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
