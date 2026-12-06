"""Synthesized stand-ins for four sound effects nobody had a generator for (2026-12-05):
Audio 29 Core Hit, Audio 30/31 Card Reveal Rare/Legendary and Audio 32 Logo Intro Sting
(Docs/AI/AUDIO_ASSET_PROMPTS.md). Layered additive synthesis: pitch-dropping sine thumps,
inharmonic bell partials, filtered noise and a small convolution tail. Everything is seeded, so a
re-run writes the same files.

Writes 44.1 kHz 16-bit WAV into Assets/Audio/SFX/ and prints a check per file (duration, peak, RMS,
spectral centroid, DC, clipping, edge samples); the asserts at the end fail the run if a file clips,
clicks at an edge or misses its length. The .meta files and the cue wiring are not touched here, so
re-running after a tweak keeps every reference.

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
)


def main():
    results = {}
    for seed, (name, build, seconds) in enumerate(SOUNDS):
        pcm = to_int16(normalise(build(np.random.default_rng(seed))))
        wavfile.write(OUT / name, SR, pcm)
        stats = report(name, pcm)
        assert abs(stats['duration'] - seconds) < 0.01, name
        assert stats['clipped'] == 0 and stats['edge'] == 0, name
        assert abs(stats['dc']) < 0.002, name
        results[name] = stats
    rare, legendary = results['sfx_card_reveal_rare.wav'], results['sfx_card_reveal_legendary.wav']
    assert legendary['energy'] > 3 * rare['energy'], 'Legendary must be clearly bigger than Rare'


if __name__ == '__main__':
    main()
