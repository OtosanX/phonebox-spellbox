using System.Buffers.Binary;
using System.Text;

namespace PhoneBox.Wow;

internal sealed record DeckMenu(int Id, int Parent, string Name);
internal sealed record MenuPlacement(int Page, string Action, bool Visible);

internal static class MenuEditor
{
    internal const int FirstMenu = 100;
    internal const int FormOffset = 32;
    internal static readonly IReadOnlyDictionary<string, int> Pages = new Dictionary<string, int>
    {
        ["journey"] = 1, ["spell"] = 2, ["bar"] = 3, ["macro"] = 4, ["addon"] = 5, ["camping"] = 6,
        ["item"] = 7, ["trinket"] = 8, ["food"] = 9, ["potion"] = 10, ["poison"] = 11, ["pet"] = 12,
        ["hunter-pet"] = 13, ["profession"] = 14, ["form"] = 15,
    };
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

    internal static int[][] VisiblePlacements(DeckOptions? options, DeckButton[] actions)
    {
        var slots = actions.Where(action => action.FavoriteTap > 0)
            .ToDictionary(action => action.Id, action => (int)(action.FavoriteTap % 1000), StringComparer.Ordinal);
        return (options?.Placements ?? []).Where(p => slots.ContainsKey(p.Action)).Take(160)
            .Select(p => new[] { p.Page, slots[p.Action], p.Visible ? 1 : 0 }).ToArray();
    }

    internal static DeckOptions Apply(DeckOptions options, byte[] request, WowSpellList? book)
    {
        if (request.Length < 4 || request[0] != request.Length) throw new ArgumentException("Invalid page edit.");
        var op = request[1];
        var target = BinaryPrimitives.ReadUInt16BigEndian(request.AsSpan(2));
        var menus = options.Menus ?? [];
        var placements = options.Placements ?? [];
        var existing = menus.FirstOrDefault(m => m.Id == target);
        var validPage = existing is not null || Pages.Values.Contains(target) ||
            (target > FormOffset && book?.Forms.ContainsKey(target - FormOffset) == true);
        if (!validPage) throw new ArgumentException("This page is no longer available.");

        switch (op)
        {
            case 1:
                if (menus.Length >= 24) throw new InvalidOperationException("SpellBox supports up to 24 custom menus.");
                var next = Math.Max(FirstMenu, Math.Max(options.NextMenuId, menus.Select(m => m.Id + 1).DefaultIfEmpty(FirstMenu).Max()));
                if (next >= ushort.MaxValue) throw new InvalidOperationException("No more menu IDs are available.");
                return options with { Menus = [.. menus, new DeckMenu(next, target, ReadName(request))], NextMenuId = next + 1 };
            case 2 when existing is not null:
                var name = ReadName(request);
                return options with { Menus = menus.Select(m => m.Id == target ? m with { Name = name } : m).ToArray() };
            case 3 when existing is not null && request.Length == 4:
                var removed = new HashSet<int> { target };
                while (menus.Any(m => removed.Contains(m.Parent) && removed.Add(m.Id))) { }
                return options with
                {
                    Menus = menus.Where(m => !removed.Contains(m.Id)).ToArray(),
                    Placements = placements.Where(p => !removed.Contains(p.Page)).ToArray(),
                };
            case 4 when book is not null && request.Length == 10 && request[9] <= 1:
                var token = MenuPackets.ReadToken(request);
                var action = Deck.Actions(book).FirstOrDefault(a => a.FavoriteTap != 0 && a.FavoriteTap == token);
                if (action is null) throw new ArgumentException("The spellbook changed. Choose the action again.");
                var entries = placements.Where(p => p.Page != target || p.Action != action.Id).ToList();
                var visible = request[9] == 1;
                if (visible != IsDefault(target, action))
                {
                    if (entries.Count >= 160) throw new InvalidOperationException("SpellBox supports up to 160 page customizations.");
                    entries.Add(new MenuPlacement(target, action.Id, visible));
                }
                return options with { Placements = entries.ToArray() };
            default:
                throw new ArgumentException("Invalid page edit.");
        }
    }

    private static string ReadName(byte[] request)
    {
        var name = Utf8.GetString(request, 4, request.Length - 4).Trim();
        if (name.Length is < 1 or > 40 || name.Any(char.IsControl)) throw new ArgumentException("Enter a menu name up to 40 characters.");
        return name;
    }

    private static bool IsDefault(int page, DeckButton action)
    {
        if (page == Pages["journey"]) return action.Category == "adventure";
        if (page is > FormOffset and < FirstMenu)
        {
            var form = page - FormOffset;
            return action.Forms?.Contains(form) == true || (form != 30 && action.OpensForm == form && !action.FormExit);
        }
        return action.Category != "form" && Pages.TryGetValue(action.Category, out var category) && page == category;
    }
}
