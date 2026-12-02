## SpellBox 1.2.25-beta.8

- Party & Raid buttons now have distinct symbols for Next Enemy, Ready Check, Group Finder, Skull Marker, Cross Marker, and Clear Marker.
- The Druid's Return to caster form button uses its own symbol. Game actions with unavailable artwork use their labels.
- The new project logo appears on GitHub and in the optional SpellBox Android Launcher. The launcher opens official PhoneBox and works alongside its normal updater. Set SpellBox as the device's home page in PhoneBox to open there.
- The matching WoW Forever add-on reports the new beta version. Its action exports and bindings are unchanged.

## Changes carried forward from beta 7

- Select **Check for updates** in Windows SpellBox Settings, or turn on the optional daily check to show available updates on the panel. The companion checks published releases for its release channel. Downloads and installs are manual.
- In WoW, type `/pbversion` to show the installed PhoneBox Spellbook version and where to get updates.
- A live update to the widget no longer interrupts a home-tile hold.

## Changes carried forward from beta 6

- Windows settings explain what paired panels can do when WoW controls are enabled and how the add-on uses temporary key combinations. Saved WoW keybinds stay intact.
- The optional WoW icon toggle is in Windows SpellBox Settings. Hold a home tile on the panel for live font and icon size previews.
- The matching WoW Forever add-on keeps the existing export format and binding names.

## Changes carried forward from beta 5

- Fix a connector crash when optional game icons are enabled while WoW is closed.
- Add an in-widget icon-size slider alongside the live text preview.
- Start Windows setup by double-clicking `SpellBox.exe`. Launcher setup opens only when selected.

## Changes carried forward from beta 4

- Hold a Spellbox home tile to open Settings. Preview text size, choose optional game icons and the navigation side, and show or hide launcher tiles. Settings save on the companion PC.
- Windows setup offers optional launcher configuration in a browser or through a local `launchers.json` file. Retail, Classic, and WoW Forever presets have blank launch paths. Custom launchers can use local artwork.
- The panel distinguishes a closed game, a game awaiting an export, and a disconnected companion.

### Downloads

- **Windows companion** is the install and update package. Extract it and double-click **SpellBox.exe** while [official PhoneBox](https://github.com/ersinkoc/phonebox/releases) is open. Reserve a free 6 × 4 landscape area on an existing page or let setup create a dedicated page.
- **WoW Forever add-on** is the package for [PhoneBox Spellbook on CurseForge](https://www.curseforge.com/wow/addons/phonebox-spellbook). The add-on uses the existing export and binding format.
- **Android launcher APK** is optional. Install it alongside official PhoneBox on Android 5.1 or later for a SpellBox icon in the app drawer.
- **Source archive** contains the connector, widget, installer, WoW add-on, and Android launcher source. **SHA256SUMS.txt** covers the downloads.

Touchscreen functionality requires official PhoneBox 0.10.4 or later, the standalone Windows companion, and the WoW add-on. In-game controls target WoW Forever 1.60.1. Launching another client through a preset does not add in-game export support. Game input is opt-in and requires WoW in the foreground. Form detection can be affected by HDR and overlays. The Windows beta package is unsigned.

PhoneBox was created by **Ersin KOÇ**. SpellBox and PhoneBox Spellbook are maintained by **OtosanX** with development assistance from **ChatGPT Codex**. [Standalone Spellbox source and setup guide](https://github.com/OtosanX/phonebox-spellbox)
