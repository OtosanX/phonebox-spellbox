# Changelog

## 1.2.25-beta.9

- Use the SpellBox logo on the Windows executable, Setup window, and Start menu shortcut.
- Retire the optional Android launcher. Open SpellBox on your paired panel from official PhoneBox.

## 1.2.25-beta.8

- Give each Party & Raid action its own symbol, including a white skull and a red cross.
- Give the Druid's Return to caster form action a dedicated icon. Show labels for game actions whose artwork is unavailable.
- Update the GitHub project logo.
- Update the matching WoW add-on version. Its exports and bindings are unchanged.

## 1.2.25-beta.7

- Check for published SpellBox releases from Windows settings. Optional daily checks show an update notice on the panel.
- Add `/pbversion` to show the installed WoW add-on version and where to find updates.
- Let a home-tile hold finish when fresh data arrives, so opening widget settings is more reliable.

## 1.2.25-beta.6

- Clarify what enabling WoW controls and SpellBox menu editing allows, and explain how temporary bindings interact with saved WoW keybinds.
- Move the WoW icon opt-in to Windows settings. Keep live font and icon size previews in the widget.
- Keep the existing in-game export format and saved binding names.

## 1.2.25-beta.5

- Fix launch tiles disappearing when game icons are enabled and WoW is closed.
- Add live icon sizing in the widget's appearance settings.
- Add a Windows setup window with optional launcher configuration.

## 1.2.25-beta.4

- Hold a Spellbox home tile to open Settings. Preview text sizing and save appearance, navigation side, and launcher visibility on the Windows companion.
- Make launcher setup optional during installation. Keep Retail, Classic, and WoW Forever presets, and support local artwork paths for custom launchers.
- Explain whether WoW is closed, waiting for in-game data, or disconnected from the companion.
- Package the matching WoW Forever add-on with the existing export and binding format.

## 1.2.25-beta.3

- Add original full-square artwork for the Spells folder.
- Start portrait action grids below the header, with wider tiles, larger icons and more room for wrapped labels.
- Publish the standalone Windows installer and updater for official PhoneBox 0.10.4 alongside the matching PhoneBox Spellbook package.

## 1.2.25-beta.2

- Add a Widget appearance section in SpellBox Settings with optional game images, an artwork credit, and a text size slider from 80% to 150%.
- Fit image icons into uniformly sized squares. Keep action tiles compact in portrait when a page has only a few actions.
- Refresh the release screenshots with synthetic artwork and compact portrait actions. The WoW package keeps the same export format.

## 1.2.25-beta.1

- Install SpellBox as an editable Custom HTML widget on official PhoneBox 0.10.4. Choose a dedicated page or a free region on an existing page.
- Preserve custom widget HTML, positions, launcher entries and action menus when updating. Keep WoW's existing addon folder, saved bindings and export protocol.
- Configure launcher paths, game input and optional local icons in a Windows browser. Launcher buttons share a 10-second cooldown.
- Hide Home and Back on the home screen and keep queue controls off the side panels. Populated action bars and Pet Journal pages have touch-sized arrows.
- Keep game texture IDs. Use authorized local artwork or fall back to labels and symbols.
- Package the Windows connector and the WoW Forever add-on separately with SHA-256 checksums.

## 1.2.24 companion test build

- Hide Home and Back on the SpellBox home screen. Use the full widget width when the home screen fits on one page.

## 1.2.23 companion and 1.2.19 in-game test builds

- Give Action Bar fallbacks a dedicated set of keys so existing spell reservations cannot leave whole rows disabled. Add more reserved slots for newly synced spells.
- Hide the action queue and its controls from SpellBox’s side panels.

## 1.2.18 in-game test build

- Reserve each fallback key for its Action Bar slot across rebinds and reloads. Import the last saved fallback assignments so a tablet key keeps targeting the same slot.

## 1.2.22 companion and 1.2.17 in-game test builds

- Recognize stealth even when Windows or the game alters the marker colors. Use binary color channels for form IDs so bright-color clipping cannot merge different forms.

## 1.2.21 companion and 1.2.16 in-game test builds

- Move the form indicator below the top edge so FPS overlays do not cover it. The companion reads both indicator positions.

## 1.2.20 companion and 1.2.15 in-game test builds

