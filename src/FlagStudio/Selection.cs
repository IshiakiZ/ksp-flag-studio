using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// What is selected on the flag: how much of each of its points (512 by 320, the top row first, 0 to 255), or nothing
    /// selected, when everything may be painted. While something is, the brush, the line, the fill and the rest paint only there.
    /// Made with a box, an oval, a lasso, the wand or by colour, each new, added to what is selected (Shift), taken from it
    /// (Alt), or only where it and what is selected meet (Shift and Alt), as a paint program's selection tools.
    /// </summary>
    static class Selection
    {
        public const int W = Strokes.W, H = Strokes.H;
        public enum Shape { Box, Oval, Lasso, Wand, Colour }
        public enum How { New, Add, Take, Within }

        static byte[] mask;
        public static int version;
        public static bool Any => mask != null;
        public static byte[] Mask => mask;

        public static void None()
        {
            mask = null;
            version++;
        }

        /// <summary>What is selected now, in place of what was (how much of each point, 0 to 255).</summary>
        public static void Replace(byte[] shape) => Put(shape, How.New);

        public static void All()
        {
            mask = new byte[W * H];
            for (int i = 0; i < mask.Length; i++) mask[i] = 255;
            version++;
        }

        /// <summary>What was not selected is, and what was is not (nothing selected: nothing changes).</summary>
        public static void Invert()
        {
            if (mask == null) return;
            var now = new byte[W * H];
            for (int i = 0; i < now.Length; i++) now[i] = (byte)(255 - mask[i]);
            Put(now, How.New);
        }

        /// <summary>How much of a point (in the selection's points, from the top left) is selected, 0 to 1: all, with nothing selected.</summary>
        public static float At(float x, float y)
        {
            if (mask == null) return 1f;
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            if (ix < 0 || iy < 0 || ix >= W || iy >= H) return 0f;
            return mask[iy * W + ix] / 255f;
        }

        /// <summary>A box, from corner to corner (in the selection's points), its edges' points as much in it as they are.</summary>
        public static void Box(Vector2 a, Vector2 b, How how)
        {
            float x0 = Math.Min(a.x, b.x), x1 = Math.Max(a.x, b.x), y0 = Math.Min(a.y, b.y), y1 = Math.Max(a.y, b.y);
            var shape = new byte[W * H];
            for (int y = Math.Max(0, (int)y0); y < Math.Min(H, (int)Math.Ceiling(y1)); y++)
            {
                float cy = Mathf.Clamp01(Math.Min(y + 1f, y1) - Math.Max((float)y, y0));
                for (int x = Math.Max(0, (int)x0); x < Math.Min(W, (int)Math.Ceiling(x1)); x++)
                {
                    float cx = Mathf.Clamp01(Math.Min(x + 1f, x1) - Math.Max((float)x, x0));
                    shape[y * W + x] = (byte)Mathf.RoundToInt(cx * cy * 255f);
                }
            }
            Put(shape, how);
        }

        /// <summary>An oval within a box, from corner to corner.</summary>
        public static void Oval(Vector2 a, Vector2 b, How how)
        {
            float cx = (a.x + b.x) * 0.5f, cy = (a.y + b.y) * 0.5f;
            float rx = Math.Max(0.5f, Math.Abs(b.x - a.x) * 0.5f), ry = Math.Max(0.5f, Math.Abs(b.y - a.y) * 0.5f);
            var shape = new byte[W * H];
            for (int y = Math.Max(0, (int)(cy - ry - 1)); y < Math.Min(H, (int)Math.Ceiling(cy + ry + 1)); y++)
                for (int x = Math.Max(0, (int)(cx - rx - 1)); x < Math.Min(W, (int)Math.Ceiling(cx + rx + 1)); x++)
                {
                    float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    // (half a point either side of the edge, near enough)
                    float c = Mathf.Clamp01((1f - d) * Math.Min(rx, ry) + 0.5f);
                    shape[y * W + x] = (byte)Mathf.RoundToInt(c * 255f);
                }
            Put(shape, how);
        }

        /// <summary>The inside of a line drawn round it (closed from its end back to its start): each point's middle in it or not.</summary>
        public static void Lasso(List<Vector2> points, How how)
        {
            if (points.Count < 3) return;
            var shape = new byte[W * H];
            var crossings = new List<float>();
            for (int y = 0; y < H; y++)
            {
                float py = y + 0.5f;
                crossings.Clear();
                for (int i = 0; i < points.Count; i++)
                {
                    Vector2 p = points[i], q = points[(i + 1) % points.Count];
                    if ((p.y <= py && q.y > py) || (q.y <= py && p.y > py))
                        crossings.Add(p.x + (py - p.y) / (q.y - p.y) * (q.x - p.x));
                }
                crossings.Sort();
                for (int k = 0; k + 1 < crossings.Count; k += 2)
                {
                    int from = Math.Max(0, (int)Math.Ceiling(crossings[k] - 0.5f)), to = Math.Min(W - 1, (int)Math.Floor(crossings[k + 1] - 0.5f));
                    for (int x = from; x <= to; x++) shape[y * W + x] = 255;
                }
            }
            Put(shape, how);
        }

        /// <summary>The wand: every point joined to the one clicked whose colour is near enough its own (`cover` from Strokes.Region,
        /// a field fw by fh, the top row first), stretched to the selection's points. Also what a layer has painted (from
        /// Strokes.Covers).</summary>
        public static void Wand(float[] cover, int fw, int fh, How how)
        {
            var shape = new byte[W * H];
            for (int y = 0; y < H; y++)
            {
                int sy = Math.Min(fh - 1, y * fh / H);
                for (int x = 0; x < W; x++)
                {
                    int sx = Math.Min(fw - 1, x * fw / W);
                    shape[y * W + x] = (byte)Mathf.RoundToInt(Mathf.Clamp01(cover[sy * fw + sx]) * 255f);
                }
            }
            Put(shape, how);
        }

        // ---- by colour

        /// <summary>What a selection by colour takes, as a paint program's Color Range: the colour clicked; the reds, yellows,
        /// greens, cyans, blues or magentas; or the highlights, midtones or shadows.</summary>
        public enum Range { Clicked, Reds, Yellows, Greens, Cyans, Blues, Magentas, Highlights, Midtones, Shadows }

        /// <summary>What the selection by colour takes now.</summary>
        public static Range range;
        /// <summary>How far past what it takes wholly a point is still selected in part, the less the further (in levels of
        /// 255: its red, green, blue or clearness, the furthest of them, or its lightness), nothing at that far; 0, only what
        /// it takes wholly.</summary>
        public static float fuzziness = 40f;
        /// <summary>The lightness the highlights, midtones or shadows take wholly, from and to (in levels of 255).</summary>
        public static float rangeFrom = 192f, rangeTo = 255f;

        /// <summary>What the selection by colour takes chosen: the highlights, midtones or shadows each with the lightness it
        /// takes wholly at first (ours, a paint program publishing none: the brightest quarter, the middle quarter, the darkest
        /// quarter).</summary>
        public static void RangeChosen(Range r)
        {
            range = r;
            if (r == Range.Highlights) { rangeFrom = 192f; rangeTo = 255f; }
            else if (r == Range.Midtones) { rangeFrom = 96f; rangeTo = 160f; }
            else if (r == Range.Shadows) { rangeFrom = 0f; rangeTo = 64f; }
        }

        /// <summary>How much a selection by colour takes of each point of the flag as seen (its points fw by fh, rows from the
        /// bottom, red, green, blue and clearness), the top row first, as Wand takes it. With the colour clicked (`at`, in the
        /// flag's points from its top left): wholly where a point is that colour, the less the further it is from it (its red,
        /// green, blue or clearness, the furthest of them), nothing at `fuzz` or further. With one of the six colours: as much
        /// as a point is that colour, as the selective colour measures it (a red wholly, an orange half, a grey not at all).
        /// With the highlights, midtones or shadows: wholly where its lightness as the eye sees it (see Lightness) is from `from`
        /// to `to`, the less the further it is beyond, nothing at `fuzz` beyond. A clear point is taken only by a clear colour
        /// clicked. None for a click off the flag.</summary>
        public static float[] Ranged(byte[] seen, int fw, int fh, Vector2 at, Range r, float fuzz, float from, float to)
        {
            if (seen == null || fw <= 0 || fh <= 0 || seen.Length != fw * fh * 4) return null;
            int cr = 0, cg = 0, cb = 0, ca = 0;
            if (r == Range.Clicked)
            {
                int sx = (int)Math.Floor(at.x), sy = (int)Math.Floor(at.y);
                if (sx < 0 || sy < 0 || sx >= fw || sy >= fh) return null;
                int so = ((fh - 1 - sy) * fw + sx) * 4;
                cr = seen[so];
                cg = seen[so + 1];
                cb = seen[so + 2];
                ca = seen[so + 3];
            }
            float lo = Math.Min(from, to), hi = Math.Max(from, to);
            var cover = new float[fw * fh];
            for (int y = 0; y < fh; y++)
            {
                int o = (fh - 1 - y) * fw * 4;
                for (int x = 0; x < fw; x++, o += 4)
                {
                    float c;
                    if (r == Range.Clicked)
                    {
                        int d = Math.Max(Math.Max(Math.Abs(seen[o] - cr), Math.Abs(seen[o + 1] - cg)),
                            Math.Max(Math.Abs(seen[o + 2] - cb), Math.Abs(seen[o + 3] - ca)));
                        c = d == 0 ? 1f : fuzz <= 0f ? 0f : Math.Max(0f, 1f - d / fuzz);
                    }
                    else
                    {
                        float pr = seen[o] / 255f, pg = seen[o + 1] / 255f, pb = seen[o + 2] / 255f;
                        if (r < Range.Highlights) c = Adjust.PartOf(r - Range.Reds, pr, pg, pb);
                        else
                        {
                            float l = Lightness(seen[o], seen[o + 1], seen[o + 2]), beyond = Math.Max(lo - l, l - hi);
                            c = beyond <= 0f ? 1f : fuzz <= 0f ? 0f : Math.Max(0f, 1f - beyond / fuzz);
                        }
                        c *= seen[o + 3] / 255f;
                    }
                    cover[y * fw + x] = c;
                }
            }
            return cover;
        }

        // (sRGB's levels in linear light, for Lightness)
        static readonly float[] Linear = MakeLinear();

        static float[] MakeLinear()
        {
            var t = new float[256];
            for (int i = 0; i < 256; i++)
            {
                double c = i / 255.0;
                t[i] = (float)(c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4));
            }
            return t;
        }

        /// <summary>A colour's lightness as the eye sees it, in levels of 255: CIE L* (0 to 100, from how much light it gives,
        /// its red, green and blue in linear light) times 2.55, as a paint program's tonal ranges take a colour's lightness
        /// (a red or a grey of 128 in the middle, a blue darker, a yellow lighter).</summary>
        public static float Lightness(byte r, byte g, byte b)
        {
            double y = 0.2126 * Linear[r] + 0.7152 * Linear[g] + 0.0722 * Linear[b];
            double f = y > 216.0 / 24389.0 ? Math.Pow(y, 1.0 / 3.0) : (24389.0 / 27.0 * y + 16.0) / 116.0;
            return (float)((116.0 * f - 16.0) * 2.55);
        }

        /// <summary>What is selected and a new shape put together point by point (each 0 to 255), as a paint program puts them:
        /// added, a point goes as much of the way toward all as the new one has it selected; taken away, as much of the way
        /// toward nothing; where they meet, it is the one's share of the other (40 % taken from 50 % leaves 30 %; added, 70 %;
        /// both, 20 %). So a soft edge taken from itself is left a quarter selected at most, and added to itself is harder.</summary>
        static void Put(byte[] shape, How how)
        {
            if (how == How.New || mask == null)
            {
                if (how == How.Take) return;   // (taken from nothing selected: still nothing)
                mask = shape;
            }
            else
                for (int i = 0; i < mask.Length; i++) mask[i] = Mix(mask[i], shape[i], how);
            // (all taken away: nothing selected, and everything may be painted again)
            bool any = false;
            for (int i = 0; i < mask.Length && !any; i++) any = mask[i] > 0;
            if (!any) mask = null;
            version++;
        }

        /// <summary>A point as much selected as `was` has it and a new shape as much as `shape` does (each 0 to 255), put together:
        /// added, taken away, kept where they meet, or the new one in its place.</summary>
        static byte Mix(int was, int shape, How how) => (byte)(how == How.Add ? was + ((255 - was) * shape + 127) / 255
            : how == How.Within ? (was * shape + 127) / 255 : how == How.Take ? (was * (255 - shape) + 127) / 255 : shape);

        /// <summary>A kept selection made what is selected (turned about first, if so: what it does not select), new, added to what
        /// is, taken from it or met with it, as the tools put a shape; its own points left as they are.</summary>
        public static void Load(byte[] kept, bool turned, How how)
        {
            if (kept == null || kept.Length != W * H) return;
            var shape = new byte[W * H];
            for (int i = 0; i < shape.Length; i++) shape[i] = turned ? (byte)(255 - kept[i]) : kept[i];
            Put(shape, how);
        }

        /// <summary>What is selected put into a kept selection (none: nothing kept yet), as a paint program saves a selection into
        /// an alpha channel: in its place (New), added to it, taken from it, or kept where they meet, as the tools put them (nothing
        /// selected: as nothing). A new array, the kept one's own points left as they are.</summary>
        public static byte[] Into(byte[] kept, How how)
        {
            var now = new byte[W * H];
            bool has = kept != null && kept.Length == now.Length;
            for (int i = 0; i < now.Length; i++) now[i] = Mix(has ? kept[i] : 0, mask != null ? mask[i] : 0, how);
            return now;
        }

        /// <summary>The selection's edge softened over about this many points (a blur of it).</summary>
        public static void Feather(float radius)
        {
            if (mask == null || radius < 0.5f) return;
            var f = new float[W * H];
            for (int i = 0; i < f.Length; i++) f[i] = mask[i] / 255f;
            Soften(f, (int)Math.Round(radius));
            var now = new byte[W * H];
            for (int i = 0; i < now.Length; i++) now[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(f[i]) * 255f);
            Put(now, How.New);
        }

        /// <summary>A band along the selection's edge, this many points wide, inside it, on it or outside it (where: less than
        /// nothing, nothing, more): how much of each of the flag's points (W by H, the top row first) it covers, or none with
        /// nothing selected. The flag's own edge is an edge of what is selected there.</summary>
        public static float[] Edge(float width, int where)
        {
            if (mask == null || width <= 0f) return null;
            var inside = new bool[W * H];
            var outside = new bool[W * H];
            for (int i = 0; i < inside.Length; i++) { inside[i] = mask[i] >= 128; outside[i] = !inside[i]; }
            float[] toIn = DistanceTo(inside), toOut = DistanceTo(outside);
            float lo = where < 0 ? -width : where > 0 ? 0f : -width * 0.5f, hi = lo + width;
            var band = new float[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    // (how far the point's middle is from the edge, less than nothing inside: beyond the flag's edge is outside)
                    float s = inside[i] ? -(Math.Min(toOut[i], Math.Min(Math.Min(x + 1, W - x), Math.Min(y + 1, H - y))) - 0.5f) : toIn[i] - 0.5f;
                    band[i] = Mathf.Clamp01(Math.Min(s + 0.5f, hi) - Math.Max(s - 0.5f, lo));
                }
            return band;
        }

        /// <summary>How far each of the flag's points is from the nearest of these (W by H), in points; far where there are none.
        /// Felzenszwalb and Huttenlocher's distance transform: the least of the parabolas down each column, then along each row.</summary>
        static float[] DistanceTo(bool[] these)
        {
            const float far = 1e7f;
            int n = Math.Max(W, H);
            float[] f = new float[n], d = new float[n], z = new float[n + 1];
            int[] v = new int[n];
            var g = new float[W * H];
            for (int x = 0; x < W; x++)
            {
                for (int y = 0; y < H; y++) f[y] = these[y * W + x] ? 0f : far;
                Lowest(f, H, d, v, z);
                for (int y = 0; y < H; y++) g[y * W + x] = d[y];
            }
            for (int y = 0; y < H; y++)
            {
                Array.Copy(g, y * W, f, 0, W);
                Lowest(f, W, d, v, z);
                for (int x = 0; x < W; x++) g[y * W + x] = (float)Math.Sqrt(d[x]);
            }
            return g;
        }

        /// <summary>For each q of n: the least of f[p] + (q - p) squared, over every p.</summary>
        static void Lowest(float[] f, int n, float[] d, int[] v, float[] z)
        {
            int k = 0;
            v[0] = 0;
            z[0] = float.NegativeInfinity;
            z[1] = float.PositiveInfinity;
            for (int q = 1; q < n; q++)
            {
                float s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2f * (q - v[k]));
                while (s <= z[k])
                {
                    k--;
                    s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2f * (q - v[k]));
                }
                k++;
                v[k] = q;
                z[k] = s;
                z[k + 1] = float.PositiveInfinity;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                d[q] = (q - v[k]) * (q - v[k]) + f[v[k]];
            }
        }

        /// <summary>The selection made larger (or, less than nothing, smaller) by this many points all round.</summary>
        /// <summary>A band along the selection's edge, this many points wide, half inside it and half outside, softened over a
        /// quarter of its width, made what is selected in its place: a paint program's Select > Modify > Border (a soft-edged frame
        /// centred on the old edge; the flag's own edge an edge of what is selected there, as for Edge).</summary>
        public static void Border(float width)
        {
            float[] band = Edge(width, 0);
            if (band == null) return;
            Soften(band, Math.Max(1, (int)Math.Round(width / 4f)));
            var now = new byte[W * H];
            for (int i = 0; i < now.Length; i++) now[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(band[i]) * 255f);
            Put(now, How.New);
        }

        /// <summary>Each point made as most of the points round it are, out to `radius` points every way (a square; past the
        /// flag's edge, as at it): the middle of their values, so a stray point is let go, a hole or a notch filled, a sharp
        /// corner rounded, and a point selected in part along an edge stays so. A paint program's Select > Modify > Smooth: a
        /// point stays selected if more than half round it are, and goes if fewer. Huang's running count of each value, along
        /// each row.</summary>
        public static void Smooth(int radius)
        {
            if (mask == null || radius < 1) return;
            int side = 2 * radius + 1, half = side * side / 2;
            var now = new byte[W * H];
            var count = new int[256];
            for (int y = 0; y < H; y++)
            {
                Array.Clear(count, 0, 256);
                for (int dy = -radius; dy <= radius; dy++)
                {
                    int row = Math.Min(H - 1, Math.Max(0, y + dy)) * W;
                    for (int dx = -radius; dx <= radius; dx++) count[mask[row + Math.Min(W - 1, Math.Max(0, dx))]]++;
                }
                // (`below`: how many round the point are less than `mid`; the middle one, `half` of them below it)
                int mid = 0, below = 0;
                for (int x = 0; x < W; x++)
                {
                    if (x > 0)
                    {
                        int xOut = Math.Max(0, x - radius - 1), xIn = Math.Min(W - 1, x + radius);
                        for (int dy = -radius; dy <= radius; dy++)
                        {
                            int row = Math.Min(H - 1, Math.Max(0, y + dy)) * W;
                            int vOut = mask[row + xOut], vIn = mask[row + xIn];
                            count[vOut]--;
                            if (vOut < mid) below--;
                            count[vIn]++;
                            if (vIn < mid) below++;
                        }
                    }
                    while (below > half) { mid--; below -= count[mid]; }
                    while (below + count[mid] <= half) { below += count[mid]; mid++; }
                    now[y * W + x] = (byte)mid;
                }
            }
            Put(now, How.New);
        }

        public static void Grow(int by)
        {
            if (mask == null || by == 0) return;
            bool grow = by > 0;
            int r = Math.Abs(by);
            // (the most, or the least, within r points across, then down: a square's reach, near enough a circle's for this)
            var a = new byte[W * H];
            var b = new byte[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int m = grow ? 0 : 255;
                    for (int k = Math.Max(0, x - r); k <= Math.Min(W - 1, x + r); k++)
                        m = grow ? Math.Max(m, mask[y * W + k]) : Math.Min(m, mask[y * W + k]);
                    a[y * W + x] = (byte)m;
                }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int m = grow ? 0 : 255;
                    for (int k = Math.Max(0, y - r); k <= Math.Min(H - 1, y + r); k++)
                        m = grow ? Math.Max(m, a[k * W + x]) : Math.Min(m, a[k * W + x]);
                    b[y * W + x] = (byte)m;
                }
            Put(b, How.New);
        }

        /// <summary>Three box blurs of this radius, across and down (the edges' points as those beyond them).</summary>
        static void Soften(float[] f, int r)
        {
            if (r < 1) return;
            var tmp = new float[f.Length];
            float k = 1f / (r + r + 1);
            for (int pass = 0; pass < 3; pass++)
            {
                for (int y = 0; y < H; y++)
                {
                    int row = y * W;
                    float sum = f[row] * (r + 1);
                    for (int x = 0; x < r; x++) sum += f[row + Math.Min(x, W - 1)];
                    for (int x = 0; x < W; x++)
                    {
                        sum += f[row + Math.Min(W - 1, x + r)] - f[row + Math.Max(0, x - r - 1)];
                        tmp[row + x] = sum * k;
                    }
                }
                for (int x = 0; x < W; x++)
                {
                    float sum = tmp[x] * (r + 1);
                    for (int y = 0; y < r; y++) sum += tmp[Math.Min(y, H - 1) * W + x];
                    for (int y = 0; y < H; y++)
                    {
                        sum += tmp[Math.Min(H - 1, y + r) * W + x] - tmp[Math.Max(0, y - r - 1) * W + x];
                        f[y * W + x] = sum * k;
                    }
                }
            }
        }

        /// <summary>The selection moved, by whole points (with paint lifted and moved, or by the arrow keys).</summary>
        public static void Offset(int dx, int dy)
        {
            if (mask == null || (dx == 0 && dy == 0)) return;
            mask = Shifted(mask, dx, dy);
            version++;
        }

        /// <summary>A selection's points (W by H) moved by whole points, as a new array: what goes off the flag is gone.</summary>
        public static byte[] Shifted(byte[] from, int dx, int dy)
        {
            var now = new byte[W * H];
            for (int y = 0; y < H; y++)
            {
                int sy = y - dy;
                if (sy < 0 || sy >= H) continue;
                for (int x = 0; x < W; x++)
                {
                    int sx = x - dx;
                    if (sx >= 0 && sx < W) now[y * W + x] = from[sy * W + sx];
                }
            }
            return now;
        }

        /// <summary>The box round what is selected (in its points, both corners in it).</summary>
        public static bool Bounds(out int x0, out int y0, out int x1, out int y1)
        {
            x0 = y0 = int.MaxValue; x1 = y1 = int.MinValue;
            if (mask == null) return false;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (mask[y * W + x] > 0)
                    {
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        if (y > y1) y1 = y;
                    }
            return x1 >= x0;
        }

        /// <summary>The middle of what is selected, each point weighed by how much it is selected (in its points, a point's
        /// middle half a point in); the flag's middle with nothing selected.</summary>
        public static Vector2 Middle()
        {
            if (mask == null) return new Vector2(W * 0.5f, H * 0.5f);
            double sx = 0.0, sy = 0.0, all = 0.0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int m = mask[y * W + x];
                    if (m == 0) continue;
                    sx += m * (x + 0.5);
                    sy += m * (y + 0.5);
                    all += m;
                }
            return all > 0.0 ? new Vector2((float)(sx / all), (float)(sy / all)) : new Vector2(W * 0.5f, H * 0.5f);
        }

        // ---- its edge, as marching ants: a picture over the flag, the points at the edge black and white by turns

        static Texture2D ants;
        static int antsOf = -1, antsStep = -1;
        static List<int> edge;
        static Color32[] antsPx;    // (kept: made anew four times a second, it would be 650 KB of garbage each time)

        /// <summary>The picture of the selection's edge, made again when it changes (and its dashes moved four times a second).</summary>
        public static Texture2D Ants()
        {
            if (mask == null) return null;
            int step = (int)(Time.unscaledTime * 4f) & 7;
            if (ants != null && antsOf == version && antsStep == step) return ants;
            if (ants == null) ants = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Flag Studio selection" };
            if (antsPx == null) antsPx = new Color32[W * H];
            if (antsOf != version)
            {
                Array.Clear(antsPx, 0, antsPx.Length);
                edge = new List<int>();
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * W + x;
                        if (mask[i] < 128) continue;
                        if (x == 0 || y == 0 || x == W - 1 || y == H - 1 || mask[i - 1] < 128 || mask[i + 1] < 128 || mask[i - W] < 128 || mask[i + W] < 128) edge.Add(i);
                    }
            }
            var black = new Color32(0, 0, 0, 255);
            var white = new Color32(255, 255, 255, 255);
            foreach (int i in edge)
            {
                int x = i % W, y = i / W;
                // (the texture's rows from the bottom)
                antsPx[(H - 1 - y) * W + x] = (((x + y + step) >> 2) & 1) == 0 ? black : white;
            }
            ants.SetPixels32(antsPx);
            ants.Apply(false);
            antsOf = version;
            antsStep = step;
            return ants;
        }

        public static void Forget()
        {
            if (ants != null) { UnityEngine.Object.Destroy(ants); ants = null; }
            antsPx = null;
            antsOf = -1;
        }

        // ---- copied paint: points the size of the flag, the top row first, seen as much as they were selected

        static Color32[] copied;
        public static bool HasCopied => copied != null;

        /// <summary>Points (the flag's, W by H, the top row first) copied, each as much as it is selected.</summary>
        public static void Copy(Color32[] flagPoints)
        {
            var c = (Color32[])flagPoints.Clone();
            if (mask != null)
                for (int i = 0; i < c.Length; i++) c[i].a = (byte)(c[i].a * mask[i] / 255);
            copied = c;
        }

        public static Color32[] Copied => copied != null ? (Color32[])copied.Clone() : null;
    }
}
