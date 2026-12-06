# Abschied beim Beenden: der Quit-Screen, 2026-11-30

**Owner-Wunsch:** *"Erstelle Mockups für einen 'Ending'-Screen, wenn der Spieler das Spiel schließt."*

**Status:** entschieden und gebaut (0.2.11). Owner, 2026-11-30: **Variante C**. Gebaut in
`Assets/Scripts/UI/QuitScreen.cs`: Menü > Quit, Fenster-X und Alt+F4 über `Application.wantsToQuit`; erst speichern
(`ProfileSelection.FlushAllWrites`, `PlaytimeTracker.FlushNow`), dann die Front über dem letzten Bild, der Kern glimmt,
"Saved. Safe to close."; ein Schreibfehler (`JsonFileSaveStore.AnySaveFailed`) hält den Screen mit Nochmal / Trotzdem
beenden; harter Timeout 8 s; online wird die Sitzung vor dem Beenden gestoppt. Abweichung: die vier Häkchen stehen für
einen Flush aller Dateien, nicht für je eine Datei (`shortcut:` im Code). Vorschau ohne Beenden: `show` in
`QuitScreenRequest.txt` (Play Mode), Bilder `Temp/AutopilotShots/quit_screen_sweep.png` / `_saved.png`. Im Player-Build
mit Alt+F4 und im rahmenlosen Fenster noch nicht gesehen.

Grundlage: `MainMenuRouteTargetController.QuitApplication()` (heute ein direktes `Application.Quit()`),
`LocalProfileSaveManager` (Schreibpuffer, `FlushPendingWrites()`), `JsonFileSaveStore.Save` (atomares
`File.Replace`, meldet Fehler über `SaveFailed`), `PlaytimeTracker`, `StoryData_Default.asset` (die Stimme
des Kerns), die Menü-Art (`mainmenu_background.png`, `heartforge_logo.png`, `route_panel_frame.png`,
`core_main_sprite.png`) und die Farben aus `MenuKit`. Die Bilder sind mit Python/PIL aus genau diesen
Dateien gebaut, die Zahlen darin sind Beispielwerte.

---

## 1 · Der feste Rahmen (entschieden)

| | |
| --- | --- |
| **Auslöser** | Menü > Quit, das X des Fensters und Alt+F4. Alle drei laufen über `Application.wantsToQuit`: der Handler gibt beim ersten Mal `false` zurück, zeigt den Screen und ruft am Ende selbst `Application.Quit()` (mit einem Flag, damit der zweite Aufruf durchgeht). |
| **Dauer** | 2 bis 3 Sekunden, in ungeskalter Zeit (die Pause hält `Time.timeScale` auf 0). |
| **Überspringen** | Jede Taste und jeder Gamepad-Knopf schließt sofort, aber erst wenn gespeichert ist. |
| **Nicht** | bei einem Absturz, beim Beenden durch Steam ("Stop" in der Bibliothek beendet den Prozess hart) und beim Herunterfahren von Windows, soweit Windows nicht wartet. |

**Speichern zuerst, Animation danach.** Das ist bei allen drei Varianten gleich und der wichtigste Teil:

1. Frame 1 zeigt den Screen mit "Saving ..." / "Speichert ...".
2. Frame 2 ruft `FlushPendingWrites()` (und den Playtime-Flush). Das ist synchron und dauert normal
   Millisekunden, mit Virenscanner auch mal länger; solange steht Frame 1 auf dem Bild.
3. Danach steht "Saved" / "Gespeichert" da, und erst jetzt beginnt der Countdown bis zum Schließen.
4. Hat `JsonFileSaveStore.SaveFailed` gefeuert, schließt der Screen **nicht** von selbst: er zeigt
   "Could not save", **A Nochmal** schreibt erneut, **B Trotzdem beenden** schließt.
5. Ein Tastendruck während "Saving ..." heißt "schließ, sobald gespeichert ist", nicht "schließ jetzt".

So ist jede Aussage auf dem Screen wahr: "Saved" erscheint erst, wenn die Dateien auf der Platte sind.
Läuft ein Run, landet sein Stand in `run.json` und ist über Continue wieder da.

---

## 2 · Variante A: Der Kern hält Wache

![Mockup A](img/quit_screen_A.jpg)

