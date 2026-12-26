"""Synthesized stand-ins for four sound effects nobody had a generator for (2026-12-05):
Audio 29 Core Hit, Audio 30/31 Card Reveal Rare/Legendary and Audio 32 Logo Intro Sting
(Docs/AI/AUDIO_ASSET_PROMPTS.md). Layered additive synthesis: pitch-dropping sine thumps,
inharmonic bell partials, filtered noise and a small convolution tail. Everything is seeded, so a
re-run writes the same files.

Writes 44.1 kHz 16-bit WAV into Assets/Audio/SFX/ and prints a check per file (duration, peak, RMS,
spectral centroid, DC, clipping, edge samples); the asserts at the end fail the run if a file clips,
clicks at an edge or misses its length. The .meta files and the cue wiring are not touched here, so
re-running after a tweak keeps every reference.

2026-12-07 (WEAPON_FEEL): a fire and a critical clip for each of the nine weapons
(sfx_weapon_<id>_fire/_critical.wav), appended after the four above so their seeds and bytes stay put.

2026-12-15 (STAGE_AUDIO §3.4): four more weapons at the end of WEAPONS, then 25 tower, enemy, boss and
transition cues (CUES) after the weapon block - again appended, so the 22 older files do not change.

Run: python Tools/synth_sfx.py          (needs numpy and scipy)
"""
import pathlib

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, fftconvolve, sosfilt

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / 'Assets' / 'Audio' / 'SFX'
SR = 44100
PEAK_DBFS = -3.0
# Metallic bar/bell partial ratios shared by both card reveals, so Rare and Legendary sound related.
STEEL_RATIOS = (1.0, 2.0, 2.76, 4.07, 5.40)


def timeline(seconds):
    return np.arange(int(round(seconds * SR))) / SR


def filt(x, kind, cutoff, order=2):
    return sosfilt(butter(order, cutoff, btype=kind, fs=SR, output='sos'), x)


def phase(freq):
    """Phase of a sine whose frequency changes per sample (pitch glides without clicks)."""
    return 2 * np.pi * np.cumsum(freq) / SR


def smooth_attack(t, start, seconds):
    """0 before start, a raised-cosine rise over `seconds`, then 1."""
    x = np.clip((t - start) / seconds, 0.0, 1.0)
    return 0.5 - 0.5 * np.cos(np.pi * x)


def edge_fades(x, fade_in_ms=1.5, fade_out_ms=25.0):
    """Raised-cosine fades so the first and last sample are exactly zero (no click)."""
    x = x.copy()
    n_in, n_out = int(SR * fade_in_ms / 1000), int(SR * fade_out_ms / 1000)
    ramp_in = 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, n_in))
    ramp_out = 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, n_out))
    x[:n_in] *= ramp_in[:, None] if x.ndim == 2 else ramp_in
    x[-n_out:] *= ramp_out[:, None] if x.ndim == 2 else ramp_out
    return x


def bell(t, onset, f0, ratios, amps, decays, glide=None, attack=0.002):
    """Sum of decaying partials; `glide` multiplies the pitch over time (same curve for every partial)."""
    out = np.zeros_like(t)
    local = np.maximum(t - onset, 0.0)
    gate = smooth_attack(t, onset, attack)
    bend = glide(local) if glide is not None else 1.0
    for ratio, amp, decay in zip(ratios, amps, decays):
        out += amp * np.sin(phase(f0 * ratio * bend * (t >= onset))) * np.exp(-local / decay)
    return out * gate


def thump(t, onset, f_start, f_end, drop_tau, decay, attack=0.002, drive=1.5):
    """Low sine whose pitch falls exponentially; tanh drive adds harmonics laptop speakers can play."""
    local = np.maximum(t - onset, 0.0)
    freq = f_end + (f_start - f_end) * np.exp(-local / drop_tau)
    body = np.sin(phase(freq * (t >= onset))) * np.exp(-local / decay) * smooth_attack(t, onset, attack)
    return np.tanh(drive * body) / np.tanh(drive)


def noise_burst(t, onset, decay, rng, kind, cutoff):
    local = np.maximum(t - onset, 0.0)
    return filt(rng.standard_normal(t.size), kind, cutoff) * np.exp(-local / decay) * (t >= onset)


def core_hit(rng):
    """Audio 29: heavy low thud with a short glassy ring above it, ~0.3 s, mono."""
    t = timeline(0.32)
    low = thump(t, 0.0, 150.0, 58.0, drop_tau=0.035, decay=0.075)
    knock = noise_burst(t, 0.0, 0.012, rng, 'lowpass', 900.0)
    # Bell-inside-a-reactor: inharmonic partials kept below ~3 kHz so it never turns shrill on repeat.
    ring = bell(t, 0.004, 523.0, (1.0, 2.76, 5.40), (1.0, 0.5, 0.2), (0.13, 0.07, 0.035))
    # The ring carries the alarm through combat: the thud alone is lost on small speakers.
    x = 1.0 * low + 0.35 * knock + 0.75 * ring
    return edge_fades(filt(x, 'highpass', 30.0), fade_out_ms=30.0)


