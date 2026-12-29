using SkiaSharp;

namespace UWUVCI.Mac.Services;

/// <summary>
/// Shapes pictures to the exact size of a Wii U menu image, because the injector stretches whatever it
/// is given. Also draws an image from the game name when no artwork exists.
/// </summary>
public static class ArtComposer
{
    private const int MaxSourceSide = 8192;

    /// <summary>Fills the whole frame, cropping what does not fit (no bars). Null for unreadable images.</summary>
    public static byte[]? Cover(byte[] source, int width, int height) => Place(source, width, height, Math.Max);

    /// <summary>Shows the whole picture on a transparent frame. Null for unreadable images.</summary>
    public static byte[]? Fit(byte[] source, int width, int height) => Place(source, width, height, Math.Min);

    /// <summary>The whole picture stretched to 400 x 300, the 4:3 a 256 x 224 SNES screen was shown at. Null for unreadable images.</summary>
    public static byte[]? As4By3(byte[] source)
    {
        using var image = SKImage.FromEncodedData(source);
        if (image is null || image.Width > MaxSourceSide || image.Height > MaxSourceSide) return null;
        using var surface = SKSurface.Create(new SKImageInfo(400, 300));
        surface.Canvas.DrawImage(image, SKRect.Create(400, 300), new SKSamplingOptions(SKCubicResampler.Mitchell));
        return Png(surface);
    }

