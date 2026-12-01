# Install and manage SpellBox

## Quick start

Use Windows 11 x64 with the official PhoneBox 0.10.4 Windows agent and matching panel release. Install the WoW add-on in **WoW Forever 1.60.1** through CurseForge or extract its `PhoneBoxSpellbook` folder into that client's `Interface/AddOns`. Open official PhoneBox, extract the SpellBox Windows ZIP, and double-click **SpellBox.exe**. One setup window installs the widget and starts the background connector. Choose whether it should run at Windows sign-in. The terminal installer (`Install-SpellBox.cmd`) remains available for scripted setup. The installer is per-user and includes the Windows .NET runtime.

Pair the panel in official PhoneBox. In Windows Start, open **SpellBox Settings**. **Enable WoW controls and edit SpellBox menus from paired panels** lets a panel trigger a key combination while WoW is in the foreground and edit the widget’s own folders and buttons. The in-game add-on uses temporary override bindings on unused combinations. It does not change your saved WoW keybinds. If you change keybinds in WoW, run `/reload` outside combat before using the panel again. A conflicting SpellBox action may appear disabled.

### Optional game launchers

When setup finishes, select **Set up launchers** if you want to add launch tiles, or select **Done** to skip. You can also open **SpellBox Settings → Launchers** later. The Retail, Classic and WoW Forever presets have artwork and start with blank paths. Enter the path to the Windows `.exe` or Steam desktop `.url` shortcut you already use. A blank or missing target leaves that tile hidden.

For a custom server, select **Add a custom launcher**. Enter its name, executable and, if different from WoW, the game process name. **Custom client options** also has optional arguments and PNG/JPEG backgrounds and icons. Pick an image or enter its absolute local path. Supply only artwork you have permission to use. The companion only checks the paths you enter, and the paths stay on the PC. Launcher presets can open other clients. In-game action exports are supported on WoW Forever 1.60.1.

If you prefer a text editor, use `%LOCALAPPDATA%\SpellBox\data\launchers.json`. Copy the included `launchers.example.json` to that location if the file does not exist. Fill in the preset paths you want or add an object like this to the same array. Double backslashes in JSON paths.

```json
{
  "name": "Custom server",
  "edition": "classic",
  "path": "D:\\Games\\CustomWow\\Client.exe",
  "gameProcess": "CustomWow",
  "coverPath": "D:\\Artwork\\cover.jpg",
  "iconPath": "D:\\Artwork\\icon.png"
}
```

When no launcher is configured, the widget explains how to start WoW and shows **Launcher setup** instructions. Configured tiles share a ten-second launch cooldown.

WoW initializes the add-on after you log in or use `/reload`. Refresh saved action data with `/reload` outside combat after changing bindings, items or action bars. `/pbspells` requests an export and reload. Bring WoW to the foreground before tapping a game action.

## Widget placement

With the Windows agent running, open its local editor at `http://127.0.0.1:8765`. Open **Pages**, select a page in the list, and select **Layout**. Drag a tile to move it or drag its resize handle to change size. Use the editor's device and orientation previews and its save control. Select the tile to find its standard Custom HTML options. Leave the ownership comment at the top of the HTML so the installer can identify the tile.

- **Dedicated page** is the default. The installer creates the SpellBox page and a tile covering the **12 × 6** landscape grid. PhoneBox generates initial upright placements.
- **Shared page** needs a free **6 × 4** rectangle in the first six landscape rows. Arrange the page in PhoneBox and save it first. After extracting the package, run `Start-Process .\SpellBox.exe -ArgumentList 'pages' -Wait -NoNewWindow` from PowerShell to print IDs for enabled pages. Run `.\Install-SpellBox.cmd -Page PAGE_ID` with the chosen ID. Setup preserves the other tiles. If setup reports insufficient room, free a rectangle in **Pages → Layout** or re-run setup without `-Page`.
- A new tile on a page that already uses manual upright placement may need to be placed manually using the editor's portrait view. After the update, check both orientations in the editor. Existing placements stay intact.
- A reinstall retains the location of an existing SpellBox widget. To change its page, first back up any edited HTML and remove the owned widget using uninstall, then install on the destination page.

## Widget appearance

Press and hold a SpellBox home button until **SpellBox Settings** opens. Use the arrows to cycle through **Appearance**, **Navigation** and **Launchers**. Text size previews a heading, an action tile and a status line using the current orientation. Select **Save** to store the settings on the Windows PC, or **Cancel** to discard unsaved changes. The PC shares its saved preferences with its paired panels. Use the **Icon size** slider and the same preview tile to see the image size.

