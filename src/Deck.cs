using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;

namespace PhoneBox.Wow;

internal sealed record DeckButton(string Id, string Name, string Category, int Icon, int[]? Forms, int OpensForm, bool FormExit,
    long Tap, long FavoriteTap, string Shortcut, int BarPage = 0, bool RequiresForm = false);
internal sealed record Favorite(string Id, string? Label = null, string? Folder = null);
internal sealed record DeckOptions(Favorite[]? Favorites = null, bool UseGameIcons = false, string? RailSide = null,
    DeckMenu[]? Menus = null, MenuPlacement[]? Placements = null, int NextMenuId = MenuEditor.FirstMenu, int TextScale = 100,
    bool ShowLaunchers = true, int IconScale = 100, bool CheckForUpdates = false);

internal static class Deck
{
    internal const byte SaveWidgetSettings = 6;
    internal const string ShortcutId = "phonebox-wow-action";
    internal const string PushKey = "phonebox-wow";
    internal const long MaxTap = 999_999_999_999L;
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static DeckButton[] Actions(WowSpellList book)
    {
        // A button shown for an older sync or another game process cannot address a reused slot.
        var revision = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(book, Json));
        var session = (BinaryPrimitives.ReadUInt64LittleEndian(revision) % 999_999_999UL) + 1;
        var actions = book.Spells.Select(spell => new DeckButton(spell.Id, spell.Name, Category(spell), spell.Icon,
            spell.Forms, spell.OpensForm, spell.IsFormExit, (long)session * 1000 + spell.Slot,
            spell.IsFormExit ? 0 : (long)session * 1000 + spell.Slot + 300, spell.Shortcut, RequiresForm: spell.IsFormRestricted));
        if (book.BarCount > 0)
        {
            var bar = (book.BarSlots?.Values.AsEnumerable() ?? []).OrderBy(saved => saved.Slot).Select(saved =>
            {
                var slot = saved.Slot;
                var page = 1 + (slot - 1) / 12;
                var position = (slot - 1) % 12;
                var key = WowSpellbook.BarKeys[position];
                var bound = saved.Bound;
                var name = string.IsNullOrWhiteSpace(saved.Name) ? $"Action {position + 1}" : saved.Name;
                var fallback = saved.DedicatedFallback ? WowSpellbook.BarFallbackShortcut(saved.FallbackBinding) :
                    WowSpellbook.Shortcut(saved.FallbackBinding);
                var shortcut = fallback ?? WowSpellbook.BarShortcut(slot);
                return new DeckButton($"BAR:{page}:{key}", name, "bar", saved.Icon, null, 0, false,
                    bound ? (long)session * 1000 + 600 + slot : 0, bound ? (long)session * 1000 + 700 + slot : 0,
                    bound ? shortcut : "", page);
            });
            return [.. actions, .. bar];
        }
        var legacyBar = WowSpellbook.BarKeys.Select((button, index) => new DeckButton($"BAR:{button}", $"Action {index + 1}", "bar",
            book.BarIcons.GetValueOrDefault(button switch { "-" => "minus", "=" => "equals", _ => button }), null, 0, false,
            (long)session * 1000 + 201 + index, (long)session * 1000 + 501 + index, button)).Where(a => a.Icon > 0);
        return [.. actions, .. legacyBar];
    }

    private static string Category(WowSpell spell) => spell.Id switch
    {
        _ when spell.Id.StartsWith("PET:", StringComparison.Ordinal) => "hunter-pet",
        _ when spell.Id.StartsWith("ADVENTURE:", StringComparison.Ordinal) => "adventure",
        _ when spell.IsFormExit => "form",
        _ => spell.PickerCategory,
    };

    internal static bool IsReady(DeckButton action, bool? stealth, int? activeForm)
    {
        if (!action.RequiresForm || action.Forms is not { Length: > 0 } forms) return true;
        var hasStealth = forms.Contains(30);
        if (hasStealth && forms.Length == 2 && forms.Contains(1)) return stealth == true && activeForm == 1;
        return hasStealth && stealth == true || activeForm is int form && form != 30 && forms.Contains(form);
    }

    internal static bool TryRun(WowSpellList? book, long tap)
    {
        if (book is null || tap <= 0) return false;
        var window = GameInput.FocusedWindow(book.ProcessId);
        if (window == 0) return false;
        var action = Actions(book).FirstOrDefault(a => a.Tap == tap);
        var state = WowStealth.Read(window);
        return action is not null && IsReady(action, state.Stealth, ActiveForm(book, state)) &&
            GameInput.Press(window, book.ProcessId, action.Shortcut);
    }

    internal static int? ActiveForm(WowSpellList book, WowFormState state) =>
        book.ClassId == "DRUID" && state.Stealth == true && state.Form is null or 30 ? 1 : state.Form;

    internal static DeckOptions ApplyWidgetSettings(DeckOptions options, byte[] request)
    {
        var validDisplay = request is [7, SaveWidgetSettings, 0, 0, >= 80 and <= 150, <= 1, <= 3] or
            [8, SaveWidgetSettings, 0, 0, >= 80 and <= 150, <= 1, <= 3, >= 50 and <= 150];
        if (!validDisplay) throw new ArgumentException("Invalid widget settings.");
        return options with
        {
            TextScale = request[4],
            IconScale = request.Length == 8 ? request[7] : options.IconScale,
            RailSide = request[5] == 1 ? "left" : "right",
            // Older widgets sent an artwork flag here. Only Windows settings own that preference now.
            ShowLaunchers = (request[6] & 2) != 0,
        };
    }

    internal static string Snapshot(WowSpellList? book, string? status, bool focused, bool? stealth, DeckOptions? options,
        bool inputEnabled = true, LaunchTile[]? launchers = null, long launchCooldownUntil = 0, int? activeForm = null,
        bool gameRunning = false, bool hasLaunchers = false, string? availableUpdate = null)
    {
        var textScale = Math.Clamp(options?.TextScale ?? 100, 80, 150);
        var iconScale = Math.Clamp(options?.IconScale ?? 100, 50, 150);
        var gameIcons = options?.UseGameIcons == true;
        var railSide = options?.RailSide == "left" ? "left" : "right";
        var showLaunchers = options?.ShowLaunchers != false;
        if (launchers is { Length: > 0 } || book is null)
            return JsonSerializer.Serialize(new { status, launchers, launchCooldownUntil, textScale, iconScale, gameIcons,
                railSide, showLaunchers, inputEnabled, gameRunning, hasLaunchers, availableUpdate }, Json);
        var actions = Actions(book);
        var entries = actions.Select(a => new
        {
            a.Id, a.Name, a.Category, a.Forms, a.RequiresForm, a.OpensForm, a.FormExit, a.FavoriteTap, a.BarPage, canQueue = a.Tap > 0,
            icon = gameIcons && a.Icon > 0 ? $"texture-{a.Icon}" : null,
            tap = inputEnabled && focused && IsReady(a, stealth, activeForm) ? a.Tap : 0,
        }).ToArray();
        var lookup = entries.Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
        var favorites = (options?.Favorites ?? []).Where(f => f is not null && lookup.Contains(f.Id))
            .DistinctBy(f => f.Id).Take(48).Select(f => new { f.Id, label = Clean(f.Label), folder = Clean(f.Folder) }).ToArray();

        string Serialize(int take) => JsonSerializer.Serialize(new
        {
            status = !inputEnabled ? "Enable game input in SpellBox for Windows." :
                focused ? null : "Bring WoW Forever to the front to send game keys.",
            book.Character, book.ClassName, book.ClassId, book.Level, book.Forms, stealth, activeForm, book.BarCount, book.ActiveBar,
            gameIcons,
            textScale, iconScale,
            inputEnabled,
            folderIcons = gameIcons ? Artwork.Folders : null,
            genericFolderIcon = gameIcons ? Artwork.Folder : null,
            unknownIcon = gameIcons ? Artwork.Unknown : null,
            railSide, showLaunchers, hasLaunchers, gameRunning = true, availableUpdate,
            pages = MenuEditor.Pages,
            menus = options?.Menus ?? [],
            placements = MenuEditor.VisiblePlacements(options, actions),
            unavailable = book.Unavailable + entries.Length - take, favorites,
            buttons = take == entries.Length ? entries : entries.OrderByDescending(a => a.BarPage > 0).Take(take),
        }, Json);
        // Stay below PhoneBox's 64 KiB per-value limit even for long or heavily escaped names.
        var count = entries.Length;
        var snapshot = Serialize(count);
        while (count > 0 && Encoding.UTF8.GetByteCount(snapshot) > 60_000)
            snapshot = Serialize(count -= Math.Min(count, 8));
        return snapshot;
    }

    private static string? Clean(string? text) => text is { Length: > 0 and <= 48 } && !text.Any(char.IsControl) ? text : null;

}