def rising(semitones, tau):
    """Pitch curve that climbs `semitones` and settles with time constant `tau`."""
    return lambda local: 2.0 ** (semitones * (1.0 - np.exp(-local / tau)) / 12.0)


def steel_strike(t, onset, f0, decay_scale, rng, glide):
    """The struck-steel core both card reveals share, plus a detuned shimmer pair on top."""
    amps = (1.0, 0.35, 0.55, 0.30, 0.18)
    decays = tuple(decay_scale * d for d in (1.0, 0.7, 0.55, 0.4, 0.3))
    body = bell(t, onset, f0, STEEL_RATIOS, amps, decays, glide=glide)
    # Two partials 7 Hz apart beat against each other: the "shimmer".
    sparkle = bell(t, onset + 0.006, f0 * 3.0, (1.0, 1.0 + 7.0 / (f0 * 3.0)), (0.22, 0.22),
                   (0.35 * decay_scale, 0.35 * decay_scale), glide=glide)
    tick = noise_burst(t, onset, 0.004, rng, 'highpass', 3000.0)
    return body + sparkle + 0.12 * tick


def card_reveal_rare(rng):
    """Audio 30: crisp struck steel with a glassy sparkle, rising about a semitone, ~0.3 s."""
    t = timeline(0.30)
    x = steel_strike(t, 0.0, 1046.5, 0.085, rng, rising(1.0, 0.07))
    return edge_fades(filt(x, 'highpass', 200.0), fade_out_ms=30.0)


def card_reveal_legendary(rng):
    """Audio 31: soft low thud, then a warm bell that rises and settles, ~1 s, Rare's family."""
    t = timeline(1.0)
    thud = filt(thump(t, 0.0, 110.0, 52.0, drop_tau=0.05, decay=0.11, attack=0.006, drive=1.2), 'lowpass', 400.0)
    # Same steel strike a sixth lower, longer and gliding up two semitones before it settles.
    glide = rising(2.0, 0.12)
    strike = steel_strike(t, 0.03, 783.99, 0.38, rng, glide)
    # Warm harmonic layer under the steel: what makes it "amber" rather than another clang.
    warm = bell(t, 0.03, 783.99 / 2.0, (1.0, 2.0, 3.0), (0.55, 0.30, 0.12), (0.45, 0.35, 0.25),
                glide=glide, attack=0.06)
    x = 0.9 * thud + 0.8 * strike + 0.7 * warm
    return edge_fades(filt(x, 'highpass', 30.0), fade_out_ms=60.0)


def room_tail(x_mono, rng, seconds, decay, wet):
    """Stereo from mono through two decorrelated exponential-noise impulse responses."""
    t = timeline(seconds)
    channels = []
    for _ in range(2):
        ir = filt(rng.standard_normal(t.size), 'lowpass', 5000.0) * np.exp(-t / decay)
        ir /= np.sqrt(np.sum(ir ** 2))
        channels.append(x_mono + wet * fftconvolve(x_mono, ir)[:x_mono.size])
    return np.stack(channels, axis=1)


def logo_intro(rng):
    """Audio 32: warm swell, distant machine powering on, amber chime at the peak, ~2.5 s stereo.

    The intro starts the clip at 0.6 s and its flare peaks at 1.1 s (MainMenuLogoIntro), so the
    swell peaks and the chime lands about 0.5 s into the clip.
    """
    t = timeline(2.5)
    peak = 0.5
    swell_env = smooth_attack(t, 0.0, peak) * np.exp(-np.maximum(t - peak, 0.0) / 0.9)
    swell = sum(a * np.sin(2 * np.pi * f * t) for f, a in ((55.0, 1.0), (110.0, 0.55), (164.8, 0.2)))
    swell = filt(swell * swell_env, 'lowpass', 500.0)

    # Distant machine: a saw-ish tone spinning up from 38 to 82 Hz, heavily filtered so it stays far away.
    spin = 82.0 - 44.0 * np.exp(-t / 0.45)
    machine_phase = phase(spin)
    machine = sum(np.sin(k * machine_phase) / k for k in range(1, 7))
    machine = filt(machine, 'bandpass', (90.0, 700.0)) * smooth_attack(t, 0.05, 0.45) * np.exp(-t / 1.2)
    rumble = filt(rng.standard_normal(t.size), 'bandpass', (180.0, 360.0), order=2) * swell_env

    # Two notes at most: the amber chime and a soft fifth above it.
    chime = bell(t, peak, 587.33, (1.0, 2.0, 2.76, 4.07), (1.0, 0.4, 0.3, 0.12), (0.75, 0.5, 0.35, 0.2), attack=0.004)
    fifth = bell(t, peak + 0.09, 880.0, (1.0, 2.76), (0.4, 0.12), (0.6, 0.3), attack=0.01)

    dry = 0.9 * swell + 0.35 * machine + 0.08 * rumble + 0.45 * chime + 0.45 * fifth
    stereo = room_tail(filt(dry, 'highpass', 28.0), rng, 1.6, 0.45, wet=0.5)
    return edge_fades(stereo, fade_in_ms=40.0, fade_out_ms=300.0)


