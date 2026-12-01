using System.Buffers.Binary;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace PhoneBox.Wow;

internal sealed record GameLauncher(string Name, string Path, string[]? Arguments = null, string? GameProcess = null,
    string? Edition = null, string? Cover = null, string? Icon = null, string? CoverPath = null, string? IconPath = null);
internal sealed record LaunchTile(string Name, long Tap, string? Edition = null, string? Cover = null, string? Icon = null);

internal static class GameLaunchers
{
    internal const int CooldownMilliseconds = 10_000;
    private const int FirstAction = 970;
    internal const int MaxLaunchers = 12;
    internal const int MaxConfigBytes = 131_072;
    internal static string ConfigPath => Path.Combine(LocalFiles.Directory, "launchers.json");
    private static string CooldownPath => Path.Combine(LocalFiles.Directory, ".spellbox-launch-cooldown");

    internal static bool IsTap(long tap) => tap % 1000 is >= FirstAction and < FirstAction + MaxLaunchers;

    internal static GameLauncher[] Read(string[]? settings = null)
    {
        var local = File.Exists(ConfigPath) && new FileInfo(ConfigPath).Length <= MaxConfigBytes ? File.ReadAllText(ConfigPath) : "";
        return (settings ?? []).Append(local).SelectMany(Parse).DistinctBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MaxLaunchers).ToArray();
    }

    internal static GameLauncher[] Available(string[]? settings = null) =>
        Read(settings).Where(entry => File.Exists(entry.Path)).ToArray();

    internal static GameLauncher[] Parse(string value)
    {
        if (value.Length is 0 or > MaxConfigBytes) return [];
        try
        {
            var rows = JsonSerializer.Deserialize<GameLauncher[]>(value, Deck.Json) ?? [];
            return rows.Where(Valid).ToArray();
        }
        catch (JsonException) { return []; }
    }

    internal static bool Valid(GameLauncher? item) =>
        item is { Name.Length: > 0 and <= 60, Path.Length: > 0 and <= 512 } &&
        !item.Name.Any(char.IsControl) && !string.IsNullOrWhiteSpace(item.Name) &&
        IsLocalPath(item.Path) && IsArtworkPath(item.CoverPath) && IsArtworkPath(item.IconPath) &&
        (IsSteamShortcut(item) ? item.Arguments is null or { Length: 0 } :
            Path.GetExtension(item.Path).Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
            (item.Arguments is null || item.Arguments.Length <= 16 && item.Arguments.All(a => a is { Length: <= 512 } && !a.Any(char.IsControl))));

    private static bool IsLocalPath(string path) =>
        path.Length is > 3 and <= 512 && char.IsAsciiLetter(path[0]) && path[1] == ':' &&
        Path.IsPathFullyQualified(path) && !path.Any(char.IsControl);

    private static bool IsArtworkPath(string? path) => string.IsNullOrEmpty(path) || IsLocalPath(path) &&
        Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png";

    private static bool IsSteamShortcut(GameLauncher entry) =>
        Path.GetExtension(entry.Path).Equals(".url", StringComparison.OrdinalIgnoreCase);

    internal static string? SteamShortcutUri(string text)
    {
        using var lines = new StringReader(text);
        var shortcutSection = false;
        while (lines.ReadLine() is { } raw)
        {
            var line = raw.Trim();
            if (line.StartsWith('['))
                shortcutSection = line.Equals("[InternetShortcut]", StringComparison.OrdinalIgnoreCase);
            if (!shortcutSection || !line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) continue;
            var uri = line[4..].Trim();
            foreach (var prefix in new[] { "steam://rungameid/", "steam://run/" })
            {
                if (uri.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    ulong.TryParse(uri.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var gameId) &&
                    gameId != 0)
                    return prefix + gameId.ToString(CultureInfo.InvariantCulture);
            }
            return null;
        }
        return null;
    }

    private static string? ReadSteamShortcut(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 8192) return null;
        using var reader = new StreamReader(file);
        return SteamShortcutUri(reader.ReadToEnd());
    }

    internal static LaunchTile[] Tiles(GameLauncher[] entries)
    {
        var first = FirstTap(entries);
        return entries.Select((item, i) => new LaunchTile(item.Name, first + i,
            item.Edition is "retail" or "classic" or "forever" ? item.Edition :
                item.Name.Contains("Forever", StringComparison.OrdinalIgnoreCase) ? "forever" :
                item.Name.Contains("Classic", StringComparison.OrdinalIgnoreCase) ? "classic" : "retail",
            ReadArtwork(item.CoverPath, 80, 45, 2600) ?? Artwork(item.Cover, 2600),
            ReadArtwork(item.IconPath, 28, 28, 1100) ?? Artwork(item.Icon, 1100))).ToArray();
    }

    private static long FirstTap(GameLauncher[] entries)
    {
        var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(entries, Deck.Json));
        var revision = (BinaryPrimitives.ReadUInt64LittleEndian(hash) % 999_999_999UL) + 1;
        return (long)revision * 1000 + FirstAction;
    }

    private sealed record CachedArtwork(DateTime Modified, long Bytes, string? Data);
    private static readonly Dictionary<(string Path, int Width), CachedArtwork> LocalArtwork = new();

    private static string? ReadArtwork(string? path, int width, int height, int limit)
    {
        if (string.IsNullOrEmpty(path) || !IsArtworkPath(path)) return null;
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > 5_000_000) return null;
            var key = (path, width);
            if (LocalArtwork.TryGetValue(key, out var cached) && cached.Modified == file.LastWriteTimeUtc && cached.Bytes == file.Length)
                return cached.Data;
            if (LocalArtwork.Count >= MaxLaunchers * 2) LocalArtwork.Clear();
            var data = ResizeArtwork(file.FullName, width, height, limit);
            LocalArtwork[key] = new CachedArtwork(file.LastWriteTimeUtc, file.Length, data);
            return data;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
        {
            return null;
        }
    }

    private static string? ResizeArtwork(string path, int width, int height, int limit)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 5_000_000) return null;
        using var image = Image.FromStream(file);
        if (image.Width > 4096 || image.Height > 4096 ||
            (image.RawFormat.Guid != ImageFormat.Png.Guid && image.RawFormat.Guid != ImageFormat.Jpeg.Guid)) return null;
        using var bitmap = new Bitmap(width, height);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        var scale = Math.Max((float)width / image.Width, (float)height / image.Height);
        var w = image.Width * scale;
        var h = image.Height * scale;
        graphics.DrawImage(image, (width - w) / 2, (height - h) / 2, w, h);
        var jpeg = ImageCodecInfo.GetImageEncoders().Single(codec => codec.FormatID == ImageFormat.Jpeg.Guid);
        foreach (var quality in new long[] { 80, 64, 48, 32, 16 })
        {
            using var output = new MemoryStream();
            using var settings = new EncoderParameters(1);
            settings.Param[0] = new EncoderParameter(Encoder.Quality, quality);
            bitmap.Save(output, jpeg, settings);
            var data = "data:image/jpeg;base64," + Convert.ToBase64String(output.ToArray());
            if (data.Length <= limit) return data;
        }
        return null;
    }

    private static string? Artwork(string? value, int limit)
    {
        const string prefix = "data:image/jpeg;base64,";
        return value is { Length: > 23 } && value.Length <= limit && value.StartsWith(prefix, StringComparison.Ordinal) &&
            Convert.TryFromBase64Chars(value.AsSpan(prefix.Length), new byte[limit], out _) ? value : null;
    }

    internal static bool Running(GameLauncher[] entries)
    {
        var names = entries.Select(item => item.GameProcess)
            .Where(name => name is { Length: > 0 and <= 80 } &&
                name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.'))
            .Select(name => name!.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name);
        foreach (var name in new[] { "Wow", "WowClassic" }.Concat(names).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var games = Process.GetProcessesByName(name);
            foreach (var game in games) game.Dispose();
            if (games.Length > 0) return true;
        }
        return false;
    }

    internal static int Remaining()
    {
        if (!File.Exists(CooldownPath)) return 0;
        var elapsed = long.TryParse(File.ReadAllText(CooldownPath), out var start) ? Environment.TickCount64 - start : -1;
        return elapsed is >= 0 and < CooldownMilliseconds ? CooldownMilliseconds - (int)elapsed : 0;
    }

    internal static string? Start(long tap, GameLauncher[] entries)
    {
        using var gate = new Mutex(false, @"Local\SpellBoxGameLauncher");
        try
        {
            if (!gate.WaitOne(TimeSpan.FromSeconds(2))) return "A launch request is already in progress.";
        }
        catch (AbandonedMutexException) { }
        try
        {
            if (Remaining() > 0) return null;
            var index = tap - FirstTap(entries);
            if (index < 0 || index >= entries.Length) return "Launch entries changed. Try again.";
            if (Running(entries)) return "WoW is already running.";
            var entry = entries[index];
            if (!File.Exists(entry.Path)) return "The configured executable or Steam shortcut was not found.";
            ProcessStartInfo start;
            if (IsSteamShortcut(entry))
            {
                var uri = ReadSteamShortcut(entry.Path);
                if (uri is null) return "The shortcut must contain a Steam game launch link.";
                start = new ProcessStartInfo(uri) { UseShellExecute = true };
            }
            else
            {
                start = new ProcessStartInfo(entry.Path)
                {
                    WorkingDirectory = Path.GetDirectoryName(entry.Path)!,
                    UseShellExecute = false,
                };
                foreach (var argument in entry.Arguments ?? []) start.ArgumentList.Add(argument);
            }
            File.WriteAllText(CooldownPath, Environment.TickCount64.ToString(CultureInfo.InvariantCulture));
            using var launched = Process.Start(start);
            if (launched is null && !start.UseShellExecute) return "Windows did not start the configured executable.";
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return "Windows could not open the configured executable or Steam shortcut.";
        }
        finally { gate.ReleaseMutex(); }
    }
}
