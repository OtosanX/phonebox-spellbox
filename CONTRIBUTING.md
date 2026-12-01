# Contributing to SpellBox

Use Windows 11 x64, the .NET 10 SDK, and PowerShell 7.4 or later. Run `dotnet test tests/SpellBox.Tests.csproj` for the connector tests. Run `pwsh -File tools/Build-Beta.ps1` for a clean source copy, test run, self-contained connector, ZIP validation and checksums.

When testing against PhoneBox, check out the [official release](https://github.com/ersinkoc/phonebox/tree/v0.10.4). Install Playwright and Chromium locally, set `NODE_PATH` to that install's `node_modules`, and run `tests/Test-StockPhoneBox.ps1` with the official checkout and built connector. The test runs an isolated profile on a separate port with fixture character data.

Keep the game export format compatible when feasible. Use fictional characters and generic local paths in tests. Discuss new network destinations, retained data or third-party artwork in the pull request. Credit inherited work and keep tickets scoped to SpellBox.