# ---- Weapon cues (2026-12-07, WEAPON_FEEL): one fire and one critical clip per weapon ----------
# Each weapon gets its own family (crack, click, blast, zap, chime, thump, swell, rail, whoosh) so a
# Rapid and a Spread stay apart when six slots fire at once (Weapons.md, Audio). The critical clip
# is the same shot with a bright rising steel ping on top: the shot stays recognisable, the ping is
# the payoff. Rapid-fire clips stay under their cue interval (MinFireCueIntervalSeconds).

def sweep(t, onset, f_start, f_end, tau, decay, harmonics=1):
    """Tone gliding exponentially from f_start to f_end; odd harmonics make it buzzier."""
    local = np.maximum(t - onset, 0.0)
    ph = phase((f_end + (f_start - f_end) * np.exp(-local / tau)) * (t >= onset))
    tone = sum(np.sin((2 * k - 1) * ph) / (2 * k - 1) for k in range(1, harmonics + 1))
    return tone * np.exp(-local / decay) * smooth_attack(t, onset, 0.002)


def whoosh(t, onset, attack, decay, rng, band):
    local = np.maximum(t - onset, 0.0)
    env = smooth_attack(t, onset, attack) * np.exp(-np.maximum(local - attack, 0.0) / decay)
    return filt(rng.standard_normal(t.size), 'bandpass', band) * env


def fire_rapid(t, rng):
    crack = noise_burst(t, 0.0, 0.010, rng, 'bandpass', (1500.0, 6000.0))
    body = thump(t, 0.0, 320.0, 140.0, drop_tau=0.01, decay=0.022)
    click = bell(t, 0.0, 2200.0, (1.0, 2.76), (1.0, 0.4), (0.012, 0.006))
    return crack + 0.6 * body + 0.25 * click


def fire_smg(t, rng):
    tick = noise_burst(t, 0.0, 0.006, rng, 'highpass', 2500.0)
    click = bell(t, 0.0, 3200.0, (1.0, 2.0), (1.0, 0.3), (0.009, 0.005))
    body = thump(t, 0.0, 420.0, 220.0, drop_tau=0.006, decay=0.012)
    return tick + 0.35 * click + 0.35 * body


def fire_spread(t, rng):
    blast = noise_burst(t, 0.0, 0.045, rng, 'lowpass', 3000.0)
    body = thump(t, 0.0, 180.0, 60.0, drop_tau=0.02, decay=0.06, drive=2.0)
    rattle = noise_burst(t, 0.012, 0.02, rng, 'bandpass', (2000.0, 5000.0))
    return blast + 0.9 * body + 0.3 * rattle


def fire_beam(t, rng):
    zap = sweep(t, 0.0, 2200.0, 650.0, tau=0.03, decay=0.06, harmonics=3)
    hum = sweep(t, 0.0, 440.0, 330.0, tau=0.05, decay=0.08)
    fizz = noise_burst(t, 0.0, 0.02, rng, 'highpass', 4000.0)
    return zap + 0.4 * hum + 0.12 * fizz


def fire_cryo(t, rng):
    glass = bell(t, 0.0, 1568.0, (1.0, 2.76, 5.40), (1.0, 0.5, 0.25), (0.09, 0.05, 0.03))
    hiss = whoosh(t, 0.0, 0.004, 0.05, rng, (5000.0, 12000.0))
    crack = noise_burst(t, 0.0, 0.004, rng, 'highpass', 3000.0)
    return 0.8 * glass + 0.5 * hiss + 0.3 * crack


def fire_launcher(t, rng):
    tube = thump(t, 0.0, 150.0, 45.0, drop_tau=0.05, decay=0.12, drive=2.2)
    puff = noise_burst(t, 0.0, 0.04, rng, 'lowpass', 800.0)
    latch = bell(t, 0.03, 1100.0, (1.0, 2.76), (1.0, 0.4), (0.02, 0.01))
    return tube + 0.6 * puff + 0.15 * latch


