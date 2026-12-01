using System.Net.Http;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace PhoneBox.Wow;

internal sealed class GameIcons(PhoneBoxClient client)
{
    private static readonly JsonSerializerOptions IconJson = new(Deck.Json) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly Dictionary<string, string> cached = new(StringComparer.Ordinal);
    private Task publishing = Task.CompletedTask;
    private string? lastRequested;
    private DateTimeOffset retryAt;

    internal void Refresh(string snapshot, CancellationToken ct)
    {
        if (!publishing.IsCompleted) return;
        using var json = JsonDocument.Parse(snapshot);
        if (!json.RootElement.TryGetProperty("gameIcons", out var enabled) || !enabled.GetBoolean())
        {
            lastRequested = null;
            return;
        }
        var data = json.RootElement;
        if (!data.TryGetProperty("buttons", out var buttons) || !data.TryGetProperty("folderIcons", out var folders))
        {
            lastRequested = null;
            return;
        }
        var names = buttons.EnumerateArray()
            .Select(button => button.GetProperty("icon").GetString()).OfType<string>()
            .Concat(folders.EnumerateObject().Select(folder => folder.Value.GetString()).OfType<string>())
            .Concat([Artwork.Folder, Artwork.Unknown])
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var requested = string.Join(',', names);
        if (requested == lastRequested && DateTimeOffset.UtcNow < retryAt) return;
        lastRequested = requested;
        publishing = Publish(names, ct);
    }

    private async Task Publish(string[] names, CancellationToken ct)
    {
        retryAt = DateTimeOffset.UtcNow.AddMinutes(1);
        try
        {
            cached.Clear();
            foreach (var batch in names.Chunk(6))
            {
                foreach (var (name, encoded) in await Task.WhenAll(batch.Select(name => Fetch(name, ct))))
                    if (encoded is not null) cached[name] = encoded;
            }
            var group = new Dictionary<string, string>(StringComparer.Ordinal);
            var length = 2;
            var index = 0;
            foreach (var name in names)
            {
                if (!cached.TryGetValue(name, out var encoded)) continue;
                var entryLength = name.Length + encoded.Length + 6;
                if (length + entryLength >= 48_000)
                {
                    await SendGroup(group, index++, ct);
                    group.Clear();
                    length = 2;
                }
                group.Add(name, encoded);
                length += entryLength;
            }
            if (group.Count > 0) await SendGroup(group, index, ct);
            if (names.All(cached.ContainsKey)) retryAt = DateTimeOffset.UtcNow.AddMinutes(5);
        }
        catch (HttpRequestException) { }
        catch (OperationCanceledException) { }
    }

    private Task SendGroup(Dictionary<string, string> group, int index, CancellationToken ct) =>
        client.Publish(JsonSerializer.Serialize(group, IconJson), ct, $"phonebox-wow-icons-{index}", 600);

    private async Task<(string Name, string? Encoded)> Fetch(string name, CancellationToken ct)
    {
        try
        {
            if (name.Length > 50 || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-')) return (name, null);
            foreach (var extension in new[] { ".png", ".jpg" })
            {
                var path = Path.Combine(LocalFiles.Directory, "icons", name + extension);
                if (!File.Exists(path)) continue;
                using var image = File.OpenRead(path);
                var buffer = new byte[12_289];
                var count = await image.ReadAtLeastAsync(buffer, buffer.Length, false, ct);
                if (count is < 8 or >= 12_289) continue;
                var matches = extension == ".jpg" ? buffer[0] == 0xff && buffer[1] == 0xd8
                    : buffer.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a });
                if (matches) return (name, Convert.ToBase64String(buffer, 0, count));
            }
            return (name, null);
        }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException or OperationCanceledException)
        {
            return (name, null);
        }
    }

}
