# 3D-Evaluation: Kann HEARTFORGE vom 2D- zum 3D-Spiel werden?

Stand: 2026-11-30. Status: Bewertung, keine Entscheidung. Owner-Anfrage: "Evaluiere die Möglichkeit, aus dem
2D- ein 3D-Spiel zu machen." Alle Aufwände sind **Schätzungen** in Personenwochen (PW) für einen Entwickler mit
KI-Agenten. Alle Zählungen stammen aus einer Suche im Code am 2026-11-30.

## 1. Kurzfazit

Technisch ist der Weg zu 3D offener, als die Vision vermuten lässt. Die Spiellogik nutzt Physics2D fast nur für
Abfragen (Kreis-Overlaps), nicht für Simulation. Die Spielstände speichern keine Weltpositionen. Teuer ist die Kunst:
Rund 45 Figuren, Türme und der Core sowie 15 Umgebungssets müssten als 3D-Modelle neu entstehen, mit Rig und
Animation. Die Gründe, aus denen der Owner am 2026-09-21 2.5D ausgeschlossen hat, gelten weiter.
**Empfehlung: Option A** (2D bleibt), ergänzt um die schon beschlossene Schein-Tiefe. 3D soll nur als **Quelle für
Sprites** dienen. Option D kann ein Prototyp von 1-2 Tagen auf einem Nebenzweig klären.

## 2. Was heute an 2D hängt

### 2.1 Zahlen aus dem Code

| Bereich | Treffer | Dateien | Bemerkung |
| --- | --- | --- | --- |
| Skripte gesamt (`Assets/Scripts/**/*.cs`) | - | 373 | eine Kompiliereinheit, kein `.asmdef` |
| `Rigidbody2D`, `Collider2D`, `Physics2D`, `RaycastHit2D` | 94 | 21 | Kern: Player, Enemy, Boss, Projektil, HitReceiver, Tower, Net |
| davon echte `Physics2D.*`-Aufrufe | 16 | 10 | 11x `OverlapCircle(NonAlloc/All)`, 2x `Raycast(All)`, 1x `CircleCastAll` |
| `SpriteRenderer` | 177 | 36 | jede sichtbare Weltfigur, Marker, Ringe, Badges |
| `sortingOrder` / `sortingLayer` / `Light2D` / `ShadowCaster2D` | 105 | 48 | Zeichenreihenfolge per Sorting-Layer |
| `Light2D` im Code | 3 | 1 | nur `ArenaStageCrossfade`; Szenen nicht geprüft (GUID-Referenzen) |
| `Vector2` in `Assets/Scripts` | 1528 | 124 | rund 900 unter `Gameplay/`, der Rest ist UI-Layout und bleibt |
| `Vector2`/2D-Typen in `Assets/Editor` | 207 | 13 | `DebugAutopilot` 60, Layout-Tools, 5 Testklassen |
| `ScreenToWorldPoint` / `WorldToScreenPoint` / `WorldToViewportPoint` | 10 | 5 | Zielen, Fadenkreuz, Core-Warnung, Turm-Panel, Autopilot |
| Rotation nur um Z (`Quaternion.Euler(0f, 0f, ...)`) | 28 | 19 | Projektile, Boss-Marken, Ringe, Barrikaden |

### 2.2 Systeme, die 2D voraussetzen

- **Kamera:** `CameraFollowController` rahmt die Arena über `orthographicSize` (Arena-Höhe, Seitenverhältnis,
  Co-op-Skalierung). `BossIntroDirector` leiht sich die Kamera über `SetFocus`.
- **Zielen:** `PlayerAimResolver` liest die Maus als Bildschirmposition und rechnet sie mit `ScreenToWorldPoint` in
  die Welt um. Das klappt nur bei orthografischer Kamera.
- **Treffer und Gegner:** `CombatHitReceiver`, `CombatProjectile`, `EnemyRuntimeController`, `BossSignatureRunner`,
  `BossSignatureMath` mit eigenen Tests. Alles rechnet auf der XY-Ebene.
- **Arena:** `StageArenaArtPresenter` (+ `.Layout`), `ArenaLayoutRuntime`, `ArenaLayoutVariant`,
  `StageArenaLayoutData`, `StageArenaMazeGenerator`, `LaneGraph`. Die 15 Layouts schreibt
  `Tools/build_arena_layouts.py` als 2D-Daten.