def fire_nova(t, rng):
    swell = sweep(t, 0.0, 300.0, 900.0, tau=0.06, decay=0.12, harmonics=2)
    ring = bell(t, 0.03, 587.33, (1.0, 1.5, 2.0), (1.0, 0.5, 0.3), (0.16, 0.12, 0.08), attack=0.01)
    air = whoosh(t, 0.0, 0.03, 0.06, rng, (800.0, 3000.0))
    return 0.6 * swell + 0.8 * ring + 0.25 * air


def fire_railgun(t, rng):
    snap = noise_burst(t, 0.0, 0.005, rng, 'highpass', 2000.0)
    zing = sweep(t, 0.0, 3200.0, 700.0, tau=0.05, decay=0.12, harmonics=2)
    steel = bell(t, 0.0, 1200.0, STEEL_RATIOS, (1.0, 0.35, 0.5, 0.3, 0.15), (0.15, 0.1, 0.08, 0.05, 0.04))
    body = thump(t, 0.0, 95.0, 40.0, drop_tau=0.04, decay=0.14, drive=2.0)
    return 1.2 * snap + 0.5 * zing + 0.45 * steel + 0.9 * body


def fire_scorcher(t, rng):
    flame = whoosh(t, 0.0, 0.015, 0.06, rng, (400.0, 2500.0))
    roar = whoosh(t, 0.0, 0.02, 0.07, rng, (80.0, 300.0))
    crackle = noise_burst(t, 0.03, 0.008, rng, 'highpass', 3500.0) * (rng.random(t.size) > 0.7)
    return flame + 0.8 * roar + 0.3 * crackle


def fire_arc_caster(t, rng):
    zap = sweep(t, 0.0, 1800.0, 900.0, tau=0.04, decay=0.06, harmonics=4)
    crackle = noise_burst(t, 0.0, 0.05, rng, 'highpass', 2500.0) * (rng.random(t.size) > 0.8)
    fizz = noise_burst(t, 0.0, 0.015, rng, 'bandpass', (3000.0, 8000.0))
    return 0.7 * zap + 0.8 * crackle + 0.2 * fizz


def fire_shredder(t, rng):
    # Shrapnel rip: noise chopped at ~70 Hz so it tears instead of hissing.
    rip = noise_burst(t, 0.0, 0.06, rng, 'bandpass', (700.0, 3500.0)) * (0.55 + 0.45 * np.sign(np.sin(2 * np.pi * 70.0 * t)))
    body = thump(t, 0.0, 240.0, 90.0, drop_tau=0.015, decay=0.04, drive=2.0)
    grit = noise_burst(t, 0.01, 0.02, rng, 'highpass', 4000.0) * (rng.random(t.size) > 0.75)
    return rip + 0.6 * body + 0.3 * grit


def fire_glaive(t, rng):
    # Spinning whir: air whoosh pulsed at a blade rate that speeds up, over a rising tone.
    spin = 0.5 + 0.5 * np.sin(phase(28.0 + 30.0 * t / t[-1]))
    air = whoosh(t, 0.0, 0.03, 0.12, rng, (900.0, 4000.0)) * spin
    tone = sweep(t, 0.0, 520.0, 780.0, tau=0.08, decay=0.15, harmonics=2)
    return air + 0.35 * tone


def fire_mine_layer(t, rng):
    drop = thump(t, 0.0, 210.0, 85.0, drop_tau=0.02, decay=0.07, drive=1.8)
    clunk = bell(t, 0.012, 640.0, (1.0, 2.31, 3.87), (1.0, 0.5, 0.25), (0.05, 0.03, 0.02))
    latch = noise_burst(t, 0.06, 0.006, rng, 'highpass', 2500.0)
    return drop + 0.6 * clunk + 0.3 * latch


def critical_ping(t, onset, f0):
    """The shared payoff: a bright steel ping rising two semitones, pitched per weapon family."""
    return bell(t, onset, f0, STEEL_RATIOS[:4], (1.0, 0.3, 0.45, 0.2), (0.09, 0.06, 0.045, 0.03),
                glide=rising(2.0, 0.03))


# (id, fire recipe, fire seconds, critical ping Hz) - ids match WeaponData._weaponId without "weapon_".
WEAPONS = (
    ('rapid', fire_rapid, 0.08, 2093.0),
    ('smg', fire_smg, 0.06, 2637.0),
    ('spread', fire_spread, 0.20, 1760.0),
    ('beam', fire_beam, 0.16, 2349.3),
    ('cryo', fire_cryo, 0.20, 3136.0),
    ('launcher', fire_launcher, 0.28, 1318.5),
    ('nova', fire_nova, 0.30, 1760.0),
    ('railgun', fire_railgun, 0.36, 1568.0),
    ('scorcher', fire_scorcher, 0.18, 1975.5),
    # 2026-12-15 (NEW_WEAPONS, STAGE_AUDIO §3.4): appended, so the seeds of the nine above stay put.
    ('arc_caster', fire_arc_caster, 0.16, 2793.8),
    ('shredder', fire_shredder, 0.18, 1661.2),
    ('glaive', fire_glaive, 0.26, 2217.5),
    ('mine_layer', fire_mine_layer, 0.22, 1480.0),
)
CRITICAL_EXTRA_SECONDS = 0.10


