using System.Text.Json;

namespace PhoneBox.Wow;

// Stock Custom HTML accepts only a number in a shortcut call. Negative values carry three
// bytes of a bounded page edit, never a keypress. One acknowledgment allows the next packet.
internal static class MenuPackets
{
    private const int Sequences = 28;
    private const int Transactions = 2048;
    private const long ChunkSize = 1L << 24;
    internal const long Max = Sequences * Transactions * ChunkSize;

    private sealed record Pending(byte[] Bytes, int Next, long Packet, bool Done, string? Error, DateTimeOffset At);

    internal static async Task<bool> Receive(long packet, PhoneBoxClient client, bool gameInput)
    {
        var encoded = -packet - 1;
        var header = (int)(encoded / ChunkSize);
        var transaction = header / Sequences;
        var index = header % Sequences;
        var chunk = (int)(encoded % ChunkSize);
        var result = Accept(transaction, index, packet, [(byte)(chunk >> 16), (byte)(chunk >> 8), (byte)chunk], gameInput);
        await client.Publish(JsonSerializer.Serialize(new { packet, result.Done, result.Error }, Deck.Json),
            CancellationToken.None, $"phonebox-wow-edit-{transaction}", 15);
        return result.Error is null;
    }

    private static Pending Accept(int transaction, int index, long packet, byte[] chunk, bool gameInput)
    {
        var now = DateTimeOffset.UtcNow;
        using var gate = new Mutex(false, @"Local\SpellBoxMenuPackets");
        try
        {
            if (!gate.WaitOne(TimeSpan.FromSeconds(2))) throw new IOException("SpellBox is busy.");
        }
        catch (AbandonedMutexException) { }
        try
        {
            var path = Path.Combine(LocalFiles.Directory, $".spellbox-edit-{transaction}.json");
            var prior = File.Exists(path) ? JsonSerializer.Deserialize<Pending>(File.ReadAllText(path), Deck.Json) : null;
            if (prior is not null && now - prior.At > TimeSpan.FromSeconds(30)) prior = null;
            if (prior?.Packet == packet) return prior;
            if (index == 0)
            {
                if (prior is { Done: false }) return Failed("Another panel is editing. Try again.");
                foreach (var expired in Directory.EnumerateFiles(LocalFiles.Directory, ".spellbox-edit-*.json"))
                    if (File.GetLastWriteTimeUtc(expired) < now.UtcDateTime.AddSeconds(-30)) File.Delete(expired);
                prior = new Pending([], 0, 0, false, null, now);
            }
            if (prior is null || prior.Done || prior.Next != index) return Failed("The page edit expired. Try again.");
            var bytes = prior.Bytes.Concat(chunk).ToArray();
            if (bytes[0] is < 4 or > Sequences * 3) return Failed("Invalid page edit.");
            var result = new Pending(bytes, index + 1, packet, bytes.Length >= bytes[0], null, now);
            if (bytes[1] != Deck.SaveWidgetSettings && !gameInput)
                result = Failed("Enable game input in SpellBox for Windows.");
            else if (result.Done)
            {
                try
                {
                    var request = bytes[..bytes[0]];
                    if (request[1] == Deck.SaveWidgetSettings)
                        Preferences.Update(options => Deck.ApplyWidgetSettings(options, request));
                    else
                    {
                        var (book, _) = WowSpellbook.Read();
                        if (request[1] == 5 && request.Length == 9 && request[2] == 0 && request[3] == 0)
                        {
                            if (!Deck.TryRun(book, ReadToken(request)))
                                result = Failed("WoW did not receive the key. Check focus and action availability.");
                        }
                        else Preferences.Update(options => MenuEditor.Apply(options, request, book));
                    }
                }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
                {
                    result = Failed(error is IOException or UnauthorizedAccessException ? "Could not save local SpellBox settings." :
                        error is System.Text.DecoderFallbackException ? "Invalid menu name." : error.Message);
                }
            }
            File.WriteAllText(path, JsonSerializer.Serialize(result, Deck.Json));
            return result;
        }
        finally { gate.ReleaseMutex(); }

        Pending Failed(string error) => new([], index + 1, packet, true, error, now);
    }

    internal static long ReadToken(byte[] request)
    {
        long token = 0;
        for (var i = 4; i < 9; i++) token = (token << 8) | request[i];
        return token;
    }
}