**Was man sieht:** Das Menü sinkt in 0,4 s ins Dunkle, der Kern (das Arena-Sprite) leuchtet in der
Mitte auf und pulsiert langsam. Darunter eine Zeile vom Kern, in seiner Stimme aus `StoryData`:
*"Rest, Binder. I will hold until you return."* / *"Ruh dich aus, Binder. Ich halte durch, bis du
zurückkommst."* Ab 2,0 s wird der Kern dunkler, das Bild geht auf Schwarz, das Fenster schließt.
Unten links klein das Logo, unten rechts "Saved" und der Hinweis zum Überspringen.

**Ausbau, wenn gewünscht:** die Zeile hängt vom Zustand ab. Im laufenden Run: *"Your run is kept. I
will hold the ring."*; nach dem ersten Sieg eine andere; als neue `StoryLine`-Felder in `StoryData`,
damit alle Texte des Kerns an einer Stelle bleiben.

**Aufwand: S.** Ein Overlay-Canvas, ein Sprite, ein Glow, zwei Texte, ein Fade. Keine neuen Daten.

**Stärke:** passt zur Geschichte ("it will bring you back") und ist ruhig. **Schwäche:** sagt dem
Spieler nichts Neues.

---

## 3 · Variante B: Die Sitzungs-Postkarte

![Mockup B](img/quit_screen_B.jpg)

**Was man sieht:** Das Menü wird unscharf und dunkler, eine Karte im Rahmen der Menü-Routen
(`route_panel_frame.png`, mit `MenuKit.RouteFrameTint`) steigt in 0,3 s auf: *"See you soon, Binder"*,
darunter die Zahlen **dieser Sitzung**: Spielzeit, Runs (davon gewonnen), beste Stufe, besiegte
Bosse. Darunter das nächste Ziel: die Freischaltung, die am nächsten an kaufbar ist, mit Balken
("Next up: Catalyst, noch 180 Alloy"). Unten "Saved" und der Hinweis. Ab 2,4 s Fade auf Schwarz.

**Was dafür neu gebaut werden muss:** Es gibt heute keine Sitzungszahlen, nur Gesamtwerte in
`StatisticsSaveData` (`TotalRunsStarted`, `TotalRunsCompleted`, `HighestStageReached`,
`TotalPlaytimeSeconds`). Beim Start (und bei jedem Profilwechsel) einen Schnappschuss nehmen und beim
Beenden die Differenz zeigen. "Beste Stufe dieser Sitzung" und "Bosse dieser Sitzung" brauchen einen
eigenen Zähler. "Next up" fragt die Unlocks der Progression ab (billigste nicht gekaufte gegen das
aktuelle Alloy). Ohne Runs in der Sitzung zeigt die Karte nur Spielzeit und den Gruß; ist nichts mehr
zu kaufen, fällt die Zeile weg.

**Aufwand: M.** Karte selbst klein (MenuKit hat Well, Text, Rahmen), dazu der Sitzungs-Schnappschuss
und die Unlock-Abfrage.

**Stärke:** gibt einen Grund zurückzukommen ("noch 180 Alloy"). **Schwäche:** 2,5 s sind knapp, um
fünf Zahlen zu lesen; wer schnell weg will, sieht eine Tabelle.

---

## 4 · Variante C: In der Anlage gehen die Lichter aus

![Mockup C](img/quit_screen_C.jpg)

**Was man sieht:** Der Menühintergrund bleibt stehen, und eine Abschalt-Front läuft in 2,4 s von
links nach rechts darüber: alles hinter ihr wird dunkel und grau, ein Funke läuft an der Kante. Der
Kristall des Kerns geht als Letztes nicht aus, er glimmt weiter. Unten vier Häkchen für das, was
gespeichert wird: **Run · Progress · Records · Settings** (Lauf, Fortschritt, Statistik,
Einstellungen), rechts "Saving your Works ..." und danach "Saved. Safe to close." Ein dünner Strich
am unteren Rand läuft mit der Front mit.

