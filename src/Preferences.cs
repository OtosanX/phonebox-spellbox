using System.Text.Json;

namespace PhoneBox.Wow;

internal static class Preferences
{
    internal static string FilePath => Path.Combine(LocalFiles.Directory, "deck.local.json");

    internal static void SetGameIcons(bool enabled) => Update(options => options with { UseGameIcons = enabled });

    internal static void Toggle(string id) => Update(options =>
    {
        var favorites = (options.Favorites ?? []).Where(f => f is not null).ToList();
        if (favorites.RemoveAll(f => f.Id == id) == 0)
        {
            if (favorites.Count >= 48) throw new InvalidOperationException("SpellBox supports 48 favorite actions.");
            favorites.Add(new Favorite(id));
        }
        return options with { Favorites = favorites.ToArray() };
    });

    internal static void ImportDeck(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 8_000_000) throw new InvalidOperationException("The PhoneBox Deck backup is too large.");
        using var doc = JsonDocument.Parse(file, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        });
        var imported = ReadDeckFavorites(doc.RootElement);
        if (imported.Length == 0) throw new InvalidOperationException("No linked WoW actions were found in this PhoneBox Deck backup.");
        Update(options => options with { Favorites = (options.Favorites ?? []).Where(f => f is not null)
            .Concat(imported).DistinctBy(f => f.Id).Take(48).ToArray() });
    }

    internal static Favorite[] ReadDeckFavorites(JsonElement config)
    {
        var profiles = Array(Property(config, "console"), "profiles");
        return profiles.Where(profile => (Text(profile, "apps") ?? "").Split(',', StringSplitOptions.TrimEntries)
                .Any(app => app.Equals("wow", StringComparison.OrdinalIgnoreCase) || app.Equals("wow.exe", StringComparison.OrdinalIgnoreCase)))
            .SelectMany(profile => Array(profile, "keys").Select(key => (Profile: profile, Key: key, Id: Text(key, "wowSpell"))))
            .Where(entry => entry.Id is { Length: >= 3 and <= 150 } && !entry.Id.Any(char.IsControl))
            .Select(entry => new Favorite(entry.Id!, Label(Text(entry.Key, "label")), Label(Text(entry.Profile, "label"))))
            .DistinctBy(f => f.Id).Take(48).ToArray();
    }

    private static JsonElement Property(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) ? value : default;
    private static IEnumerable<JsonElement> Array(JsonElement item, string name) =>
        Property(item, name) is { ValueKind: JsonValueKind.Array } value ? value.EnumerateArray() : [];
    private static string? Text(JsonElement item, string name) =>
        Property(item, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
    private static string? Label(string? label) => label is { Length: > 0 and <= 48 } && !label.Any(char.IsControl) ? label : null;

    internal static void Update(Func<DeckOptions, DeckOptions> change)
    {
        using var gate = new Mutex(false, @"Local\SpellBoxPreferences");
        try
        {
            if (!gate.WaitOne(TimeSpan.FromSeconds(2))) throw new IOException("SpellBox preferences are busy.");
        }
        catch (AbandonedMutexException) { }
        try
        {
            var options = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<DeckOptions>(File.ReadAllText(FilePath), Deck.Json) ?? new DeckOptions() : new DeckOptions();
            var temporary = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(change(options),
                    new JsonSerializerOptions(Deck.Json) { WriteIndented = true }));
                File.Move(temporary, FilePath, overwrite: true);
            }
            finally { File.Delete(temporary); }
        }
        finally { gate.ReleaseMutex(); }
    }
}
