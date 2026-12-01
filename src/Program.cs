using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Runtime.InteropServices;
using PhoneBox.Wow;

try
{
    if (args.Length == 0 && OperatingSystem.IsWindows())
    {
        var setup = Path.Combine(AppContext.BaseDirectory, "Install-SpellBox.ps1");
        if (File.Exists(setup))
        {
            SetupWindow.Run(setup);
            return 0;
        }
    }
    if (args.FirstOrDefault() != "run" && OperatingSystem.IsWindows()) ConsoleHost.Attach();
    if (!OperatingSystem.IsWindows() || args.Length == 0)
    {
        Console.Error.WriteLine("SpellBox for Windows: install, install-on <page-id>, refresh-widget, pages, settings, uninstall, watch, game-input <on|off>, game-icons <on|off>, import-deck <backup>, or run <id>. Add --port <PhoneBox port> for an isolated agent.");
        return 2;
    }
    var positional = args[0] is "run" or "import-deck" or "game-icons" or "game-input" or "install-on" ? 2 : 1;
    var port = 8765;
    if (args.Length != positional && (args.Length != positional + 2 || args[positional] != "--port" ||
        !int.TryParse(args[positional + 1], NumberStyles.None, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535))
        throw new ArgumentException("Use --port followed by a valid PhoneBox port.");
    switch (args[0])
    {
        case "install":
        case "install-on":
        case "refresh-widget":
        case "install-native":
            using (var client = new PhoneBoxClient(port))
            {
                var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Cannot locate the bridge executable.");
                if (string.Equals(Path.GetFileNameWithoutExtension(executable), "dotnet", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Install using the published SpellBox.exe.");
                await client.Configure(executable, native: args[0] == "install-native",
                    targetPageId: args[0] == "install-on" ? args[1] : null, refreshWidget: args[0] == "refresh-widget");
            }
            Console.WriteLine("SpellBox is available in PhoneBox. Keep the companion running with the watch command.");
            return 0;
        case "pages":
            using (var client = new PhoneBoxClient(port)) Console.WriteLine(await client.ListPages());
            return 0;
        case "settings":
            using (var client = new PhoneBoxClient(port)) await SettingsPage.Open(client);
            return 0;
        case "uninstall":
            using (var client = new PhoneBoxClient(port))
            {
                await client.Configure(null);
                await client.RemoveSnapshot();
            }
            Console.WriteLine("SpellBox was removed from PhoneBox. The in-game add-on and local preferences are still installed.");
            return 0;
        case "import-deck":
            Preferences.ImportDeck(args[1]);
            Console.WriteLine("Imported linked WoW actions and their labels into SpellBox preferences.");
            return 0;
        case "game-icons":
            if (args[1] is not ("on" or "off")) throw new ArgumentException("Use game-icons on or game-icons off.");
            Preferences.SetGameIcons(args[1] == "on");
            return 0;
        case "game-input":
            if (args[1] is not ("on" or "off")) throw new ArgumentException("Use game-input on or game-input off.");
            using (var client = new PhoneBoxClient(port)) await client.Configure(null, args[1] == "on");
            return 0;
        case "watch":
            using (File.Open(Path.Combine(LocalFiles.Directory, $"spellbox-{port}.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            using (var client = new PhoneBoxClient(port))
            using (var stop = new CancellationTokenSource())
            {
                Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
                try { await Watch(client, stop.Token); }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            }
            return 0;
        case "run":
        {
            if (!long.TryParse(args[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var tap) ||
                tap == 0 || tap < -MenuPackets.Max || tap > Deck.MaxTap)
                return 2;
            using var client = new PhoneBoxClient(port);
            var state = await client.WidgetState();
            if (tap > 0 && GameLaunchers.IsTap(tap))
            {
                if (!state.Launch) return 1;
                var launchers = GameLaunchers.Available(state.NativeLaunch ? await client.LauncherSettings() : null);
                var error = GameLaunchers.Start(tap, launchers);
                var remaining = GameLaunchers.Remaining();
                await client.Publish(JsonSerializer.Serialize(new { error, remaining }, Deck.Json),
                    CancellationToken.None, "phonebox-wow-launch", 15);
                return error is null ? 0 : 1;
            }
            if (tap < 0)
            {
                if (!state.Active) return 1;
                return await MenuPackets.Receive(tap, client, state.Input) ? 0 : 1;
            }
            if (!state.Input) return 1;
            var (book, _) = WowSpellbook.Read();
            if (book is null) return 1;
            var actions = Deck.Actions(book);
            var favorite = actions.FirstOrDefault(a => a.FavoriteTap == tap);
            if (favorite is not null) { Preferences.Toggle(favorite.Id); return 0; }
            return Deck.TryRun(book, tap) ? 0 : 1;
        }
        default:
            throw new ArgumentException("Choose install, uninstall, or watch.");
    }
}
catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException or HttpRequestException or
    OperationCanceledException or JsonException or UnauthorizedAccessException or System.Net.HttpListenerException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static async Task Watch(PhoneBoxClient client, CancellationToken ct)
{
    var optionsPath = Preferences.FilePath;
    var stamp = DateTime.MinValue;
    DeckOptions? options = null;
    string? sent = null, shownError = null;
    var last = -15_000L;
    var updatePollAt = 0L;
    UpdateResult? update = null;
    Task<UpdateResult>? updateTask = null;
    var since = Stopwatch.StartNew();
    var icons = new GameIcons(client);
    using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
    do
    {
        try
        {
            var state = await client.WidgetState(ct);
            if (!state.Active)
            {
                if (sent is not null) await client.RemoveSnapshot(ct);
                sent = shownError = null;
                continue;
            }
            var modified = File.Exists(optionsPath) ? File.GetLastWriteTimeUtc(optionsPath) : DateTime.MinValue;
            if (modified != stamp)
            {
                options = modified == DateTime.MinValue ? null :
                    JsonSerializer.Deserialize<DeckOptions>(await File.ReadAllTextAsync(optionsPath, ct), Deck.Json);
                stamp = modified;
            }
            if (updateTask?.IsCompleted == true)
            {
                update = await updateTask;
                updateTask = null;
            }
            if (since.ElapsedMilliseconds >= updatePollAt)
            {
                updatePollAt = since.ElapsedMilliseconds + 15_000;
                update = Updates.Read();
                if (options?.CheckForUpdates == true && updateTask is null && Updates.IsDue(update, DateTimeOffset.UtcNow))
                    updateTask = Updates.Check(manual: false, ct);
            }
            var (book, status) = WowSpellbook.Read();
            var window = book is null ? 0 : GameInput.FocusedWindow(book.ProcessId);
            var currentOptions = state.Icons is bool artwork ? (options ?? new DeckOptions()) with { UseGameIcons = artwork } : options;
            var configured = state.Launch ? GameLaunchers.Available(state.NativeLaunch ? await client.LauncherSettings(ct) : null) : [];
            var running = book is not null || GameLaunchers.Running(configured);
            if (!running) status = "WoW isn’t running. Start WoW to use SpellBox.";
            var remaining = configured.Length > 0 ? GameLaunchers.Remaining() : 0;
            var launchers = configured.Length > 0 && (remaining > 0 || !running)
                ? GameLaunchers.Tiles(configured) : null;
            var until = remaining > 0 ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + remaining : 0;
            var form = WowStealth.Read(window);
            var snapshot = Deck.Snapshot(book, status, window != 0, form.Stealth, currentOptions, state.Input, launchers, until,
                book is null ? null : Deck.ActiveForm(book, form), running, configured.Length > 0,
                Updates.Available(update, DateTimeOffset.UtcNow));
            if (currentOptions?.UseGameIcons == true || snapshot != sent) icons.Refresh(snapshot, ct);
            if (snapshot != sent || since.ElapsedMilliseconds - last >= 10_000)
            {
                await client.Publish(snapshot, ct);
                sent = snapshot;
                last = since.ElapsedMilliseconds;
            }
            shownError = null;
        }
        catch (Exception error) when (error is HttpRequestException or IOException or JsonException or UnauthorizedAccessException ||
            error is OperationCanceledException && !ct.IsCancellationRequested)
        {
            if (shownError != error.Message) Console.Error.WriteLine(error.Message);
            shownError = error.Message;
        }
    } while (await timer.WaitForNextTickAsync(ct));
}

internal static class ConsoleHost
{
    internal static void Attach() => AttachConsole(uint.MaxValue);
    [DllImport("kernel32.dll")] private static extern bool AttachConsole(uint processId);
}
