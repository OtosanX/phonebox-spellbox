# Beta verification

## Compatibility

| Component | Beta coverage |
| --- | --- |
| PhoneBox | Official v0.10.4 tag (commit `05b6e5b15cf0ea95cde11675810fbc7451d68e0c`) Windows agent and stock browser panel. The test build redirects Windows state paths into its scratch directory. |
| Windows connector | Windows 11 x64, .NET 10 self-contained. |
| WoW add-on | Forever interface `16001` (1.60.1). The connector accepts export schemas PB2–PB8. The current WoW package writes PB8. |
| Panel layouts | Chromium portrait and landscape using a fictional character and injected game state. |

## Test scope

Automated tests exercise export compatibility, Action Bar slot identity, class and form gating, launcher cooldown and input control, payload limits, and widget ownership. The integration test sends menu edits through PhoneBox's numeric shortcut. The browser intercepts live key requests and uses fixture snapshots for the class, action bar, Pet Journal and launcher displays.

The extracted Windows beta installer passed clean installation on a shared page, reinstall, preservation of an edited tile and saved launcher file, and removal while retaining local user data. The official settings editor resized the Custom HTML tile and opened the upright inspector. The release build ran 35 connector tests.

The beta 2 browser tests verified that a sparse portrait page uses nearly square tiles, image frames are equal squares, the font slider changes label size, and the icon option hides images. The appearance editor test used a simulated settings response. A read-only live check with the prior beta also received a real WoW export through the compatible protocol with game input off.

Live gameplay with the final package, a physical panel over USB and paired Wi-Fi, and upgrades across two shipped PhoneBox or WoW builds still need testing. The checked-in screenshots show the browser fixture. The harness does not run the distributed PhoneBox executable against a live Windows profile, since that build uses shared push and log paths even with a separate configuration file.

## Publication audit

The build script copies reviewed source files into a clean staging directory. The packaging check extracts every ZIP, compares exact entry names and validates every file hash. The release excludes local configurations, Git history from development builds, the extracted icon index, debug symbols and PhoneBox installers or APKs. The executable is checked for debug and development-path markers and old artwork resources. The legacy SpellBox history had non-noreply author metadata, so the standalone repository begins with a sanitized source snapshot using GitHub's noreply identity. Gitleaks found no credential matches in the legacy commit. See [third-party notices](../THIRD-PARTY-NOTICES.md) for the artwork review.
