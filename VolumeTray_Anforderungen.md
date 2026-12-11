# VolumeTray – Anforderungen und Implementierungsauftrag

## 1. Ziel
Eine kleine eigenständige Windows-Anwendung zur Steuerung der Systemlautstärke über globale Tastenkombinationen. Sie läuft ohne sichtbares Hauptfenster im Infobereich (System-Tray). Entwicklung in C# mit Visual Studio Code und Claude Code, Zielsystem Windows 11 x64.

## 2. Funktionale Anforderungen

| Tastenkombination | Aktion |
|---|---|
| Alt + Bild ↑ | Lautstärke um 5 Prozentpunkte erhöhen |
| Alt + Bild ↓ | Lautstärke um 5 Prozentpunkte reduzieren |

- Tastenkombinationen funktionieren systemweit, auch wenn eine andere Anwendung den Fokus hat.
- Grenzen: 0 bis 100 Prozent; keine Über- oder Unterschreitung.
- Gedrückthalten der Taste soll eine wiederholte Änderung ermöglichen; keine künstlich erzeugten Tastendrücke.
- Gesteuert wird das aktuelle Windows-Standard-Wiedergabegerät, nicht die Lautstärke einer einzelnen Anwendung oder des Mikrofons.
- Externe Lautstärkeänderungen werden berücksichtigt; vor jeder Änderung aktuellen Wert abfragen.
- Nach einem Wechsel des Standard-Wiedergabegeräts das neue Gerät verwenden.
- Stummschaltung nicht automatisch verändern; keine zusätzliche Mute-Tastenkombination im ersten Release.

## 3. System-Tray

- Kein Hauptfenster beim Start, kein Taskleistenfenster und kein Konsolenfenster.
- Eigenes dezentes Lautsprechersymbol mit Tooltip (Anwendungsname und aktuelle Lautstärke, soweit verfügbar).
- Rechtsklick-Menü: Lautstärke anzeigen, Lauter, Leiser, Autostart aktivieren/deaktivieren, Beenden.
- Menü zeigt den Autostart-Status korrekt an. Keine aufdringlichen Benachrichtigungen bei regulären Lautstärkeänderungen.
- Bei fehlendem Audiogerät weiterlaufen und beim nächsten Aufruf erneut versuchen.
- Beenden entfernt das Tray-Symbol, gibt Hotkeys und native Ressourcen frei.

## 4. Technische Umsetzung

- C# mit Windows Forms (NotifyIcon, ContextMenuStrip, ApplicationContext), Windows-spezifisches .NET-Zielframework.
- Bevorzugt .NET 10 LTS (`net10.0-windows`), sofern SDK und Unternehmensrichtlinien dies zulassen; vorhandenes SDK mit `dotnet --list-sdks` prüfen und Abweichung dokumentieren. Keine SDK-Installation ohne Zustimmung.
- Projekt als `WinExe`, `UseWindowsForms=true`, Nullable Reference Types aktivieren.
- Globale Hotkeys über Win32 `RegisterHotKey` und `WM_HOTKEY`, `MOD_ALT`, `VK_PRIOR` (PageUp) und `VK_NEXT` (PageDown); kein `MOD_NOREPEAT`, da Wiederholung gewünscht ist.
- Nachrichten über ein verstecktes Fenster bzw. NativeWindow mit aktivem Windows-Message-Loop verarbeiten.
- Rückgabewert jeder Registrierung prüfen. Bei Konflikten verständliche Meldung mit betroffener Kombination; keine vorhandenen Hotkeys anderer Programme überschreiben. Bei teilweiser Registrierung bereits registrierte Hotkeys wieder freigeben und Anwendung kontrolliert beenden.
- Audio über Windows Core Audio (`IMMDeviceEnumerator`, `IAudioEndpointVolume`), vorzugsweise über eine gepflegte, kompatible NAudio-Abhängigkeit, sofern im Repository/Unternehmen zulässig. Paketversion explizit festlegen, Lizenz dokumentieren; alternativ direkte COM-Interop begründen.
- Lautstärkeskala von Core Audio (0.0–1.0) korrekt in Prozent umrechnen. Ressourcen deterministisch freigeben.
- Nur eine laufende Instanz pro Windows-Benutzer/Sitzung (Mutex); zweite Instanz ohne erneute Registrierung beenden, ggf. kurze Hinweismeldung.
- Fehlerbehandlung für Audio-Endpunkte, Hotkeys und Autostart. Keine ungefangenen Ausnahmen im Tray-Eventhandler.
- Keine Adminrechte, Dienste, Hintergrund-Netzwerkverbindungen, Telemetrie, globalen Tastatur-Hooks oder Eingriffe in die Unternehmensrichtlinien.

## 5. Autostart und Bereitstellung

