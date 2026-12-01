using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace PhoneBox.Wow;

internal sealed class PhoneBoxClient(int port) : IDisposable
{
    private const string PageId = "phonebox-wow";
    private const string WidgetId = "phonebox-wow-deck";
    private const string Owner = "<!-- phonebox-wow community widget -->";
    private const string InputOption = "spellBoxInput";
    private const string NativeType = "spellbox";
    private readonly HttpClient http = new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        BaseAddress = new Uri($"http://127.0.0.1:{port}/"),
        Timeout = TimeSpan.FromSeconds(3),
    };

    internal async Task Configure(string? executable, bool? enableInput = null, bool native = false,
        string? targetPageId = null, bool refreshWidget = false)
    {
        if (native)
        {
            var catalog = await http.GetFromJsonAsync<JsonObject>("api/catalog");
            if (!(catalog?["widgets"] as JsonArray ?? []).OfType<JsonObject>().Any(w => w["type"]?.GetValue<string>() == NativeType))
                throw new InvalidOperationException("This PhoneBox build does not have the native SpellBox widget.");
        }
        using var current = await http.GetAsync("api/settings");
        current.EnsureSuccessStatusCode();
        var config = (await current.Content.ReadFromJsonAsync<JsonObject>()) ?? throw new InvalidOperationException("PhoneBox returned no settings.");
        if (!current.Headers.TryGetValues("X-Config-Version", out var versions))
            throw new InvalidOperationException("The running agent does not support versioned settings.");
        var version = versions.Single();
        using var widget = typeof(PhoneBoxClient).Assembly.GetManifestResourceStream("WoWWidget.html")!;
        using var reader = new StreamReader(widget);
        var html = Owner + "\n" + await reader.ReadToEndAsync();
        using var art = typeof(PhoneBoxClient).Assembly.GetManifestResourceStream("LauncherArt.css")!;
        using var artReader = new StreamReader(art);
        html = html.Replace("/* SPELLBOX_LAUNCHER_ART */", await artReader.ReadToEndAsync(), StringComparison.Ordinal);
        using var spells = typeof(PhoneBoxClient).Assembly.GetManifestResourceStream("SpellsFolder.jpg")!;
        using var image = new MemoryStream();
        await spells.CopyToAsync(image);
        html = html.Replace("__SPELLBOX_SPELLS_JPEG__", Convert.ToBase64String(image.ToArray()), StringComparison.Ordinal);
        var defaults = native && File.Exists(Preferences.FilePath)
            ? System.Text.Json.JsonSerializer.Deserialize<DeckOptions>(await File.ReadAllTextAsync(Preferences.FilePath), Deck.Json)
            : null;
        var before = config.DeepClone();
        if (!(enableInput is bool allowed ? SetInput(config, allowed) :
            Configure(config, executable, port, html, native, defaults, targetPageId, refreshWidget)) ||
            JsonNode.DeepEquals(config, before)) return;
        using var request = new HttpRequestMessage(HttpMethod.Put, "api/settings") { Content = JsonContent.Create(config) };
        request.Headers.Add("X-Config-Version", version);
        using var saved = await http.SendAsync(request);
        if (saved.StatusCode == HttpStatusCode.Conflict)
            throw new InvalidOperationException("PhoneBox settings changed. Run the same command again.");
        saved.EnsureSuccessStatusCode();
    }

    internal async Task<(bool Active, bool Input, bool? Icons, bool Launch, bool NativeLaunch)> WidgetState(CancellationToken ct = default)
    {
        var result = await http.GetFromJsonAsync<JsonObject>("api/config", ct);
        return GetWidgetState(result?["config"] as JsonObject);
    }

    internal async Task<string> ListPages()
    {
        var config = await http.GetFromJsonAsync<JsonObject>("api/settings");
        var pages = (config?["pages"] as JsonArray ?? []).OfType<JsonObject>().Where(p => IsTrue(p["enabled"]));
        return string.Join(Environment.NewLine, pages.Select(p => $"{p["id"]}  {p["title"]}"));
    }

    internal static (bool Active, bool Input, bool? Icons, bool Launch, bool NativeLaunch) GetWidgetState(JsonObject? config)
    {
        var native = NativeWidgets(config, enabledOnly: true).ToArray();
        var matches = InstalledWidgets(config).ToArray();
        var html = matches.Length == 1 && IsOwned(matches[0].Widget) &&
            matches[0].Widget["type"]?.GetValue<string>() == "html" &&
            IsTrue(matches[0].Page["enabled"]) && HasPlacement(matches[0].Page, matches[0].Widget) ? matches[0].Widget : null;
        var input = IsTrue(html?["options"]?[InputOption]) || native.Any(w => IsTrue(w["options"]?[InputOption]));
        var launch = native.Any(w => IsTrue(w["options"]?["spellBoxLaunch"]));
        return (html is not null || native.Length > 0, input,
            native.Any(w => IsTrue(w["options"]?["spellBoxIcons"])) ? true :
                html is not null || native.Length == 0 ? null : false,
            html is not null || launch, launch);
    }

    internal async Task<string[]> LauncherSettings(CancellationToken ct = default)
    {
        var config = await http.GetFromJsonAsync<JsonObject>("api/settings", ct);
        return NativeWidgets(config, enabledOnly: true).Where(w => IsTrue(w["options"]?["spellBoxLaunch"]))
            .Select(w => w["options"]?["spellBoxLaunchers"] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null)
            .OfType<string>().ToArray();
    }

    private static bool IsTrue(JsonNode? node) => node is JsonValue value && value.TryGetValue<bool>(out var enabled) && enabled;
    private static bool HasPlacement(JsonObject page, JsonObject widget) => !IsTrue(widget["landscapeHidden"]) ||
        IsTrue(page["upright"]) && widget["upright"] is JsonObject;

    private static bool SetInput(JsonObject config, bool enabled)
    {
        var matches = InstalledWidgets(config).ToArray();
        if (matches.Length != 1 || !IsOwned(matches[0].Widget)) throw new InvalidOperationException("Install the SpellBox widget first.");
        matches[0].Widget["options"]![InputOption] = enabled;
        return true;
    }

    private static IEnumerable<(JsonObject Page, JsonObject Widget)> InstalledWidgets(JsonObject? config) =>
        (config?["pages"] as JsonArray ?? []).OfType<JsonObject>()
            .SelectMany(p => (p["widgets"] as JsonArray ?? []).OfType<JsonObject>()
                .Where(w => w["id"]?.GetValue<string>() == WidgetId).Select(w => (Page: p, Widget: w)));

    private static IEnumerable<JsonObject> NativeWidgets(JsonObject? config, bool enabledOnly) =>
        (config?["pages"] as JsonArray ?? []).OfType<JsonObject>()
            .Where(p => !enabledOnly || IsTrue(p["enabled"]))
            .SelectMany(p => (p["widgets"] as JsonArray ?? []).OfType<JsonObject>().Where(w => !enabledOnly || HasPlacement(p, w)))
            .SelectMany(w => new[] { w }.Concat(w["type"]?.GetValue<string>() == "stack"
                ? (w["options"]?["widgets"] as JsonArray ?? []).OfType<JsonObject>().Where(c => IsTrue(c["enabled"])) : []))
            .Where(w => w["type"]?.GetValue<string>() == NativeType);

    private static bool IsOwned(JsonObject widget) => widget["type"]?.GetValue<string>() switch
    {
        "html" => widget["options"]?["html"]?.GetValue<string>().StartsWith(Owner, StringComparison.Ordinal) == true,
        NativeType => IsTrue(widget["options"]?["spellBoxOwned"]),
        _ => false,
    };

    private const string DefaultHash = "<!-- spellbox-default-sha256:";

    private static string Hash(string body) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body.ReplaceLineEndings("\n"))));

    private static string MarkDefault(string html)
    {
        var body = html[Owner.Length..].TrimStart('\r', '\n');
        return $"{Owner}\n{DefaultHash}{Hash(body)} -->\n{body}";
    }

    private static bool Unedited(string html)
    {
        var lines = html.ReplaceLineEndings("\n").Split('\n', 3);
        return lines.Length == 3 && lines[1] == $"{DefaultHash}{Hash(lines[2])} -->";
    }

    private static (int X, int Y) FindRoom(JsonArray widgets, int width, int height)
    {
        for (var y = 0; y <= 6 - height; y++)
        for (var x = 0; x <= 12 - width; x++)
        {
            if (!widgets.OfType<JsonObject>().Where(w => !IsTrue(w["landscapeHidden"])).Any(w =>
                x < (int)w["x"]! + (int)w["w"]! && x + width > (int)w["x"]! &&
                y < (int)w["y"]! + (int)w["h"]! && y + height > (int)w["y"]!))
                return (x, y);
        }
        throw new InvalidOperationException("That page needs a free 6 × 4 landscape area. Free space in Pages → Layout or install without a page ID to create a dedicated SpellBox page.");
    }

    internal static bool Configure(JsonObject config, string? executable, int port, string html, bool native = false,
        DeckOptions? defaults = null, string? targetPageId = null, bool refreshWidget = false)
    {
        var pages = config["pages"]?.AsArray() ?? throw new InvalidOperationException("PhoneBox settings contain no page list.");
        var shortcuts = config["shortcuts"]?.AsArray() ?? throw new InvalidOperationException("PhoneBox settings contain no shortcut list.");
        var matches = InstalledWidgets(config).ToArray();
        var page = pages.OfType<JsonObject>().SingleOrDefault(p => p["id"]?.GetValue<string>() == PageId);
        var shortcut = shortcuts.OfType<JsonObject>().SingleOrDefault(s => s["id"]?.GetValue<string>() == Deck.ShortcutId);
        if (matches.Length > 1 || matches.Any(x => !IsOwned(x.Widget)) ||
            shortcut is not null && (shortcut["args"]?.GetValue<string>().StartsWith("run {value} --port ", StringComparison.Ordinal) != true ||
            !string.Equals(Path.GetFileName(shortcut["cmd"]?.GetValue<string>()), "SpellBox.exe", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("A SpellBox ID is already in use. Rename the conflicting entry in PhoneBox settings.");
        if (executable is null)
        {
            foreach (var (ownerPage, widget) in matches)
            {
                var widgets = ownerPage["widgets"]!.AsArray();
                widgets.Remove(widget);
            }
            if (shortcut is not null) shortcuts.Remove(shortcut);
            return matches.Length > 0 || shortcut is not null;
        }
        if (matches.Length == 0 && !(native && NativeWidgets(config, enabledOnly: false).Any()))
        {
            if (targetPageId is null)
            {
                if (page is not null && (page["title"]?.GetValue<string>() != "SpellBox" || page["widgets"] is not JsonArray { Count: 0 }))
                    throw new InvalidOperationException("A PhoneBox page already uses the SpellBox ID.");
                if (page is null)
                {
                    page = new JsonObject { ["id"] = PageId, ["title"] = "SpellBox", ["icon"] = "⚔", ["enabled"] = true, ["widgets"] = new JsonArray() };
                    pages.Add(page);
                }
            }
            else
            {
                page = pages.OfType<JsonObject>().SingleOrDefault(p => p["id"]?.GetValue<string>() == targetPageId);
                if (page is null || !IsTrue(page["enabled"]))
                    throw new InvalidOperationException("Choose the ID of an enabled PhoneBox page or install without a page ID.");
            }
            var widgets = page["widgets"]!.AsArray();
            var (width, height) = targetPageId is null ? (12, 6) : (6, 4);
            var (x, y) = FindRoom(widgets, width, height);
            widgets.Add(new JsonObject
            {
                ["id"] = WidgetId, ["type"] = native ? NativeType : "html", ["x"] = x, ["y"] = y, ["w"] = width, ["h"] = height,
                ["options"] = native ? NativeOptions(defaults, input: false) :
                    new JsonObject { ["html"] = MarkDefault(html), ["transparent"] = true, [InputOption] = false },
            });
        }
        else if (matches.Length == 1)
        {
            var widget = matches[0].Widget;
            var widgetOptions = widget["options"]!.AsObject();
            // The pre-opt-in builds already installed an active game shortcut.
            if (!widgetOptions.ContainsKey(InputOption)) widgetOptions[InputOption] = shortcut is not null;
            if (widget["type"]?.GetValue<string>() == "html")
            {
                if (native)
                {
                    widget["type"] = NativeType;
                    widget["options"] = NativeOptions(defaults, IsTrue(widgetOptions[InputOption]));
                }
                else if (refreshWidget || Unedited(widgetOptions["html"]!.GetValue<string>()))
                    widgetOptions["html"] = MarkDefault(html);
            }
            else if (!native)
                throw new InvalidOperationException("This profile has the experimental native widget. Export the old layout and use an official PhoneBox profile for the beta.");
        }
        if (shortcut is null)
        {
            shortcut = new JsonObject { ["id"] = Deck.ShortcutId, ["label"] = "SpellBox action", ["icon"] = "⚔" };
            shortcuts.Add(shortcut);
        }
        shortcut["cmd"] = executable;
        shortcut["args"] = "run {value} --port " + port.ToString(CultureInfo.InvariantCulture);
        shortcut["value"] = new JsonObject { ["min"] = -MenuPackets.Max, ["max"] = Deck.MaxTap, ["step"] = 1 };
        return true;
    }

    private static JsonObject NativeOptions(DeckOptions? options, bool input) => new()
    {
        ["spellBoxOwned"] = true, [InputOption] = input, ["spellBoxIcons"] = options?.UseGameIcons == true,
        ["spellBoxRail"] = options?.RailSide == "left" ? "left" : "right",
    };

    internal async Task Publish(string data, CancellationToken ct, string key = Deck.PushKey, int ttl = 20)
    {
        using var content = new StringContent(data, Encoding.UTF8, "application/json");
        using var result = await http.PutAsync($"api/push/{key}?ttl={ttl}", content, ct);
        result.EnsureSuccessStatusCode();
    }

    internal async Task RemoveSnapshot(CancellationToken ct = default)
    {
        using var result = await http.DeleteAsync($"api/push/{Deck.PushKey}", ct);
        if (result.StatusCode != HttpStatusCode.NotFound) result.EnsureSuccessStatusCode();
    }

    public void Dispose() => http.Dispose();
}
