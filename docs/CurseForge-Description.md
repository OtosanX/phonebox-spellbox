**PhoneBox Spellbook** adds touchscreen controls for **World of Warcraft Forever 1.60.1**. Browse your character’s spells, action bars, macros, items, and pets from a paired PhoneBox panel and tap to use them in WoW.

**Beta.** PhoneBox Spellbook installs the in-game add-on. Touchscreen functionality requires **official PhoneBox** on Windows and your panel, plus the **standalone PhoneBox Spellbox companion** on Windows. The beta is built for Windows 11 x64 and tested with official PhoneBox 0.10.4.

- [Download official PhoneBox by Ersin KOÇ](https://github.com/ersinkoc/phonebox/releases)
- [Download standalone PhoneBox Spellbox by OtosanX](https://github.com/OtosanX/phonebox-spellbox/releases)
- [PhoneBox Spellbox source, installer instructions and project information](https://github.com/OtosanX/phonebox-spellbox)

## Features

- Browse learned active spells and run existing account-wide or character-specific WoW macros. Action Bar shows named, occupied slots and lets you cycle through populated bars.
- Use supported bag items, food and drink, potions, trinkets, Hearthstone and Camp Tent. Adventure can also show fishing and learned profession actions. Rogues can select which weapon receives a poison.
- Page through and summon owned companion pets. Hunters can also get a separate menu for supported active pet commands such as attack, follow, stay and passive.
- Open action lists for supported forms and stances, such as Rogue Stealth, Druid forms and Prowl, and Warrior stances. Supported states can show an exit or return action.
- Use group tools such as target markers, ready check and Group Finder, subject to WoW’s permissions and availability.
- Tap **Edit page** within a section to choose actions by category. Create, rename and delete custom submenus.
- Set up optional Windows executable or Steam desktop shortcut launchers. The launch buttons appear while the configured game is closed and share a 10-second cooldown.

## Installation and widget setup

1. Install PhoneBox Spellbook for WoW Forever 1.60.1 through CurseForge. For a manual install, extract the `PhoneBoxSpellbook` folder into that client’s `Interface/AddOns`.
2. Start official PhoneBox and pair your panel. Extract the standalone Windows ZIP and run **Install-SpellBox.cmd**.
3. Setup creates a dedicated SpellBox page by default. To place the widget beside existing tiles, make a free **6 × 4** area in the landscape grid and save the page. Run `SpellBox.exe pages` to list page IDs, then run `Install-SpellBox.cmd -Page PAGE_ID`.
4. Use **Pages → Layout** in PhoneBox to move or resize the **Custom HTML** widget. Check landscape and upright layouts. A manually arranged upright page may need its own placement.
5. Open **SpellBox Settings** from Windows Start. Enable game input to send WoW actions and edit menus. **Widget appearance** controls text size, navigation side, and optional local artwork.
6. Log into WoW and run `/reload` outside combat to save a fresh action export. The add-on command `/pbspells` refreshes the export and reloads the UI. Keep WoW in the foreground when using actions.

## Updating and beta limitations

Update the in-game add-on and the Windows companion separately. Keep the existing add-on folder and SavedVariables to retain action slots and bar bindings. Run the installer from the newer Windows ZIP to update Spellbox. Widget placement, custom HTML, saved launcher entries and action menus are preserved. Setup refreshes the default widget when its HTML still matches the installed copy.

Conflicting bindings and stale exports can leave some actions unavailable. Use `/reload` outside combat after changing your bars, equipment or macros if the panel still shows old data. HDR and display overlays may affect detection of the small in-game form marker.

## Privacy and artwork

WoW saves the character and action export locally. The companion reads that export and sends the display data and numeric action information to the local PhoneBox agent for paired panels. Character-specific macro identifiers can include the character and realm names. Launcher paths and arguments stay on Windows. Form detection samples the in-game marker and stores no screenshots. The companion sends no telemetry and makes no external artwork requests.

Optional game icons use authorized local PNG or JPEG files supplied by the user and matched to WoW texture IDs. World of Warcraft and Warcraft are trademarks or registered trademarks of Blizzard Entertainment, Inc. Game icons and artwork belong to Blizzard Entertainment or their respective rights holders. PhoneBox Spellbook is an independent community project with no Blizzard affiliation, sponsorship or endorsement.

## Credits

Original **PhoneBox** by **Ersin KOÇ**. **PhoneBox Spellbook** and the **standalone PhoneBox Spellbox companion** are maintained by **OtosanX**, with development assistance from **ChatGPT Codex**. [Official PhoneBox source](https://github.com/ersinkoc/phonebox) · [Standalone Spellbox and PhoneBox Spellbook source](https://github.com/OtosanX/phonebox-spellbox)