    /// <summary>A plain card with the game name, one line per <c>|</c> part.</summary>
    public static byte[] Placeholder(string name, int width, int height)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        surface.Canvas.Clear(new SKColor(0x1E, 0x2A, 0x44));
        var lines = name.Split('|', StringSplitOptions.RemoveEmptyEntries);
        using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var font = new SKFont(SKTypeface.Default, height / (lines.Length * 2.5f));
        var widest = lines.Select(l => font.MeasureText(l)).DefaultIfEmpty(0).Max();
        if (widest > width * 0.9f) font.Size *= width * 0.9f / widest;
        var y = (height - lines.Length * font.Spacing) / 2 - font.Metrics.Ascent;
        foreach (var line in lines)
        {
            surface.Canvas.DrawText(line, width / 2f, y, SKTextAlign.Center, font, paint);
            y += font.Spacing;
        }
        return Png(surface);
    }

    // The Virtual Console template of the N64: the TV screen is the frame the Windows app uses (the picture goes in the white box on
    // the left, the name and the players beside it), and the icon keeps the bands that every official icon shares.
    private static readonly SKRect TvPicture = SKRect.Create(131, 249, 400, 300);
    private const float TvPictureRadius = 14;
    private const int IconTop = 9, IconBottom = 101;

    /// <summary>
    /// The 1280 x 720 TV screen of a game that has no official one, inside the Virtual Console template: its picture in the box, its name
    /// and the number of players. Null for an unreadable picture.
    /// </summary>
    /// <param name="picture">The game's picture (a title screen, a snapshot or a box).</param>
    /// <param name="name">Menu name, one line per <c>|</c> part.</param>
    /// <param name="players">Number of players, 0 when not known (the line is left out).</param>
    /// <param name="frame">Another console's template with the same picture box, or null for the N64's.</param>
    public static byte[]? VcTv(byte[] picture, string name, int players, byte[]? frame = null)
    {
        using var shot = SKImage.FromEncodedData(picture);
        using var template = frame is null ? Resource("vc-tv-n64.png") : SKImage.FromEncodedData(frame);
        if (shot is null || shot.Width > MaxSourceSide || shot.Height > MaxSourceSide || template is null) return null;
        using var surface = SKSurface.Create(new SKImageInfo(1280, 720));
        var canvas = surface.Canvas;
        canvas.DrawImage(template, 0, 0);

        // A picture that is not 4:3 (a box) is shown whole on black rather than cut.
        var box = SKRect.Inflate(TvPicture, 1, 1);
        canvas.Save();
        canvas.ClipRoundRect(new SKRoundRect(box, TvPictureRadius + 1), antialias: true);
        bool wide = Math.Abs((float)shot.Width / shot.Height - 4f / 3) < 0.12f;
        if (!wide) canvas.DrawRect(box, new SKPaint { Color = SKColors.Black });
        var scale = wide ? Math.Max(box.Width / shot.Width, box.Height / shot.Height) : Math.Min(box.Width / shot.Width, box.Height / shot.Height);
        var (w, h) = (shot.Width * scale, shot.Height * scale);
        canvas.DrawImage(shot, SKRect.Create(box.MidX - w / 2, box.MidY - h / 2, w, h), new SKSamplingOptions(SKCubicResampler.Mitchell));
        canvas.Restore();

        DrawName(canvas, name, 588, 376, 612);
        if (players > 0)
            DrawText(canvas, "Players: " + (players == 1 ? "1" : $"1-{Math.Min(players, 4)}"), 593, 534, 38, 612);
        return Png(surface);
    }

    /// <summary>
    /// The 128 x 128 menu icon of a game that has no official one: its picture between the bands every official icon has,
    /// the "Virtual Console" strip at the bottom. Null for an unreadable picture.
    /// </summary>
    public static byte[]? VcIcon(byte[] picture)
    {
        using var shot = SKImage.FromEncodedData(picture);
        using var frame = Resource("vc-icon-frame.png");
        if (shot is null || shot.Width > MaxSourceSide || shot.Height > MaxSourceSide || frame is null) return null;
        using var surface = SKSurface.Create(new SKImageInfo(128, 128));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Black);
        var area = SKRect.Create(0, IconTop, 128, IconBottom - IconTop);
        var scale = Math.Max(area.Width / shot.Width, area.Height / shot.Height);
        var (w, h) = (shot.Width * scale, shot.Height * scale);
        canvas.Save();
        canvas.ClipRect(area);
        canvas.DrawImage(shot, SKRect.Create(area.MidX - w / 2, area.MidY - h / 2, w, h), new SKSamplingOptions(SKCubicResampler.Mitchell));
        canvas.Restore();
        canvas.DrawImage(frame, 0, 0);
        return Png(surface);
    }

    private static SKImage? Resource(string name)
    {
        using var stream = typeof(ArtComposer).Assembly.GetManifestResourceStream(name);
        return stream is null ? null : SKImage.FromEncodedData(stream);
    }

    // One or two lines at the size that fits the room beside the picture, centred on the line y.
    private static void DrawName(SKCanvas canvas, string name, float x, float centerY, float room)
    {
        var lines = name.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToList();
        if (lines.Count == 1 && Measure(lines[0], 46) > room && lines[0].Contains(' '))
        {
            // Too long for one line: break at the space nearest to the middle.
            var text = lines[0];
            var cut = Enumerable.Range(0, text.Length).Where(i => text[i] == ' ').OrderBy(i => Math.Abs(i - text.Length / 2)).First();
            lines = [text[..cut], text[(cut + 1)..]];
        }
        var size = lines.Count > 1 ? 42f : 48f;
        var widest = lines.Select(l => Measure(l, size)).DefaultIfEmpty(0).Max();
        if (widest > room) size = Math.Max(26, size * room / widest);
        var lineHeight = size * 1.2f;
        var top = centerY - (lines.Count - 1) * lineHeight / 2;
        for (int i = 0; i < lines.Count; i++) DrawText(canvas, lines[i], x, top + i * lineHeight + size * 0.35f, size, room);
    }

    private static float Measure(string text, float size)
    {
        using var font = new SKFont(Face(), size);
        return font.MeasureText(text);
    }

    // Dark letters with a light halo, as on the official screens.
    private static void DrawText(SKCanvas canvas, string text, float x, float baseline, float size, float room)
    {
        using var font = new SKFont(Face(), size);
        if (font.MeasureText(text) > room) font.Size = size * room / font.MeasureText(text);
        using var halo = new SKPaint { Color = new SKColor(255, 255, 255, 170), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 5, StrokeJoin = SKStrokeJoin.Round };
        using var ink = new SKPaint { Color = new SKColor(0x1C, 0x1C, 0x1C), IsAntialias = true };
        canvas.DrawText(text, x, baseline, SKTextAlign.Left, font, halo);
        canvas.DrawText(text, x, baseline, SKTextAlign.Left, font, ink);
    }

    private static SKTypeface Face() =>
        SKTypeface.FromFamilyName("Helvetica Neue", new SKFontStyle(600, 5, SKFontStyleSlant.Upright))
        ?? SKTypeface.FromFamilyName("Helvetica", SKFontStyle.Bold) ?? SKTypeface.Default;

    private static byte[]? Place(byte[] source, int width, int height, Func<float, float, float> scaleOf)
    {
        using var image = SKImage.FromEncodedData(source);
        if (image is null || image.Width > MaxSourceSide || image.Height > MaxSourceSide) return null;
        var scale = scaleOf((float)width / image.Width, (float)height / image.Height);
        var (w, h) = (image.Width * scale, image.Height * scale);
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.DrawImage(image, SKRect.Create((width - w) / 2, (height - h) / 2, w, h),
            new SKSamplingOptions(SKCubicResampler.Mitchell));
        return Png(surface);
    }

    private static byte[] Png(SKSurface surface)
    {
        using var snapshot = surface.Snapshot();
        using var data = snapshot.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