- Try an unused key when a filled Action Bar slot’s usual SpellBox key is already assigned. Preserve existing WoW bindings.
- Initialize the visible form indicator independently of the stealth driver and size it from the game’s screen dimensions.

## 1.2.19 companion and 1.2.14 in-game test builds

- Follow the form or stance reported by WoW and show the corresponding actions after the change. Keep Rogue stealth and Druid Prowl separate from ordinary Cat Form.
- Check the active state again before sending a form-restricted key and keep the class-specific exit buttons in the corresponding menus.

## 1.2.18 companion test build

- Skip empty action bars and wrap the page arrows between the first and last populated bars. Keep the original WoW bar numbers and hide the arrows when there is only one bar to show.

## 1.2.17 companion and 1.2.13 in-game test builds

- Fix action-bar exports that blocked the entire SpellBox widget after `/reload`. The companion also reads exports from earlier builds that added an extra number.
- Refresh the in-game bindings on login. WoW writes the export when you reload the UI or leave the character.

## 1.2.16 companion test build

- Add collapsible setup for Retail, Classic, and Forever launchers. Each uses a path entered in the web editor.
- Add selectable launcher art and custom background and icon uploads. Show the icon in the center with a larger fantasy-serif label beneath it.

## 1.2.15 companion test build

- Show manually entered Steam desktop shortcuts (`.url`) as launch buttons. On tap, resolve Steam game launch links and report invalid shortcuts in the widget.

## 1.2.14 companion test build

- Add a launcher form to the native SpellBox widget's web editor. Create, edit, or remove launcher entries and optionally enter Steam arguments or a custom process name.
- When launch buttons are enabled and no entries are saved, show where to add them on Windows.

## 1.2.13 companion test build

- Make game input opt-in on new installs and verify that the owned widget is on an enabled page before handling a panel request. Preserve working input on upgrade from previous test builds.
- Isolate browser-test settings, pushed data, and logs from the installed PhoneBox profile. Document artwork providers and opt-out controls.
- Add optional, manually configured launch buttons with a shared ten-second cooldown. Support the native test widget's game-input, artwork, launcher, and navigation options.

## 1.2.12 test build

- Show spell, item, and macro names on Action Bar buttons. Hide empty slots and keep empty bars browsable with the page arrows.

## 1.2.11 test build

- Browse individual WoW Action Bar pages with larger arrows. A populated slot uses the matching in-game slot, regardless of the currently visible bar.
- Keep the next queued action in place if Windows rejects its keypress. Advance the queue only after Windows confirms it sent the key.

## 1.2.10 companion test build

- Keep a numbered **Next up** tile above the queue controls. Queue spells, usable items, profession actions, or macros and tap the next tile to request one action.
- Move the game artwork toggle off the panel. The companion keeps the saved artwork preference.

## 1.2.9 companion test build

- Use WoW artwork for folder tiles and built-in actions, including the game's Skull, Cross, Ready Check, and Group Finder graphics. Keep each synced spell, item, pet, macro, and assigned action-bar slot's own icon.
- Use WoW's question mark when an action's icon is unavailable. Leave empty action-bar slots and tiles with artwork disabled without an icon.

## 1.2.8 test build

- Fill available space in both orientations with balanced action tiles and larger Home and Back buttons.
- Edit actions from inside each page. Add, rename, and delete custom submenus and choose actions by category.
- Show the synced character level and list learned profession skills, such as Cooking, Leatherworking, and First Aid, in their own category.

## 1.2.7 test build

- Bring back compact purple tiles with balanced rows in portrait and landscape. Enable Blizzard artwork from the widget for spells, items, pets, and assigned action-bar slots.
- Show form folders for the current character’s learned actions. Return to the previous folder when Rogue stealth breaks, or to Cat Form when Druid Prowl ends.
- Save the current SpellBox export on normal WoW reloads outside combat. Keep `/pbspells` for manual sync.

## 1.2.6 test build

- Rename the in-game add-on to SpellBox (A PhoneBox Add-on), preserving the add-on folder, `/pbspells`, and existing SavedVariables.
- Add a standalone Windows companion and a stock PhoneBox Custom HTML widget for actions, favorites, categories, and paged companion pets.
- Retain the existing live stealth indicator and one-key binding path. Add optional game icons and a manually stepped action queue.
