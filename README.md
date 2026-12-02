# SpellBox (A PhoneBox Add-on)

<img src="docs/media/spellbox-icon.png" alt="SpellBox logo" width="160">

SpellBox turns an editable PhoneBox tile into a touchscreen deck for **WoW Forever 1.60.1**. Browse spells, items, macros, populated action bars, professions and pets. Organize actions into editable submenus, and open class-specific actions when WoW reports the corresponding form or stealth state.

**Beta · Windows 11 x64 · PhoneBox 0.10.4.** The desktop and panel have been tested in an isolated browser setup using the official 0.10.4 release source. See the [verification log](docs/Verification.md) for the scope of testing.

![SpellBox Rogue home in landscape](https://raw.githubusercontent.com/OtosanX/phonebox-spellbox/main/docs/media/PhoneBox-Spellbook-Home-Landscape.png)
![SpellBox Rogue home in portrait](https://raw.githubusercontent.com/OtosanX/phonebox-spellbox/main/docs/media/PhoneBox-Spellbook-Home-Portrait.png)

## Install

1. Install and start [official PhoneBox](https://github.com/ersinkoc/phonebox/releases/tag/v0.10.4) on Windows and pair your panel.
2. Extract the Windows x64 ZIP from this project's [GitHub releases](../../releases) and double-click **SpellBox.exe**. Setup adds the standard **Custom HTML** tile on a dedicated SpellBox page. To put it alongside other widgets, leave a free **6 × 4** landscape area and follow the [shared-page steps](docs/Install.md).
3. Install the **SpellBox (A PhoneBox Add-on)** Beta file in the existing [PhoneBox Spellbook CurseForge project](https://www.curseforge.com/wow/addons/phonebox-spellbook). Alternatively extract the WoW Forever ZIP from GitHub into `Interface/AddOns`, keeping the `PhoneBoxSpellbook` folder name.
4. Open **SpellBox Settings** from Windows Start. Enable **WoW controls** if you want to trigger game actions or edit SpellBox menus from a paired panel. The WoW add-on uses temporary, unused key combinations and keeps your saved bindings intact. Launcher targets and game icons are optional Windows settings. Start WoW, log into a character and run `/reload` outside combat after changing game actions. Bring WoW to the foreground when using the deck.

Hold a home button to open SpellBox Settings on the panel. Preview text and icon sizes, choose the navigation side, and show or hide configured launcher tiles. Save stores these options on the companion PC. Photos and icons use matching square frames. In portrait, a page with only a few actions uses compact tiles.

On Android 5.1 and later, the optional **SpellBox Android Launcher** APK in [GitHub releases](../../releases) adds a SpellBox icon that opens official PhoneBox. In PhoneBox's phone settings, set the device's home page to SpellBox if you want to open there. Continue updating PhoneBox through its official releases.

The **Windows connector** reads the local WoW export and sends widget updates to PhoneBox. The **WoW add-on** exports action details and registers bindings. The **Custom HTML tile** appears in the official **Pages** editor, where you can resize it and adjust the two orientations. For the most room use the full **12 × 6** landscape page and let PhoneBox generate the initial upright layout.

## Use and update

- Select **Adventure** or another folder and **Edit page** to choose actions or add submenus. Action Bar arrows skip empty bars and wrap in either direction. The Pet Journal arrows browse companion pets. Hunter pet abilities have their own menu on Hunter characters.
- Optional launchers use paths you enter in **SpellBox Settings**. Launcher buttons share a 10-second cooldown. The presets supply labels and original artwork. Game export support is verified separately from launcher presets.
- Open **SpellBox Settings** on Windows to check for Spellbox updates or enable the optional daily notice. In WoW, `/pbversion` shows your installed add-on version.
- Use official PhoneBox’s built-in updater to update PhoneBox. Re-run the SpellBox Windows installer to update the connector while retaining widget placement, edited HTML, local launchers and saved action menus. Update the in-game add-on through CurseForge. See [update instructions](docs/Install.md#updates-repair-and-backups).
- If actions are absent, check the required WoW version, bring the game to the foreground, and run `/reload` outside combat. See [troubleshooting and compatibility](docs/Install.md#troubleshooting).

## Privacy and credits

SpellBox sends WoW character and action data to PhoneBox for display on paired panels. Launcher file paths stay in the Windows settings. See [Privacy](PRIVACY.md), [Security](SECURITY.md) and [third-party notices](THIRD-PARTY-NOTICES.md).

SpellBox is independently maintained by **OtosanX**, with development assistance from **ChatGPT Codex**. **Ersin KOÇ** created PhoneBox, which supplies the Windows agent, panel and integration API. [Original PhoneBox on GitHub](https://github.com/ersinkoc/phonebox) · [Official PhoneBox downloads](https://github.com/ersinkoc/phonebox/releases)

This is the source for the standalone companion and its in-game add-on. You can get the WoW package from the [PhoneBox Spellbook project on CurseForge](https://www.curseforge.com/wow/addons/phonebox-spellbook) or from the [standalone SpellBox releases](https://github.com/OtosanX/phonebox-spellbox/releases). Re-run the Windows installer from a newer ZIP to update the connector and its default widget.

World of Warcraft and Warcraft are trademarks or registered trademarks of Blizzard Entertainment, Inc. Game assets belong to their respective rights holders. SpellBox is an independent community project without Blizzard affiliation, sponsorship or endorsement.

For source builds and bug reports, see [Contributing](CONTRIBUTING.md) and the [issue tracker](../../issues).