- **Netz:** `NetAvatar` synchronisiert `NetworkVariable<Vector2> _position`. `NetEnemy` und `NetBossMarks`
  übertragen 2D-Positionen und Sprite-Pfade.
- **Kunst zur Laufzeit:** Bilder werden als Bytes aus `Assets/StreamingAssets/Art/` gelesen. `SpriteSheetData`
  schneidet Zellen und kann eine Zeile schon als Animation liefern. `StageThemeData` speichert Pfade als Strings.
- **Renderer:** `Assets/Settings/Renderer2D.asset` (URP 2D Renderer) in `UniversalRP.asset`.
- **Welt-UI:** `WorldBadge`, `WorldRing`, `HudHealthBars`, `EnemyMarks`, `CoreThreatPresenter`, `AimReticlePresenter`.

### 2.3 Kunstbestand

- 123 PNG in `Assets/Art`, 118 im Spiegel `Assets/StreamingAssets/Art`, 140 Einträge in
  `Docs/AI/GRAPHICS_ASSET_PROMPTS.md`.
- Figuren: 5 Spielerklassen, 5 Bosse, 25 Gegner-Sprites (5 Typen mal 5 Stage-Varianten), 4 Türme, der Core. Die
  Spieler-Sprites sind Einzelbilder ohne Laufzyklus.
- Umgebung: pro Stage Boden-Tileset, Prop-Set und Rand-Set (15 Sets), dazu Spawn-Gate, Objective-Ring,
  Salvage-Cache.
- Jeder Prompt verlangt "seen from directly above" und "flat sprite for Unity 2D". Es gibt keine Seitenansichten.

### 2.4 Was nicht an 2D hängt

- **Spielstände:** In Dateien mit Save, Profile, Meta oder Persist im Namen steht kein `Vector2`/`Vector3`, außer in
  zwei Menü-Presentern. Die Speicherdaten enthalten also keine Weltpositionen (Stichprobe über Dateinamen, keine
  volle Prüfung).
- **Screen-Space-UI:** Karten, Shop, HUD, Skill Tree und Menüs bleiben in jeder Option, wie sie sind.
- **Spieldaten:** Karten, Factory, Währungen, Wellen und Heat sind ScriptableObjects ohne Raumbezug.

### 2.5 Festgehaltene Entscheidungen

