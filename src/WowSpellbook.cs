using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace PhoneBox.Wow;

internal sealed record WowSpell(string Id, string Name, string Shortcut, string Kind = "spell", int Icon = 0,
    int[]? Forms = null, int OpensForm = 0, int Slot = 0)
{
    internal bool IsFormExit => Id.StartsWith("EXIT:", StringComparison.Ordinal);
    internal bool IsSelectable => !IsFormExit && !Id.StartsWith("ADVENTURE:", StringComparison.Ordinal);
    // The form table also lists ordinary spells permitted in a form (for example
    // Power Word: Shield in Shadowform). Keep those spells in their regular category.
    internal bool IsFormRestricted => IsFormExit || Forms is { Length: > 0 } forms &&
        forms.All(form => form is 1 or 5 or 17 or 18 or 19 or 22 or 24 or 30);
    internal string PickerCategory => IsFormRestricted ? "form" : Id switch
    {
        "ITEM:279978" or "ITEM:279981" or "ITEM:211527" => "camping",
        _ when Id.StartsWith("PARTY:", StringComparison.Ordinal) || Id.StartsWith("ADDON:", StringComparison.Ordinal) => "addon",
        _ when Id.StartsWith("TRINKET:", StringComparison.Ordinal) => "trinket",
        _ => Kind,
    };
}

internal sealed record WowBarSlot(int Slot, int Icon, bool Bound, string Name = "", int FallbackBinding = 0, bool DedicatedFallback = false);

internal sealed record WowSpellList(string Character, string ClassName, string ClassId, List<WowSpell> Spells, int Unavailable, int ProcessId,
    Dictionary<string, int> BarIcons, Dictionary<int, string> Forms, long StartTime = 0, int? Level = null,
    int BarCount = 0, int ActiveBar = 0, Dictionary<int, WowBarSlot>? BarSlots = null);

