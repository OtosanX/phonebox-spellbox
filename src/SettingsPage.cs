using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PhoneBox.Wow;

internal static class SettingsPage
{
    private sealed record Values(bool Input, bool Icons, string? RailSide, int? TextScale, GameLauncher[] Launchers);

    internal static async Task Open(PhoneBoxClient client)
    {
        using var server = new HttpListener();
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        var origin = $"http://127.0.0.1:{port}";
        var route = "/" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) + "/";
        server.Prefixes.Add(origin + "/");
        server.Start();
        using var window = Process.Start(new ProcessStartInfo(origin + route) { UseShellExecute = true });
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        try
        {
            while (!deadline.IsCancellationRequested)
            {
                var context = await server.GetContextAsync().WaitAsync(deadline.Token);
                if (await Handle(context, client, origin, route, deadline.Token)) return;
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested) { }
    }

    private static async Task<bool> Handle(HttpListenerContext context, PhoneBoxClient client, string origin, string route, CancellationToken ct)
    {
        var request = context.Request;
        using var response = context.Response;
        response.Headers["Cache-Control"] = "no-store";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; " +
            "script-src 'nonce-spellbox-settings'; connect-src 'self'; img-src data: blob:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        if (request.Url?.GetLeftPart(UriPartial.Authority) != origin)
        {
            response.StatusCode = 404;
            return false;
        }
        if (request.RawUrl == route && request.HttpMethod == "GET")
        {
            await Reply(response, Page, "text/html", ct);
            return false;
        }
        if (request.RawUrl != route + "values" || request.Headers["X-SpellBox-Settings"] != "1")
        {
            response.StatusCode = 404;
            return false;
        }
        try
        {
            if (request.HttpMethod == "GET")
            {
                var state = await client.WidgetState(ct);
                var options = File.Exists(Preferences.FilePath)
                    ? JsonSerializer.Deserialize<DeckOptions>(await File.ReadAllTextAsync(Preferences.FilePath, ct), Deck.Json) : null;
                await Reply(response, JsonSerializer.Serialize(new Values(state.Input, options?.UseGameIcons == true,
                    options?.RailSide, Math.Clamp(options?.TextScale ?? 100, 80, 150), GameLaunchers.Read()), Deck.Json),
                    "application/json", ct);
                return false;
            }
            if (request.HttpMethod != "POST" || request.Headers["Origin"] != origin ||
                request.ContentLength64 is <= 0 or > GameLaunchers.MaxConfigBytes)
            {
                response.StatusCode = 400;
                return false;
            }
            var values = await JsonSerializer.DeserializeAsync<Values>(request.InputStream, Deck.Json, ct);
            if (values?.Launchers is not { Length: <= GameLaunchers.MaxLaunchers } ||
                !values.Launchers.All(GameLaunchers.Valid) || values.Launchers.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != values.Launchers.Length)
                throw new ArgumentException("Use unique names, absolute Windows .exe paths or Steam .url shortcuts, and local PNG or JPEG artwork paths.");

            var destination = GameLaunchers.ConfigPath;
            var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(values.Launchers,
                    new JsonSerializerOptions(Deck.Json) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), ct);
                await client.Configure(null, values.Input);
                Preferences.Update(options => options with
                {
                    UseGameIcons = values.Icons,
                    RailSide = values.RailSide == "left" ? "left" : "right",
                    TextScale = Math.Clamp(values.TextScale ?? options.TextScale, 80, 150),
                });
                File.Move(temporary, destination, overwrite: true);
            }
            finally { File.Delete(temporary); }
            await Reply(response, "Settings saved. You can close this tab.", "text/plain", ct);
            return true;
        }
        catch (Exception error) when (error is ArgumentException or IOException or HttpRequestException or InvalidOperationException or JsonException)
        {
            response.StatusCode = 400;
            await Reply(response, error is ArgumentException ? error.Message : "Could not read or save SpellBox settings. Check that PhoneBox is running and the widget is installed.",
                "text/plain", ct);
            return false;
        }
    }

    private static Task Reply(HttpListenerResponse response, string text, string type, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        response.ContentType = type + "; charset=utf-8";
        response.ContentLength64 = bytes.Length;
        return response.OutputStream.WriteAsync(bytes, ct).AsTask();
    }

    private const string Page = """
        <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>SpellBox Settings</title><style>
        :root{color-scheme:dark}body{max-width:48rem;margin:2rem auto;padding:0 1rem;font:16px system-ui}
        label{display:block;margin:.6rem 0}input:not([type=checkbox]),select,textarea{box-sizing:border-box;width:100%;padding:.4rem}
        details{margin:1rem 0;padding:.7rem;border:1px solid #767676;border-radius:.4rem}summary{cursor:pointer}
        button{font:inherit;padding:.4rem .8rem;margin:.4rem .4rem .4rem 0}fieldset{margin:.8rem 0}
        </style><h1>SpellBox Settings</h1>
        <p>In PhoneBox, open <b>Pages</b> and select a page to move or resize SpellBox. Leave a free 6 × 4 area in landscape or use a dedicated page.</p>
        <form hidden><label><input type="checkbox" id="input"> Allow the paired panel to send game keys and edit action menus</label>
        <fieldset><legend>Widget appearance</legend>
        <label><input type="checkbox" id="icons"> Show game icon images</label>
        <p>Use PNG or JPEG images you’re authorized to use. Put them in SpellBox’s local <code>data\icons</code> folder under names like <code>texture-132320.png</code>. World of Warcraft artwork and icons belong to Blizzard Entertainment or their respective rights holders.</p>
        <label for="scale">Text size <output id="scale-value" for="scale">100%</output></label>
        <input type="range" id="scale" min="80" max="150" step="5" value="100">
        <button type="button" id="reset-scale">Reset text size</button>
        <label>Navigation side<select id="rail"><option value="right">Right</option><option value="left">Left</option></select></label>
        </fieldset>
        <details open><summary>Launchers</summary>
        <p>Leave a path blank to hide that tile. Enter the executable or Steam desktop shortcut you already use. SpellBox only checks the paths you enter.</p>
        <p>For a custom server, select <b>Add a custom launcher</b> and enter its executable and optional game process name. Launching another client does not add in-game support for it.</p>
        <div id="entries"></div><button type="button" id="add">Add a custom launcher</button></details>
        <button type="submit">Save settings</button></form><p id="status" role="status">Loading…</p>
        <template><fieldset><legend></legend><label>Name<input name="name" maxlength="60"></label>
        <label>Executable or Steam shortcut<input name="path" maxlength="512"></label>
        <details><summary>Custom client options</summary><label>Process name<input name="gameProcess" maxlength="80"></label>
        <label>Arguments (one per line)<textarea name="args"></textarea></label>
        <label>Included artwork<select name="edition"><option value="retail">Retail</option><option value="classic">Classic</option><option value="forever">Forever</option></select></label>
        <label>Custom background<input name="cover" type="file" accept="image/png,image/jpeg"></label>
        <label>Custom icon<input name="icon" type="file" accept="image/png,image/jpeg"></label>
        <label>Or enter a local background path<input name="coverPath" maxlength="512"></label>
        <label>Or enter a local icon path<input name="iconPath" maxlength="512"></label>
        <button type="button" data-reset-art>Use included artwork</button>
        </details><button type="button">Remove launcher</button></fieldset></template>
        <script nonce="spellbox-settings">
        const $ = selector => document.querySelector(selector);
        const headers = {'X-SpellBox-Settings':'1','Content-Type':'application/json'};
        const rows = new Map();
        const form = $('form');
        const status = $('#status');
        const busy = new Set();
        const scale = $('#scale');
        function showScale() { $('#scale-value').textContent = scale.value + '%'; }
        scale.oninput = showScale;
        $('#reset-scale').onclick = () => { scale.value = 100; showScale(); };
        async function artwork(file, width, height, max) {
          if (!file || !['image/png','image/jpeg'].includes(file.type) || file.size > 5_000_000)
            throw Error('Choose a PNG or JPEG under 5 MB.');
          const bitmap = await createImageBitmap(file);
          const canvas = document.createElement('canvas');
          try {
            canvas.width = width; canvas.height = height;
            const ctx = canvas.getContext('2d', {alpha:false});
            const scale = Math.max(width / bitmap.width, height / bitmap.height);
            ctx.drawImage(bitmap, (width - bitmap.width * scale) / 2, (height - bitmap.height * scale) / 2,
              bitmap.width * scale, bitmap.height * scale);
            for (const quality of [.8,.64,.48,.32,.16]) {
              const result = canvas.toDataURL('image/jpeg', quality);
              if (result.length <= max) return result;
            }
            throw Error('That image is too detailed. Select a simpler picture.');
          } finally { bitmap.close(); }
        }
        function add(item) {
          if (rows.size >= 12) return;
          const row = $('template').content.firstElementChild.cloneNode(true);
          const field = name => row.querySelector('[name="' + name + '"]');
          row.querySelector('legend').textContent = item.name || 'Custom launcher';
          for (const name of ['name','path','gameProcess','coverPath','iconPath']) field(name).value = item[name] || '';
          field('edition').value = item.edition || 'retail';
          field('args').value = (item.arguments || []).join('\n');
          for (const [name, width, height, max] of [['cover',80,45,2600],['icon',28,28,1100]]) {
            field(name).onchange = async () => {
              if (!field(name).files.length) return;
              const file = field(name).files[0];
              busy.add(field(name));
              try { item[name] = await artwork(file, width, height, max); field(name + 'Path').value = ''; status.textContent = 'Artwork ready to save.'; }
              catch (error) { status.textContent = error.message; field(name).value = ''; }
              finally { busy.delete(field(name)); }
            };
          }
          row.querySelector('[data-reset-art]').onclick = () => {
            for (const name of ['cover','icon']) { delete item[name]; field(name).value = ''; field(name + 'Path').value = ''; }
          };
          row.querySelector('fieldset > button').onclick = () => { rows.delete(row); row.remove(); };
          rows.set(row, () => ({...item,name:field('name').value.trim(),path:field('path').value.trim().replace(/^"(.*)"$/, '$1'),
            gameProcess:field('gameProcess').value.trim(),edition:field('edition').value,
            coverPath:field('coverPath').value.trim().replace(/^"(.*)"$/, '$1') || null,
            iconPath:field('iconPath').value.trim().replace(/^"(.*)"$/, '$1') || null,
            arguments:field('args').value.split('\n').filter(Boolean)}));
          $('#entries').append(row);
        }
        $('#add').onclick = () => add({});
        form.onsubmit = async event => {
          event.preventDefault();
          if (busy.size) { status.textContent = 'Wait for artwork to finish loading.'; return; }
          status.textContent = 'Saving…';
          try {
            const launchers = Array.from(rows.values(), get => get()).filter(entry => entry.path);
            const response = await fetch('values', {method:'POST',headers,body:JSON.stringify({
              launchers,input:$('#input').checked,icons:$('#icons').checked,railSide:$('#rail').value,textScale:Number(scale.value)})});
            status.textContent = await response.text();
            if (response.ok) form.hidden = true;
          } catch { status.textContent = 'The local settings session has closed. Open SpellBox Settings again.'; }
        };
        fetch('values',{headers}).then(response => {
          if (!response.ok) throw Error();
          return response.json();
        }).then(values => {
          $('#input').checked = values.input;
          $('#icons').checked = values.icons;
          $('#rail').value = values.railSide === 'left' ? 'left' : 'right';
          scale.value = values.textScale || 100;
          showScale();
          values.launchers.forEach(add);
          for (const edition of ['retail','classic','forever']) {
            const name = 'WoW ' + edition[0].toUpperCase() + edition.slice(1);
            if (!values.launchers.some(item => item.name.toLowerCase() === name.toLowerCase())) add({name,edition});
          }
          form.hidden = false;
          status.textContent = '';
        }).catch(() => {status.textContent = 'Start PhoneBox and install the widget, then open SpellBox Settings again.';});
        </script></html>
        """;
}
