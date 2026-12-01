using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PhoneBox.Wow;
using Xunit;

public sealed class SpellBoxTests
{
    private const string Export = "ROGUE\nRogue\nFixture\nform\t30\tStealth Spells\n1\tspell\tROGUE:Stealth\t132320\tStealth\t\t30\n2\tspell\tROGUE:Ambush\t132282\tAmbush\t30\t0\n0";
    private static string SavedVariables(string contents, int version = 3) =>
        $"PhoneBoxSpellbookExport = \"PB{version}:{Convert.ToHexString(Encoding.UTF8.GetBytes(contents))}\"";

    [Fact]
    public void ExistingExportsKeepBindingsAndRejectReusedSlots()
    {
        var book = WowSpellbook.Parse(SavedVariables(Export), 101)!;
        Assert.NotNull(book);
        Assert.Equal("ctrl+shift+f1", book.Spells[0].Shortcut);
        Assert.Equal("ctrl+shift+f2", book.Spells[1].Shortcut);
        Assert.Null(WowSpellbook.Parse(SavedVariables(Export.Replace("2\tspell", "1\tspell")), 101));
        var old = WowSpellbook.Parse(SavedVariables("ROGUE\nRogue\nFixture\n1\tStealth\n0", 2), 101);
        Assert.Equal("ROGUE:Stealth", Assert.Single(old!.Spells).Id);
        var actions = Deck.Actions(book);
        Assert.DoesNotContain(Deck.Actions(book with { ProcessId = 102 }), a => a.Tap == actions[0].Tap);
        Assert.DoesNotContain(Deck.Actions(book with { StartTime = 1 }), a => a.Tap == actions[0].Tap);
        Assert.Equal(actions.Length * 2, actions.SelectMany(a => new[] { a.Tap, a.FavoriteTap }).Distinct().Count());
    }

    [Fact]
    public void StatefulActionsAreDisabledWithoutFocusOrStealth()
    {
        var book = WowSpellbook.Parse(SavedVariables(Export), 101)!;
        JsonElement Action(bool focused, bool? stealth) => JsonDocument.Parse(Deck.Snapshot(book, null, focused, stealth, null))
            .RootElement.GetProperty("buttons")[1];
        Assert.Equal(0, Action(false, true).GetProperty("tap").GetInt64());
        Assert.Equal(0, Action(true, false).GetProperty("tap").GetInt64());
        Assert.Equal(0, Action(true, null).GetProperty("tap").GetInt64());
        Assert.True(Action(true, true).GetProperty("tap").GetInt64() > 0);
        Assert.Equal(JsonValueKind.Null, Action(true, true).GetProperty("icon").ValueKind);
        using var icons = JsonDocument.Parse(Deck.Snapshot(book, null, true, true, new DeckOptions(UseGameIcons: true)));
        Assert.False(string.IsNullOrWhiteSpace(icons.RootElement.GetProperty("buttons")[0].GetProperty("icon").GetString()));
    }

    [Fact]
    public void SnapshotHonorsPhoneBoxPayloadLimit()
    {
        var book = WowSpellbook.Parse(SavedVariables(Export), 101)!;
        var spells = Enumerable.Range(1, 148).Select(i => new WowSpell("PET:" + new string('界', 100) + i,
            new string('界', 120), "ctrl+shift+f1", Slot: i)).ToList();
        var snapshot = Deck.Snapshot(book with { Spells = spells }, null, true, false, null);
        Assert.InRange(Encoding.UTF8.GetByteCount(snapshot), 1, 60_000);
        using var data = JsonDocument.Parse(snapshot);
        Assert.True(data.RootElement.GetProperty("unavailable").GetInt32() > 0);
    }