internal static partial class WowSpellbook
{
    private static readonly string[] Modifiers = ["ctrl+shift+", "ctrl+shift+alt+", "ctrl+alt+", "alt+shift+"];
    private static readonly string[] ChordKeys = ["f1", "f2", "f3", "f5", "f6", "f7", "f8", "f9", "f10", "f11", "f12",
        .. Enumerable.Range('a', 26).Select(code => ((char)code).ToString())];
    internal static readonly string[] BarKeys = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "="];

    internal static string BarShortcut(int slot)
    {
        if (slot == 52) return "ctrl+/";
        var page = (slot - 1) / 12;
        var position = (slot - 1) % 12;
        return page < Modifiers.Length ? Modifiers[page] + BarKeys[position] :
            (page == 4 ? "ctrl+f" : "shift+f") + (position + 1);
    }

    internal static string? BarFallbackShortcut(int slot) => slot switch
    {
        >= 1 and <= 26 => "ctrl+" + (char)('a' + slot - 1),
        >= 27 and <= 52 => "shift+" + (char)('a' + slot - 27),
        _ => null,
    };

    internal static (WowSpellList? Book, string? Error) Read()
    {
        const string sync = "Waiting for in-game data. Log into a WoW Forever character. If it doesn’t sync, run /reload outside combat.";
        if (!OperatingSystem.IsWindows()) return (null, sync);
        var games = Process.GetProcessesByName("Wow");
        try
        {
            if (games.Length != 1) return (null, sync);
            var game = games[0];
            var root = Path.GetDirectoryName(game.MainModule?.FileName);
            if (root is null || !Path.GetFileName(root).Equals("_forever_", StringComparison.OrdinalIgnoreCase))
                return (null, sync);
            var accounts = Path.Combine(root, "WTF", "Account");
            if (!Directory.Exists(accounts)) return (null, sync);
            var files = Directory.EnumerateDirectories(accounts)
                .Select(path => Path.Combine(path, "SavedVariables", "PhoneBoxSpellbook.lua"))
                .Where(File.Exists).ToArray();
            if (files.Length > 1) return (null, "PhoneBox detected spellbooks from multiple WoW accounts. Spell buttons are unavailable.");
            if (files.Length != 1 || File.GetLastWriteTimeUtc(files[0]) < game.StartTime.ToUniversalTime()
                || new FileInfo(files[0]).Length > 128_000) return (null, sync);
            var book = Parse(File.ReadAllText(files[0]), game.Id);
            return book is null ? (null, "WoW saved an export that SpellBox could not read. Check that the in-game add-on is up to date and run /reload outside combat.")
                : (book with { StartTime = game.StartTime.ToUniversalTime().Ticks }, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return (null, sync);
        }
        finally
        {
            foreach (var game in games) game.Dispose();
        }
    }

    internal static WowSpellList? Parse(string text, int processId)
    {
        // SavedVariables is Lua source. Only extract and decode our own bounded string. Never evaluate the file.
        var match = Export().Match(text);
        if (!match.Success || match.Groups[2].Length % 2 != 0) return null;
        var version = match.Groups[1].Value[0] - '0';
        var legacy = version == 2;
        var lines = Encoding.UTF8.GetString(Convert.FromHexString(match.Groups[2].Value)).Split('\n');
        if (lines.Length < 4 || !ClassId().IsMatch(lines[0]) || lines[1].Length is < 1 or > 64
            || lines[2].Length is < 1 or > 64 || !int.TryParse(lines[^1], out var unavailable) || unavailable < 0)
            return null;
        var spells = new List<WowSpell>();
        var slots = new HashSet<int>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var bar = new Dictionary<string, int>();
        var forms = new Dictionary<int, string>();
        var barSlots = new Dictionary<int, WowBarSlot>();
        var fallbackBindings = new HashSet<int>();
        var barCount = 0;
        var activeBar = 0;
        int? level = null;
        foreach (var line in lines.Skip(3).SkipLast(1))
        {
            var fields = line.Split('\t');
            if (version >= 5 && fields is ["bars", var count, var active])
            {
                if (barCount != 0 || !int.TryParse(count, out barCount) || barCount is < 1 or > 6 ||
                    !int.TryParse(active, out activeBar) || activeBar < 1 || activeBar > barCount) return null;
                continue;
            }
            if (version >= 5 && fields[0] == "barSlot")
            {
                // Some PB6 exporters appended Lua gsub's replacement count after the action name.
                if (version == 6 && fields.Length == 6 && int.TryParse(fields[5], out var replacements) && replacements >= 0)
                    fields = fields[..5];
                if (fields.Length != (version >= 7 ? 6 : version == 6 ? 5 : 4)) return null;
                var slotName = version >= 6 ? fields[4] : "";
                var fallback = 0;
                if (version >= 7 && (!int.TryParse(fields[5], out fallback) || fallback < 0 ||
                    (fallback > 0 && (fields[3] != "1" ||
                        (version >= 8 ? BarFallbackShortcut(fallback) : Shortcut(fallback)) is null ||
                        !fallbackBindings.Add(fallback))))) return null;
                if (!int.TryParse(fields[1], out var barSlot) || barSlot < 1 || barSlot > barCount * 12 ||
                    !int.TryParse(fields[2], out var slotIcon) || slotIcon < (version >= 6 ? 0 : 1) ||
                    fields[3] is not ("0" or "1") || slotName.Length > 120 || slotName.Any(char.IsControl) ||
                    !barSlots.TryAdd(barSlot, new WowBarSlot(barSlot, slotIcon, fields[3] == "1", slotName, fallback,
                        version >= 8 && fallback > 0))) return null;
                continue;
            }
            if (!legacy && fields is ["level", var levelText])
            {
                if (level is not null || !int.TryParse(levelText, out var parsedLevel) || parsedLevel is < 1 or > 255) return null;
                level = parsedLevel;
                continue;
            }
            if (!legacy && fields is ["bar", var key, var texture])
            {
                if (key.Length != 1 || !"1234567890-=".Contains(key[0]) || !int.TryParse(texture, out var barIcon)
                    || barIcon <= 0 || !bar.TryAdd(key switch { "-" => "minus", "=" => "equals", _ => key }, barIcon)) return null;
                continue;
            }
            if (!legacy && fields is ["form", var formKey, var title])
            {
                if (!TryForm(formKey, out var formId) || title.Length is < 1 or > 40 || title.Any(char.IsControl)
                    || !forms.TryAdd(formId, title)) return null;
                continue;
            }
            if ((legacy ? fields.Length != 2 : fields.Length != 7) || !int.TryParse(fields[0], out var slot)
                || !slots.Add(slot) || Shortcut(slot) is not { } shortcut) return null;
            var name = legacy ? fields[1] : fields[4];
            var id = legacy ? lines[0] + ":" + name : fields[2];
            var kind = legacy ? "spell" : fields[1];
            var icon = 0;
            if (name.Length is < 1 or > 120 || name.Any(char.IsControl) || id.Length is < 3 or > 150
                || id.Any(char.IsControl) || id.StartsWith("BAR:", StringComparison.Ordinal) || !ids.Add(id)
                || kind is not ("spell" or "item" or "poison" or "pet" or "macro" or "food" or "potion" or "profession")
                || (!legacy && (!int.TryParse(fields[3], out icon) || icon < 0))) return null;
            var required = new List<int>();
            var opens = 0;
            if (!legacy)
            {
                foreach (var value in fields[5].Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!TryForm(value, out var number) || required.Contains(number)) return null;
                    required.Add(number);
                }
                if (fields[6] != "0" && !TryForm(fields[6], out opens)) return null;
            }
            spells.Add(new WowSpell(id, name, shortcut, kind, icon, required.Count == 0 ? null : required.ToArray(), opens, slot));
        }
        if ((version == 7 && slots.Overlaps(fallbackBindings)) || spells.Any(spell => (spell.OpensForm != 0 && !forms.ContainsKey(spell.OpensForm))
            || spell.Forms?.Any(id => !forms.ContainsKey(id)) == true)) return null;
        return new WowSpellList(lines[2], lines[1], lines[0], spells, unavailable, processId, bar, forms,
            Level: level, BarCount: barCount, ActiveBar: activeBar, BarSlots: barSlots);
    }

    private static bool TryForm(string text, out int id) => int.TryParse(text, out id) && id is >= 1 and <= 64;
    internal static string? Shortcut(int slot)
    {
        var index = slot - 1;
        var extra = index - Modifiers.Length * ChordKeys.Length;
        if (extra is >= 0 and < 26) return "alt+" + (char)('a' + extra);
        if (index < 0 || index >= Modifiers.Length * ChordKeys.Length) return null;
        return Modifiers[index / ChordKeys.Length] + ChordKeys[index % ChordKeys.Length];
    }

    [GeneratedRegex("""(?m)^PhoneBoxSpellbookExport\s*=\s*"PB([2345678]):([0-9A-F]{8,80000})"\s*$""")]
    private static partial Regex Export();

    [GeneratedRegex("^[A-Z]{2,20}$")]
    private static partial Regex ClassId();

}
