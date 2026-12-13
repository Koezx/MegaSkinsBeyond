using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace MegaSkins.Services;

/// <summary>
/// Flat pixel-art avatar styles built from the front of the skin: Mini (big-head chibi) and Drops
/// (chunky, bevel-shaded full body with a drop shadow). Both honour the second-layer toggles.
/// </summary>
public static class StyledAvatars
{
    /// <summary>Front view of the whole player on a 16x32 canvas, with per-part second layers.</summary>
    public static Image<Rgba32> ComposeFront(Image<Rgba32> skin, bool slim, Tiny3DRenderer.Options opt)
    {
        var canvas = new Image<Rgba32>(16, 32);
        var legacy = skin.Height <= 32;
        var aw = slim ? 3 : 4;

        void Draw(int sx, int sy, int w, int h, int dx, int dy, bool flip = false)
        {
            if (sx + w > skin.Width || sy + h > skin.Height) return;
            using var piece = skin.Clone(c => { c.Crop(new Rectangle(sx, sy, w, h)); if (flip) c.Flip(FlipMode.Horizontal); });
            canvas.Mutate(c => c.DrawImage(piece, new Point(dx, dy), 1f));
        }

        Draw(8, 8, 8, 8, 4, 0);
        if (opt.Hat && !HatFullyOpaque(skin)) Draw(40, 8, 8, 8, 4, 0);

        Draw(20, 20, 8, 12, 4, 8);
        if (!legacy && opt.Jacket) Draw(20, 36, 8, 12, 4, 8);

        // Player's right limbs sit on the left of a front view.
        Draw(44, 20, aw, 12, slim ? 1 : 0, 8);
        if (!legacy && opt.RightSleeve) Draw(44, 36, aw, 12, slim ? 1 : 0, 8);
        if (legacy) Draw(44, 20, aw, 12, 12, 8, flip: true);
        else
        {
            Draw(36, 52, aw, 12, 12, 8);
            if (opt.LeftSleeve) Draw(52, 52, aw, 12, 12, 8);
        }

        Draw(4, 20, 4, 12, 4, 20);
        if (!legacy && opt.RightPants) Draw(4, 36, 4, 12, 4, 20);
        if (legacy) Draw(4, 20, 4, 12, 8, 20, flip: true);
        else
        {
            Draw(20, 52, 4, 12, 8, 20);
            if (opt.LeftPants) Draw(4, 52, 4, 12, 8, 20);
        }
        return canvas;
    }

    /// <summary>Chibi: full-size head on a half-size body (torso 4x6, arms 2x6, legs 2x4), optional outline.</summary>
    public static Image<Rgba32> Mini(Image<Rgba32> skin, int size, bool slim, Tiny3DRenderer.Options opt, Rgba32? outline)
    {
        using var full = ComposeFront(skin, slim, opt);
        var canvas = new Image<Rgba32>(10, 20); // 1px padding for the outline

        void Put(Rectangle src, int w, int h, int dx, int dy)
        {
            using var piece = full.Clone(c => c.Crop(src).Resize(new ResizeOptions { Size = new Size(w, h), Sampler = KnownResamplers.Box, Mode = ResizeMode.Stretch }));
            canvas.Mutate(c => c.DrawImage(piece, new Point(dx, dy), 1f));
        }

        Put(new Rectangle(4, 0, 8, 8), 8, 8, 1, 1);
        Put(new Rectangle(4, 8, 8, 12), 4, 6, 3, 9);
        Put(new Rectangle(slim ? 1 : 0, 8, slim ? 3 : 4, 12), 2, 6, 1, 9);
        Put(new Rectangle(12, 8, slim ? 3 : 4, 12), 2, 6, 7, 9);
        Put(new Rectangle(4, 20, 4, 12), 2, 4, 3, 15);
        Put(new Rectangle(8, 20, 4, 12), 2, 4, 5, 15);

        if (outline is { } o) Outline(canvas, o);
        return ToSquare(canvas, size);
    }

    /// <summary>Chunky full-body figure: bevel-shaded edges, light from the top left, outline and drop shadow.</summary>
    public static Image<Rgba32> Drops(Image<Rgba32> skin, int size, bool slim, Tiny3DRenderer.Options opt, Rgba32? outline, bool shadow)
    {
        using var full = ComposeFront(skin, slim, opt);
        const int W = 16, H = 32;
        var shaded = new Image<Rgba32>(W, H);
        bool Solid(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && full[x, y].A > 0;

        for (var y = 0; y < H; y++)
        {
            for (var x = 0; x < W; x++)
            {
                var p = full[x, y];
                if (p.A == 0) continue;
                var k = 1.08 - 0.22 * (x / (double)W * 0.6 + y / (double)H * 0.4) * 2;
                if (!Solid(x + 1, y)) k *= 0.82;
                if (!Solid(x, y + 1)) k *= 0.82;
                if (!Solid(x - 1, y)) k *= 1.12;
                if (!Solid(x, y - 1)) k *= 1.12;
                shaded[x, y] = new Rgba32(C(p.R * k), C(p.G * k), C(p.B * k), p.A);
            }
        }

        // 1px padding for the outline, a little room under the feet for the shadow.
        var canvas = new Image<Rgba32>(W + 4, H + 6);
        if (shadow)
        {
            double cx = (W + 4) / 2.0, cy = H + 3.5;
            for (var y = 0; y < canvas.Height; y++)
                for (var x = 0; x < canvas.Width; x++)
                {
                    var d = Math.Pow((x + 0.5 - cx) / 7.5, 2) + Math.Pow((y + 0.5 - cy) / 1.8, 2);
                    if (d <= 1) canvas[x, y] = new Rgba32(0, 0, 0, (byte)(90 * (1 - d * 0.5)));
                }
        }
        canvas.Mutate(c => c.DrawImage(shaded, new Point(2, 2), 1f));
        shaded.Dispose();
        if (outline is { } o) Outline(canvas, o, skipShadow: true);
        return ToSquare(canvas, size);
    }

    /// <summary>Paints transparent pixels that touch an opaque one (4-neighbourhood) with the outline colour.</summary>
    private static void Outline(Image<Rgba32> img, Rgba32 color, bool skipShadow = false)
    {
        var src = img.Clone();
        bool Opaque(int x, int y) => x >= 0 && y >= 0 && x < src.Width && y < src.Height && src[x, y].A >= (skipShadow ? 200 : 1);
        for (var y = 0; y < img.Height; y++)
            for (var x = 0; x < img.Width; x++)
            {
                if (Opaque(x, y)) continue;
                if (Opaque(x - 1, y) || Opaque(x + 1, y) || Opaque(x, y - 1) || Opaque(x, y + 1))
                    img[x, y] = color;
            }
        src.Dispose();
    }

    private static Image<Rgba32> ToSquare(Image<Rgba32> art, int size)
    {
        var side = Math.Max(art.Width, art.Height);
        var sq = new Image<Rgba32>(side, side);
        sq.Mutate(c => c.DrawImage(art, new Point((side - art.Width) / 2, (side - art.Height) / 2), 1f));
        art.Dispose();
        sq.Mutate(c => c.Resize(new ResizeOptions { Size = new Size(size, size), Sampler = KnownResamplers.NearestNeighbor }));
        return sq;
    }

    private static byte C(double v) => (byte)Math.Clamp(v, 0, 255);

    private static bool HatFullyOpaque(Image<Rgba32> skin)
    {
        for (var y = 8; y < 16; y++)
            for (var x = 40; x < 48; x++)
                if (x >= skin.Width || y >= skin.Height || skin[x, y].A != 255) return false;
        return true;
    }
}