    [Fact]
    public void InstallUpdateAndRemoveOnlyOwnEntries()
    {
        var config = JsonNode.Parse("""{"pages":[{"id":"user","title":"User","widgets":[{"id":"other","type":"note"}]}],"shortcuts":[]}""")!.AsObject();
        const string html = "<!-- phonebox-wow community widget -->\n<div>Example</div>";
        Assert.True(PhoneBoxClient.Configure(config, "SpellBox.exe", 18765, html));
        Assert.True(PhoneBoxClient.Configure(config, "SpellBox.exe", 18765, html + "\n<style></style>"));
        var pages = config["pages"]!.AsArray();
        Assert.Equal(2, pages.Count);
        var widgets = pages[1]!["widgets"]!.AsArray();
        var moved = widgets[0]!;
        widgets.Remove(moved);
        pages[0]!["widgets"]!.AsArray().Add(moved);
        Assert.True(PhoneBoxClient.Configure(config, null, 18765, html));
        Assert.Equal("other", pages[0]!["widgets"]!.AsArray().Single()!["id"]!.GetValue<string>());
        Assert.Empty(config["shortcuts"]!.AsArray());
    }

    [Fact]
    public void AnotherWidgetWithTheSameIdIsNeverOverwritten()
    {
        var config = JsonNode.Parse("""{"pages":[{"id":"user","widgets":[{"id":"phonebox-wow-deck","type":"note"}]}],"shortcuts":[]}""")!.AsObject();
        Assert.Throws<InvalidOperationException>(() => PhoneBoxClient.Configure(config, "SpellBox.exe", 18765, ""));
        Assert.Throws<InvalidOperationException>(() => PhoneBoxClient.Configure(config, null, 18765, ""));
    }

    [Fact]
    public void GameInputRequiresAnOwnedEnabledWidgetAndAnExplicitOption()
    {
        var config = JsonNode.Parse("""{"pages":[],"shortcuts":[]}""")!.AsObject();
        const string html = "<!-- phonebox-wow community widget -->\n<div>Example</div>";
        Assert.Equal((false, false, (bool?)null, false, false), PhoneBoxClient.GetWidgetState(config));
        PhoneBoxClient.Configure(config, "SpellBox.exe", 18765, html);
        Assert.Equal((true, false, (bool?)null, true, false), PhoneBoxClient.GetWidgetState(config));
        var page = config["pages"]![0]!;
        var widgetOptions = page["widgets"]![0]!["options"]!.AsObject();
        widgetOptions["spellBoxInput"] = "true";
        Assert.Equal((true, false, (bool?)null, true, false), PhoneBoxClient.GetWidgetState(config));
        widgetOptions["spellBoxInput"] = true;
        Assert.Equal((true, true, (bool?)null, true, false), PhoneBoxClient.GetWidgetState(config));
        page["enabled"] = false;
        Assert.Equal((false, false, (bool?)null, false, false), PhoneBoxClient.GetWidgetState(config));
        page["enabled"] = true;
        widgetOptions.Remove("spellBoxInput");
        PhoneBoxClient.Configure(config, "SpellBox.exe", 18765, html);
        Assert.Equal((true, true, (bool?)null, true, false), PhoneBoxClient.GetWidgetState(config));
        PhoneBoxClient.Configure(config, null, 18765, html);
        Assert.Equal((false, false, (bool?)null, false, false), PhoneBoxClient.GetWidgetState(config));
    }

    [Fact]
    public void LaunchTilesExposeNamesAndTokensOnly()
    {
        var entries = GameLaunchers.Parse("""
            [
            {"name":"Steam Warcraft","path":"C:\\Fixture\\steam.exe","arguments":["steam://rungameid/123"]},
            {"name":"Relative","path":"wow.exe"},
            {"name":"Script","path":"C:\\Fixture\\launch.cmd"}
            ]
            """);
        Assert.Equal("Steam Warcraft", Assert.Single(entries).Name);
        var tiles = GameLaunchers.Tiles(entries);
        Assert.True(GameLaunchers.IsTap(Assert.Single(tiles).Tap));
        var snapshot = Deck.Snapshot(null, null, false, null, null, launchers: tiles);
        Assert.Contains("Steam Warcraft", snapshot);
        Assert.DoesNotContain("steam.exe", snapshot);
        Assert.DoesNotContain("rungameid", snapshot);
    }

