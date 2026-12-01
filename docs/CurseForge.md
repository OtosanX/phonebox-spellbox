# CurseForge beta submission

Update the [existing PhoneBox Spellbook project](https://www.curseforge.com/wow/addons/phonebox-spellbook), ID **1829639**. Keep the existing project and files. Use **SpellBox (A PhoneBox Add-on)** as the display name, **MIT** as the code license, **WoW Forever 1.60.1** as the verified game version, and **Beta** for the new file. Keep the current categories or use **Plugins**, **Action Bars**, and **Class** if the author portal asks for them.

**Short summary**

Use an Android touchscreen to browse and trigger WoW Forever actions with official PhoneBox.

**Description**

SpellBox exports your WoW Forever actions so you can use them from a paired PhoneBox touchscreen. Browse learned spells, items, macros, action bars, professions and pets. Choose actions in folders such as Adventure. Supported forms and stealth open the matching action list.

This file installs the in-game half for **WoW Forever 1.60.1**. To use the touchscreen, install official [PhoneBox](https://github.com/ersinkoc/phonebox/releases/tag/v0.10.4) and the separate Windows x64 connector from the [SpellBox releases](https://github.com/OtosanX/phonebox-spellbox/releases). Open the official PhoneBox **Pages** editor. Use a dedicated SpellBox page or leave a **6 × 4** landscape area to place it alongside another widget. The Custom HTML tile can be moved and resized in **Layout**. Enable game input in **SpellBox Settings** on Windows, and run `/reload` outside combat to save a fresh export.

SpellBox sends character and action display information to the local PhoneBox agent and its paired panels. Launcher paths stay on Windows. See the [source, privacy information and issue tracker](https://github.com/OtosanX/phonebox-spellbox). PhoneBox was created by Ersin Koç. World of Warcraft and Warcraft are trademarks or registered trademarks of Blizzard Entertainment, Inc. Game assets belong to their respective owners. SpellBox is independently maintained and has no Blizzard affiliation, sponsorship or endorsement.

**Beta file changelog**

- Adds support for the standalone SpellBox tile on official PhoneBox 0.10.4 through the separate Windows connector.
- Keeps the established `PhoneBoxSpellbook` folder, saved action slots, reserved action-bar bindings and compatible export format.
- Exports action names and texture IDs for the widget and refreshes the export through `/reload` or `/pbspells`.
- The matching Windows connector adds adjustable widget text, optional local images and compact portrait action tiles. The game export format stays compatible with the prior beta.
- Targets WoW Forever 1.60.1. Please report any mismatched action-bar buttons, unreliable form changes, or layout issues with device and version details.

**Upload and artwork**

Once approved, upload `SpellBox-WoW-Forever-1.2.25-beta.2.zip` under **Files** and compare its SHA-256 with the GitHub asset. Mark it **Beta**. Link the standalone source and [issue tracker](https://github.com/OtosanX/phonebox-spellbox/issues) once public. Use the original project icon and the fixture screenshots under `docs/media`. Keep the required connector described and link to its source and releases. If moderation requests details about the companion, provide its source, local data flow and separate Windows installation. The author portal can confirm final moderation and flavor options. [CurseForge submission and moderation guides](https://support.curseforge.com/support/solutions/articles/9000197241)

An optional manual workflow can stage the exact checksummed GitHub ZIP for moderation. Before enabling it, configure required approval on the `curseforge-beta` environment, add `CURSEFORGE_TOKEN` as an environment secret, and verify the numeric version ID for **Forever 1.60.1** in the author portal or version API. The workflow requests manual release and leaves the final publication to the project owner. [CurseForge Upload API](https://support.curseforge.com/support/solutions/articles/9000197321)
