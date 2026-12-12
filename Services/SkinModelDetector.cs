using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace MegaSkins.Services;

/// <summary>Infers the slim (3px arm) model from the texture itself.</summary>
public static class SkinModelDetector
{
    /// <summary>
    /// A 64x64 slim skin leaves the 4th arm column empty: x=54..55 (right arm, y=20..31)
    /// and x=46..47 (left arm, y=52..63) are fully transparent. Legacy 64x32 skins are always classic.
    /// </summary>
    public static bool LooksSlim(Image<Rgba32> skin)
    {
        if (skin.Width != 64 || skin.Height != 64)
            return false;

        return RegionTransparent(skin, 54, 20, 2, 12) && RegionTransparent(skin, 46, 52, 2, 12);
    }

    /// <summary>Parses "slim", "classic" or "auto"/empty. Returns null for auto, throws nothing for junk.</summary>
    public static bool? ParseOverride(string? model) => model?.Trim().ToLowerInvariant() switch
    {
        "slim" or "alex" => true,
        "classic" or "default" or "steve" => false,
        _ => null
    };

    private static bool RegionTransparent(Image<Rgba32> img, int x, int y, int w, int h)
    {
        for (var yy = y; yy < y + h; yy++)
            for (var xx = x; xx < x + w; xx++)
                if (img[xx, yy].A != 0)
                    return false;
        return true;
    }
}
