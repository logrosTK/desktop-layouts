<img src="assets/desktop-layouts.png" alt="" width="72" align="right">

# Desktop Layouts

[简体中文](README.zh-CN.md) · [Download the Windows installer](https://github.com/logrosTK/desktop-layouts/releases/latest)

Save the positions of Windows desktop icons and bring them back when switching between a laptop screen and different extended displays.

## Install

1. Download `DesktopLayouts-Setup.exe` from Releases and run it on Windows 10 or 11.
2. Choose English or simplified Chinese and select an installation folder. Setup installs for the current user. It offers a Start menu entry and an optional desktop shortcut.
3. Open **Desktop Layouts**. Previous versions' layout archives are read from the same folder automatically.

The installer for this release is unsigned and Windows may show a SmartScreen notice. The release includes a SHA-256 checksum.

## Use

1. Set Windows to **Extend**, if applicable. On the desktop, open **View** and turn off **Auto arrange icons**.
2. Arrange the icons. Choose **Save current** for a selected slot or **New and save…** for a custom name. The preview shows all saved screens. Click a screen to zoom and hover over icons for their names.
3. Choose **Restore layout** to apply the selected snapshot. To automate switching, assign one default for each display setup and turn on **Restore when displays change**. A manual restore stays in place until the next display transition.
4. Use **Layouts → Undo last restore** or **Ctrl+Z** to return to the positions captured before the last restore in this session. The corresponding displays must be connected.

With auto-restore on, the app stays in the notification area when the window closes. Choose **Options → Start when I sign in** if you want it to launch with Windows. Use **Exit** from the tray menu to stop it.

Restore checks the saved screen geometry, primary display, scaling, taskbar work area and icon spacing. Auto-restore also matches the monitor identifiers Windows reports, so identically sized monitors can have separate defaults when Windows identifies them separately.

## Layout files

**Layouts** contains rename, delete, export and import commands. Import adds layouts and numbers colliding names. Existing defaults take precedence if a backup contains a default for the same setup.

Data is stored locally in `%LOCALAPPDATA%\DesktopLayouts`. A layout archive can include icon names, paths, thumbnails and screen geometry. Inspect exported backups before sharing them. The app keeps layout data when uninstalled. The app does not use telemetry or a cloud service.

## Build and test

Run these from the repository root on Windows. The installer build uses [Inno Setup 7](https://jrsoftware.org/inno-setup/downloads).

```powershell
.\build.ps1 -Package
.\test.ps1
```

The installer is written to `dist\DesktopLayouts-Setup.exe`. Use `-InnoCompiler` to point to a specific compiler. Inno Setup 6.7 can also build it when its `Languages` folder contains the upstream `ChineseSimplified.isl`.

[Changelog](CHANGELOG.md) · [Contributing](CONTRIBUTING.md) · [MIT License](LICENSE)