def weapon_fire(recipe, seconds):
    def build(rng):
        t = timeline(seconds)
        return edge_fades(filt(recipe(t, rng), 'highpass', 35.0), fade_out_ms=min(25.0, seconds * 250))
    return build


def weapon_critical(recipe, seconds, ping_hz):
    def build(rng):
        t = timeline(seconds + CRITICAL_EXTRA_SECONDS)
        x = recipe(t, rng) + 0.7 * critical_ping(t, 0.004, ping_hz)
        return edge_fades(filt(x, 'highpass', 35.0), fade_out_ms=30.0)
    return build


# ---- Towers, enemies, bosses and transitions (2026-12-15, STAGE_AUDIO §3.4) ----------------------
# Built by weapon_fire (highpass + edge fades), appended after the weapon block so no older seed moves.

def gate(t, start, end, ramp=0.008):
    """1 between start and end with short raised-cosine ramps: a held note without clicks."""
    return smooth_attack(t, start, ramp) * (1.0 - smooth_attack(t, end - ramp, ramp))


def saw(ph, partials):
    return sum(np.sin(k * ph) / k for k in range(1, partials + 1))


def tower_ballista(t, rng):
    snap = bell(t, 0.0, 330.0, (1.0, 2.0, 3.0, 4.0), (1.0, 0.6, 0.35, 0.2), (0.05, 0.035, 0.025, 0.02),
                glide=lambda local: 1.0 - 0.15 * (1.0 - np.exp(-local / 0.02)))
    bolt = whoosh(t, 0.01, 0.02, 0.07, rng, (600.0, 3000.0))
    return snap + 0.7 * bolt


def tower_mortar(t, rng):
    tube = thump(t, 0.0, 110.0, 40.0, drop_tau=0.05, decay=0.14, drive=2.4)
    puff = noise_burst(t, 0.0, 0.05, rng, 'lowpass', 500.0)
    return tube + 0.5 * puff


def tower_sentinel(t, rng):
    zap = sweep(t, 0.0, 2600.0, 1200.0, tau=0.02, decay=0.03, harmonics=3)
    fizz = noise_burst(t, 0.0, 0.012, rng, 'highpass', 4000.0)
    return zap + 0.25 * fizz


def tower_support(t, rng):
    chime = bell(t, 0.0, 880.0, (1.0, 2.0, 3.0), (1.0, 0.3, 0.12), (0.12, 0.08, 0.05), glide=rising(3.0, 0.06), attack=0.012)
    air = whoosh(t, 0.0, 0.04, 0.06, rng, (2000.0, 6000.0))
    return chime + 0.08 * air


def tower_build(t, rng):
    # Ratchet: five clicks 50 ms apart, then the clamp lands.
    ratchet = sum(noise_burst(t, 0.05 * k, 0.004, rng, 'highpass', 2000.0)
                  + 0.4 * bell(t, 0.05 * k, 1800.0 + 60.0 * k, (1.0, 2.76), (1.0, 0.3), (0.012, 0.006))
                  for k in range(5))
    clamp = thump(t, 0.3, 180.0, 70.0, drop_tau=0.02, decay=0.07, drive=2.0)
    ring = bell(t, 0.3, 420.0, STEEL_RATIOS, (1.0, 0.35, 0.5, 0.3, 0.15), (0.12, 0.08, 0.06, 0.04, 0.03))
    return 0.5 * ratchet + clamp + 0.5 * ring


def tower_upgrade(t, rng):
    first = saw(phase(392.0 + 131.0 * smooth_attack(t, 0.0, 0.18)), 5) * gate(t, 0.0, 0.26)
    second = saw(phase(523.0 + 261.0 * smooth_attack(t, 0.28, 0.18)), 5) * gate(t, 0.28, 0.6) * np.exp(-np.maximum(t - 0.4, 0.0) / 0.08)
    servo = whoosh(t, 0.0, 0.05, 0.4, rng, (1500.0, 3500.0))
    return filt(first + second, 'lowpass', 3500.0) + 0.15 * servo


