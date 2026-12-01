# Third-party notices

- [PhoneBox](https://github.com/ersinkoc/phonebox) by Ersin Koç is MIT licensed. The license retains upstream attribution. Install PhoneBox separately from the official release.
- Cinzel, used in launcher labels, is distributed under the [SIL Open Font License 1.1](src/Cinzel-OFL.txt). The Windows package includes that license next to the installer. Launcher backgrounds, the SpellBox project icon and the Spells folder icon use original SpellBox artwork.
- The self-contained Windows build includes the [.NET runtime and its third-party notices](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT). Windows desktop components retain their [third-party notices](https://github.com/dotnet/winforms/blob/main/THIRD-PARTY-NOTICES.TXT).

## World of Warcraft artwork

World of Warcraft and Warcraft are trademarks or registered trademarks of Blizzard Entertainment, Inc. Blizzard game art remains the property of its respective rights holders. SpellBox is independently developed and has no Blizzard affiliation, sponsorship or endorsement.

The Lua add-on asks the game for texture IDs through its spell, item, action and pet APIs. IDs are references, and the connector never extracts artwork from game files. The beta uses authorized local PNG or JPEG files keyed by those IDs and displays labels or built-in symbols when artwork is unavailable. The connector can read such files when requested, keep bytes in memory and send them to PhoneBox, whose Push API offers its own short-lived local persistence.

Earlier development builds used a lookup derived from Wago's ManifestInterfaceData, Blizzard's icon CDN, and a public UI-texture mirror. No affirmative redistribution permission for that combination was verified. Those services and the lookup are excluded from this build and the archived source. Review [Blizzard's add-on policy](https://eu.forums.blizzard.com/en/wow/t/wow-user-interface-add-on-development-policy/1642/1), [Blizzard legal resources](https://www.blizzard.com/en-us/legal/) and the [legal FAQ](https://www.blizzard.com/en-us/legal/c1ae32ac-7ff9-4ac3-a03b-fc04b8697010/blizzard-legal-faq) before proposing an asset provider. Blizzard's legal pages returned an access error during this review.