`Docs/00_PROJECT_VISION.md` sagt an vier Stellen das Gleiche (Zeile 30, Zeile 633, Tabelle 20: "Camera: Fully
top-down 2D. Not 2.5D.", Entscheidungslog 2026-09-21): Die Kunst ist bewusst flach bestellt. Asset 46 musste neu
entstehen, weil eine Ecke in 3/4-Perspektive kam und kaputt wirkte. Ein Boden-Tileset wird unter Neigung
gleichzeitig Boden und Wand. Schein-Tiefe bringt den Großteil des Looks ohne Neuzeichnen.

Optionen B und C öffnen diese Entscheidung wieder. Das darf nur der Owner.

## 3. Optionen

### (A) Bleibt 2D, plus Schein-Tiefe

Kamera, Physik und Kunst bleiben. Die schon beschlossene Schein-Tiefe wird umgesetzt: Normal Maps für Figuren und
Türme, 2D-Licht, Schlagschatten, leichter Parallax am Rand, Y-Sortierung. `Light2D` ist heute im Code fast
ungenutzt, hier liegt also noch Luft.

- **Aufwand (Schätzung):** 0 PW für den Status quo. 1-3 PW für die Schein-Tiefe (Normal Maps für rund 45 Sprites,
  Licht pro Stage, Performance-Check mit voller Welle).
- **Risiko:** gering. Normal Maps aus KI-Sprites können unruhig wirken; ein Test an einer Figur zeigt es.
- **Spieler gewinnt:** mehr Volumen und Stimmung, gleiche Lesbarkeit.
- **Was bricht:** nichts. Der Validator `Validate Art Pipeline` muss neue Normal-Map-Dateien kennen.

### (B) 2.5D: 3D-Kamera und 3D-Umgebung, Gameplay bleibt auf der Ebene

Die Spiellogik bleibt auf der XY-Ebene mit Physics2D. Eine perspektivische Kamera schaut schräg von oben (etwa 50-70
Grad). Boden, Ränder und Props werden 3D-Geometrie. Figuren sind Billboards aus den alten Sprites oder neue
3D-Modelle.

Code, der sich ändern muss:
- Renderer wechselt von `Renderer2D` auf den Universal Renderer (echte 3D-Beleuchtung und Schatten). Sprite-Materialien
  laufen dort, 2D-Lichter nicht mehr.
- `CameraFollowController`: Rahmen über Sichtfeld und Abstand statt `orthographicSize`; das Boss-Intro ebenso.
- 10 Stellen mit `ScreenToWorldPoint`/`WorldToScreenPoint` werden zu einem Strahl-Ebene-Schnitt, vor allem
  `PlayerAimResolver`. Das Fadenkreuz muss auf dem Boden liegen.
- 105 Sorting-Stellen in 48 Dateien: Opake 3D-Meshes sortieren über den Tiefenpuffer, Sprites über Sorting-Layer.
- Welt-UI (Badges, Ringe, Lebensbalken, Marker) muss zur Kamera zeigen.
- 3D-Modelle brauchen eine Drehung um -90 Grad um X (Spielwelt XY, Kamera auf -Z, Werkzeuge liefern Y-oben). Lösbar,
  aber eine dauerhafte Stolperfalle.
- Die Arena-Layouts bleiben 2D-Daten; neu ist ein Aufbau, der aus jedem der 15 Layouts 3D-Geometrie stellt.

| Teil | PW (Schätzung) |
| --- | --- |
| Code (Renderer, Kamera, Zielen, Sortierung, Welt-UI) | 3-5 |
| 3D-Figuren (rund 45 Modelle, je Rig plus 3-5 Animationen) | 5-12 |
| 3D-Umgebung (5 Stages, Boden, Ränder, Props, Gates) | 3-6 |
| Lesbarkeit, Balance, Autopilot-Nachzug | 2-4 |
| Store-Material neu | 1 |
| **Summe** | **14-28** |

"B mit alten Sprites als Billboards" spart die Figuren-PW, ist aber genau der Bruch aus dem Entscheidungslog:
Draufsicht-Sprites ohne Seitenansicht wirken unter Neigung wie Aufkleber.

- **Risiko:** hoch. Unter Perspektive wirken Gegner oben im Bild kleiner als unten; Abstände und Ausweichwege lesen
  sich schlechter (Design Boundary 6, "readable during intense combat"). Die Stilgleichheit von rund 45 KI-Modellen
  ist offen (Abschnitt 4).
- **Spieler gewinnt:** Tiefe, Licht und Schatten, stärkere Boss-Intros, wertigere Screenshots.
- **Was bricht:**
  - Spielstände: nichts (Stichprobe, siehe 2.4).
  - Netzcode: Positionen bleiben `Vector2`; zum Sprite-Pfad käme eine Modell-ID. Klein.
  - Kunst-Pipeline: Der Bytes-aus-StreamingAssets-Weg gilt nur für PNG. 3D-Modelle laufen über normale Unity-Assets,
    also zwei Pipelines und ein zweiter Zweig im Validator.
  - Autopilot: Logik bleibt; die 3 Umrechnungen in `DebugAutopilot` müssen mit; alle Screenshot-Referenzen und
    `steam`/`trailer`-Aufnahmen neu.

### (C) Voll 3D: Physik, Modelle, Animation

Rigidbody, Collider und Physics in 3D, `Vector3` in der Spiellogik, Höhe als Spielelement, dazu alle Kunst aus B.

- **Aufwand (Schätzung):** 30-50 PW oder mehr. Alles aus B, dazu 94 Physik-Treffer in 21 Dateien, rund 900
  Vector2-Stellen unter `Gameplay/`, Boss-Signaturen samt Tests, Pfadsuche (`LaneGraph`), Netzsync auf `Vector3`,
  Arena-Layouts mit Höhendaten und der Autopilot. Faktisch ein Neubau auf altem Design.
- **Risiko:** sehr hoch. Jedes Verhalten, das Playtests seit September geschliffen haben (Hitboxen, Boss-Muster,
  Co-op-Skalierung), müsste neu bestätigt werden.
- **Spieler gewinnt:** wenig über B hinaus, solange die Höhe nicht ins Spiel eingreift. Greift sie ein (Sprünge,
  Ebenen), leidet die Lesbarkeit (Boundaries 6 und 9).
- **Was bricht:** alles aus B, dazu Netzcode (Vector3, Interpolation in drei Achsen), Arena-Daten und
  `build_arena_layouts.py`, die Edit-Mode-Tests mit 2D-Geometrie (`BossSignatureMathTests`, `BossSpawnGateTests`,
  `BurnJumpTargetTests`, `ArenaLayoutTests`, `CoopRulesTests`) und große Teile des Autopiloten.

### (D) 3D nur für die Präsentation

Die Arena bleibt 2D. 3D gibt es nur, wo keine Kampf-Lesbarkeit verlangt ist: Hauptmenü-Hintergrund (ein drehender
Core), Boss-Intros (3D-Modell in eine RenderTexture, über `BossIntroDirector` eingeblendet), vielleicht die
Klassenwahl.

- **Aufwand (Schätzung):** Menü-Core 1-2 PW, Boss-Intros für 5 Bosse 2-4 PW, zusammen 2-6 PW.
- **Risiko:** mittel. Hauptrisiko ist ein Stilbruch: Ein 3D-Boss im Intro und ein flaches Sprite im Kampf müssen als
  dasselbe Wesen lesbar sein. Einen 3D-Core **in der Arena** empfehle ich nicht.
- **Spieler gewinnt:** stärkere erste Eindrücke (Menü, Trailer, Boss-Auftritt) ohne Risiko für den Kampf.
- **Was bricht:** fast nichts. Ob ein Mesh unter dem 2D Renderer brauchbar aussieht, ist **ungeprüft**; der sichere
  Weg ist eine eigene Kamera mit eigenem Renderer in eine RenderTexture.

### Übersicht

| | A (+Tiefe) | B | C | D |
| --- | --- | --- | --- | --- |
| Aufwand (PW, Schätzung) | 0 / 1-3 | 14-28 | 30-50+ | 2-6 |
| Risiko | gering | hoch | sehr hoch | mittel |
| Spielstände | heil | heil | heil | heil |
| Netzcode | heil | klein | groß | heil |
| Kunst-Pipeline | Normal Maps | zweite Pipeline | zweite Pipeline | kleine Zusatzpipeline |
| Autopilot | heil | Referenzen neu | großer Umbau | Shots neu |
| Widerspricht Vision 20 | nein | ja | ja | nein |

## 4. Kunst-Pipeline: KI-3D gegen KI-2D

**Heute:** Prompt, Bild, Freistellen, Spiegeln nach StreamingAssets, Validator. Ein Asset kostet Minuten bis eine
Stunde; ein Fehlgriff wird mit einem neuen Prompt behoben.

**KI-3D, Stand bis Mitte 2026 (ohne aktuelle Prüfung):**
- Bild-zu-3D und Text-zu-3D liefern brauchbare **statische** Modelle mit gebackener Textur (z. B. Meshy, Tripo,
  Rodin/Hyper3D, Hunyuan3D 2.x, TRELLIS). Aus einem Draufsicht-Sprite entsteht ein Startmodell; Rück- und Unterseite
  rät das Werkzeug.
- Die Topologie ist oft unsauber und zu dicht; für viele Gegner gleichzeitig braucht es Reduktion.
- **Rigging:** Für Menschenformen gibt es Auto-Rigging (Meshy/Tripo, Mixamo, AccuRIG). Für Mechs, Drohnen und Bosse
  ist es schwach, und das betrifft einen großen Teil der Gegner und alle 5 Bosse.
- **Animation:** Bibliotheken für Menschenformen (Mixamo); KI-Bewegung aus Text schwankt. Boss-Animationen für
  Telegraphs und Signaturen wären Handarbeit.
- **Stilgleichheit** über rund 45 Modelle und 5 Stage-Varianten pro Gegner ist der schwerste Teil.
- **Lizenz:** hängt von Werkzeug und Tarif ab, vor dem Einsatz prüfen. Die Steam-Angabe zu KI-Inhalten müsste die
  neue Pipeline nennen.

**Schätzung pro Figur:** 0,5-1,5 Tage für Erzeugen, Aufräumen, Rig und 3-5 Animationen, bei Bossen mehr. Ein Sprite
heute: unter einer Stunde.

**Der Mittelweg: 3D als Quelle für Sprites.** Ein 3D-Modell erzeugen, von oben rendern und Einzelbilder (Laufzyklus,
Treffer, Tod) plus Normal Map exportieren. Für HEARTFORGE heißt das:
- Die Engine bleibt 2D; Code, Netz, Autopilot und Spielstände bleiben unberührt.
- `SpriteSheetData` kann eine Zeile schon als Animation liefern.
- Normal Maps für Option A fallen nebenbei ab.
- Die Perspektive bleibt exakt Draufsicht; das Problem aus Asset 46 kann nicht auftreten.
- Rigging und Animation kosten nur dort, wo eine Figur Bewegung wirklich braucht.

## 5. Steam und Markt

- **Store-Seite:** Bei B und C sind alle Screenshots, der Trailer, die Capsule-Bilder und die Tags neu zu machen. Bei
  A und D bleibt die Seite, und D liefert stärkeres Trailer-Material.
- **Zeitplan:** B kostet 14-28 PW (Schätzung), grob 3,5 bis 7 Monate ohne neue Inhalte. C etwa ein Jahr.
- **Markt:** Kein belastbarer Beleg bekannt, dass 3D in diesem Genre besser verkauft. Starke Titel der Nachbarschaft
  sind 2D oder nutzen vorgerenderte 2D-Figuren (Vampire Survivors, Brotato, Halls of Torment, Hades). Einschätzung,
  keine Marktanalyse.
- **Performance:** In 3D treiben viele Gegner, Projektile, Schatten und Co-op mit 3 Spielern die Mindestanforderungen
  hoch (Instancing, LODs, Schatten-Budget nötig). Ein Steam-Deck-Ziel würde unter B/C deutlich schwerer.

## 6. Empfehlung

1. **A beibehalten.** Die Kosten von B und C liegen fast ganz in der Kunst; der Gewinn ist vor allem optisch, und die
   Lesbarkeit wird dafür schlechter.
2. **Die Schein-Tiefe aus dem Beschluss vom 2026-09-21 umsetzen** (1-3 PW, Schätzung).
3. **3D als Quelle für Sprites prüfen**, falls Animation und Volumen der eigentliche Wunsch sind.
4. **Option D nur nach dem Prototyp entscheiden.**

Will der Owner B trotzdem, ist das eine Änderung an Vision 20: dann zuerst Entscheidung und Begründung dort ins Log.

### Prototyp (1-2 Tage, ohne Risiko für den Hauptzweig)

Rahmen: ein eigener Branch (z. B. `proto/3d`), alles in `Assets/Prototypes/3D/`, nichts in `Assets/Art` oder
`StreamingAssets/Art`, keine Änderung an den Hauptszenen oder Pipeline-Assets auf `main`, kein Run (kein Profil
berührt).

**Tag 1, liest ein KI-3D-Modell in unserem Bild?**
1. `boss_stage1_topdown.png` und `core_main_sprite.png` in ein Bild-zu-3D-Werkzeug geben (Lizenz vorher prüfen),
   GLB/FBX nach `Assets/Prototypes/3D/`.
2. Neue Szene `Proto3D.unity`: Boden-Tileset von Stage 1, Boss-Sprite, Gegner-Sprite und das 3D-Modell nebeneinander.
3. Prüfen, ob der 2D Renderer das Mesh brauchbar zeichnet; sonst zweite Kamera mit Universal Renderer in eine
   RenderTexture.
4. Screenshots bei 1920 x 1080 in der Kampf-Zoomstufe (`orthographicSize` 3,5-7,5).

**Tag 2, Präsentation und Sprite-Render**
1. D-Test: Boss-Modell drehen, in eine RenderTexture zeichnen, in einem Test-Canvas nach Art des Boss-Intros zeigen.
   Erkennt man denselben Boss wie im Kampf-Sprite?
2. Sprite-Render-Test: Modell orthografisch von oben in ein Sheet rendern (4-8 Frames) plus Normal Map, als
   `SpriteSheetData`-Zeile laden und mit `Light2D` beleuchten.
3. Optional ein Neigungstest bei 0, 15, 30 und 45 Grad.

**Ergebnis:** eine Bildreihe und eine kurze Notiz mit drei Antworten: Passt ein KI-3D-Modell neben die Sprites?
Lohnt D für die Boss-Intros? Ist der Sprite-Render-Weg schneller oder besser als direkte 2D-Prompts?

**Nicht geprüft:** Light2D-Komponenten in Szenen und Prefabs (Zählung nur im Code); ob URP 2D in Unity 6.3 3D-Meshes
brauchbar beleuchtet; der Stand der KI-3D-Werkzeuge und ihrer Lizenzen nach Mitte 2026; "Spielstände ohne
Positionen" beruht auf einer Dateinamen-Stichprobe.
