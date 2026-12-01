using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhoneBox.Wow;

internal sealed record UpdateResult(DateTimeOffset CheckedAt, string? Latest, string Status);

internal static partial class Updates
{
    private const string Feed = "https://api.github.com/repos/OtosanX/phonebox-spellbox/releases?per_page=30";
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 2_000_000,
    };
    private static string CachePath => Path.Combine(LocalFiles.Directory, ".spellbox-updates.json");
    internal static string Current { get; } = typeof(Updates).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";

    static Updates()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("PhoneBox-Spellbox");
        Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    internal static UpdateResult? Read()
    {
        try
        {
            var file = new FileInfo(CachePath);
            return file.Exists && file.Length <= 4096
                ? JsonSerializer.Deserialize<UpdateResult>(File.ReadAllText(file.FullName), Deck.Json) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    internal static UpdateResult? ForSettings(UpdateResult? result, DateTimeOffset now) =>
        result is not null && result.CheckedAt <= now && now - result.CheckedAt < TimeSpan.FromDays(7)
            ? result with { Latest = Available(result, now) } : null;

    internal static bool IsDue(UpdateResult? cached, DateTimeOffset now) =>
        cached is null || cached.CheckedAt > now || now - cached.CheckedAt >= TimeSpan.FromDays(1);

    internal static string? Available(UpdateResult? cached, DateTimeOffset now) =>
        cached is { Status: "ok", Latest: { } latest } && cached.CheckedAt <= now &&
        now - cached.CheckedAt < TimeSpan.FromDays(7) && IsNewer(Current, latest) ? latest : null;

    internal static async Task<UpdateResult> Check(bool manual, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var cached = Read();
        if (Reuse(cached, now, manual)) return cached!;
        FileStream gate;
        try { gate = File.Open(CachePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return new UpdateResult(now, null, "busy"); }
        catch (UnauthorizedAccessException) { return new UpdateResult(now, null, "error"); }
        using (gate)
        {
            cached = Read();
            if (Reuse(cached, now, manual)) return cached!;
            UpdateResult result;
            try
            {
                using var response = await Http.GetAsync(Feed, ct);
                response.EnsureSuccessStatusCode();
                await using var body = await response.Content.ReadAsStreamAsync(ct);
                using var json = await JsonDocument.ParseAsync(body, cancellationToken: ct);
                result = new UpdateResult(now, Latest(json.RootElement, Current), "ok");
            }
            catch (Exception error) when (error is HttpRequestException or IOException or JsonException ||
                error is OperationCanceledException && !ct.IsCancellationRequested)
            {
                result = new UpdateResult(now, null, "error");
            }

            var temp = CachePath + ".tmp";
            try
            {
                await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(result, Deck.Json), ct);
                File.Move(temp, CachePath, overwrite: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            return result;
        }
    }

    private static bool Reuse(UpdateResult? cached, DateTimeOffset now, bool manual) =>
        cached is not null && cached.CheckedAt <= now && (!manual ? !IsDue(cached, now) :
            now - cached.CheckedAt < TimeSpan.FromMinutes(1));

    internal static string? Latest(JsonElement releases, string installed)
    {
        if (releases.ValueKind != JsonValueKind.Array || Parse(installed) is not { } current)
            throw new JsonException("Unexpected SpellBox release metadata.");
        var highest = current;
        string? result = null;
        foreach (var release in releases.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object ||
                !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
                !release.TryGetProperty("prerelease", out var preview) ||
                preview.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                !release.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String ||
                Parse(tag.GetString()) is not { } version ||
                (preview.ValueKind == JsonValueKind.True) != (version.Beta != int.MaxValue) ||
                current.Beta == int.MaxValue && preview.ValueKind == JsonValueKind.True ||
                version.CompareTo(highest) <= 0) continue;
            highest = version;
            result = version.Number.ToString(3) + (version.Beta == int.MaxValue ? "" : $"-beta.{version.Beta}");
        }
        return result;
    }

    private static bool IsNewer(string installed, string other) =>
        Parse(installed) is { } current && Parse(other) is { } candidate &&
        (current.Beta != int.MaxValue || candidate.Beta == int.MaxValue) && candidate.CompareTo(current) > 0;

    private static (Version Number, int Beta)? Parse(string? value)
    {
        if (value is not { Length: > 0 and < 32 }) return null;
        var match = ReleaseTag().Match(value);
        if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var version)) return null;
        return (version, match.Groups[2].Success ? int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) : int.MaxValue);
    }

    [GeneratedRegex(@"\Av?([0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5})(?:-beta\.([1-9][0-9]{0,5}))?\z")]
    private static partial Regex ReleaseTag();
}