def chaser_death(t, rng):
    crunch = noise_burst(t, 0.0, 0.04, rng, 'bandpass', (800.0, 4000.0)) * (rng.random(t.size) > 0.6)
    body = thump(t, 0.0, 260.0, 120.0, drop_tau=0.015, decay=0.04)
    return crunch + 0.5 * body


def chaser_attack(t, rng):
    return whoosh(t, 0.0, 0.03, 0.05, rng, (3000.0, 9000.0))


def ranged_death(t, rng):
    glass = bell(t, 0.0, 1975.5, (1.0, 2.76, 5.40), (1.0, 0.5, 0.3), (0.06, 0.035, 0.02))
    pop = noise_burst(t, 0.0, 0.006, rng, 'highpass', 1500.0)
    shards = noise_burst(t, 0.02, 0.05, rng, 'highpass', 5000.0) * (rng.random(t.size) > 0.9)
    return glass + 0.8 * pop + 0.5 * shards


def ranged_attack(t, rng):
    # Charge whine: rises in pitch and in level over the Gunner's windup.
    whine = sweep(t, 0.0, 600.0, 2400.0, tau=0.12, decay=1.0, harmonics=2) * smooth_attack(t, 0.0, 0.25)
    return whine * gate(t, 0.0, 0.35, ramp=0.04)


def bruiser_death(t, rng):
    impact = thump(t, 0.0, 120.0, 40.0, drop_tau=0.05, decay=0.2, drive=2.5)
    clatter = sum(bell(t, onset, f0, STEEL_RATIOS, (1.0, 0.35, 0.5, 0.3, 0.15), (0.1, 0.07, 0.05, 0.035, 0.025))
                  for onset, f0 in ((0.0, 220.0), (0.12, 260.0), (0.25, 190.0)))
    debris = noise_burst(t, 0.0, 0.15, rng, 'lowpass', 1500.0)
    return impact + 0.5 * clatter + 0.4 * debris


def bruiser_attack(t, rng):
    # Growl-rev: a low saw revving up, chopped at 25 Hz.
    rev = saw(phase(70.0 + 70.0 * smooth_attack(t, 0.0, 0.3)), 6) * (0.6 + 0.4 * np.sin(2 * np.pi * 25.0 * t))
    return filt(rev, 'lowpass', 900.0) * smooth_attack(t, 0.0, 0.08) * np.exp(-np.maximum(t - 0.25, 0.0) / 0.08)


def areacontrol_death(t, rng):
    boom = thump(t, 0.0, 90.0, 45.0, drop_tau=0.06, decay=0.18, drive=2.0)
    hollow = bell(t, 0.0, 180.0, (1.0, 2.3, 3.9), (1.0, 0.5, 0.25), (0.2, 0.12, 0.08))
    rush = noise_burst(t, 0.0, 0.08, rng, 'lowpass', 1200.0)
    return boom + 0.6 * hollow + 0.4 * rush


def areacontrol_attack(t, rng):
    cough = thump(t, 0.0, 160.0, 70.0, drop_tau=0.02, decay=0.06, drive=2.0)
    puff = noise_burst(t, 0.0, 0.05, rng, 'lowpass', 1200.0)
    return cough + 0.7 * puff


def support_death(t, rng):
    down = sweep(t, 0.0, 900.0, 120.0, tau=0.18, decay=0.35, harmonics=3)
    hum = np.sin(2 * np.pi * 110.0 * t) * np.exp(-t / 0.2)
    return down + 0.4 * hum


def support_attack(t, rng):
    hum = sum(a * np.sin(2 * np.pi * f * t) for f, a in ((110.0, 1.0), (220.0, 0.5), (330.0, 0.25), (660.0, 0.1)))
    return hum * smooth_attack(t, 0.0, 0.3) * np.exp(-np.maximum(t - 0.3, 0.0) / 0.06)


def saboteur_death(t, rng):
    # Spark sputter: sparse crackles that thin out, over a short dying zap.
    sparks = noise_burst(t, 0.0, 0.15, rng, 'highpass', 2500.0) * (rng.random(t.size) > 0.97 - 0.2 * np.exp(-t / 0.1))
    zap = sweep(t, 0.0, 1600.0, 500.0, tau=0.05, decay=0.08, harmonics=3)
    return sparks + 0.4 * zap


def saboteur_attack(t, rng):
    screech = sweep(t, 0.0, 2400.0, 3100.0, tau=0.1, decay=0.4, harmonics=4) * gate(t, 0.0, 0.3, ramp=0.02)
    grind = noise_burst(t, 0.0, 0.2, rng, 'bandpass', (2500.0, 4500.0))
    return screech + 0.4 * grind


