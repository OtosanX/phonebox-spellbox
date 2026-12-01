namespace PhoneBox.Wow;

internal static class Artwork
{
    internal const string Folder = "folder";
    internal const string Unknown = "unknown";
    internal static readonly IReadOnlyDictionary<string, string> Folders = new[]
    {
        "spell", "bar", "macro", "addon", "journey", "camping", "item", "trinket", "food", "potion",
        "poison", "pet", "hunter-pet", "profession", "form",
    }.ToDictionary(category => category, category => "folder-" + category);
}