In **SpellBox Settings** on Windows, turn on **Use World of Warcraft icons** to display authorized local images or leave it off to use text and symbols. Place PNG or JPEG images in `%LOCALAPPDATA%\SpellBox\data\icons` keyed by the WoW texture ID, for example `texture-132320.png`. SpellBox fits the images into matching square frames. Game artwork and icons belong to Blizzard Entertainment or their respective rights holders.

Set **Text size** between **80% and 150%** and **Icon size** between **50% and 150%** in the widget. To override either setting just for a tile, edit that tile in PhoneBox's **Custom HTML** inspector. On the element with `id="deck"`, use `data-text-scale="125"` to set that tile's scale or `data-game-icons="off"` to hide images there.

## Updates, repair and backups

### Update official PhoneBox

On Windows, use the official PhoneBox setup executable so PhoneBox runs from its managed install folder and can update from its own settings. Update PhoneBox through its built-in updater. The SpellBox installer uses its own installation folder and registers its widget and shortcut through the official settings API. PhoneBox controls its update settings, release downloads, and application files. [Official PhoneBox releases](https://github.com/ersinkoc/phonebox/releases)

If a PhoneBox test or portable build offers an update but stays on the same version, check whether it is running from the managed install folder. In the PhoneBox browser, `/api/update` reports this as `"installed": true` or `false`. For a build outside that folder, use the official Windows setup executable. If switching from a test setup, back up its PhoneBox layout and settings first, then install the standalone SpellBox widget into the official profile.

### Update SpellBox

Open **SpellBox Settings** on Windows and select **Check for updates**. Optional daily checks are off by default. When enabled, they compare published GitHub releases against the installed companion and show a notice on the SpellBox home screen if a newer release is available. Beta installations see prereleases, and stable installations check stable releases. In WoW, `/pbversion` shows the installed add-on version. CurseForge handles its own add-on updates.

Re-run the setup from the new Windows ZIP. The agent's versioned settings API protects unrelated changes from stale writes. The installer backs up SpellBox entries and local preferences before setup changes into `%LOCALAPPDATA%\SpellBox\backups`. Keep these backups private. The connector and in-game add-on use separate installations and preserve existing SavedVariables, including action reservations and bar bindings.

Setup refreshes shipped HTML when it still matches the package that installed it. A modified tile or one from an older package has its HTML kept. To replace that HTML intentionally, back up the version you want to keep and run `.\Install-SpellBox.cmd -RefreshWidget`. This retains placement and other widget options. If migrating from a test build that used an experimental catalog widget, export its layout first and install the supported tile on the official PhoneBox profile. Earlier standalone portable installations can transfer their local launcher and deck files when the existing owned shortcut points to the portable connector. A legacy Deck backup can supply linked actions using `SpellBox.exe import-deck <backup>`.

For a portable install, keep the self-contained `SpellBox.exe` in a writable folder, then run its `install`, `settings` and `watch` commands. For a nondefault agent port, use `-Port` on setup or `--port` with each connector command. Manually start the installed connector with `SpellBox.exe watch` after opting out of startup.

## Remove

Run `.\Install-SpellBox.cmd -Uninstall` or use `SpellBox.exe uninstall` for a portable install. Setup removes the owned tile, shortcut and connector. It preserves the page, PhoneBox, the game add-on and SpellBox backups and data. Use CurseForge to remove the WoW add-on separately. WoW's SavedVariables can be kept for reinstall. To remove Windows preferences too, remove the SpellBox `data` and `backups` folders after uninstall.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Setup cannot find PhoneBox | Open the official Windows agent first and verify its local port. |
| Setup cannot place SpellBox | Enable the intended page and leave a free 6 × 4 rectangle in **Pages → Layout**, or install on a dedicated page. |
| Widget fits landscape but is absent in portrait | Check the page's manual upright layout in the official editor and place SpellBox there. |
| Panel says to start the connector | Start the connector and verify that the panel is paired to the same official PhoneBox agent/profile. |
| Game actions are stale or grey | Enable input in **SpellBox Settings**, bring WoW Forever forward, and run `/reload` after changing bindings. A filled slot with a conflicting binding may need a free key in WoW. |
| Form menu does not switch | Bring WoW forward and make sure overlays leave the in-game marker visible. HDR, overlays and display capture can affect marker detection. |
| Action icons show labels or symbols | Enable local artwork in **SpellBox Settings** and provide authorized PNG or JPEG files under `data/icons` with names such as `texture-132320.png`. Use the FileDataID returned by the game. Each file may be up to 12 KiB. |
| Launcher tile is missing | Save a valid executable or Steam shortcut path in **SpellBox Settings**. Tiles show when the configured game is closed. |