def splitter_death(t, rng):
    squelch = noise_burst(t, 0.0, 0.06, rng, 'lowpass', 2000.0)
    split = bell(t, 0.01, 600.0, (1.0, 1.07, 2.76), (1.0, 1.0, 0.4), (0.12, 0.12, 0.05),
                 glide=lambda local: 1.0 - 0.2 * (1.0 - np.exp(-local / 0.08)))
    body = thump(t, 0.0, 200.0, 90.0, drop_tau=0.02, decay=0.05)
    return squelch + 0.6 * split + 0.5 * body


def splitter_attack(t, rng):
    return sum(bell(t, onset, 1400.0, (1.0, 2.76), (1.0, 0.4), (0.012, 0.006))
               + 0.5 * noise_burst(t, onset, 0.003, rng, 'highpass', 2000.0) for onset in (0.0, 0.05))


def boss_eruption(t, rng):
    rumble = filt(rng.standard_normal(t.size), 'lowpass', 120.0) * smooth_attack(t, 0.0, 0.05) * np.exp(-t / 0.6)
    blast = thump(t, 0.0, 70.0, 30.0, drop_tau=0.1, decay=0.5, drive=3.0)
    debris = noise_burst(t, 0.15, 0.4, rng, 'highpass', 1500.0) * (rng.random(t.size) > 0.97)
    return 2.0 * rumble + blast + 0.6 * debris


def boss_enrage(t, rng):
    rise = saw(phase(110.0 + 330.0 * smooth_attack(t, 0.0, 0.6)), 6) * smooth_attack(t, 0.0, 0.4)
    return np.tanh(3.0 * rise) * gate(t, 0.0, 0.75, ramp=0.05)


def stage_change(t, rng):
    air = whoosh(t, 0.0, 0.25, 0.2, rng, (300.0, 4000.0))
    shimmer = bell(t, 0.25, 1318.5, (1.0, 1.0 + 7.0 / 1318.5, 2.0), (0.5, 0.5, 0.2), (0.3, 0.3, 0.15), attack=0.02)
    return air + 0.6 * shimmer


def boss_helper_call(t, rng):
    horn = saw(phase(146.8 * np.ones_like(t)), 8) + 0.6 * saw(phase(220.0 * np.ones_like(t)), 8)
    return filt(horn, 'lowpass', 1800.0) * gate(t, 0.0, 0.65, ramp=0.04) * np.exp(-t / 0.5)


def event_warning(t, rng):
    square = lambda f: sum(np.sin((2 * k - 1) * 2 * np.pi * f * t) / (2 * k - 1) for k in range(1, 5))
    return square(660.0) * gate(t, 0.0, 0.3) + square(494.0) * gate(t, 0.35, 0.7)


# (file name, recipe, seconds). Enemy ids follow Enemy_<Id>.asset (ranged = Gunner, areacontrol =
# Mortar, support = Relay Warden).
CUES = (
    ('sfx_tower_ballista_fire.wav', tower_ballista, 0.24),
    ('sfx_tower_mortar_fire.wav', tower_mortar, 0.35),
    ('sfx_tower_sentinel_fire.wav', tower_sentinel, 0.12),
    ('sfx_tower_support_fire.wav', tower_support, 0.30),
    ('sfx_tower_build.wav', tower_build, 0.55),
    ('sfx_tower_upgrade.wav', tower_upgrade, 0.60),
    ('sfx_enemy_chaser_death.wav', chaser_death, 0.22),
    ('sfx_enemy_chaser_attack.wav', chaser_attack, 0.18),
    ('sfx_enemy_ranged_death.wav', ranged_death, 0.25),
    ('sfx_enemy_ranged_attack.wav', ranged_attack, 0.35),
    ('sfx_enemy_bruiser_death.wav', bruiser_death, 0.60),
    ('sfx_enemy_bruiser_attack.wav', bruiser_attack, 0.45),
    ('sfx_enemy_areacontrol_death.wav', areacontrol_death, 0.50),
    ('sfx_enemy_areacontrol_attack.wav', areacontrol_attack, 0.30),
    ('sfx_enemy_support_death.wav', support_death, 0.55),
    ('sfx_enemy_support_attack.wav', support_attack, 0.45),
    ('sfx_enemy_saboteur_death.wav', saboteur_death, 0.40),
    ('sfx_enemy_saboteur_attack.wav', saboteur_attack, 0.30),
    ('sfx_enemy_splitter_death.wav', splitter_death, 0.35),
    ('sfx_enemy_splitter_attack.wav', splitter_attack, 0.15),
    ('sfx_boss_eruption.wav', boss_eruption, 1.50),
    ('sfx_boss_enrage.wav', boss_enrage, 0.75),
    ('sfx_stage_change.wav', stage_change, 0.80),
    ('sfx_boss_helper_call.wav', boss_helper_call, 0.70),
    ('sfx_event_warning.wav', event_warning, 0.75),
)