- Autostart optional und standardmäßig aus; nur auf ausdrückliche Auswahl im Tray-Menü aktivieren.
- Verknüpfung im benutzerspezifischen Autostartordner (`Environment.SpecialFolder.Startup`), korrekt auf den absoluten Programmpfad verweisend. Nur die eigene Verknüpfung verwalten. Fehler bei gesperrtem Zugriff verständlich melden.
- Die EXE muss an einem dauerhaften Ort liegen, solange Autostart aktiv ist. Nach Verschieben ggf. Autostart neu einrichten.
- Portabler Windows-x64-Release, bevorzugt selbstenthaltende Einzeldatei ohne separat installiertes .NET-Runtime-Paket. Keine Trimming- oder NativeAOT-Experimente im ersten Release.
- Beispiel-Publish (bei kompatibler SDK-/Paketkonfiguration):

```powershell
dotnet publish .\VolumeTray.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false
```

- Tatsächliche Publish-Ausgabe prüfen und dokumentieren; Single-File bedeutet nicht zwangsläufig geringe Dateigröße oder keinerlei temporäre Extraktion. Unternehmensrichtlinien können Ausführung und Autostart trotzdem blockieren; nicht umgehen.

## 6. Projektstruktur (Vorschlag)

```text
VolumeTray/
├── VolumeTray_Anforderungen.md
├── settings.json
├── README.md
├── VolumeTray.csproj
├── Program.cs
├── VolumeTrayContext.cs
├── Services/
│   ├── AudioService.cs
│   ├── HotkeyService.cs
│   └── AutostartService.cs
├── Assets/
│   └── VolumeTray.ico
└── .gitignore
```

An bestehende Repository-Konventionen anpassen. Kein neues Git-Repository innerhalb des vorhandenen Repos initialisieren. Keine Änderungen an anderen Projekten ohne Rücksprache. `bin/`, `obj/`, Publish-Ausgaben und lokale IDE-Artefakte nicht committen. Kein Commit oder Push ohne Auftrag.

## 7. Qualitätsanforderungen

- Übersichtlicher, wartbarer C#-Code mit getrennten Zuständigkeiten; keine unnötigen Frameworks oder komplexen Architekturen.
- Englische Klassen- und Methodennamen gemäß C#-Konventionen, deutsche Benutzeroberfläche.
- Globale Hotkeys und Schrittweite über `settings.json` konfigurierbar machen; Standard: Alt + PageUp, Alt + PageDown und 5 Prozentpunkte. Fehlende Datei mit Standardwerten anlegen, ungültige Werte verständlich melden. Keine grafische Einstellungsoberfläche im ersten Release.
- README mit Voraussetzungen, Build-, Start-, Publish- und Autostart-Anleitung sowie bekannten Einschränkungen.
- Hinweis: Alt + PageUp/PageDown sind in Excel für horizontale Navigation belegt. Die systemweite Belegung ist ausdrücklich gewünscht; alternative Kombinationen können über settings.json eingestellt werden.
- Ziel: geringer Ressourcenverbrauch im Leerlauf, keine permanenten Abfrageschleifen. Tooltip bei Öffnen des Menüs und nach eigener Lautstärkeänderung aktualisieren; für unmittelbar aktuelle Anzeige nach externen Änderungen ggf. Core-Audio-Benachrichtigungen verwenden.

## 8. Abnahmekriterien

- [ ] Debug- und Release-Build erfolgreich.
- [ ] Start ohne Konsolen- oder Hauptfenster, Tray-Symbol sichtbar (ggf. im Überlaufbereich).
- [ ] Alt + PageUp und Alt + PageDown ändern Lautstärke auch bei Fokus in anderen Programmen um jeweils 5 Prozentpunkte.
- [ ] Änderungen der Hotkeys und Schrittweite in settings.json werden nach Neustart übernommen.
- [ ] Gedrückthalten funktioniert; 0 und 100 werden korrekt begrenzt.
- [ ] Extern geänderte Lautstärke und Wechsel des Standardgeräts werden berücksichtigt.
- [ ] Tray-Menü funktioniert, Stummschaltstatus bleibt unverändert.
- [ ] Zweiter Start erzeugt keine zweite aktive Instanz.
- [ ] Hotkey-Konflikt und fehlendes Audiogerät werden verständlich behandelt.
- [ ] Nach Beenden sind Hotkeys wieder freigegeben.
- [ ] Autostart lässt sich ohne Adminrechte ein- und ausschalten, sofern erlaubt.
- [ ] Portable Release-Ausgabe auf Windows 11 x64 geprüft.

Automatisierte Tests für reine Berechnungslogik, soweit sinnvoll. Hardware-, Hotkey- und Tray-Tests erfordern eine interaktive Windows-Sitzung; nicht durchgeführte Tests ausdrücklich als offen kennzeichnen.

## 9. Arbeitsauftrag für Claude Code

1. Repository-Struktur, bestehende Konventionen und verfügbare SDKs prüfen.
2. Kurzen Implementierungsplan erstellen und anschließend direkt umsetzen.
3. Projektdateien und Dokumentation im vorgesehenen Unterordner anlegen; außerhalb davon nichts unnötig ändern.
4. Build ausführen, Fehler beheben und Release-Publish versuchen, sofern Umgebung und Richtlinien es erlauben.
5. Abschließend geänderte Dateien, Build-Ergebnisse, EXE-Pfad, Startanweisung und offene manuelle Tests nennen. Keine nicht ausgeführten Tests als bestanden ausgeben.