    [Fact]
    public void WidgetSettingsUpdateOnlyDisplayPreferences()
    {
        var original = new DeckOptions(Menus: [new DeckMenu(100, 1, "Camping")]);
        var changed = Deck.ApplyWidgetSettings(original, [7, Deck.SaveWidgetSettings, 0, 0, 145, 1, 1]);
        Assert.Equal(145, changed.TextScale);
        Assert.Equal("left", changed.RailSide);
        Assert.False(changed.UseGameIcons);
        Assert.False(changed.ShowLaunchers);
        var iconsEnabled = original with { UseGameIcons = true };
        Assert.True(Deck.ApplyWidgetSettings(iconsEnabled, [8, Deck.SaveWidgetSettings, 0, 0, 145, 1, 2, 125]).UseGameIcons);
        Assert.Same(original.Menus, changed.Menus);
        var resized = Deck.ApplyWidgetSettings(changed, [8, Deck.SaveWidgetSettings, 0, 0, 140, 0, 3, 125]);
        Assert.Equal(125, resized.IconScale);
        Assert.Equal(125, Deck.ApplyWidgetSettings(resized, [7, Deck.SaveWidgetSettings, 0, 0, 140, 0, 3]).IconScale);
        Assert.Throws<ArgumentException>(() => Deck.ApplyWidgetSettings(resized, [8, Deck.SaveWidgetSettings, 0, 0, 140, 0, 3, 151]));
        Assert.Throws<ArgumentException>(() => Deck.ApplyWidgetSettings(original, [7, Deck.SaveWidgetSettings, 0, 0, 151, 1, 1]));
        Assert.Throws<ArgumentException>(() => Deck.ApplyWidgetSettings(original, [7, Deck.SaveWidgetSettings, 0, 1, 100, 1, 1]));
    }

    [Fact]
    public void UpdateDiscoveryUsesPublishedReleasesAndComparesBetaNumbers()
    {
        using var json = JsonDocument.Parse("""
            [
              {"tag_name":"v1.2.25-beta.12","draft":true,"prerelease":true},
              {"tag_name":"v1.2.25-beta.10","draft":false,"prerelease":true},
              {"tag_name":"v1.2.25-beta.9","draft":false,"prerelease":true},
              {"tag_name":"v1.2.25-beta.8","draft":false,"prerelease":false},
              {"tag_name":"v2.0.0-rc.1","draft":false,"prerelease":true},
              {"tag_name":"v1.2.24","draft":false,"prerelease":false}
            ]
            """);
        Assert.Equal("1.2.25-beta.10", Updates.Latest(json.RootElement, "1.2.25-beta.6"));
        Assert.Null(Updates.Latest(json.RootElement, "1.2.25-beta.10"));
        Assert.Equal("1.2.24", Updates.Latest(json.RootElement, "1.2.23"));
        Assert.False(new DeckOptions().CheckForUpdates);
    }

    [Fact]
    public void UpdateDiscoveryCanOfferStableAndInvalidatesStaleNotices()
    {
        using var json = JsonDocument.Parse("""[{"tag_name":"v1.2.25","draft":false,"prerelease":false}]""");
        Assert.Equal("1.2.25", Updates.Latest(json.RootElement, "1.2.25-beta.12"));
        var now = DateTimeOffset.UtcNow;
        var cached = new UpdateResult(now, "9.0.0", "ok");
        Assert.False(Updates.IsDue(cached, now.AddHours(23)));
        Assert.True(Updates.IsDue(cached, now.AddHours(24)));
        Assert.Equal("9.0.0", Updates.Available(cached, now));
        Assert.Null(Updates.Available(cached, now.AddDays(7)));
        Assert.Null(Updates.ForSettings(cached with { Latest = Updates.Current }, now)!.Latest);
    }

    [Fact]
    public void EnablingIconsDoesNotRequireAnInGameExport()
    {
        using var client = new PhoneBoxClient(18765);
        var artwork = new GameIcons(client);
        var appearance = new DeckOptions(UseGameIcons: true);
        artwork.Refresh(Deck.Snapshot(null, "WoW is closed", false, null, appearance), CancellationToken.None);
        artwork.Refresh(Deck.Snapshot(null, null, false, null, appearance, launchers: [new LaunchTile("WoW", 1970)]),
            CancellationToken.None);
    }