def normalise(x):
    return x * (10 ** (PEAK_DBFS / 20) / np.max(np.abs(x)))


def to_int16(x):
    return np.round(np.clip(x, -1.0, 1.0) * 32767).astype(np.int16)


def report(name, pcm):
    x = pcm.astype(np.float64) / 32767
    mono = x.mean(axis=1) if x.ndim == 2 else x
    spectrum = np.abs(np.fft.rfft(mono))
    freqs = np.fft.rfftfreq(mono.size, 1 / SR)
    centroid = float(np.sum(freqs * spectrum) / np.sum(spectrum))
    window = int(0.05 * SR)
    loudest = max(np.sqrt(np.mean(mono[i:i + window] ** 2)) for i in range(0, mono.size - window, window // 2))
    stats = {
        'duration': mono.size / SR,
        'peak_db': 20 * np.log10(np.max(np.abs(x))),
        'rms_db': 20 * np.log10(np.sqrt(np.mean(mono ** 2))),
        'loudest50ms_db': 20 * np.log10(loudest),
        'energy': float(np.sum(mono ** 2) / SR),
        'centroid_hz': centroid,
        'dc': float(np.mean(x)),
        'clipped': int(np.sum(np.abs(pcm.astype(np.int32)) >= 32767)),
        'edge': int(max(np.max(np.abs(pcm[:1])), np.max(np.abs(pcm[-1:])))),
    }
    print(f"{name:32s} {stats['duration']:.2f}s peak {stats['peak_db']:.1f} dBFS  rms {stats['rms_db']:.1f}"
          f"  loudest50ms {stats['loudest50ms_db']:.1f}  energy {stats['energy']:.4f}"
          f"  centroid {stats['centroid_hz']:.0f} Hz  dc {stats['dc']:+.5f}"
          f"  clipped {stats['clipped']}  edge {stats['edge']}  ch {pcm.shape[1] if pcm.ndim == 2 else 1}")
    return stats


SOUNDS = (
    ('sfx_core_hit.wav', core_hit, 0.32),
    ('sfx_card_reveal_rare.wav', card_reveal_rare, 0.30),
    ('sfx_card_reveal_legendary.wav', card_reveal_legendary, 1.0),
    ('sfx_logo_intro_hum.wav', logo_intro, 2.5),
) + tuple(
    entry
    for weapon, recipe, seconds, ping in WEAPONS
    for entry in ((f'sfx_weapon_{weapon}_fire.wav', weapon_fire(recipe, seconds), seconds),
                  (f'sfx_weapon_{weapon}_critical.wav', weapon_critical(recipe, seconds, ping),
                   seconds + CRITICAL_EXTRA_SECONDS))
) + tuple((name, weapon_fire(recipe, seconds), seconds) for name, recipe, seconds in CUES)


def band_energy(pcm, centre_hz):
    """Energy within +-15 % of centre_hz: how much a critical clip's ping adds over the plain shot."""
    x = pcm.astype(np.float64) / 32767
    spectrum = np.abs(np.fft.rfft(x)) ** 2
    freqs = np.fft.rfftfreq(x.size, 1 / SR)
    return float(np.sum(spectrum[(freqs > 0.85 * centre_hz) & (freqs < 1.15 * centre_hz)]))


def main():
    results = {}
    for seed, (name, build, seconds) in enumerate(SOUNDS):
        pcm = to_int16(normalise(build(np.random.default_rng(seed))))
        wavfile.write(OUT / name, SR, pcm)
        stats = report(name, pcm)
        assert abs(stats['duration'] - seconds) < 0.01, name
        assert stats['clipped'] == 0 and stats['edge'] == 0, name
        assert abs(stats['dc']) < 0.002, name
        stats['pcm'] = pcm
        results[name] = stats
    rare, legendary = results['sfx_card_reveal_rare.wav'], results['sfx_card_reveal_legendary.wav']
    assert legendary['energy'] > 3 * rare['energy'], 'Legendary must be clearly bigger than Rare'
    for weapon, _, _, ping in WEAPONS:
        fire = band_energy(results[f'sfx_weapon_{weapon}_fire.wav']['pcm'], ping)
        crit = band_energy(results[f'sfx_weapon_{weapon}_critical.wav']['pcm'], ping)
        print(f'{weapon:9s} ping band {ping:.0f} Hz: crit/fire energy x{crit / fire:.1f}')
        assert crit > 2 * fire, f'{weapon}: the crit ping must stand out from the shot'
    centroids = sorted(results[f'sfx_weapon_{w}_fire.wav']['centroid_hz'] for w, *_ in WEAPONS)
    print('weapon fire centroids, Hz:', ', '.join(f'{c:.0f}' for c in centroids))


if __name__ == '__main__':
    main()
