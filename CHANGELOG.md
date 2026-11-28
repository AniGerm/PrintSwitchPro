# Changelog

## 3.0.6 — 2026-11-29

### Behoben

- **Einstellungen → Update-Buttons:** Beschriftung wurde abgeschnitten (feste Standardbreite). Buttons nutzen jetzt AutoSize; Labels kürzer und klarer („Updates prüfen“, „Herunterladen“, „Installieren“)

## 3.0.5 — 2026-11-29

### Verbessert

- Prozessliste zeigt **installierte Programme** (Startmenü-Verknüpfungen, WindowsApps-Aliase, u. a. **Notepad**), nicht nur laufende Fenster-Apps
- Laufende Store-/Win11-Apps ohne `MainWindowHandle` werden erkannt, wenn sie als installiert bekannt sind
- Weiterhin ohne `EnumWindows` (Defender-sicher)

## 3.0.4 — 2026-11-29

### Behoben

- **Defender „Virus“-Falschalarm bei 3.0.3:** `EnumWindows`/`GetWindowLong`/`GetShellWindow` entfernt (Heuristik). Prozessliste wieder wie bei installierbarem 3.0.2 über `MainWindowHandle`, plus gespeicherte Zuordnungen und „Programm hinzufügen…“. Settings-Fix aus 3.0.3 bleibt.

## 3.0.3 — 2026-11-29

### Behoben

- **Einstellungen** hängten/stürzten ab: Endlosrekursion beim Sprach-Combo (`ApplyLanguage` ↔ `SelectedIndexChanged`)
- **Prozessliste** zeigte oft nur die eigene App: Fenster-Enumeration über `EnumWindows`, gespeicherte Zuordnungen bleiben sichtbar, Button **Programm hinzufügen…** (beliebige `.exe`)

## 3.0.2 — 2026-11-28

### Behoben

- **CreateProcess 14001 / Side-by-Side ungültig:** Tippfehler in `app.manifest` — Vista-`supportedOS`-GUID war `{…-5fe-…}` (ungültig) statt `{…-5fef-…}`. Dadurch konnte Windows die EXE nach der Installation nicht starten.

## 3.0.1 — 2026-11-26

### Behoben / verbessert

- Portable ZIP im Release (`PrintSwitchPro-Portable-*-win-x64.zip`) — Workaround für **Fehler 4551** / Smart App Control beim Inno-Setup
- Publish ohne Single-File (weniger Extraktion nach `%TEMP%` beim Start)
- Installer installiert in `%LocalAppData%\Programs\PrintSwitchPro` (kein Admin nötig)
- Skript `scripts/run-portable.ps1` und README-Hinweise zu Smart App Control

## 3.0.0 — 2026-11-26

### Neu

- Kompletter Rewrite für **Windows 10/11 x64** (.NET 8 WinForms, self-contained)
- JSON-Einstellungen, DPI-aware, Tray/Autostart
- UI-Sprache **Deutsch / Englisch** umschaltbar
- In-App-Updater nach Inbox-Vorbild: GitHub Releases suchen, Download mit Fortschritt, Setup starten
- CI + Release-Workflow (Windows-Installer `PrintSwitchPro-Setup-*.exe`)
- EditorConfig, `dotnet format`, Pre-Commit-Hooks, Core-Unit-Tests

### Entfernt / gehärtet

- .NET Framework 3.5 / alte `PrinterSwitcher`-UI
- HTTP-Phone-Home zu computedsynergy.com und Offer-Menü
- `BinaryFormatter`-Persistenz und undurchsichtige Legacy-Installer-DLLs
- TreeGridView und ungenutzter Legacy-Code
