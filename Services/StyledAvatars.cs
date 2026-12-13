using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace MegaSkins.Services;

/// <summary>
/// Flat pixel-art avatar styles built from the front of the skin: Mini (big-head chibi) and Drops
/// (oversized head with a visible side, squashed body). Both honour the second-layer toggles.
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

    /// <summary>Chibi: full-size head on a half-size body (torso 4x6, arms 2x6, legs 2x4).</summary>
    public static Image<Rgba32> Mini(Image<Rgba32> skin, int size, bool slim, Tiny3DRenderer.Options opt)
    {
        using var full = ComposeFront(skin, slim, opt);
        var canvas = new Image<Rgba32>(10, 20);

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

        return ToSquare(canvas, size);
    }

    /// <summary>
    /// Mojang-drop style: an oversized head turned slightly so its left side shows, a squashed torso, legs and arms
    /// peeking out beneath it. Built on a half-pixel grid (2 cells per skin pixel) and scaled with nearest neighbour.
    /// </summary>
    public static Image<Rgba32> Drops(Image<Rgba32> skin, int size, bool slim, Tiny3DRenderer.Options opt)
    {
        using var full = ComposeFront(skin, slim, opt);
        var legacy = skin.Height <= 32;
        var aw = slim ? 3 : 4;
        var canvas = new Image<Rgba32>(28, 29);

        // Draws a crop of any image stretched to w x h cells, optionally darkened (side faces).
        void Put(Image<Rgba32> src, Rectangle r, int dx, int dy, int w, int h, double shade = 1, bool flip = false)
        {
            using var piece = src.Clone(c =>
            {
                c.Crop(r);
                if (flip) c.Flip(FlipMode.Horizontal);
                c.Resize(new ResizeOptions { Size = new Size(w, h), Sampler = KnownResamplers.NearestNeighbor, Mode = ResizeMode.Stretch });
            });
            if (shade != 1)
                for (var y = 0; y < piece.Height; y++)
                    for (var x = 0; x < piece.Width; x++)
                    {
                        var p = piece[x, y];
                        piece[x, y] = new Rgba32(C(p.R * shade), C(p.G * shade), C(p.B * shade), p.A);
                    }
            canvas.Mutate(c => c.DrawImage(piece, new Point(dx, dy), 1f));
        }

        // Layered side face: base region plus its overlay, honouring the toggle.
        Image<Rgba32> Side(Rectangle baseR, Rectangle? overR, bool flip = false)
        {
            var img = new Image<Rgba32>(baseR.Width, baseR.Height);
            void Blit(Rectangle r)
            {
                if (r.Right > skin.Width || r.Bottom > skin.Height) return;
                using var piece = skin.Clone(c => c.Crop(r));
                img.Mutate(c => c.DrawImage(piece, new Point(0, 0), 1f));
            }
            Blit(baseR);
            if (overR is { } o) Blit(o);
            if (flip) img.Mutate(c => c.Flip(FlipMode.Horizontal));
            return img;
        }

        var hatOn = opt.Hat && !HatFullyOpaque(skin);
        using var headSide = Side(new Rectangle(16, 8, 8, 8), hatOn ? new Rectangle(48, 8, 8, 8) : null);

        Image<Rgba32> armSide;
        if (legacy)
            armSide = Side(new Rectangle(40, 20, 4, 12), null, flip: true);
        else
            armSide = Side(new Rectangle(36 + aw, 52, 4, 12), opt.LeftSleeve ? new Rectangle(52 + aw, 52, 4, 12) : null);

        // Back to front: legs, torso, arms, head.
        Put(full, new Rectangle(4, 20, 8, 12), 5, 23, 14, 5);
        Put(full, new Rectangle(4, 8, 8, 12), 4, 18, 14, 6);
        Put(full, new Rectangle(slim ? 1 : 0, 8, aw, 12), 1, 19, 3, 5);
        Put(armSide, new Rectangle(0, 0, 4, 12), 17, 19, 8, 6, 0.8);
        armSide.Dispose();
        Put(full, new Rectangle(4, 0, 8, 8), 1, 0, 16, 18);
        Put(headSide, new Rectangle(0, 0, 8, 8), 17, 0, 9, 18, 0.8);

        // Breathing room around the figure, like the reference drops avatars.
        var padded = new Image<Rgba32>(44, 44);
        padded.Mutate(c => c.DrawImage(canvas, new Point(7, 8), 1f));
        canvas.Dispose();
        return ToSquare(padded, size);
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
