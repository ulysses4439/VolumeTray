# VolumeTray

Kleines Windows-Programm, das die Lautstärke des aktuellen **Standard-Wiedergabegeräts** über
globale Tastenkombinationen steuert. Es läuft ohne Hauptfenster im Infobereich (System-Tray).

| Tastenkombination | Aktion |
|---|---|
| **Alt + Bild ↑** | Lautstärke um 5 Prozentpunkte erhöhen |
| **Alt + Bild ↓** | Lautstärke um 5 Prozentpunkte verringern |
| **Alt + Ende** | Stummschaltung ein/aus |
| **Alt + Pause** (Untbr) | Wiedergabe der aktuellen Musik-App (z. B. Spotify) starten/pausieren |

- Funktioniert systemweit, auch wenn ein anderes Programm den Fokus hat.
- Gedrückthalten von Lauter/Leiser wiederholt die Änderung (Tastatur-Autorepeat), Grenzen 0 % und 100 %.
  Stumm und Wiedergabe/Pause lösen pro Tastendruck genau einmal aus (`MOD_NOREPEAT`), damit
  Gedrückthalten nicht hin- und herschaltet.
- Vor jeder Änderung wird der aktuelle Wert vom Gerät gelesen; Änderungen durch andere Programme
  werden also berücksichtigt. Nach einem Wechsel des Standardgeräts wird das neue Gerät verwendet.
- Lauter/Leiser verändern die Stummschaltung nie; sie wird nur über Alt + Ende bzw. das Menü umgeschaltet.
- Wiedergabe/Pause nutzt die Windows-Mediensteuerung (dieselbe Sitzung, die auch das
  Windows-Lautstärke-Flyout zeigt) – es werden keine Tastendrücke simuliert.
- Alle Tastenkombinationen und die Schrittweite sind über `settings.json` einstellbar.

## Voraussetzungen

| | |
|---|---|
| Betriebssystem | Windows 11 x64 (Windows 10 x64 ab Version 2004 sollte funktionieren, nicht getestet) |
| Entwicklung | .NET SDK 10 (getestet mit **10.0.404**), z. B. VS Code + C# Dev Kit |
| Zielframework | `net10.0-windows10.0.19041.0` (.NET 10 LTS). Abweichung von der ursprünglichen Vorgabe `net10.0-windows`: Die Windows-SDK-Version im TFM ist für die Windows-Mediensteuerung (`Windows.Media.Control`, Wiedergabe/Pause) nötig. Mindestversion damit: Windows 10 2004 (Build 19041). |
| Ausführung (portabler Release) | nichts; die .NET-Runtime ist in der EXE enthalten |
| Ausführung (Debug-/Release-Build) | .NET Desktop Runtime 10 (`Microsoft.WindowsDesktop.App`) |
| Rechte | keine Administratorrechte nötig |

### Abhängigkeiten

