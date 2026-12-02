using System.Diagnostics;
using System.Text.Json;
using System.Windows.Forms;

namespace PhoneBox.Wow;

internal static class SetupWindow
{
    internal static void Run(string script)
    {
        var ui = new Thread(() =>
        {
            Application.EnableVisualStyles();
            using var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            using var window = Create(script);
            window.Icon = icon;
            Application.Run(window);
        });
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        ui.Join();
    }

    private static Form Create(string script)
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpellBox");
        var (startup, port) = PreviousInstall(root);
        var form = new Form
        {
            Text = "SpellBox Setup", StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(490, 254), MinimumSize = new Size(475, 275),
            AutoScaleMode = AutoScaleMode.Font, MaximizeBox = false,
        };
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, AutoScroll = true,
        };
        form.Controls.Add(content);
        content.Controls.Add(new Label
        {
            AutoSize = true, Text = "Install SpellBox for PhoneBox",
            Font = new Font(form.Font.FontFamily, 14, FontStyle.Bold),
        });
        content.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(440, 0), Margin = new Padding(3, 8, 3, 10),
            Text = "Keep official PhoneBox open on this PC. Setup adds the SpellBox widget and preserves existing layouts and launchers.",
        });
        var auto = new CheckBox { AutoSize = true, Checked = startup, Text = "Start the background connector at Windows sign-in" };
        content.Controls.Add(auto);
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 10, 0, 0) };
        content.Controls.Add(buttons);
        var install = new Button { AutoSize = true, Text = "Install" };
        var launchers = new Button { AutoSize = true, Text = "Set up launchers", Visible = false };
        var close = new Button { AutoSize = true, Text = "Cancel" };
        buttons.Controls.AddRange([install, launchers, close]);
        var status = new Label { AutoSize = true, MaximumSize = new Size(440, 0), Margin = new Padding(3, 8, 3, 3) };
        content.Controls.Add(status);
        form.AcceptButton = install;
        form.CancelButton = close;
        var installing = false;
        form.FormClosing += (_, e) => { e.Cancel = installing; };
        close.Click += (_, _) => form.Close();
        install.Click += async (_, _) =>
        {
            installing = true;
            auto.Enabled = install.Enabled = close.Enabled = false;
            status.Text = "Installing SpellBox…";
            try
            {
                await Install(script, auto.Checked, port);
                status.Text = "SpellBox is ready in PhoneBox. Launcher setup is optional. Hold a home tile to change the widget’s appearance.";
                install.Visible = false;
                launchers.Visible = true;
                close.Text = "Done";
                form.AcceptButton = close;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                status.Text = ex.Message;
                install.Enabled = auto.Enabled = true;
            }
            finally
            {
                installing = false;
                close.Enabled = true;
            }
        };
        launchers.Click += (_, _) =>
        {
            try
            {
                using var helper = Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(root, "app", "SpellBox.exe"),
                    Arguments = $"settings --port {port}", UseShellExecute = false, CreateNoWindow = true,
                });
                launchers.Enabled = false;
            }
            catch (System.ComponentModel.Win32Exception) { status.Text = "Open SpellBox Settings from Windows Start to continue."; }
        };
        return form;
    }

    private static (bool Startup, int Port) PreviousInstall(string root)
    {
        try
        {
            using var marker = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "installed.json")));
            var settings = marker.RootElement;
            return (settings.TryGetProperty("startup", out var startup) && startup.ValueKind == JsonValueKind.True,
                settings.TryGetProperty("port", out var port) && port.TryGetInt32(out var number) && number is > 0 and <= 65535 ? number : 8765);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return (true, 8765);
        }
    }

    private static async Task Install(string script, bool startup, int port)
    {
        var info = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script,
            "-Port", port.ToString(System.Globalization.CultureInfo.InvariantCulture), "-RunNow",
            startup ? "-StartAtSignIn" : "-NoStartup" }) info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Could not start SpellBox setup.");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        await output;
        var error = await errors;
        if (process.ExitCode != 0)
        {
            var line = error.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim()).FirstOrDefault(line => line.Length != 0 && !line.StartsWith("At "));
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(line) ?
                "Setup could not finish. Keep PhoneBox open and try again." : line[..Math.Min(line.Length, 240)]);
        }
    }
}