**Ehrlich bleiben:** Der Strich ist Dekoration, kein Fortschrittsbalken. Die Häkchen sind echt: der
Flush schreibt die Dateien einzeln, jede in ihrem Frame, und ein Häkchen erscheint erst, wenn
`JsonFileSaveStore.Save` für diese Datei `true` zurückgegeben hat. Schlägt eine fehl, bleibt die Front
stehen, Strich und Kreuz werden rot, A/B wie oben. Dafür braucht der Save-Manager eine kleine
Erweiterung: die ausstehenden Dateien abfragen und einzeln schreiben (heute nur alle zusammen).

**Aufwand: M.** Die Abschalt-Front ist ein Shader oder eine Maske über dem Hintergrund (oder zwei
Bilder: hell und dunkel, mit einem weichen Übergang), dazu der Funke, das Glimmen und die
Datei-Liste.

**Stärke:** sieht nach Spiel aus und macht das Speichern sichtbar, ohne zu lügen. **Schwäche:** die
Häkchen sind bei schneller Platte alle sofort grün; die Front ist dann reine Stimmung.

---

## 5 · Risiken (alle Varianten)

- **Alt+F4 und `wantsToQuit`.** Alt+F4 und das X schicken `WM_CLOSE`; Unity fragt dann
  `Application.wantsToQuit`. Gibt der Handler `false` zurück, bleibt das Fenster offen, und der Screen
  muss danach wirklich `Application.Quit()` aufrufen, sonst lässt sich das Spiel nicht mehr schließen.
  Ein zweites Alt+F4 während des Screens zählt als "jetzt schließen" (nach dem Speichern). Gegen einen
  Fehler im Screen selbst: ein harter Timeout (z. B. 6 s), nach dem auf jeden Fall beendet wird.
- **Die Taste, die das Beenden auslöst, darf den Screen nicht gleich überspringen.** Confirm auf
  "Quit" oder Alt+F4 sind Tastendrücke im selben Frame: der bekannte Fehler aus CLAUDE.md
  (Ereignisse im selben Frame). Eingaben erst ab dem nächsten Frame und nach dem Loslassen annehmen.
- **Steam-Overlay.** Ist das Overlay offen (Shift+Tab), sieht und bedient der Spieler den Screen nicht;
  er läuft dann einfach seine 2 bis 3 s ab. "Stop" in der Steam-Bibliothek beendet den Prozess hart,
  ohne `wantsToQuit` und ohne Screen; dagegen hilft nur, dass ohnehin alle 1,5 s gespeichert wird.
- **Fenster ohne Rahmen (Frameless Window).** Dort gibt es kein X, nur Alt+F4 und Menü > Quit.
  `FramelessWindowStyle` ändert nur den Fensterstil (`SetWindowLongPtr`), keinen WndProc, also sollte
  `WM_CLOSE` normal ankommen. Das gilt nur für den Windows-Player und ist ungeprüft, bis es einmal im
  Build getestet ist (das Editor-Verhalten sagt darüber nichts).
- **Windows fährt herunter.** Dann wartet Windows nicht auf 3 s Animation. Deshalb Speichern im ersten
  Frame, Animation danach: auch wenn Windows den Prozess abschießt, ist schon geschrieben.
- **Online-Koop.** Beendet der Host, endet die Sitzung der Clients. Der Screen sollte die
  Netzwerk-Sitzung vor dem Speichern sauber beenden, damit die Clients "Host hat beendet" sehen statt
  eines Timeouts.
- **Editor.** `wantsToQuit` greift nur im Player. Im Editor endet "Quit" mit `isPlaying = false`; der
  Screen sollte dort auch laufen, damit er ohne Build testbar ist (Autopilot-Variante `quit`).

---

## 6 · Empfehlung

**A, mit dem ehrlichen Speicher-Teil aus C.** A ist mit Abstand am kleinsten (S), passt zur Stimme
des Kerns, die das Spiel schon an jeder ruhigen Stelle nutzt, und ist in 2,5 s ganz erfasst. Aus C
übernimmt es die Regel "Saved erst, wenn wirklich geschrieben" und das Stehenbleiben bei einem Fehler
(das ist in A schon so gezeichnet). Die Postkarte (B) gehört eher an das Ende eines Runs, wo es
Zeit zum Lesen gibt, als an den Moment, in dem jemand gehen will.

Wenn der Abschied mehr Show sein soll: C. Es ist das schönste Bild, kostet aber eine Stufe mehr und
eine Änderung am Save-Manager.