| Paket | Version | Lizenz | Zweck |
|---|---|---|---|
| [NAudio.Wasapi](https://github.com/naudio/NAudio) (inkl. NAudio.Core) | 3.3.0 | MIT | Windows Core Audio (`IMMDeviceEnumerator`, `IAudioEndpointVolume`, Gerätebenachrichtigungen) |
| Windows SDK Projection (`Microsoft.Windows.SDK.NET`) | über TFM, vom .NET SDK bereitgestellt | MIT | Zugriff auf `Windows.Media.Control` |
| [xunit.v3](https://xunit.net) | 4.0.4 | Apache-2.0 | nur Testprojekt |

Die Versionen sind fest in den `.csproj`-Dateien eingetragen. Hinweis: Auf nuget.org existiert eine
ungelistete NAudio.Wasapi-Version „22.0.0“ (offensichtlich ein Fehlrelease mit Abhängigkeit auf
NAudio.Core 2.2.0) – diese wird bewusst **nicht** verwendet.

## Projektstruktur

```text
VolumeTray/
├── VolumeTray_Anforderungen.md   Anforderungen
├── README.md
├── VolumeTray.csproj             WinExe, WinForms, Nullable, net10.0-windows10.0.19041.0
├── settings.json                 Standard-Einstellungen (wird neben die EXE kopiert)
├── global.json                   nur: dotnet test über Microsoft.Testing.Platform (kein SDK-Pinning)
├── Program.cs                    Einstiegspunkt, Single-Instance-Mutex, globale Fehlerbehandlung
├── VolumeTrayContext.cs          Tray-Symbol, Kontextmenü, Tooltip, Verdrahtung
├── Core/                         reine, testbare Logik
│   ├── VolumeMath.cs             Skalar 0.0–1.0 ⇄ Prozent, Schritt + Begrenzung
│   ├── HotkeyDefinition.cs       Hotkey-Modell + Parser ("Alt+PageUp")
│   └── AppSettings.cs            Einstellungen + Validierung von settings.json
├── Services/
│   ├── AudioService.cs           Core Audio über NAudio, Benachrichtigungen
│   ├── HotkeyService.cs          RegisterHotKey / WM_HOTKEY über Message-Only-Fenster
│   ├── AutostartService.cs       Verknüpfung im Benutzer-Autostartordner (IShellLinkW)
│   ├── MediaService.cs           Wiedergabe/Pause über die Windows-Mediensteuerung
│   └── SettingsService.cs        settings.json lesen / anlegen
├── Assets/VolumeTray.ico         Lautsprechersymbol (16–256 px)
├── tests/VolumeTray.Tests/       xUnit-Tests
└── .gitignore
```

## Build

```powershell
cd VolumeTray
dotnet build -c Debug
dotnet build -c Release
```

## Start

```powershell
dotnet run -c Debug
# oder direkt:
.\bin\Debug\net10.0-windows10.0.19041.0\VolumeTray.exe
```

Es erscheint kein Fenster. Das Lautsprechersymbol liegt im Infobereich – unter Windows 11 ggf. im
Überlaufbereich (Pfeil `^` neben der Uhr). Über *Einstellungen → Personalisierung → Taskleiste →
Andere Symbole der Taskleiste* lässt es sich dauerhaft einblenden.

### Tray-Menü (Rechtsklick)

| Eintrag | Funktion |
|---|---|
| **Lautstärke: 42 %** | zeigt den aktuellen Wert; Klick zeigt Wert und Gerätenamen als Hinweis |
| **Lauter (+5 %)** / **Leiser (−5 %)** | wie die Tastenkombinationen |
| **Stumm** | Stummschaltung ein/aus (Häkchen = stumm) |
| **Wiedergabe/Pause** | startet/pausiert die aktuelle Medienwiedergabe (z. B. Spotify) |
| **Autostart aktivieren / deaktivieren** | legt die eigene Verknüpfung an bzw. entfernt sie (Häkchen = aktiv) |
| **Beenden** | entfernt das Symbol, gibt Hotkeys und Audio-Ressourcen frei |

Der Tooltip zeigt Programmname und aktuelle Lautstärke (mit „(stumm)“, falls stummgeschaltet). Er
wird beim Öffnen des Menüs, nach eigenen Änderungen und – über Core-Audio-Benachrichtigungen, ohne
Abfrageschleife – auch nach externen Änderungen oder Gerätewechseln aktualisiert. Bei regulären
Lautstärkeänderungen gibt es keine Benachrichtigungen.

## Tests

```powershell
dotnet test --project tests\VolumeTray.Tests
```

Das Testprojekt nutzt xUnit v3 über Microsoft.Testing.Platform (aktiviert in `global.json`).
Getestet werden Prozentumrechnung/Begrenzung, Hotkey-Parser und `settings.json`-Validierung sowie
zwei Integrationstests: echte Hotkey-Registrierung inkl. Konflikt und Rollback (mit den selten
belegten Kombinationen Strg+Alt+Umschalt+F21–F24, ohne Tastendrücke) und Anlegen/Erkennen/Entfernen
der Autostart-Verknüpfung in einem temporären Ordner (der echte Autostart-Ordner bleibt unberührt).

## Konfiguration: `settings.json`

Die Datei liegt **neben der EXE**. Fehlt sie, wird sie beim Start mit Standardwerten angelegt.
Änderungen werden nach einem Neustart von VolumeTray übernommen.

```json
{
  "VolumeUpHotkey": "Alt+PageUp",
  "VolumeDownHotkey": "Alt+PageDown",
  "StepPercent": 5,
  "MuteHotkey": "Alt+End",
  "PlayPauseHotkey": "Alt+Pause"
}
```

| Einstellung | Bedeutung | Standard |
|---|---|---|
| `VolumeUpHotkey` | Tastenkombination „Lauter“ | `Alt+PageUp` |
| `VolumeDownHotkey` | Tastenkombination „Leiser“ | `Alt+PageDown` |
| `StepPercent` | Schrittweite in Prozentpunkten, ganze Zahl 1–50 | `5` |
| `MuteHotkey` | Tastenkombination „Stumm ein/aus“; `""` = deaktiviert | `Alt+End` |
| `PlayPauseHotkey` | Tastenkombination „Wiedergabe/Pause“; `""` = deaktiviert | `Alt+Pause` |

Fehlen `MuteHotkey`/`PlayPauseHotkey` (z. B. in einer älteren Datei), gelten die Standardwerte.
Kollidiert eine dieser beiden mit einer anderen Kombination, wird sie mit Hinweis deaktiviert;
Lauter/Leiser haben Vorrang.

**Schreibweise der Tastenkombinationen:** Zusatztasten und genau eine Taste, mit `+` verbunden,
Groß-/Kleinschreibung egal.

- Zusatztasten (mindestens eine): `Alt`, `Ctrl`/`Strg`, `Shift`/`Umschalt`, `Win`
- Tasten: Namen der .NET-Aufzählung [`Keys`](https://learn.microsoft.com/dotnet/api/system.windows.forms.keys),
  z. B. `PageUp`, `PageDown`, `Up`, `Down`, `F1`…`F24`, `A`…`Z`, `0`…`9`, `NumPad0`, `Add`, `Subtract`,
  `End`, `Pause`, `VolumeUp`; außerdem `PgUp`, `PgDn`, `BildAuf`, `BildAb`, `Pos1`, `Ende`, `Einfg`,
  `Entf`, `Untbr`
- Beispiele: `"Ctrl+Alt+Up"`, `"Strg+Umschalt+F10"`, `"Win+Alt+PageUp"`

Ungültige Werte werden beim Start in einer Meldung einzeln benannt; für diese Werte gelten dann die
Standardwerte, gültige Werte bleiben erhalten. Unbekannte Einträge (z. B. Tippfehler im Namen) werden
gemeldet und ignoriert. Kommentare (`//`) und abschließende Kommas werden toleriert.

Ist eine Tastenkombination bereits von einem anderen Programm (oder von Windows) belegt, meldet
VolumeTray die betroffene Kombination, gibt bereits registrierte Kombinationen wieder frei und
beendet sich. Fremde Hotkeys werden nie überschrieben.

> **Hinweis:** `settings.json` im Projektordner ist die Vorlage für Build und Publish. Beim Build
> wird sie nur kopiert, wenn sie neuer ist als die Datei im Ausgabeordner.

## Portabler Release (Publish)

```powershell
dotnet publish .\VolumeTray.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false
```

Ausgabe in `bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\` – tatsächlich geprüft (11.12.2026, SDK 10.0.404):

| Datei | Größe |
|---|---|
| `VolumeTray.exe` | ca. 128 MB (selbstenthaltend, ohne Trimming, unkomprimiert; davon ca. 24 MB für die Windows-Mediensteuerung) |
| `settings.json` | < 1 KB (bewusst nicht in die EXE eingebettet, damit sie editierbar bleibt) |

- Die EXE enthält die komplette .NET- und Windows-Desktop-Runtime, daher die Größe. Auf Trimming und
  NativeAOT wird im ersten Release bewusst verzichtet. Optional verkleinert
  `-p:EnableCompressionInSingleFile=true` die Datei; das kostet etwas Startzeit und Arbeitsspeicher.
- Im Test wurde keine Extraktion nach `%TEMP%\.net` beobachtet. Single-File kann je nach
  Konfiguration dennoch Dateien temporär entpacken (Ziel steuerbar über `DOTNET_BUNDLE_EXTRACT_BASE_DIR`).
- Für die Weitergabe genügen `VolumeTray.exe` und optional `settings.json` in einem gemeinsamen Ordner.
- Speicherbedarf im Leerlauf (gemessen): ca. 12 MB privater Speicher, keine messbare CPU-Last.

## Autostart

- Standardmäßig **aus**. Aktivierung nur über *Rechtsklick → Autostart aktivieren*.
- Angelegt wird ausschließlich `VolumeTray.lnk` im Autostartordner des Benutzers
  (`%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup`, `Environment.SpecialFolder.Startup`).
  Die Verknüpfung verweist auf den absoluten Pfad der laufenden EXE. Andere Dateien werden nicht
  angefasst; es werden keine Registry-Einträge geschrieben und keine Adminrechte benötigt.
- Die EXE muss an einem **dauerhaften Ort** liegen (z. B. `%LOCALAPPDATA%\Programs\VolumeTray\`),
  solange Autostart aktiv ist. Beim Start aus einem temporären Ordner fragt VolumeTray nach.
- Wurde die EXE verschoben, zeigt das Menü *„Autostart neu einrichten (Programmpfad geändert)“*;
  ein Klick richtet die Verknüpfung für den neuen Pfad ein.
- Ist der Zugriff gesperrt (z. B. durch Richtlinien), erscheint eine verständliche Fehlermeldung.
  Unternehmensrichtlinien (AppLocker, SmartScreen, deaktivierter Autostart) werden nicht umgangen.

## Verhalten in Sonderfällen

- **Zweiter Start:** Hinweis „VolumeTray läuft bereits“, die zweite Instanz beendet sich, ohne
  Hotkeys zu registrieren (Mutex pro Benutzersitzung).
- **Kein Audiogerät:** VolumeTray läuft weiter, Tooltip „Kein Audiogerät verfügbar“; beim ersten
  fehlgeschlagenen Tastendruck einmalig ein Hinweis, beim nächsten Aufruf wird es erneut versucht.
- **Fehler in Ereignishandlern** werden abgefangen und als Hinweis angezeigt, das Programm läuft weiter.

## Bekannte Einschränkungen

- **Excel:** Alt + Bild ↑/↓ dient dort der horizontalen Navigation. Solange VolumeTray läuft, erreicht
  diese Kombination Excel nicht mehr (systemweite Belegung ist so gewünscht). Alternative
  Kombinationen lassen sich in `settings.json` einstellen.
- **Alt + Leertaste** wurde bewusst nicht für Stumm verwendet: Es öffnet in jedem Windows-Fenster
  das Fenstermenü und würde systemweit fehlen.
- **Pause-Taste:** Viele Laptop-Tastaturen haben keine eigene Pause-Taste (nur über Fn). Dann
  `PlayPauseHotkey` in `settings.json` ändern oder mit `""` deaktivieren.
- **Wiedergabe/Pause** wirkt auf die Mediensitzung, die Windows als aktuell ansieht (wie im
  Lautstärke-Flyout). Laufen mehrere Medien-Apps (z. B. Spotify und ein Browser-Video), kann das
  auch die andere App sein. Gibt es keine aktuelle Sitzung, wird Spotify bevorzugt.
- Gesteuert wird die Master-Lautstärke des Standardgeräts der Rolle „Multimedia“, nicht die
  Lautstärke einzelner Anwendungen, des Kommunikationsgeräts oder des Mikrofons.
- Geräte ohne Lautstärkeregelung (manche digitalen/HDMI-Ausgänge) können die Änderung ablehnen;
  VolumeTray zeigt dann einen Hinweis.
- Auf dem sicheren Desktop (UAC-Abfrage, Sperrbildschirm) wirken globale Hotkeys nicht.
- Ob Hinweise angezeigt werden, hängt von den Windows-Benachrichtigungseinstellungen
  (z. B. „Nicht stören“) ab.
- Die EXE ist nicht signiert; SmartScreen oder Unternehmensrichtlinien können den Start blockieren.
- Keine grafische Einstellungsoberfläche.