    [Fact]
    public void LauncherArtworkFileStaysOnThePc()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".png");
        try
        {
            using var source = new System.Drawing.Bitmap(40, 40);
            source.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            var entry = new GameLauncher("Custom", @"C:\Games\Wow.exe", CoverPath: path, IconPath: path);
            Assert.True(GameLaunchers.Valid(entry));
            Assert.False(GameLaunchers.Valid(entry with { CoverPath = "relative.png" }));
            var tile = Assert.Single(GameLaunchers.Tiles([entry]));
            Assert.StartsWith("data:image/jpeg;base64,", tile.Cover);
            Assert.StartsWith("data:image/jpeg;base64,", tile.Icon);
            Assert.DoesNotContain(System.IO.Path.GetFileName(path), Deck.Snapshot(null, null, false, null, null, launchers: [tile]));
        }
        finally { System.IO.File.Delete(path); }
    }

    [Fact]
    public void SavedSteamShortcutShowsAsATileWithoutOpeningTheFile()
    {
        var entries = GameLaunchers.Parse("""
            [{"name":"Steam Warcraft","path":"C:\\Fixture\\Warcraft.url"}]
            """);
        Assert.Equal("Steam Warcraft", Assert.Single(GameLaunchers.Tiles(entries)).Name);
    }

    [Theory]
    [InlineData("[InternetShortcut]\r\nURL=steam://rungameid/12345678901234567890", "steam://rungameid/12345678901234567890")]
    [InlineData("[InternetShortcut]\nURL=steam://run/123", "steam://run/123")]
    [InlineData("[Other]\nURL=steam://run/123", null)]
    [InlineData("[InternetShortcut]\nURL=https://example.com", null)]
    [InlineData("[InternetShortcut]\nURL=steam://run/123//-extra", null)]
    [InlineData("[InternetShortcut]\nURL=steam://install/123", null)]
    public void SteamShortcutResolvesOnlyGameLaunchUris(string body, string? expected)
    {
        Assert.Equal(expected, GameLaunchers.SteamShortcutUri(body));
    }

    [Fact]
    public void MigratingToTheCatalogWidgetKeepsPlacementAndRequiresAnExplicitLauncherOptIn()
    {
        var config = JsonNode.Parse("""{"pages":[],"shortcuts":[]}""")!.AsObject();
        const string html = "<!-- phonebox-wow community widget -->\n<div>Example</div>";
        PhoneBoxClient.Configure(config, "SpellBox.exe", 18765, html);
        var page = config["pages"]![0]!;
        var widget = page["widgets"]![0]!;
        widget["w"] = 8;
        widget["options"]!["spellBoxInput"] = true;
        PhoneBoxClient.Configure(config, "SpellBox.exe", 18765, html, native: true, new DeckOptions(UseGameIcons: true, RailSide: "left"));
        Assert.Equal("spellbox", widget["type"]!.GetValue<string>());
        Assert.Equal(8, widget["w"]!.GetValue<int>());
        Assert.Equal("left", widget["options"]!["spellBoxRail"]!.GetValue<string>());
        Assert.Equal((true, true, (bool?)true, false, false), PhoneBoxClient.GetWidgetState(config));
        widget["options"]!["spellBoxLaunch"] = true;
        Assert.Equal((true, true, (bool?)true, true, true), PhoneBoxClient.GetWidgetState(config));
        widget["landscapeHidden"] = true;
        Assert.Equal((false, false, (bool?)null, false, false), PhoneBoxClient.GetWidgetState(config));
        page["upright"] = true;
        widget["upright"] = new JsonObject { ["w"] = 3, ["h"] = 2 };
        Assert.Equal((true, true, (bool?)true, true, true), PhoneBoxClient.GetWidgetState(config));
    }

    [Fact]
    public void MigrationImportsOnlyLinkedWoWActions()
    {
        using var old = JsonDocument.Parse("""
            {"console":{"profiles":[{"apps":"other.exe, Wow.exe","label":"Rogue utility","keys":[
              {"label":"My Ambush","wowSpell":"ROGUE:Ambush"},{"keys":"ctrl+f1"},
              {"label":"Duplicate","wowSpell":"ROGUE:Ambush"}]},
              {"apps":"calculator","keys":[{"wowSpell":"ROGUE:Stealth"}]}]}}
            """);
        Assert.Equal(new Favorite("ROGUE:Ambush", "My Ambush", "Rogue utility"), Assert.Single(Preferences.ReadDeckFavorites(old.RootElement)));
    }

    [Fact]
    public void RecentExportsIncludeLevelAndProfessionActions()
    {
        var export = Export.Replace("\n0", "\nlevel\t27\n3\tprofession\tROGUE:Cooking\t133971\tCooking\t\t0\n0");
        var book = WowSpellbook.Parse(SavedVariables(export, 4), 101)!;
        Assert.Equal(27, book.Level);
        Assert.Equal("profession", Deck.Actions(book)[2].Category);
        Assert.Null(WowSpellbook.Parse(SavedVariables(Export), 101)!.Level);
    }

    [Fact]
    public void ArtworkUsesGameTextureIdsWithoutAssumingAnExternalIconSource()
    {
        var export = Export.Replace("\n0", "\n3\tmacro\tPARTY:MARK_SKULL\t0\tSkull Marker\t\t0\n0");
        var book = WowSpellbook.Parse(SavedVariables(export), 101)!;
        using var enabled = JsonDocument.Parse(Deck.Snapshot(book, null, true, false, new DeckOptions(UseGameIcons: true)));
        var data = enabled.RootElement;
        Assert.Equal("texture-132320", data.GetProperty("buttons")[0].GetProperty("icon").GetString());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("buttons")[2].GetProperty("icon").ValueKind);
        Assert.Equal("folder-journey", data.GetProperty("folderIcons").GetProperty("journey").GetString());
        Assert.Equal(3, data.GetProperty("buttons").GetArrayLength());
        using var disabled = JsonDocument.Parse(Deck.Snapshot(book, null, true, false, null));
        Assert.Equal(JsonValueKind.Null, disabled.RootElement.GetProperty("folderIcons").ValueKind);
        Assert.Equal(JsonValueKind.Null, disabled.RootElement.GetProperty("buttons")[2].GetProperty("icon").ValueKind);
    }

    [Fact]
    public void FormRestrictedActionsRequireTheConfirmedFormAndProwlNeedsCatAndStealth()
    {
        var action = Deck.Actions(WowSpellbook.Parse(SavedVariables(Export), 101)!).First(a => a.Id == "ROGUE:Ambush");
        Assert.True(Deck.IsReady(action, true, null));
        Assert.False(Deck.IsReady(action, false, 30));
        Assert.True(Deck.IsReady(action with { Forms = [17, 18] }, false, 18));
        Assert.False(Deck.IsReady(action with { Forms = [17, 18] }, false, 19));
        Assert.False(Deck.IsReady(action with { Forms = [17, 18] }, false, null));
        Assert.False(Deck.IsReady(action with { Forms = [1, 30] }, false, 1));
        Assert.False(Deck.IsReady(action with { Forms = [1, 30] }, true, 5));
        Assert.True(Deck.IsReady(action with { Forms = [1, 30] }, true, 1));
        var shield = new WowSpell("PRIEST:Shield", "Power Word: Shield", "ctrl+alt+f5", Forms: [28]);
        Assert.Equal("spell", shield.PickerCategory);
        Assert.False(shield.IsFormRestricted);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    [InlineData(false, 18)]
    [InlineData(false, 31)]
    public void VisibleStateMarkerDecodesTheFormAndStealth(bool stealth, int form)
    {
        static int Rgb(int r, int g, int b) => r << 16 | g << 8 | b;
        static int Channel(int digit) => 24 + digit * 48;
        int Pixel(int x, int y) => x >= 4 && y is >= 40 and <= 49 ? ((x - 4) / 8) switch
        {
            0 => Rgb(27, 93, 248), 1 => Rgb(199, 26, 227),
            2 => stealth ? Rgb(38, 240, 61) : Rgb(250, 115, 26),
            3 => Rgb(Channel(form % 5), Channel(form / 5 % 5), Channel(form / 25)),
            _ => 0,
        } : 0;
        Assert.Equal(new WowFormState(stealth, form), WowStealth.Decode(Pixel));
        Assert.Equal(new WowFormState(stealth, null), WowStealth.Decode((x, y) =>
            x is >= 4 and <= 11 && y is >= 40 and <= 49 ? Rgb(15, 209, 245) : Pixel(x, y)));
    }

    [Fact]
    public void DecodesTheMeasuredBoostedDisplayColorsWithoutAnotherInGameReload()
    {
        static int Rgb(int r, int g, int b) => r << 16 | g << 8 | b;
        int Pixel(int x, int y) => x >= 5 && y is >= 40 and <= 49 ? ((x - 5) / 10) switch
        {
            0 => Rgb(16, 131, 255), 1 => Rgb(255, 17, 255),
            2 => Rgb(34, 255, 76), 3 => Rgb(10, 94, 94), _ => 0,
        } : 0;
        Assert.Equal(new WowFormState(true, 30), WowStealth.Decode(Pixel));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(18)]
    [InlineData(31)]
    [InlineData(62)]
    [InlineData(63)]
    public void BinaryFormSwatchesStayReadableWhenBrightColorsClip(int form)
    {
        static int Rgb(int r, int g, int b) => r << 16 | g << 8 | b;
        static int Bits(int value) => Rgb((value & 1) * 246, (value >> 1 & 1) * 255, (value >> 2 & 1) * 255);
        int Pixel(int x, int y) => x >= 5 && y is >= 40 and <= 49 ? ((x - 5) / 10) switch
        {
            0 => Rgb(255, 255, 12), 1 => Rgb(255, 17, 255),
            2 => Rgb(255, 176, 20), 3 => Bits(form % 8), 4 => Bits(form / 8), _ => 0,
        } : 0;
        Assert.Equal(new WowFormState(false, form == 63 ? null : form), WowStealth.Decode(Pixel));
    }

    [Fact]
    public void BarSlotsUseExportedFallbackBindingsWithoutCollidingWithSpells()
    {
        var export = Export.Replace("\n0", "\nbars\t6\t1\nbarSlot\t50\t42\t1\tPotion\t3\n0");
        var book = Assert.IsType<WowSpellList>(WowSpellbook.Parse(SavedVariables(export, 7), 101));
        var bar = Assert.Single(Deck.Actions(book), button => button.BarPage == 5);
        Assert.Equal("ctrl+shift+f3", bar.Shortcut);
        Assert.Null(WowSpellbook.Parse(SavedVariables(export.Replace("Potion\t3", "Potion\t1"), 7), 101));
    }

    [Fact]
    public void DedicatedBarFallbacksDoNotConsumeSpellBindings()
    {
        var export = Export.Replace("\n0", "\n149\tspell\tROGUE:Sprint\t132307\tSprint\t\t0\nbars\t6\t1\nbarSlot\t64\t132320\t1\tStealth\t1\n0");
        var book = Assert.IsType<WowSpellList>(WowSpellbook.Parse(SavedVariables(export, 8), 101));
        var buttons = Deck.Actions(book);
        Assert.Equal("ctrl+a", Assert.Single(buttons, button => button.BarPage == 6).Shortcut);
        Assert.Equal("alt+a", Assert.Single(buttons, button => button.Name == "Sprint").Shortcut);
        Assert.Null(WowSpellbook.Parse(SavedVariables(export.Replace("Stealth\t1", "Stealth\t53"), 8), 101));
    }

    [Fact]
    public void PaddedLegacyBarRowsStillLoadTheSpellbook()
    {
        var export = Export.Replace("\n0", "\nbars\t6\t1\nbarSlot\t1\t132320\t1\tStealth\t0\nbarSlot\t2\t0\t1\tHealing Potion\t1\n0");
        var book = Assert.IsType<WowSpellList>(WowSpellbook.Parse(SavedVariables(export, 6), 101));
        Assert.Equal(2, book.Spells.Count);
        Assert.Equal("Stealth", book.BarSlots![1].Name);
        Assert.Equal("Healing Potion", book.BarSlots[2].Name);
        Assert.Null(WowSpellbook.Parse(SavedVariables(export.Replace("Stealth\t0", "Stealth\tunexpected"), 6), 101));
    }

    [Fact]
    public void BarPagesKeepDistinctSlotsAndLeaveUnboundKeysInactive()
    {
        var export = Export.Replace("\n0", "\nbars\t6\t2\nbarSlot\t1\t132320\t1\nbarSlot\t13\t132282\t1\nbarSlot\t14\t132282\t0\n0");
        var book = WowSpellbook.Parse(SavedVariables(export, 5), 101)!;
        Assert.Equal(2, book.ActiveBar);
        var bars = Deck.Actions(book).Where(a => a.BarPage > 0).ToArray();
        Assert.Equal(3, bars.Length);
        Assert.Equal("ctrl+shift+1", bars[0].Shortcut);
        Assert.Equal("ctrl+shift+alt+1", bars[1].Shortcut);
        Assert.NotEqual(bars[0].Tap, bars[1].Tap);
        Assert.Equal(0, bars[2].Tap);
        Assert.Equal(132282, bars[2].Icon);
        Assert.Null(WowSpellbook.Parse(SavedVariables(export.Replace("barSlot\t14", "barSlot\t13"), 5), 101));

        var namedExport = Export.Replace("\n0", "\nbars\t6\t2\nbarSlot\t1\t132320\t1\tStealth\nbarSlot\t16\t0\t1\tHealing Potion\n0");
        var namedBook = WowSpellbook.Parse(SavedVariables(namedExport, 6), 101)!;
        var named = Deck.Actions(namedBook).Where(a => a.BarPage > 0).ToArray();
        Assert.Equal(["Stealth", "Healing Potion"], named.Select(a => a.Name));
        Assert.Equal("BAR:2:4", named[1].Id);
        Assert.Equal("ctrl+shift+alt+4", named[1].Shortcut);
        Assert.NotEqual(0, named[1].Tap);
    }

    [Fact]
    public void MenuChangesAreScopedAndDeletingAParentRemovesItsSubtree()
    {
        var book = WowSpellbook.Parse(SavedVariables(Export), 101)!;
        DeckOptions options = new();
        byte[] Name(string text) => Encoding.UTF8.GetBytes(text);
        void Edit(byte op, int page, params byte[] data) =>
            options = MenuEditor.Apply(options, [(byte)(4 + data.Length), op, (byte)(page >> 8), (byte)page, .. data], book);
        Edit(1, MenuEditor.Pages["journey"], Name("Crafting"));
        var id = Assert.Single(options.Menus!).Id;
        Edit(1, id, Name("Cooking"));
        var child = options.Menus![1].Id;
        Edit(2, id, Name("Camp café"));
        Assert.Equal("Camp café", options.Menus![0].Name);
        var token = Deck.Actions(book)[0].FavoriteTap;
        var action = new[] { (byte)(token >> 32), (byte)(token >> 24), (byte)(token >> 16), (byte)(token >> 8), (byte)token, (byte)1 };
        Edit(4, child, action);
        Assert.Equal(new MenuPlacement(child, "ROGUE:Stealth", true), Assert.Single(options.Placements!));
        action[^1] = 0;
        Edit(4, MenuEditor.Pages["spell"], action);
        Edit(3, id);
        Assert.Empty(options.Menus!);
        Assert.Equal(new MenuPlacement(MenuEditor.Pages["spell"], "ROGUE:Stealth", false), Assert.Single(options.Placements!));
        Edit(1, MenuEditor.Pages["journey"], Name("Replacement"));
        Assert.True(Assert.Single(options.Menus!).Id > child);
    }
}
