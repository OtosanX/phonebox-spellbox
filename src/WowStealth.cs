namespace PhoneBox.Wow;

internal readonly record struct WowFormState(bool? Stealth, int? Form);

/// <summary>Reads only the add-on's visible corner indicator and discards the sampled region.</summary>
internal static class WowStealth
{
    private const int SampleWidth = 104;
    private const int SampleHeight = 96;

    internal static WowFormState Read(nint window)
    {
        if (window == 0 || GetForegroundWindow() != window || !GetClientRect(window, out var rect)
            || rect.Right < SampleWidth || rect.Bottom < SampleHeight) return default;
        var origin = new Point();
        if (!ClientToScreen(window, ref origin)) return default;
        try
        {
            using var sample = new System.Drawing.Bitmap(SampleWidth, SampleHeight, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using var graphics = System.Drawing.Graphics.FromImage(sample);
            graphics.CopyFromScreen(origin.X, origin.Y, 0, 0, sample.Size);
            if (GetForegroundWindow() != window) return default;
            return Decode((x, y) => sample.GetPixel(x, y).ToArgb());
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or ArgumentException)
        {
            return default;
        }
    }

    internal static WowFormState Decode(Func<int, int, int> pixel)
    {
        for (var y = 1; y < SampleHeight - 2; y += 2)
        for (var x = 1; x < 24; x += 2)
        {
            var first = pixel(x, y);
            var marker = Marker(first);
            if (marker == 0) continue;
            for (var width = 5; width <= 16; width++)
            {
                if (!Magenta(pixel(x + width, y))) continue;
                var middle = x + width / 2;
                var state = StealthState(pixel(middle + width * 2, y));
                if (state is null || Marker(pixel(x, y + 2)) != marker ||
                    !Magenta(pixel(middle + width, y)) || !Magenta(pixel(middle + width, y + 2)) ||
                    state != StealthState(pixel(middle + width * 2, y + 2))) continue;
                int? ReadForm(int row) => marker switch
                {
                    3 => DecodeBits(pixel(middle + width * 3, row), pixel(middle + width * 4, row)),
                    2 => DecodeForm(pixel(middle + width * 3, row), Green(first) >= 117),
                    _ => null,
                };
                var form = ReadForm(y);
                return new(state, form == ReadForm(y + 2) ? form : null);
            }
        }
        return default;
    }

    private static int Marker(int pixel) =>
        Red(pixel) >= 175 && Green(pixel) >= 160 && Blue(pixel) < 85 ? 3 :
        Red(pixel) < 90 && Blue(pixel) >= 190 && Green(pixel) is >= 40 and < 170 ? 2 :
        Red(pixel) < 90 && Blue(pixel) >= 190 && Green(pixel) >= 170 ? 1 : 0;

    private static bool Magenta(int pixel) => Red(pixel) >= 155 && Green(pixel) < 100 && Blue(pixel) >= 172;

    private static bool? StealthState(int pixel) =>
        Green(pixel) >= 165 && Red(pixel) < 112 && Blue(pixel) < 150 ? true :
        Red(pixel) >= 205 && Red(pixel) - Green(pixel) >= 35 && Green(pixel) >= 55 && Blue(pixel) < 105 ? false : null;

    private static int? DecodeBits(int low, int high)
    {
        static int? Swatch(int color)
        {
            static int Bit(int channel) => channel <= 48 ? 0 : channel >= 180 ? 1 : -1;
            var r = Bit(Red(color));
            var g = Bit(Green(color));
            var b = Bit(Blue(color));
            return r < 0 || g < 0 || b < 0 ? null : r + 2 * g + 4 * b;
        }
        if (Swatch(low) is not int lower || Swatch(high) is not int upper) return null;
        var form = lower + 8 * upper;
        return form == 63 ? null : form; // Two white swatches mean the game did not expose a form.
    }

    private static int? DecodeForm(int argb, bool boosted)
    {
        int Digit(int value)
        {
            // The old palette can clip its highest values on boosted displays.
            if (boosted)
                return value is >= 0 and <= 29 ? 0 : Math.Abs(value - 94) <= 21 ? 1 :
                    Math.Abs(value - 181) <= 20 ? 2 : -1;
            var digit = value / 48;
            return digit <= 4 && Math.Abs(value - (24 + digit * 48)) <= 17 ? digit : -1;
        }
        var red = Digit((argb >> 16) & 255);
        var green = Digit((argb >> 8) & 255);
        var blue = Digit(argb & 255);
        var form = red + 5 * green + 25 * blue;
        return red >= 0 && green >= 0 && blue >= 0 && form <= 64 ? form : null;
    }

    private static int Red(int pixel) => (pixel >> 16) & 255;
    private static int Green(int pixel) => (pixel >> 8) & 255;
    private static int Blue(int pixel) => pixel & 255;

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ClientToScreen(nint window, ref Point point);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out Rect rect);
}
