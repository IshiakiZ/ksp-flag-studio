using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>A line of words as the shapes of its letters: how much of each point is covered, and how far each is from the letters'
    /// edge, both made when first asked (on the painter's thread: setting the letters out takes milliseconds).</summary>
    sealed class Glyphs
    {
        public int w, h;                 // the field, its top row first
        public float tall;               // from the lowest point of any letter to the top of a capital, in the field's points
        internal Func<float[]> fill;
        float[] cover, distances;

        /// <summary>How much of each point is covered, 0 to 1.</summary>
        public float[] Cover
        {
            get
            {
                lock (this)
                {
                    if (cover == null) { cover = fill(); fill = null; }
                    return cover;
                }
            }
        }

        /// <summary>How far each point is from the nearest edge of a letter, in points: less than nought inside one.</summary>
        public float[] Field
        {
            get
            {
                lock (this)
                {
                    if (distances == null) distances = Painter.Distances(Cover, w, h);
                    return distances;
                }
            }
        }
    }

    /// <summary>A picture's points, readable on any thread, the top row first.</summary>
    sealed class Picture
    {
        public int w, h;
        public Color32[] px;
    }

    /// <summary>
    /// A design painted into points, on a thread of its own: each layer in turn over those under it. Every shape is found by how far
    /// each point is from its edge, which gives smooth edges (a point half in, half covered) and a line round it of any width; the
    /// words are found so too, from the letters drawn by the game's own fonts.
    /// </summary>
    static class Painter
    {
        /// <summary>The flag, rows from the bottom as the game's textures have them: four bytes a point, red, green, blue and how much it is seen.</summary>
        public static byte[] Paint(Design d, int W, int H)
        {
            var buf = new float[W * H * 4];                     // as seen (each colour times how much of it is seen), the top row first
            foreach (Layer l in d.layers)
                if (!l.hidden && l.opacity > 0.002f) One(buf, W, H, l);
            var bytes = new byte[W * H * 4];
            for (int y = 0; y < H; y++)
            {
                int s = y * W * 4, o = (H - 1 - y) * W * 4;
                for (int x = 0; x < W; x++, s += 4, o += 4)
                {
                    float a = buf[s + 3];
                    if (a <= 0.0005f) continue;
                    float inv = 1f / a;
                    bytes[o] = Byte(buf[s] * inv);
                    bytes[o + 1] = Byte(buf[s + 1] * inv);
                    bytes[o + 2] = Byte(buf[s + 2] * inv);
                    bytes[o + 3] = Byte(a);
                }
            }
            return bytes;
        }

        static byte Byte(float v) => (byte)(v <= 0f ? 0 : v >= 1f ? 255 : (int)(v * 255f + 0.5f));
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>How big a layer is on the flag, in points, before it is turned: half its width and half its height.</summary>
        public static void Size(Layer l, float H, out float hw, out float hh)
        {
            if (l.kind == Kind.Text && l.glyphs != null && l.glyphs.w > 0)
            {
                float s = l.h * H / Math.Max(1f, l.glyphs.tall);
                hw = l.glyphs.w * s * 0.5f;
                hh = l.glyphs.h * s * 0.5f;
                return;
            }
            hw = Math.Max(0.5f, l.w * H * 0.5f);
            hh = Math.Max(0.5f, l.h * H * 0.5f);
        }

        static void One(float[] buf, int W, int H, Layer l)
        {
            float cx = l.x * W, cy = l.y * H;
            Size(l, H, out float hw, out float hh);
            Glyphs g = null;
            float s = 1f;
            if (l.kind == Kind.Text)
            {
                g = l.glyphs;
                if (g == null || g.w == 0) return;
                s = l.h * H / Math.Max(1f, g.tall);
            }
            Picture pic = null;
            if (l.kind == Kind.Picture)
            {
                pic = l.image;
                if (pic == null || pic.px == null) return;
            }
            float ow = l.kind == Kind.Picture ? 0f : Math.Max(0f, l.outline * H);
            if (g != null) ow = Math.Min(ow, Pad * 0.9f * s);   // (no further than the letters' field reaches)
            float reach = (float)Math.Sqrt(hw * hw + hh * hh) + ow + 2f;
            int x0 = Math.Max(0, (int)(cx - reach)), x1 = Math.Min(W, (int)Math.Ceiling(cx + reach));
            int y0 = Math.Max(0, (int)(cy - reach)), y1 = Math.Min(H, (int)Math.Ceiling(cy + reach));
            float t = l.turn * Mathf.Deg2Rad, cos = (float)Math.Cos(t), sin = (float)Math.Sin(t);
            float op = Clamp01(l.opacity);
            Shape shape = l.kind == Kind.Shape ? new Shape(l, hw, hh) : null;
            float[] field = g != null ? g.Field : null;
            for (int py = y0; py < y1; py++)
            {
                for (int px = x0; px < x1; px++)
                {
                    float dx = px + 0.5f - cx, dy = py + 0.5f - cy;
                    float lx = dx * cos + dy * sin, ly = -dx * sin + dy * cos;
                    float r, gr, bl, al;
                    if (pic != null)
                    {
                        float cover = Clamp01(0.5f - Box(lx, ly, hw, hh));
                        if (cover <= 0f) continue;
                        Sample(pic, (lx + hw) / (2f * hw), (ly + hh) / (2f * hh), out r, out gr, out bl, out al);
                        r *= cover; gr *= cover; bl *= cover; al *= cover;
                    }
                    else
                    {
                        float sd = shape != null ? shape.Distance(lx, ly) : Words(g, field, lx, ly, hw, hh, s);
                        float fill = Clamp01(0.5f - sd);
                        float all = ow > 0f ? Clamp01(0.5f - (sd - ow)) : fill;
                        if (all <= 0f) continue;
                        Colour(l, lx, ly, hw, hh, out r, out gr, out bl);
                        float edge = all - fill;
                        r = r * fill + l.line.r * edge;
                        gr = gr * fill + l.line.g * edge;
                        bl = bl * fill + l.line.b * edge;
                        al = all;
                    }
                    r *= op; gr *= op; bl *= op; al *= op;
                    int i = (py * W + px) * 4;
                    float keep = 1f - al;
                    buf[i] = r + buf[i] * keep;
                    buf[i + 1] = gr + buf[i + 1] * keep;
                    buf[i + 2] = bl + buf[i + 2] * keep;
                    buf[i + 3] = al + buf[i + 3] * keep;
                }
            }
        }

        /// <summary>A layer's colour at a point of it: one colour, one fading into another, or stripes of two or three.</summary>
        static void Colour(Layer l, float lx, float ly, float hw, float hh, out float r, out float g, out float b)
        {
            if (l.paint == Colouring.Plain) { r = l.a.r; g = l.a.g; b = l.a.b; return; }
            float u, length;
            switch (l.run)
            {
                case 1: u = lx; length = 2f * hw; break;
                case 2: u = (lx + ly) * 0.70710678f; length = (hw + hh) * 1.41421356f; break;
                case 3: u = (lx - ly) * 0.70710678f; length = (hw + hh) * 1.41421356f; break;
                default: u = ly; length = 2f * hh; break;
            }
            length = Math.Max(0.001f, length);
            float along = u + length * 0.5f;
            if (l.paint == Colouring.Fade)
            {
                float f = Clamp01(along / length);
                r = l.a.r + (l.b.r - l.a.r) * f; g = l.a.g + (l.b.g - l.a.g) * f; b = l.a.b + (l.b.b - l.a.b) * f;
                return;
            }
            int n = Math.Max(1, l.stripes);
            float wide = length / n;
            float at = along / wide;
            int k = (int)Math.Floor(at);
            if (k < 0) k = 0;
            if (k > n - 1) k = n - 1;
            float within = (at - k) * wide;                                       // points from the stripe's near side
            float before = k > 0 ? Math.Max(0f, 0.5f - within) : 0f;              // (a point on the line between two stripes: half of each)
            float after = k < n - 1 ? Math.Max(0f, 0.5f - (wide - within)) : 0f;
            float self = 1f - before - after;
            if (self < 0f) { self = 0f; float sum = before + after; before /= sum; after /= sum; }
            Color c0 = Of(l, k), cb = k > 0 ? Of(l, k - 1) : c0, ca = k < n - 1 ? Of(l, k + 1) : c0;
            r = c0.r * self + cb.r * before + ca.r * after;
            g = c0.g * self + cb.g * before + ca.g * after;
            b = c0.b * self + cb.b * before + ca.b * after;
        }

        static Color Of(Layer l, int stripe)
        {
            int k = stripe % (l.three ? 3 : 2);
            return k == 0 ? l.a : k == 1 ? l.b : l.c;
        }

        /// <summary>A rectangle's distance: less than nought inside.</summary>
        public static float Box(float x, float y, float hw, float hh)
        {
            float qx = Math.Abs(x) - hw, qy = Math.Abs(y) - hh;
            float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
            return (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0f);
        }

        /// <summary>An oval's (near enough at its edge, where it matters): less than nought inside.</summary>
        static float Oval(float x, float y, float a, float b)
        {
            if (Math.Abs(a - b) < 0.002f * Math.Max(a, b)) return (float)Math.Sqrt(x * x + y * y) - a;
            float k0 = (float)Math.Sqrt(x * x / (a * a) + y * y / (b * b));
            float k1 = (float)Math.Sqrt(x * x / (a * a * a * a) + y * y / (b * b * b * b));
            if (k1 < 1e-9f) return -Math.Min(a, b);
            return k0 * (k0 - 1f) / k1;
        }

        /// <summary>The distance of a point from a band of some width along a line through the middle.</summary>
        static float Band(float x, float y, float dx, float dy, float half) => Math.Abs(x * dy - y * dx) - half;

        /// <summary>A shape, its corners worked out once for all its points.</summary>
        sealed class Shape
        {
            readonly Form form;
            readonly float hw, hh, detail;
            readonly float[] vx, vy;

            public Shape(Layer l, float hw, float hh)
            {
                form = l.form;
                this.hw = hw; this.hh = hh;
                detail = l.detail;
                switch (form)
                {
                    case Form.Star:
                    {
                        int n = Math.Max(3, Math.Min(24, l.count));
                        float inner = Math.Max(0.05f, Math.Min(0.95f, l.detail));
                        vx = new float[n * 2]; vy = new float[n * 2];
                        for (int i = 0; i < n * 2; i++)
                        {
                            double angle = -Math.PI / 2 + i * Math.PI / n;
                            float r = i % 2 == 0 ? 1f : inner;
                            vx[i] = (float)Math.Cos(angle) * hw * r;
                            vy[i] = (float)Math.Sin(angle) * hh * r;
                        }
                        break;
                    }
                    case Form.Polygon:
                    {
                        int n = Math.Max(3, Math.Min(24, l.count));
                        vx = new float[n]; vy = new float[n];
                        for (int i = 0; i < n; i++)
                        {
                            double angle = -Math.PI / 2 + i * 2 * Math.PI / n;
                            vx[i] = (float)Math.Cos(angle) * hw;
                            vy[i] = (float)Math.Sin(angle) * hh;
                        }
                        break;
                    }
                    case Form.Triangle:
                        // (pointing into the flag, as the triangles at the side of flags do; turned for any other way)
                        vx = new[] { -hw, hw, -hw }; vy = new[] { -hh, 0f, hh };
                        break;
                    case Form.Diamond:
                        vx = new[] { 0f, hw, 0f, -hw }; vy = new[] { -hh, 0f, hh, 0f };
                        break;
                }
            }

            public float Distance(float x, float y)
            {
                switch (form)
                {
                    case Form.Rectangle:
                    {
                        float round = Math.Max(0f, Math.Min(1f, detail)) * Math.Min(hw, hh);
                        return Box(x, y, hw - round, hh - round) - round;
                    }
                    case Form.Ellipse: return Oval(x, y, hw, hh);
                    case Form.Ring:
                    {
                        float hole = Math.Max(0.05f, Math.Min(0.97f, detail));
                        float mid = (1f + hole) * 0.5f;
                        return Math.Abs(Oval(x, y, hw * mid, hh * mid)) - (1f - hole) * 0.5f * Math.Min(hw, hh);
                    }
                    case Form.Cross:
                    {
                        float half = Math.Max(0.02f, Math.Min(1f, detail)) * Math.Min(hw, hh);
                        return Math.Min(Box(x, y, hw, half), Box(x, y, half, hh));
                    }
                    case Form.Saltire:
                    {
                        float half = Math.Max(0.02f, Math.Min(1f, detail)) * Math.Min(hw, hh);
                        float len = (float)Math.Sqrt(hw * hw + hh * hh);
                        float dx = hw / len, dy = hh / len;
                        return Math.Max(Math.Min(Band(x, y, dx, dy, half), Band(x, y, dx, -dy, half)), Box(x, y, hw, hh));
                    }
                    case Form.Crescent:
                    {
                        float inner = Math.Max(0.3f, Math.Min(0.97f, detail));
                        float shift = (1.05f - inner) * hw;
                        return Math.Max(Oval(x, y, hw, hh), -Oval(x - shift, y, hw * inner, hh * inner));
                    }
                    case Form.Chevron:
                    {
                        float half = Math.Max(0.02f, Math.Min(1f, detail)) * Math.Min(hw, hh);
                        float d = Math.Min(Segment(x, y, -hw, -hh, hw, 0f), Segment(x, y, hw, 0f, -hw, hh));
                        return Math.Max(d - half, Box(x, y, hw, hh));
                    }
                    default: return Polygon(x, y, vx, vy);
                }
            }
        }

        static float Segment(float px, float py, float ax, float ay, float bx, float by)
        {
            float ex = bx - ax, ey = by - ay, wx = px - ax, wy = py - ay;
            float t = Clamp01((wx * ex + wy * ey) / Math.Max(1e-6f, ex * ex + ey * ey));
            float x = wx - ex * t, y = wy - ey * t;
            return (float)Math.Sqrt(x * x + y * y);
        }

        /// <summary>A polygon's distance, any polygon (a star is one): less than nought inside.</summary>
        static float Polygon(float px, float py, float[] vx, float[] vy)
        {
            int n = vx.Length;
            float d = (px - vx[0]) * (px - vx[0]) + (py - vy[0]) * (py - vy[0]);
            float sign = 1f;
            for (int i = 0, j = n - 1; i < n; j = i, i++)
            {
                float ex = vx[j] - vx[i], ey = vy[j] - vy[i];
                float wx = px - vx[i], wy = py - vy[i];
                float ee = ex * ex + ey * ey;
                if (ee > 1e-9f)
                {
                    float t = Clamp01((wx * ex + wy * ey) / ee);
                    float bx = wx - ex * t, by = wy - ey * t;
                    d = Math.Min(d, bx * bx + by * by);
                }
                bool c1 = py >= vy[i], c2 = py < vy[j], c3 = ex * wy > ey * wx;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) sign = -sign;
            }
            return sign * (float)Math.Sqrt(d);
        }

        /// <summary>How far round the letters' field reaches beyond the letters, in its points.</summary>
        public const int Pad = 24;

        /// <summary>The words' distance at a point of the layer, from their field.</summary>
        static float Words(Glyphs g, float[] field, float lx, float ly, float hw, float hh, float s)
        {
            float mx = (lx + hw) / s - 0.5f, my = (ly + hh) / s - 0.5f;
            if (mx < -1f || my < -1f || mx > g.w || my > g.h) return 1e6f;
            return Bilinear(field, g.w, g.h, mx, my) * s;
        }

        static float Bilinear(float[] f, int w, int h, float x, float y)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float tx = x - x0, ty = y - y0;
            int xa = Math.Max(0, Math.Min(w - 1, x0)), xb = Math.Max(0, Math.Min(w - 1, x0 + 1));
            int ya = Math.Max(0, Math.Min(h - 1, y0)), yb = Math.Max(0, Math.Min(h - 1, y0 + 1));
            float top = f[ya * w + xa] + (f[ya * w + xb] - f[ya * w + xa]) * tx;
            float bottom = f[yb * w + xa] + (f[yb * w + xb] - f[yb * w + xa]) * tx;
            return top + (bottom - top) * ty;
        }

        /// <summary>A picture's colour at a place in it (0 to 1 each way, from the top left), between its points, as seen (times how much it is seen).</summary>
        static void Sample(Picture p, float u, float v, out float r, out float g, out float b, out float a)
        {
            float fx = u * p.w - 0.5f, fy = v * p.h - 0.5f;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            float tx = fx - x0, ty = fy - y0;
            int xa = Math.Max(0, Math.Min(p.w - 1, x0)), xb = Math.Max(0, Math.Min(p.w - 1, x0 + 1));
            int ya = Math.Max(0, Math.Min(p.h - 1, y0)), yb = Math.Max(0, Math.Min(p.h - 1, y0 + 1));
            r = g = b = a = 0f;
            Add(p.px[ya * p.w + xa], (1f - tx) * (1f - ty), ref r, ref g, ref b, ref a);
            Add(p.px[ya * p.w + xb], tx * (1f - ty), ref r, ref g, ref b, ref a);
            Add(p.px[yb * p.w + xa], (1f - tx) * ty, ref r, ref g, ref b, ref a);
            Add(p.px[yb * p.w + xb], tx * ty, ref r, ref g, ref b, ref a);
        }

        static void Add(Color32 c, float weight, ref float r, ref float g, ref float b, ref float a)
        {
            float seen = c.a / 255f * weight;
            r += c.r / 255f * seen; g += c.g / 255f * seen; b += c.b / 255f * seen; a += seen;
        }

        /// <summary>
        /// How far each point of a field is from the edge of what covers it (half covered or more is in), in points, less than nought
        /// inside: found exactly for every point (Felzenszwalb and Huttenlocher's way, a row and a column at a time), then made finer
        /// at the edge from how much of each point there is covered.
        /// </summary>
        public static float[] Distances(float[] cover, int w, int h)
        {
            int n = w * h;
            var outside = new float[n];
            var inside = new float[n];
            const float Far = 1e20f;
            for (int i = 0; i < n; i++)
            {
                bool inner = cover[i] >= 0.5f;
                outside[i] = inner ? 0f : Far;
                inside[i] = inner ? Far : 0f;
            }
            Squared(outside, w, h);
            Squared(inside, w, h);
            var field = new float[n];
            for (int i = 0; i < n; i++)
            {
                float c = cover[i];
                if (c > 0.0001f && c < 0.9999f) field[i] = 0.5f - c;
                else if (c >= 0.5f) field[i] = 0.5f - (float)Math.Sqrt(inside[i]);
                else field[i] = (float)Math.Sqrt(outside[i]) - 0.5f;
            }
            return field;
        }

        static void Squared(float[] f, int w, int h)
        {
            int most = Math.Max(w, h);
            var line = new float[most];
            var d = new float[most];
            var v = new int[most];
            var z = new float[most + 1];
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++) line[y] = f[y * w + x];
                One(line, h, d, v, z);
                for (int y = 0; y < h; y++) f[y * w + x] = d[y];
            }
            for (int y = 0; y < h; y++)
            {
                Array.Copy(f, y * w, line, 0, w);
                One(line, w, d, v, z);
                Array.Copy(d, 0, f, y * w, w);
            }
        }

        static void One(float[] f, int n, float[] d, int[] v, float[] z)
        {
            int k = 0;
            v[0] = 0;
            z[0] = float.NegativeInfinity;
            z[1] = float.PositiveInfinity;
            for (int q = 1; q < n; q++)
            {
                float s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2f * q - 2f * v[k]);
                while (s <= z[k])
                {
                    k--;
                    s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2f * q - 2f * v[k]);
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
    }

    /// <summary>
    /// What the painter needs from the game, got on the game's own thread: the letters of a line of words in a font (drawn by the
    /// game's fonts into their own texture, read back from the graphics card), and the points of a flag or picture.
    /// </summary>
    static class Sources
    {
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static readonly Dictionary<string, Glyphs> texts = new Dictionary<string, Glyphs>();
        static readonly Dictionary<string, Picture> pictures = new Dictionary<string, Picture>();
        static string[] installed;
        static Font own;

        /// <summary>The fonts on this computer, by name.</summary>
        public static string[] Installed
        {
            get
            {
                if (installed == null)
                {
                    try { installed = Font.GetOSInstalledFontNames(); }
                    catch (Exception) { installed = new string[0]; }
                    Array.Sort(installed, StringComparer.OrdinalIgnoreCase);
                }
                return installed;
            }
        }

        const int Size = 96;

        static Font FontOf(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                // (an Arial of the designer's own, made from the computer's: the game's built-in one shares its letters with the game's
                // windows, and the first words drawn in it at this size held the game up for up to a third of a second)
                if (own == null)
                {
                    try { own = Font.CreateDynamicFontFromOSFont("Arial", Size); }
                    catch (Exception) { own = null; }
                    if (own == null) own = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return own;
            }
            if (fonts.TryGetValue(name, out Font font) && font != null) return font;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            try { font = Font.CreateDynamicFontFromOSFont(name, Size); }
            catch (Exception) { font = null; }
            lastFont = name + " made in " + Ms(System.Diagnostics.Stopwatch.GetTimestamp() - began) + " ms";
            if (font == null) font = FontOf("");
            fonts[name] = font;
            return font;
        }

        /// <summary>The letters of a line of words (nothing for no words).</summary>
        public static Glyphs Text(string text, string font, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string key = (font ?? "") + "|" + bold + "|" + text;
            if (texts.TryGetValue(key, out Glyphs made)) return made;
            if (texts.Count > 24) texts.Clear();
            try { made = Make(text, FontOf(font), bold ? FontStyle.Bold : FontStyle.Normal); }
            catch (Exception ex) { Keystone.Kit.Log(Studio.Name, "could not draw the words \"" + text + "\": " + ex.Message); made = null; }
            texts[key] = made;
            return made;
        }

        static Glyphs Make(string text, Font font, FontStyle style)
        {
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            string want = text + "H";
            font.RequestCharactersInTexture(want, Size, style);
            Ink ink = InkOf(font, want, style, out bool read);
            long inked = System.Diagnostics.Stopwatch.GetTimestamp();
            int asc = 0, desc = 0;
            if (font.GetCharacterInfo('H', out CharacterInfo cap, Size, style)) asc = cap.maxY;
            var infos = new CharacterInfo[text.Length];
            var have = new bool[text.Length];
            int pen = 0, left = 0, right = 0;
            var at = new int[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                at[i] = pen;
                if (font.GetCharacterInfo(text[i], out infos[i], Size, style))
                {
                    have[i] = true;
                    CharacterInfo ci = infos[i];
                    if (ci.maxX > ci.minX && ci.maxY > ci.minY)
                    {
                        asc = Math.Max(asc, ci.maxY);
                        desc = Math.Min(desc, ci.minY);
                        left = Math.Min(left, pen + ci.minX);
                        right = Math.Max(right, pen + ci.maxX);
                    }
                    pen += ci.advance;
                }
                else pen += Size / 3;
            }
            right = Math.Max(right, pen);
            int tall = Math.Max(1, asc - desc);
            int pad = Painter.Pad;
            int w = right - left + 2 * pad, h = tall + 2 * pad;
            if (w > 8192) throw new ArgumentException("too long");
            lastWords = "\"" + text + "\": " + Ms(inked - began) + " ms for its letters (" + (read ? ink.how : "kept from before") + ")";
            int top = pad + asc - 1, across = pad - left;
            return new Glyphs { w = w, h = h, tall = tall, fill = () => SetOut(ink, infos, have, at, w, h, top, across) };
        }

        /// <summary>The letters copied from the font's texture into a field of their own (on any thread).</summary>
        static float[] SetOut(Ink ink, CharacterInfo[] infos, bool[] have, int[] at, int w, int h, int top, int across)
        {
            var cover = new float[w * h];
            byte[] points = ink.alpha;
            int aw = ink.w, ah = ink.h;
            for (int i = 0; i < infos.Length; i++)
            {
                if (!have[i]) continue;
                CharacterInfo ci = infos[i];
                int gw = ci.maxX - ci.minX, gh = ci.maxY - ci.minY;
                if (gw <= 0 || gh <= 0) continue;
                // (where each point of the letter is in the font's texture: a corner and a step along each side, in the texture's points)
                float ox = ci.uvBottomLeft.x * aw, oy = ci.uvBottomLeft.y * ah;
                float xu = (ci.uvBottomRight.x - ci.uvBottomLeft.x) * aw / gw, yu = (ci.uvBottomRight.y - ci.uvBottomLeft.y) * ah / gw;
                float xv = (ci.uvTopLeft.x - ci.uvBottomLeft.x) * aw / gh, yv = (ci.uvTopLeft.y - ci.uvBottomLeft.y) * ah / gh;
                int left = across + at[i] + ci.minX;
                for (int gy = 0; gy < gh; gy++)
                {
                    int row = top - (ci.minY + gy);         // (rows of the field from its top)
                    if (row < 0 || row >= h) continue;
                    float v = gy + 0.5f;
                    for (int gx = 0; gx < gw; gx++)
                    {
                        int col = left + gx;
                        if (col < 0 || col >= w) continue;
                        float u = gx + 0.5f;
                        int sx = (int)(ox + xu * u + xv * v), sy = (int)(oy + yu * u + yv * v);
                        if (sx < 0) sx = 0; else if (sx >= aw) sx = aw - 1;
                        if (sy < 0) sy = 0; else if (sy >= ah) sy = ah - 1;
                        float c = points[sy * aw + sx] / 255f;
                        int o = row * w + col;
                        if (c > cover[o]) cover[o] = c;
                    }
                }
            }
            return cover;
        }

        /// <summary>A font's letters as the game drew them on the graphics card, read once and kept until the game draws that font's letters
        /// afresh: words typed after it need no reading. (Read back for every word, they took up to 10 ms of the game's frame a word.)</summary>
        sealed class Ink
        {
            public byte[] alpha;                                        // (how much of each point is letter, the bottom row first)
            public int w, h;
            public string how;
            public readonly HashSet<int> letters = new HashSet<int>();  // (the letters in it, each as char * 4 + style)

            public bool Has(string want, int style)
            {
                foreach (char c in want) if (!letters.Contains(c * 4 + style)) return false;
                return true;
            }

            public void Ask(Font font, string want, FontStyle style)
            {
                font.RequestCharactersInTexture(want, Size, style);
                foreach (char c in want) letters.Add(c * 4 + (int)style);
            }
        }

        static readonly Dictionary<Font, Ink> inks = new Dictionary<Font, Ink>();
        static bool watching;
        static int rebuilds;
        static string lastWords, lastFont;

        // (the letters a keyboard types without help: asked for with the first words in a font, so that typing more needs no reading)
        const string Usual = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

        static void Rebuilt(Font f)
        {
            rebuilds++;
            inks.Remove(f);
        }

        static Ink InkOf(Font font, string want, FontStyle style, out bool read)
        {
            if (!watching) { Font.textureRebuilt += Rebuilt; watching = true; }
            inks.TryGetValue(font, out Ink old);
            read = old == null || !old.Has(want, (int)style);
            if (!read) return old;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            var ink = new Ink();
            bool settled = false;
            for (int round = 0; round < 3 && !settled; round++)
            {
                int was = rebuilds;
                ink.letters.Clear();
                if (old != null && round == 0) ink.letters.UnionWith(old.letters);   // (still where they were: nothing has been drawn afresh since that reading)
                ink.Ask(font, Usual, style);
                ink.Ask(font, want, style);
                settled = rebuilds == was;   // (nothing drawn afresh while asking: every letter asked for is where the font now says)
            }
            Texture atlas = font.material != null ? font.material.mainTexture : null;
            if (atlas == null) throw new InvalidOperationException("the font has no letters drawn");
            ink.w = atlas.width;
            ink.h = atlas.height;
            // (always from the graphics card: what a font made from the computer's own fonts holds in memory is not its letters, nor
            // anything else, but the same number at every point)
            byte[] rgba = ReadBytes(atlas, ink.w, ink.h, false);
            var a = new byte[ink.w * ink.h];
            for (int i = 0, j = 3; i < a.Length; i++, j += 4) a[i] = rgba[j];
            ink.alpha = a;
            ink.how = "read back from the graphics card";
            ink.how += ", " + ink.w + " by " + ink.h + ", " + Ms(System.Diagnostics.Stopwatch.GetTimestamp() - began) + " ms";
            if (settled)
            {
                if (inks.Count >= 4) inks.Clear();
                inks[font] = ink;
            }
            return ink;
        }

        static string Ms(long ticks) => (ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("F1");

        /// <summary>For the tests: what drawing the last words and making the last font took.</summary>
        internal static string Said() => (lastWords ?? "no words drawn yet") + "; " + (lastFont ?? "no font made yet");

        /// <summary>A texture's points as bytes, four to a point (red, green, blue, alpha), read back from the graphics card (any texture, readable or not), the bottom row first.</summary>
        static byte[] ReadBytes(Texture texture, int w, int h, bool colour)
        {
            RenderTexture was = RenderTexture.active;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, colour ? RenderTextureReadWrite.Default : RenderTextureReadWrite.Linear);
            Texture2D copy = null;
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(w, h, TextureFormat.RGBA32, false, !colour);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);   // (into memory only: nothing need go back to the card)
                return copy.GetRawTextureData();
            }
            finally
            {
                if (copy != null) UnityEngine.Object.Destroy(copy);
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>A texture's points, read back from the graphics card (any texture, readable or not), the bottom row first.</summary>
        static Color32[] Read(Texture texture, int w, int h, bool colour)
        {
            RenderTexture was = RenderTexture.active;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, colour ? RenderTextureReadWrite.Default : RenderTextureReadWrite.Linear);
            Texture2D copy = null;
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(w, h, TextureFormat.RGBA32, false, !colour);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);   // (into memory only: nothing need go back to the card)
                return copy.GetPixels32();
            }
            finally
            {
                if (copy != null) UnityEngine.Object.Destroy(copy);
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>A flag's (or any texture's in the game's list) points, by its name in the list: no more than 512 on its longest side.</summary>
        public static Picture Image(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            if (pictures.TryGetValue(url, out Picture made)) return made;
            made = null;
            try
            {
                Texture2D texture = GameDatabase.Instance.GetTexture(url, false);
                if (texture != null)
                {
                    float scale = Math.Min(1f, 512f / Math.Max(texture.width, texture.height));
                    int w = Math.Max(1, Mathf.RoundToInt(texture.width * scale)), h = Math.Max(1, Mathf.RoundToInt(texture.height * scale));
                    Color32[] bottomUp = Read(texture, w, h, true);
                    var px = new Color32[w * h];
                    for (int y = 0; y < h; y++) Array.Copy(bottomUp, (h - 1 - y) * w, px, y * w, w);
                    made = new Picture { w = w, h = h, px = px };
                }
            }
            catch (Exception ex) { Keystone.Kit.Log(Studio.Name, "could not read the picture " + url + ": " + ex.Message); }
            pictures[url] = made;
            return made;
        }

        /// <summary>The pictures read again when next asked (a flag has changed).</summary>
        public static void ForgetPictures() => pictures.Clear();

        /// <summary>All of it let go (the designer is shut).</summary>
        public static void Forget()
        {
            texts.Clear();
            pictures.Clear();
            inks.Clear();
        }
    }
}
