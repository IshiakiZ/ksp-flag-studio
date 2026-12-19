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
        public float start, end;         // where its lines' letters begin across, and where the widest line ends, in the field's points
        public float baseline;           // how far down the first line's foot is (its letters standing on it), in the field's points
        public int step;                 // how far apart its lines are, in the field's points
        public string text;              // the words; each letter's advance, in the field's points; and how much further apart
        public int[] advances;           // its letters are set (for words set inside a path, laid out in lines anew: see
        public int apart;                // Paths.Along)
        internal Func<float[]> fill;
        internal Func<Letter[]> each;
        float[] cover, distances;
        Letter[] letters;
        /// <summary>For the tests: how long the last words' letters took to make each in a field of its own, and how long the
        /// last words on a path took to set (see Paths.Along).</summary>
        internal static string lastLetters, lastSet;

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

        /// <summary>Each of its letters in a field of its own (a letter met again sharing one), for words set along or inside a
        /// path (see Paths.Along): made when first asked, on the painter's thread; none for words with no letters.</summary>
        public Letter[] Letters
        {
            get
            {
                lock (this)
                {
                    if (letters == null && each != null)
                    {
                        long began = System.Diagnostics.Stopwatch.GetTimestamp();
                        letters = each();
                        each = null;
                        double took = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                        lastLetters = (letters != null ? letters.Length : 0) + " letters in " + FieldsOf(letters) + " fields of their own in "
                            + took.ToString("F1") + " ms";
                    }
                    return letters;
                }
            }
        }

        /// <summary>How many fields of their own `letters` have between them (a letter met again shares the first one's).</summary>
        static int FieldsOf(Letter[] letters)
        {
            var fields = new HashSet<float[]>();
            if (letters != null) foreach (Letter one in letters) fields.Add(one.field);
            return fields.Count;
        }
    }

    /// <summary>One letter of words in a field of its own (see Glyphs.Letters): how far each point is from its edge (less than
    /// nought inside it), `w` wide from the words' own column `x0` and `h` high from their row `top`, as far round its ink as
    /// the words' own field reaches (the same letter met again shares it); the middle of its advance and half of it, and how
    /// far its ink reaches each way, in the words' own points; the line it is on, which letter of the words it is (`index`),
    /// and how far down the words the foot it stands on is (`baseline`).</summary>
    sealed class Letter
    {
        public int x0, w, top, h, line, index;
        public float mid, half, inkLeft, inkRight, inkTop, inkBottom, baseline;
        public float[] field;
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
        public static byte[] Paint(Design d, int W, int H) => Paint(d, W, H, 0, 0, W, H, null);

        [ThreadStatic] static float[] scratch, under;

        /// <summary>The same, of only the points from (x0, y0) up to (x1, y1), not those (from the top left), painted into `into`
        /// (a flag already painted, W by H: its other points are left as they are) or into a new one.</summary>
        public static byte[] Paint(Design d, int W, int H, int x0, int y0, int x1, int y1, byte[] into)
        {
            x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(W, x1); y1 = Math.Min(H, y1);
            byte[] bytes = into != null && into.Length == W * H * 4 ? into : new byte[W * H * 4];
            int bw = x1 - x0, bh = y1 - y0;
            if (bw <= 0 || bh <= 0) return bytes;
            // (as seen, each colour times how much of it is seen, the top row first: the part painted alone, kept for the next time
            // on this thread, as a stroke paints a little of the flag many times a second)
            int n = bw * bh * 4;
            if (scratch == null || scratch.Length < n) scratch = new float[Math.Max(n, 64 * 64 * 4)];
            else Array.Clear(scratch, 0, n);
            float[] buf = scratch;
            // (a layer clipped to the one under it is seen only where that one is: how much of each point that one covers, kept
            // while it is painted, for it and the clipped ones over it; it hidden, they are too)
            float[] cover = null;
            // (groups, see Groups: where each one's layers begin, and what was under them as they began, kept for a group not
            // wholly seen)
            List<int>[] begin = Groups.Begins(d.layers);
            float[][] before = null;
            for (int i = 0; i < d.layers.Count; i++)
            {
                if (begin != null && begin[i] != null)
                {
                    // (a group's layers begin here, none of them clipped to a layer under it: a hidden group's passed over, or one
                    // not seen at all, the outermost first)
                    cover = null;
                    int past = -1;
                    foreach (int g in begin[i])
                    {
                        Layer gl = d.layers[g];
                        if (gl.hidden || gl.opacity <= 0.002f) { past = g; break; }
                        if (gl.opacity < 0.998f)
                        {
                            if (before == null) before = new float[d.layers.Count][];
                            before[g] = KeepUnder(buf, n);
                        }
                    }
                    if (past >= 0) { i = past; continue; }
                }
                Layer l = d.layers[i];
                if (l.kind == Kind.Group)
                {
                    // (its layers painted, each over what is under it as if it were not there: as much of what they made seen as
                    // it is, what was under them through the rest)
                    cover = null;
                    float[] was = before != null ? before[i] : null;
                    if (was != null)
                    {
                        float o = l.opacity;
                        for (int k = 0; k < n; k++) buf[k] = was[k] + (buf[k] - was[k]) * o;
                        LetGo(was);
                        before[i] = null;
                    }
                    continue;
                }
                bool clippedTo = !l.clipped && i + 1 < d.layers.Count && d.layers[i + 1].clipped && d.layers[i + 1].kind != Kind.Group
                    && (begin == null || begin[i + 1] == null);
                if (!l.clipped)
                {
                    cover = null;
                    if (clippedTo)
                    {
                        if (under == null || under.Length < bw * bh) under = new float[Math.Max(bw * bh, 64 * 64)];
                        else Array.Clear(under, 0, bw * bh);
                        cover = under;
                    }
                }
                // (words typed with the Type tool's mask painted on no flag: they are to be a selection, see Layer.typeMask; nor a
                // selection's outline being sized and turned, see Layer.selOutline)
                if (l.hidden || l.typeMask || l.selOutline || l.opacity <= 0.002f) continue;
                if (l.kind == Kind.Adjust)
                {
                    Adjusting(buf, W, H, l, x0, y0, bw, bh, clippedTo ? cover : null, l.clipped ? cover : null);
                    continue;
                }
                if (l.shadow && !l.clipped && l.shadowStrength > 0.002f) Shadow(buf, W, H, l, x0, y0, bw, bh);
                One(buf, W, H, l, x0, y0, bw, bh, clippedTo ? cover : null, l.clipped ? cover : null);
                if (l.satin && !l.clipped && l.satinStrength > 0.002f) Satin(buf, W, H, l, x0, y0, bw, bh);
                if (l.inner && !l.clipped && l.innerStrength > 0.002f) Inner(buf, W, H, l, x0, y0, bw, bh);
                if (l.bevel && !l.clipped && l.bevelStrength > 0.002f) Bevel(buf, W, H, l, x0, y0, bw, bh);
            }
            for (int y = y0; y < y1; y++)
            {
                int s = (y - y0) * bw * 4, o = ((H - 1 - y) * W + x0) * 4;
                for (int x = x0; x < x1; x++, s += 4, o += 4)
                {
                    float a = buf[s + 3];
                    if (a <= 0.0005f) { bytes[o] = 0; bytes[o + 1] = 0; bytes[o + 2] = 0; bytes[o + 3] = 0; continue; }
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

        // (what was under a group's layers as they began, kept while they are painted: a few kept on each thread for the next)
        [ThreadStatic] static List<float[]> keptUnder;

        static float[] KeepUnder(float[] buf, int n)
        {
            float[] c = null;
            List<float[]> s = keptUnder;
            if (s != null)
                for (int k = s.Count - 1; k >= 0; k--)
                    if (s[k].Length >= n) { c = s[k]; s.RemoveAt(k); break; }
            if (c == null) c = new float[Math.Max(n, 64 * 64 * 4)];
            Array.Copy(buf, c, n);
            return c;
        }

        static void LetGo(float[] c)
        {
            if (keptUnder == null) keptUnder = new List<float[]>();
            if (keptUnder.Count < 4) keptUnder.Add(c);
        }

        /// <summary>How far a layer's shadow reaches from the layer, in points of a flag H high (for painting the flag again in part).</summary>
        public static int ShadowReach(Layer l, int H)
        {
            if (!l.shadow || l.clipped) return 0;
            int dx = (int)Math.Round(l.shadowX * H), dy = (int)Math.Round(l.shadowY * H);
            int r = Math.Max(0, (int)Math.Round(l.shadowSoft * H / 3f));
            return Math.Abs(dx) + Math.Abs(dy) + 3 * r + 2;
        }

        [ThreadStatic] static float[] shadeCover, shadeBuf, shadeTmp, bevelHeight;

        /// <summary>How far a layer's inner shadow reaches from where the layer changes, in points of a flag H high (for painting the
        /// flag again in part).</summary>
        public static int InnerReach(Layer l, int H)
        {
            if (!l.inner || l.clipped) return 0;
            int dx = (int)Math.Round(l.innerX * H), dy = (int)Math.Round(l.innerY * H);
            int r = Math.Max(0, (int)Math.Round(l.innerSoft * H / 3f));
            return Math.Abs(dx) + Math.Abs(dy) + 3 * r + 4;
        }

        /// <summary>A layer's inner shadow or glow, over it and only where it is: how much of each point the layer does not cover
        /// (as it is masked), moved, softened by three box blurs, spread, and laid in its colour over the layer.</summary>
        static void Inner(float[] buf, int W, int H, Layer l, int ox, int oy, int bw, int bh)
        {
            int dx = (int)Math.Round(l.innerX * H), dy = (int)Math.Round(l.innerY * H);
            int r = Math.Max(0, (int)Math.Round(l.innerSoft * H / 3f));
            int reach = Math.Abs(dx) + Math.Abs(dy) + 3 * r + 4;
            int cw = bw + 2 * reach, ch = bh + 2 * reach, n = cw * ch;
            if (shadeCover == null || shadeCover.Length < n) shadeCover = new float[n];
            else Array.Clear(shadeCover, 0, n);
            if (shadeBuf == null || shadeBuf.Length < n * 4) shadeBuf = new float[n * 4];
            else Array.Clear(shadeBuf, 0, n * 4);
            One(shadeBuf, W, H, l, ox - reach, oy - reach, cw, ch, shadeCover, null);
            // (the shade at a point: how much is not covered as far up and back as the shadow falls, so that it lies along the
            // edges toward the light)
            if (bevelHeight == null || bevelHeight.Length < n) bevelHeight = new float[n];
            float[] shade = bevelHeight;
            for (int y = 0; y < ch; y++)
            {
                int sy = y - dy;
                for (int x = 0; x < cw; x++)
                {
                    int sx = x - dx;
                    shade[y * cw + x] = sx >= 0 && sx < cw && sy >= 0 && sy < ch ? 1f - shadeCover[sy * cw + sx] : 1f;
                }
            }
            if (r > 0) Soften(shade, cw, ch, r);
            float gain = 1f / Math.Max(0.02f, 1f - Clamp01(l.innerSpread));
            float k = Clamp01(l.innerStrength) * Clamp01(l.opacity);
            Color c = l.innerColour;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    int j = (y + reach) * cw + (x + reach);
                    float cov = shadeCover[j];
                    if (cov <= 0.002f) continue;
                    float a = Clamp01(shade[j] * gain) * k * cov;
                    if (a <= 0.0005f) continue;
                    int i = (y * bw + x) * 4;
                    float keep = 1f - a;
                    buf[i] = c.r * a + buf[i] * keep;
                    buf[i + 1] = c.g * a + buf[i + 1] * keep;
                    buf[i + 2] = c.b * a + buf[i + 2] * keep;
                    buf[i + 3] = a + buf[i + 3] * keep;
                }
        }

        [ThreadStatic] static float[] satinOther;

        /// <summary>How far a satin's two copies are moved, across and down (points of a flag H high), and how soft (the box blur's radius).</summary>
        static void SatinShift(Layer l, int H, out int dx, out int dy, out int r)
        {
            double a = l.satinAngle * Math.PI / 180.0;
            float d = Math.Max(0f, l.satinDistance) * H;
            dx = (int)Math.Round(Math.Cos(a) * d);
            dy = (int)Math.Round(-Math.Sin(a) * d);
            r = Math.Max(0, (int)Math.Round(l.satinSize * H / 3f));
        }

        /// <summary>How far a layer's satin reaches from where the layer changes, in points of a flag H high (for painting the flag
        /// again in part).</summary>
        public static int SatinReach(Layer l, int H)
        {
            if (!l.satin || l.clipped) return 0;
            SatinShift(l, H, out int dx, out int dy, out int r);
            return Math.Abs(dx) + Math.Abs(dy) + 3 * r + 4;
        }

        /// <summary>A layer's satin, over it and only where it is: how much of each point the layer covers (as it is masked), moved
        /// one way along the satin's angle and the other way, each softened by three box blurs; where the two differ (or, turned
        /// about, where they agree) its colour laid over the layer. The angle is kept on the flag, as the shadows' are.</summary>
        static void Satin(float[] buf, int W, int H, Layer l, int ox, int oy, int bw, int bh)
        {
            SatinShift(l, H, out int dx, out int dy, out int r);
            int reach = Math.Abs(dx) + Math.Abs(dy) + 3 * r + 4;
            int cw = bw + 2 * reach, ch = bh + 2 * reach, n = cw * ch;
            if (shadeCover == null || shadeCover.Length < n) shadeCover = new float[n];
            else Array.Clear(shadeCover, 0, n);
            if (shadeBuf == null || shadeBuf.Length < n * 4) shadeBuf = new float[n * 4];
            else Array.Clear(shadeBuf, 0, n * 4);
            One(shadeBuf, W, H, l, ox - reach, oy - reach, cw, ch, shadeCover, null);
            if (bevelHeight == null || bevelHeight.Length < n) bevelHeight = new float[n];
            if (satinOther == null || satinOther.Length < n) satinOther = new float[n];
            float[] one = bevelHeight, other = satinOther;
            for (int y = 0; y < ch; y++)
            {
                int ay = y - dy, by = y + dy;
                bool aIn = ay >= 0 && ay < ch, bIn = by >= 0 && by < ch;
                for (int x = 0; x < cw; x++)
                {
                    int ax = x - dx, bx = x + dx;
                    one[y * cw + x] = aIn && ax >= 0 && ax < cw ? shadeCover[ay * cw + ax] : 0f;
                    other[y * cw + x] = bIn && bx >= 0 && bx < cw ? shadeCover[by * cw + bx] : 0f;
                }
            }
            if (r > 0)
            {
                Soften(one, cw, ch, r);
                Soften(other, cw, ch, r);
            }
            float k = Clamp01(l.satinStrength) * Clamp01(l.opacity);
            Color c = l.satinColour;
            bool invert = l.satinInvert;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    int j = (y + reach) * cw + (x + reach);
                    float cov = shadeCover[j];
                    if (cov <= 0.002f) continue;
                    float s = Math.Abs(one[j] - other[j]);
                    if (invert) s = 1f - s;
                    float a = Clamp01(s) * k * cov;
                    if (a <= 0.0005f) continue;
                    int i = (y * bw + x) * 4;
                    float keep = 1f - a;
                    buf[i] = c.r * a + buf[i] * keep;
                    buf[i + 1] = c.g * a + buf[i + 1] * keep;
                    buf[i + 2] = c.b * a + buf[i + 2] * keep;
                    buf[i + 3] = a + buf[i + 3] * keep;
                }
        }

        static int BevelRadius(Layer l, int H) => Math.Max(1, (int)Math.Round(l.bevelSize * H / 3f));

        /// <summary>How far a layer's bevel reaches from where the layer changes, in points of a flag H high (for painting the flag
        /// again in part).</summary>
        public static int BevelReach(Layer l, int H) => !l.bevel || l.clipped ? 0 : 3 * BevelRadius(l, H) + 3;

        /// <summary>A layer's bevel, over it: how much of each point the layer covers (as it is masked), softened into a height by
        /// three box blurs, and lit from the light's side: lighter where its edge slopes toward the light, darker where away, within
        /// the layer only.</summary>
        static void Bevel(float[] buf, int W, int H, Layer l, int ox, int oy, int bw, int bh)
        {
            int r = BevelRadius(l, H);
            int reach = 3 * r + 2;
            int cw = bw + 2 * reach, ch = bh + 2 * reach, n = cw * ch;
            if (shadeCover == null || shadeCover.Length < n) shadeCover = new float[n];
            else Array.Clear(shadeCover, 0, n);
            if (shadeBuf == null || shadeBuf.Length < n * 4) shadeBuf = new float[n * 4];
            else Array.Clear(shadeBuf, 0, n * 4);
            One(shadeBuf, W, H, l, ox - reach, oy - reach, cw, ch, shadeCover, null);
            if (bevelHeight == null || bevelHeight.Length < n) bevelHeight = new float[n];
            Array.Copy(shadeCover, bevelHeight, n);
            Soften(bevelHeight, cw, ch, r);
            // (toward the light, on the flag, its top row first; the slope made about 1 at its steepest)
            double t = l.bevelLight * Math.PI / 180.0;
            float lx = (float)Math.Cos(t), ly = -(float)Math.Sin(t), depth = 2.5f * r;
            float k = Clamp01(l.bevelStrength) * Clamp01(l.opacity);
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    int j = (y + reach) * cw + (x + reach);
                    float cov = shadeCover[j];
                    if (cov <= 0.002f) continue;
                    float gx = (bevelHeight[j + 1] - bevelHeight[j - 1]) * 0.5f * depth, gy = (bevelHeight[j + cw] - bevelHeight[j - cw]) * 0.5f * depth;
                    float lit = -(gx * lx + gy * ly);
                    if (lit > 1f) lit = 1f; else if (lit < -1f) lit = -1f;
                    float a = Math.Abs(lit) * k * cov;
                    if (a <= 0.0005f) continue;
                    int i = (y * bw + x) * 4;
                    float keep = 1f - a, add = lit > 0f ? a : 0f;
                    buf[i] = add + buf[i] * keep;
                    buf[i + 1] = add + buf[i + 1] * keep;
                    buf[i + 2] = add + buf[i + 2] * keep;
                    buf[i + 3] = a + buf[i + 3] * keep;
                }
        }

        /// <summary>A layer's shadow or glow, under it: how much of each point the layer covers (as it is masked), moved, softened by
        /// three box blurs, spread, and laid in its colour over what is under it.</summary>
        static void Shadow(float[] buf, int W, int H, Layer l, int ox, int oy, int bw, int bh)
        {
            int dx = (int)Math.Round(l.shadowX * H), dy = (int)Math.Round(l.shadowY * H);
            int r = Math.Max(0, (int)Math.Round(l.shadowSoft * H / 3f));
            int reach = 3 * r + 1;
            int cw = bw + 2 * reach, ch = bh + 2 * reach, n = cw * ch;
            if (shadeCover == null || shadeCover.Length < n) shadeCover = new float[n];
            else Array.Clear(shadeCover, 0, n);
            if (shadeBuf == null || shadeBuf.Length < n * 4) shadeBuf = new float[n * 4];
            else Array.Clear(shadeBuf, 0, n * 4);
            // (the layer painted alone over the part of the flag its shadow here falls from, for how much it covers)
            One(shadeBuf, W, H, l, ox - dx - reach, oy - dy - reach, cw, ch, shadeCover, null);
            if (r > 0) Soften(shadeCover, cw, ch, r);
            float gain = 1f / Math.Max(0.02f, 1f - Clamp01(l.shadowSpread));
            float k = Clamp01(l.shadowStrength) * Clamp01(l.opacity);
            Color c = l.shadowColour;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    float a = Clamp01(shadeCover[(y + reach) * cw + (x + reach)] * gain) * k;
                    if (a <= 0f) continue;
                    int i = (y * bw + x) * 4;
                    float keep = 1f - a;
                    buf[i] = c.r * a + buf[i] * keep;
                    buf[i + 1] = c.g * a + buf[i + 1] * keep;
                    buf[i + 2] = c.b * a + buf[i + 2] * keep;
                    buf[i + 3] = a + buf[i + 3] * keep;
                }
        }

        /// <summary>Three box blurs of radius r, across and down, the points beyond the edges as those at them (the sums in doubles,
        /// so that a part painted alone comes out as the whole flag does).</summary>
        static void Soften(float[] f, int w, int h, int r)
        {
            int n = w * h;
            if (shadeTmp == null || shadeTmp.Length < n) shadeTmp = new float[n];
            float[] tmp = shadeTmp;
            double k = 1.0 / (r + r + 1);
            for (int pass = 0; pass < 3; pass++)
            {
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    double sum = 0;
                    for (int x = -r - 1; x < r; x++) sum += f[row + Math.Min(w - 1, Math.Max(0, x))];
                    for (int x = 0; x < w; x++)
                    {
                        sum += f[row + Math.Min(w - 1, x + r)] - f[row + Math.Max(0, x - r - 1)];
                        tmp[row + x] = (float)(sum * k);
                    }
                }
                for (int x = 0; x < w; x++)
                {
                    double sum = 0;
                    for (int y = -r - 1; y < r; y++) sum += tmp[Math.Min(h - 1, Math.Max(0, y)) * w + x];
                    for (int y = 0; y < h; y++)
                    {
                        sum += tmp[Math.Min(h - 1, y + r) * w + x] - tmp[Math.Max(0, y - r - 1) * w + x];
                        f[y * w + x] = (float)(sum * k);
                    }
                }
            }
        }
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>Whether a layer painted alone over nothing on a flag W by H comes out as its own points, each as it is: a paint
        /// layer of the flag's size where it was made (not moved, sized or turned), fully seen, with no mask, shadow, satin, inner
        /// shadow, bevel or overlay. Each of its points then falls on one of the flag's, and is laid over nothing as it is (see
        /// One and Sample). Only exactly so: a point's worth off, or a little less seen, and it is painted.</summary>
        public static bool AsItsPoints(Layer l, int W, int H)
        {
            if (l.kind != Kind.Paint || l.pixels == null || l.pw != W || l.ph != H) return false;
            if (l.x != 0.5f || l.y != 0.5f || l.turn != 0f || l.opacity < 1f || l.mask != null) return false;
            Size(l, H, out float hw, out float hh);
            if (hw != W * 0.5f || hh != H * 0.5f) return false;
            if ((l.shadow && l.shadowStrength > 0.002f) || (l.satin && l.satinStrength > 0.002f) || (l.inner && l.innerStrength > 0.002f)
                || (l.bevel && l.bevelStrength > 0.002f)) return false;
            Overlay over = OverlayOf(l, hw, hh, H);
            return !(over.colour || over.gradient || over.pattern);
        }

        /// <summary>Such a layer as it is painted alone (see AsItsPoints): its points, those not seen at all made clear black, as
        /// Paint leaves them.</summary>
        public static Color32[] ItsPoints(Layer l)
        {
            var px = (Color32[])l.pixels.Clone();
            for (int i = 0; i < px.Length; i++)
                if (px[i].a == 0) px[i] = new Color32(0, 0, 0, 0);
            return px;
        }

        /// <summary>A copy of a layer to paint alone for what it covers: whole and seen through nowhere, in one colour (a picture
        /// in its own), its outline only if `outlined`, none of its styles (a shadow or glow, an inner one, a satin, a bevel, an
        /// overlay), its mask or its blend; moved, sized, turned, slanted, bent, warped or distorted as it is.</summary>
        public static Layer Bare(Layer l, bool outlined)
        {
            Layer c = l.Copy();
            c.opacity = 1f;
            c.hidden = false;
            c.typeMask = false;
            c.selOutline = false;
            c.clipped = false;
            c.mask = null;
            c.blend = Blend.Normal;
            if (!outlined) c.outline = 0f;
            c.shadow = c.inner = c.satin = c.bevel = false;
            c.colourOver = c.gradientOver = c.patternOver = false;
            if (c.kind != Kind.Picture)
            {
                c.paint = Colouring.Plain;
                c.a = Color.white;
                c.line = Color.white;
            }
            return c;
        }

        /// <summary>How much of each point of a flag painted by Paint is covered (w by h, the top row first, 0 to 1): its points'
        /// seeing-through, Paint's rows being from the foot up, as a texture has them.</summary>
        public static float[] Covers(byte[] raw, int w, int h)
        {
            var cover = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                int o = (h - 1 - y) * w * 4 + 3;
                for (int x = 0; x < w; x++, o += 4) cover[y * w + x] = raw[o] / 255f;
            }
            return cover;
        }

        /// <summary>How big a layer is on the flag, in points, before it is turned: half its width and half its height (words
        /// along a path: their path's box, as a shape's).</summary>
        public static void Size(Layer l, float H, out float hw, out float hh)
        {
            if (l.kind == Kind.Text && !l.Along && l.glyphs != null && l.glyphs.w > 0)
            {
                float s = l.h * H / Math.Max(1f, l.glyphs.tall);
                hw = l.glyphs.w * s * 0.5f;
                hh = l.glyphs.h * s * 0.5f;
                return;
            }
            hw = Math.Max(0.5f, l.w * H * 0.5f);
            hh = Math.Max(0.5f, l.h * H * 0.5f);
        }

        /// <summary>An adjustment layer: the colours under it changed its way, as much as it is seen (its opacity and mask, and,
        /// clipped, where the layer under it is), and mixed with them by its blend. How much is seen of them is kept as it was.</summary>
        static void Adjusting(float[] buf, int W, int H, Layer l, int ox, int oy, int bw, int bh, float[] keep, float[] clip)
        {
            Adjust.Change change = Adjust.Point(l.way, l.Values, l.wayToggled, l.a, l.b, l.Stops());
            Picture mask = l.mask != null ? l.mask.image : null;
            float op = Clamp01(l.opacity);
            bool blend = l.blend != Blend.Normal;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    int k = y * bw + x;
                    float m = 1f;
                    if (mask != null)
                    {
                        Sample(mask, (ox + x + 0.5f) / W, (oy + y + 0.5f) / H, out float mr, out float mg, out float mb, out float ma);
                        m = Clamp01(1f - ma + 0.299f * mr + 0.587f * mg + 0.114f * mb);
                    }
                    // (the layers clipped to it are seen where it is: all over, but for its mask)
                    if (keep != null) keep[k] = m;
                    if (change == null) continue;
                    if (clip != null) m *= clip[k];
                    m *= op;
                    int i = k * 4;
                    float a = buf[i + 3];
                    if (m <= 0f || a <= 0.0005f) continue;
                    float inv = 1f / a;
                    float r = Clamp01(buf[i] * inv), g = Clamp01(buf[i + 1] * inv), b = Clamp01(buf[i + 2] * inv);
                    float nr = r, ng = g, nb = b;
                    change(ref nr, ref ng, ref nb);
                    nr = Clamp01(nr); ng = Clamp01(ng); nb = Clamp01(nb);
                    if (blend) Mix(l.blend, r, g, b, nr, ng, nb, out nr, out ng, out nb);
                    buf[i] = (r + (nr - r) * m) * a;
                    buf[i + 1] = (g + (ng - g) * m) * a;
                    buf[i + 2] = (b + (nb - b) * m) * a;
                }
        }

        /// <summary>Whether a layer is bent into an arc (a paint layer never is: it is painted on as it lies).</summary>
        public static bool Bent(Layer l) => l.kind != Kind.Paint && l.kind != Kind.Adjust && Math.Abs(l.bend) >= 0.005f;

        /// <summary>Whether a layer is slanted (any but an adjustment layer may be, a paint layer too).</summary>
        public static bool Slanted(Layer l) => l.kind != Kind.Adjust && (Math.Abs(l.slant) >= 0.01f || Math.Abs(l.slantDown) >= 0.01f);

        /// <summary>A layer's slants as the shears they are, as a paint program's free transform skews: across, a point of the
        /// layer's own moved across by `sx` times how far down it is, the other way (its top to the right for more than nothing,
        /// down being more); then down, by `sy` times how far across it then is (its right side down for more than nothing).
        /// Each a shear, so the two together never squash it flat, whatever they are, and it is as big as it was.</summary>
        public static void Shears(Layer l, out float sx, out float sy)
        {
            sx = (float)Math.Tan(Mathf.Clamp(l.slant, -70f, 70f) * Mathf.Deg2Rad);
            sy = (float)Math.Tan(Mathf.Clamp(l.slantDown, -70f, 70f) * Mathf.Deg2Rad);
        }

        /// <summary>A point of a layer's own (from its middle, not turned) where the slants take it (still not turned).</summary>
        public static void Slant(float sx, float sy, ref float x, ref float y) { x -= sx * y; y += sy * x; }

        /// <summary>Where the slants took a point (from the layer's middle, not turned) back to the layer's own: Slant undone.</summary>
        public static void Unslant(float sx, float sy, ref float x, ref float y) { y -= sy * x; x += sx * y; }

        /// <summary>How much further from its middle any point of a layer may be, slanted, than it was: the most each shear
        /// stretches anything, one after the other.</summary>
        public static float Stretch(float sx, float sy) =>
            (Math.Abs(sx) + (float)Math.Sqrt(sx * sx + 4f)) * 0.5f * (Math.Abs(sy) + (float)Math.Sqrt(sy * sy + 4f)) * 0.5f;

        /// <summary>Whether a layer is distorted: its corners each moved where they were taken, as a paint program's distort (a
        /// shape, words or a picture; a paint layer's box is round what is painted, which painting more would change).</summary>
        public static bool Pinned(Layer l) => Warp.Pins(l.kind, l.pin);

        /// <summary>Where a layer's own points (from its middle, not turned) are drawn, slanted and distorted, and back again: by
        /// the slants alone, the shears they are; distorted, by the perspective that takes the layer's box to its four corners
        /// as they were placed (each where the slants put it, moved by its pin, in parts of the layer's width and height),
        /// straight lines staying straight, as a paint program's distort and perspective do.</summary>
        public struct Warp
        {
            public bool pinned;
            public float kx, ky;
            // (the layer's own to drawn: x = (m0 u + m1 v + m2) / (m6 u + m7 v + m8), y the same with m3 to m5; n the way back)
            double m0, m1, m2, m3, m4, m5, m6, m7, m8, n0, n1, n2, n3, n4, n5, n6, n7, n8;

            /// <summary>Whether `pin` distorts a layer of this kind (none for a paint or an adjustment layer).</summary>
            public static bool Pins(Kind kind, float[] pin)
            {
                if (pin == null || pin.Length != 8 || kind == Kind.Paint || kind == Kind.Adjust) return false;
                for (int k = 0; k < 8; k++) if (Math.Abs(pin[k]) > 1e-5f) return true;
                return false;
            }

            /// <summary>A layer's corners (top left, top right, bottom right, bottom left) where its slants (as shears) and pins put
            /// them, from its middle, not turned; `hw` and `hh` half its width and height.</summary>
            public static Vector2[] Corners(float kx, float ky, float hw, float hh, float[] pin)
            {
                var q = new Vector2[4];
                for (int k = 0; k < 4; k++)
                {
                    float x = k == 0 || k == 3 ? -hw : hw, y = k < 2 ? -hh : hh;
                    Slant(kx, ky, ref x, ref y);
                    if (pin != null && pin.Length == 8) { x += pin[2 * k] * 2f * hw; y += pin[2 * k + 1] * 2f * hh; }
                    q[k] = new Vector2(x, y);
                }
                return q;
            }

            /// <summary>Whether four corners, round the way a box's go, make a box not folded over itself nor flat: each turn from
            /// one side to the next the way a box's turn.</summary>
            public static bool Convex(Vector2[] q)
            {
                double least = double.MaxValue, longest = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    Vector2 a = q[(k + 1) % 4] - q[k], b = q[(k + 2) % 4] - q[(k + 1) % 4];
                    least = Math.Min(least, (double)a.x * b.y - (double)a.y * b.x);
                    longest = Math.Max(longest, (double)a.sqrMagnitude);
                }
                return least > 1e-3 * longest;
            }

            /// <summary>The warp of a layer of this kind, `hw` by `hh` (half its width and height), slanted and pinned so; pins that
            /// would fold it over itself are not taken (it is slanted alone).</summary>
            public static Warp Of(Kind kind, float hw, float hh, float slant, float slantDown, float[] pin)
            {
                var w = new Warp
                {
                    kx = (float)Math.Tan(Mathf.Clamp(slant, -70f, 70f) * Mathf.Deg2Rad),
                    ky = (float)Math.Tan(Mathf.Clamp(slantDown, -70f, 70f) * Mathf.Deg2Rad),
                };
                if (!Pins(kind, pin) || hw <= 0f || hh <= 0f) return w;
                Vector2[] q = Corners(w.kx, w.ky, hw, hh, pin);
                if (!Convex(q)) return w;
                // (a square's corners to these, as Heckbert gives it; then the layer's own points to the square's)
                double sx = q[0].x - q[1].x + q[2].x - q[3].x, sy = q[0].y - q[1].y + q[2].y - q[3].y, g = 0.0, h = 0.0;
                if (Math.Abs(sx) > 1e-9 || Math.Abs(sy) > 1e-9)
                {
                    double dx1 = q[1].x - q[2].x, dx2 = q[3].x - q[2].x, dy1 = q[1].y - q[2].y, dy2 = q[3].y - q[2].y;
                    double den = dx1 * dy2 - dx2 * dy1;
                    if (Math.Abs(den) < 1e-12) return w;
                    g = (sx * dy2 - dx2 * sy) / den;
                    h = (dx1 * sy - sx * dy1) / den;
                }
                double a = q[1].x - q[0].x + g * q[1].x, b = q[3].x - q[0].x + h * q[3].x, c = q[0].x;
                double d = q[1].y - q[0].y + g * q[1].y, e = q[3].y - q[0].y + h * q[3].y, f = q[0].y;
                double iw = 0.5 / hw, ih = 0.5 / hh;
                w.m0 = a * iw; w.m1 = b * ih; w.m2 = 0.5 * (a + b) + c;
                w.m3 = d * iw; w.m4 = e * ih; w.m5 = 0.5 * (d + e) + f;
                w.m6 = g * iw; w.m7 = h * ih; w.m8 = 0.5 * (g + h) + 1.0;
                // (and back: the cofactors over the determinant)
                double c0 = w.m4 * w.m8 - w.m5 * w.m7, c1 = w.m5 * w.m6 - w.m3 * w.m8, c2 = w.m3 * w.m7 - w.m4 * w.m6;
                double det = w.m0 * c0 + w.m1 * c1 + w.m2 * c2;
                if (Math.Abs(det) < 1e-18 || w.m8 <= 0.0) return w;
                double id = 1.0 / det;
                w.n0 = c0 * id; w.n1 = (w.m2 * w.m7 - w.m1 * w.m8) * id; w.n2 = (w.m1 * w.m5 - w.m2 * w.m4) * id;
                w.n3 = c1 * id; w.n4 = (w.m0 * w.m8 - w.m2 * w.m6) * id; w.n5 = (w.m2 * w.m3 - w.m0 * w.m5) * id;
                w.n6 = c2 * id; w.n7 = (w.m1 * w.m6 - w.m0 * w.m7) * id; w.n8 = (w.m0 * w.m4 - w.m1 * w.m3) * id;
                w.pinned = true;
                return w;
            }

            /// <summary>Where a point of the layer's own (from its middle, not turned) is drawn, from its middle, not turned.</summary>
            public Vector2 Map(Vector2 p)
            {
                if (!pinned) { float x = p.x, y = p.y; Slant(kx, ky, ref x, ref y); return new Vector2(x, y); }
                double wd = m6 * p.x + m7 * p.y + m8;
                if (Math.Abs(wd) < 1e-12) wd = wd < 0.0 ? -1e-12 : 1e-12;
                return new Vector2((float)((m0 * p.x + m1 * p.y + m2) / wd), (float)((m3 * p.x + m4 * p.y + m5) / wd));
            }

            /// <summary>How far in front a point of the layer's own is drawn, its middle's 1: nothing or less, past where the
            /// perspective takes it out of sight; the larger, the smaller it is drawn.</summary>
            public double Ahead(Vector2 p) => pinned ? (m6 * p.x + m7 * p.y + m8) / m8 : 1.0;

            /// <summary>The point of the layer's own drawn at (x, y) (from its middle, not turned), or false where none is: past
            /// where the perspective takes it out of sight.</summary>
            public bool Unmap(ref float x, ref float y)
            {
                if (!pinned) { Unslant(kx, ky, ref x, ref y); return true; }
                double wd = n6 * x + n7 * y + n8;
                if (wd <= 1e-12) return false;
                double u = (n0 * x + n1 * y + n2) / wd, v = (n3 * x + n4 * y + n5) / wd;
                x = (float)u;
                y = (float)v;
                return true;
            }

            public bool Unmap(Vector2 q, out Vector2 p)
            {
                float x = q.x, y = q.y;
                bool seen = Unmap(ref x, ref y);
                p = new Vector2(x, y);
                return seen;
            }

            /// <summary>How far from the layer's middle anything within `rx` across and `ry` down of it (in its own points) is drawn,
            /// distorted; `whole` if any of that is all but out of sight.</summary>
            public float Reach(float rx, float ry, float whole)
            {
                float most = 0f;
                for (int k = 0; k < 4; k++)
                {
                    var p = new Vector2(k == 0 || k == 3 ? -rx : rx, k < 2 ? -ry : ry);
                    if (Ahead(p) <= 1e-3) return whole;
                    most = Math.Max(most, Map(p).magnitude);
                }
                return Math.Min(whole, most + 2f);
            }
        }

        /// <summary>A point of a layer bent into an arc, its middle line along a circle (the middle up for a bend more than nothing,
        /// down for less, all the way a half circle), as the point of the layer lying straight that is seen there: its place along
        /// the arc, and how far over or under the arc it is. In the layer's own places (across, down, from its middle), `hw` half its
        /// width. A point of the straight layer at (x, y) is no further from the middle bent than the square root of y squared and
        /// x squared times (1 + y / the circle's radius): the reach above.</summary>
        public static void Unbend(float bend, float hw, ref float lx, ref float ly)
        {
            if (Math.Abs(bend) < 0.005f || hw <= 0f) return;
            double r = 2.0 * hw / (Math.Abs(bend) * Math.PI);
            double dx = lx;
            if (bend > 0f)
            {
                double dy = ly - r;                       // (from the circle's middle, under the layer)
                double d = Math.Sqrt(dx * dx + dy * dy);
                lx = (float)(Math.Atan2(dx, -dy) * r);
                ly = (float)(r - d);
            }
            else
            {
                double dy = ly + r;                       // (from the circle's middle, over the layer)
                double d = Math.Sqrt(dx * dx + dy * dy);
                lx = (float)(Math.Atan2(dx, dy) * r);
                ly = (float)(d - r);
            }
        }

        /// <summary>Where a point of a layer lying straight is drawn bent into its arc (Unbend undone): along the circle as far
        /// as it was across, and as far over or under it as it was.</summary>
        public static void Bend(float bend, float hw, ref float lx, ref float ly)
        {
            if (Math.Abs(bend) < 0.005f || hw <= 0f) return;
            double r = 2.0 * hw / (Math.Abs(bend) * Math.PI), a = lx / r;
            if (bend > 0f)
            {
                double d = r - ly;                        // (from the circle's middle, under the layer)
                lx = (float)(d * Math.Sin(a));
                ly = (float)(r - d * Math.Cos(a));
            }
            else
            {
                double d = r + ly;                        // (from the circle's middle, over the layer)
                lx = (float)(d * Math.Sin(a));
                ly = (float)(d * Math.Cos(a) - r);
            }
        }

        /// <summary>A layer's overlays, worked out once for it: whether each is on and how strong, its colours, and the gradient's
        /// way across the layer (its angle on the flag turned into the layer's own, so that it keeps its way on the flag however
        /// the layer is turned, and follows the layer round where it is bent) with how far the layer reaches along it and across.</summary>
        struct Overlay
        {
            public bool colour, gradient, pattern;
            public float colourK, gradientK, cos, sin, alongReach, acrossReach, patternK, pcos, psin, period;
            public int style, pstyle;
            public Color c, from, to, pc;
            public Color[] ramp;                // the gradient's colours at 256 places, if it has more than two
        }

        static Overlay OverlayOf(Layer l, float hw, float hh, float H)
        {
            var o = new Overlay();
            o.colour = l.colourOver && l.overStrength > 0f;
            o.gradient = l.gradientOver && l.gradientStrength > 0f;
            o.pattern = l.patternOver && l.patternStrength > 0f;
            if (!o.colour && !o.gradient && !o.pattern) return o;
            o.colourK = Clamp01(l.overStrength); o.c = l.overColour;
            o.gradientK = Clamp01(l.gradientStrength); o.from = l.gradientFrom; o.to = l.gradientTo; o.style = l.gradientStyle;
            Ramp stops = o.gradient ? l.Stops() : null;
            o.ramp = stops != null ? stops.Table() : null;
            double way = (l.gradientAngle + l.turn) * Math.PI / 180.0;
            o.cos = (float)Math.Cos(way); o.sin = (float)Math.Sin(way);
            o.alongReach = Math.Max(0.5f, hw * Math.Abs(o.cos) + hh * Math.Abs(o.sin));
            o.acrossReach = Math.Max(0.5f, hw * Math.Abs(o.sin) + hh * Math.Abs(o.cos));
            // (the pattern's repeat a share of the flag's height, the same at any size the flag is painted; its angle on the flag)
            o.patternK = Clamp01(l.patternStrength); o.pc = l.patternColour; o.pstyle = l.patternStyle;
            o.period = Math.Max(2f, l.patternSize * H);
            double pway = (l.patternAngle + l.turn) * Math.PI / 180.0;
            o.pcos = (float)Math.Cos(pway); o.psin = (float)Math.Sin(pway);
            return o;
        }

        /// <summary>A layer's overlays laid on its colour at (lx, ly) of it, its colour as much of it as `al` covers: the pattern,
        /// the gradient over it, then the colour over that, each as strong as it is set (the order of a paint program's layer
        /// styles).</summary>
        static void Lay(ref Overlay o, float lx, float ly, float hw, float hh, float al, ref float r, ref float g, ref float b)
        {
            if (o.pattern)
            {
                // (the pattern's own across and down, in repeats from the layer's middle; its edges a point soft)
                float u = (lx * o.pcos - ly * o.psin) / o.period, v = (lx * o.psin + ly * o.pcos) / o.period;
                float k = o.patternK * Clamp01(0.5f - Pattern(o.pstyle, u, v) * o.period);
                if (k > 0f)
                {
                    r += (o.pc.r * al - r) * k;
                    g += (o.pc.g * al - g) * k;
                    b += (o.pc.b * al - b) * k;
                }
            }
            if (o.gradient)
            {
                // (how far along the gradient's way from the layer's middle, and across it)
                float along = lx * o.cos - ly * o.sin, across = lx * o.sin + ly * o.cos, t;
                switch (o.style)
                {
                    case 1: { float u = lx / Math.Max(0.5f, hw), v = ly / Math.Max(0.5f, hh); t = (float)Math.Sqrt(u * u + v * v); break; }
                    case 2: t = Math.Abs(along) / o.alongReach; break;
                    case 3: t = Math.Abs(along) / o.alongReach + Math.Abs(across) / o.acrossReach; break;
                    case 4: t = (float)(Math.Atan2(-across, along) / (2.0 * Math.PI)); if (t < 0f) t += 1f; break;
                    default: t = (along / o.alongReach + 1f) * 0.5f; break;
                }
                t = Clamp01(t);
                float k = o.gradientK;
                if (o.ramp != null)
                {
                    // (a gradient of more colours: where it is clear, the layer's own colour shows through)
                    Color c = o.ramp[(int)(t * 255f + 0.5f)];
                    k *= c.a;
                    r += (c.r * al - r) * k;
                    g += (c.g * al - g) * k;
                    b += (c.b * al - b) * k;
                }
                else
                {
                    r += ((o.from.r + (o.to.r - o.from.r) * t) * al - r) * k;
                    g += ((o.from.g + (o.to.g - o.from.g) * t) * al - g) * k;
                    b += ((o.from.b + (o.to.b - o.from.b) * t) * al - b) * k;
                }
            }
            if (o.colour)
            {
                float k = o.colourK;
                r += (o.c.r * al - r) * k;
                g += (o.c.g * al - g) * k;
                b += (o.c.b * al - b) * k;
            }
        }

        /// <summary>How many patterns a pattern overlay has: stripes, checks, dots, a grid, chevrons, waves, stars and diamonds.</summary>
        public const int Patterns = 8;

        // (a pattern's five-pointed star, in repeats about its middle: its points 0.3 out and between them 0.38 of that, upright)
        static readonly float[] StarX = StarPoints(true), StarY = StarPoints(false);

        static float[] StarPoints(bool across)
        {
            var p = new float[10];
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5;
                float r = i % 2 == 0 ? 0.3f : 0.3f * 0.382f;
                p[i] = (float)(across ? Math.Cos(a) : Math.Sin(a)) * r;
            }
            return p;
        }

        static float Frac(float x) => x - (float)Math.Floor(x);

        /// <summary>A pattern's distance at (u, v), in repeats from the layer's middle, less than nought on its marks: stripes,
        /// checks, dots, a grid, chevrons, waves, stars or diamonds, one of its marks on the middle (the dots, stars and diamonds in
        /// rows, each row half a repeat along from the last).</summary>
        internal static float Pattern(int style, float u, float v)
        {
            switch (style)
            {
                case 1:
                {
                    // (checks: squares half a repeat across, one on the middle; the distance to the nearest of their sides)
                    float a = Frac(u + 0.25f), b = Frac(v + 0.25f);
                    float edge = Math.Min(Math.Abs(Frac(2f * a + 0.5f) - 0.5f), Math.Abs(Frac(2f * b + 0.5f) - 0.5f)) * 0.5f;
                    return (a < 0.5f) == (b < 0.5f) ? -edge : edge;
                }
                case 2:
                case 6:
                case 7:
                {
                    float row = (float)Math.Floor(v + 0.5f);
                    float cu = Frac(u + 0.5f + ((((int)row) & 1) != 0 ? 0.5f : 0f)) - 0.5f, cv = v - row;
                    if (style == 2) return (float)Math.Sqrt(cu * cu + cv * cv) - 0.22f;
                    if (style == 6) return Polygon(cu, cv, StarX, StarY);
                    return (Math.Abs(cu) + Math.Abs(cv) - 0.3f) * 0.7071f;
                }
                case 3:
                {
                    // (a grid: lines a tenth of a repeat wide, a square of it on the middle)
                    float cu = Frac(u + 0.5f) - 0.5f, cv = Frac(v + 0.5f) - 0.5f;
                    return Math.Min(0.5f - Math.Abs(cu), 0.5f - Math.Abs(cv)) - 0.05f;
                }
                case 4:
                {
                    // (chevrons: stripes bent up and down every half repeat; the distance taken across their slope)
                    float c = Frac(v + Math.Abs(Frac(u + 0.5f) - 0.5f) + 0.5f) - 0.5f;
                    return (Math.Abs(c) - 0.25f) * 0.7071f;
                }
                case 5:
                {
                    // (waves: stripes along a sine; the distance taken across its slope)
                    double w = 2.0 * Math.PI * u;
                    float c = Frac(v + 0.12f * (float)Math.Sin(w) + 0.5f) - 0.5f;
                    float slope = 0.12f * (float)(2.0 * Math.PI * Math.Cos(w));
                    return (Math.Abs(c) - 0.25f) / (float)Math.Sqrt(1f + slope * slope);
                }
                default:
                {
                    // (stripes: bands half a repeat wide, one on the middle)
                    float c = Frac(v + 0.5f) - 0.5f;
                    return Math.Abs(c) - 0.25f;
                }
            }
        }

        /// <summary>One layer over those under it, in the part of the flag from (ox, oy), bw by bh, that `buf` holds.</summary>
        static void One(float[] buf, int W, int H, Layer l, int ox, int oy, int bw, int bh, float[] keep, float[] clip)
        {
            float cx = l.x * W, cy = l.y * H;
            Size(l, H, out float hw, out float hh);
            Glyphs g = null;
            float s = 1f;
            if (l.kind == Kind.Text)
            {
                g = l.glyphs;
                l.leftOut = 0;
                if (g == null || g.w == 0) return;
                s = (l.Along ? l.wordSize : l.h) * H / Math.Max(1f, g.tall);
            }
            Picture pic = null;
            bool points = l.kind == Kind.Picture || l.kind == Kind.Paint;   // (a paint layer is painted as a picture of its own points)
            if (points)
            {
                pic = l.image;
                if (pic == null || pic.px == null) return;
            }
            float ow = points ? 0f : Math.Max(0f, l.outline * H);
            if (g != null) ow = Math.Min(ow, Pad * 0.9f * s);   // (no further than the letters' field reaches)
            // (words along a path: each letter set on it, see Paths.Along; never bent, warped nor distorted, the path turned and
            // slanted with the layer's box)
            Paths.Along onPath = g != null && l.Along ? Paths.Along.Of(l, g, s, W, H, ow + 2f) : null;
            if (onPath != null) l.leftOut = onPath.Out;   // (for the mark on its box: see Layer.leftOut)
            if (onPath != null && onPath.Count == 0) return;
            // (warped, see Warps: its mesh made, or kept on this thread from the last time, as far past its box as its outline
            // reaches; how far across and down from its middle any of it then lies, before it is bent)
            Warps.Field wf = onPath == null && Warps.Warped(l) ? Warps.FieldOf(l, hw, hh, ow + 2f) : null;
            float ax = wf != null ? wf.across : hw + ow, ay = wf != null ? wf.down : hh + ow;
            // (bent into an arc, its points no further from its middle than this: see Unbend. A point x across and y over the
            // arc's middle is no further than the square root of x and y squared and x squared times y over the circle's radius,
            // which is 2 hw over the bend times pi)
            bool bent = onPath == null && Bent(l);
            float reach = bent
                ? (float)Math.Sqrt(ax * ax + ay * ay + ax * ay * Math.Abs(l.bend) * Math.PI / 2.0 * Math.Max(1f, ax / hw)) + 2f
                : wf != null ? wf.reach + 2f : (float)Math.Sqrt(hw * hw + hh * hh) + ow + 2f;
            // (slanted, as much further as the slants may stretch it; distorted, as far as its corners went, or the square round
            // its middle that holds it bent, as the distortion draws that: the whole flag, if any of that is out of sight)
            bool slanted = onPath == null && Slanted(l);
            Shears(l, out float kx, out float ky);
            float flat = reach;
            if (slanted) reach *= Stretch(kx, ky);
            Warp warp = onPath == null && Pinned(l) ? Warp.Of(l.kind, hw, hh, l.slant, l.slantDown, l.pin) : default(Warp);
            bool pinned = warp.pinned;
            if (pinned) reach = bent ? warp.Reach(flat, flat, W + H) : warp.Reach(ax + 2f, ay + 2f, W + H);
            int x0 = Math.Max(ox, (int)(cx - reach)), x1 = Math.Min(ox + bw, (int)Math.Ceiling(cx + reach));
            int y0 = Math.Max(oy, (int)(cy - reach)), y1 = Math.Min(oy + bh, (int)Math.Ceiling(cy + reach));
            if (onPath != null)
            {
                // (as far as its letters reach, wherever round its path they stand)
                x0 = Math.Max(ox, (int)Math.Floor(onPath.x0));
                x1 = Math.Min(ox + bw, (int)Math.Ceiling(onPath.x1));
                y0 = Math.Max(oy, (int)Math.Floor(onPath.y0));
                y1 = Math.Min(oy + bh, (int)Math.Ceiling(onPath.y1));
            }
            float t = l.turn * Mathf.Deg2Rad, cos = (float)Math.Cos(t), sin = (float)Math.Sin(t);
            float op = Clamp01(l.opacity);
            Shape shape = l.kind == Kind.Shape ? new Shape(l, hw, hh, ow + 2f) : null;
            float[] field = g != null && onPath == null ? g.Field : null;
            Picture mask = l.mask != null ? l.mask.image : null;
            bool blend = l.blend != Blend.Normal;
            Overlay over = OverlayOf(l, hw, hh, H);
            bool overs = over.colour || over.gradient || over.pattern;
            for (int py = y0; py < y1; py++)
            {
                for (int px = x0; px < x1; px++)
                {
                    float dx = px + 0.5f - cx, dy = py + 0.5f - cy;
                    float lx = dx * cos + dy * sin, ly = -dx * sin + dy * cos;
                    if (pinned) { if (!warp.Unmap(ref lx, ref ly)) continue; }
                    else if (slanted) Unslant(kx, ky, ref lx, ref ly);
                    if (bent) Unbend(l.bend, hw, ref lx, ref ly);
                    if (wf != null && !wf.Unmap(ref lx, ref ly)) continue;
                    float r, gr, bl, al;
                    if (pic != null)
                    {
                        float cover = Clamp01(0.5f - Box(lx, ly, hw, hh));
                        if (cover <= 0f) continue;
                        Sample(pic, (lx + hw) / (2f * hw), (ly + hh) / (2f * hh), out r, out gr, out bl, out al);
                        r *= cover; gr *= cover; bl *= cover; al *= cover;
                        if (overs) Lay(ref over, lx, ly, hw, hh, al, ref r, ref gr, ref bl);
                    }
                    else
                    {
                        float sd = shape != null ? shape.Distance(lx, ly) : onPath != null ? onPath.Distance(px + 0.5f, py + 0.5f) : Words(g, field, lx, ly, hw, hh, s);
                        float fill = Clamp01(0.5f - sd);
                        float all = ow > 0f ? Clamp01(0.5f - (sd - ow)) : fill;
                        if (all <= 0f) continue;
                        Colour(l, lx, ly, hw, hh, out r, out gr, out bl);
                        // (the overlays on its fill only: its outline over them, as a paint program's stroke lies over its overlays)
                        if (overs) Lay(ref over, lx, ly, hw, hh, 1f, ref r, ref gr, ref bl);
                        float edge = all - fill;
                        r = r * fill + l.line.r * edge;
                        gr = gr * fill + l.line.g * edge;
                        bl = bl * fill + l.line.b * edge;
                        al = all;
                    }
                    int k = (py - oy) * bw + (px - ox);
                    if (mask != null)
                    {
                        // (the mask over the whole flag: dark hides, light shows, none shows)
                        Sample(mask, (px + 0.5f) / W, (py + 0.5f) / H, out float mr, out float mg, out float mb, out float ma);
                        float m = Clamp01(1f - ma + 0.299f * mr + 0.587f * mg + 0.114f * mb);
                        r *= m; gr *= m; bl *= m; al *= m;
                    }
                    if (keep != null) keep[k] = al;
                    if (clip != null) { float c = clip[k]; r *= c; gr *= c; bl *= c; al *= c; }
                    r *= op; gr *= op; bl *= op; al *= op;
                    if (al <= 0f) continue;
                    int i = k * 4;
                    float ab = buf[i + 3];
                    if (blend && ab > 0.0005f)
                    {
                        // (the layer's colour where something is under it: the two mixed its way, as much as that is seen)
                        float sr = r / al, sg = gr / al, sb = bl / al;
                        float inv = 1f / ab;
                        Mix(l.blend, buf[i] * inv, buf[i + 1] * inv, buf[i + 2] * inv, sr, sg, sb, out float xr, out float xg, out float xb);
                        float seen = Math.Min(1f, ab);
                        r = al * (sr + (xr - sr) * seen);
                        gr = al * (sg + (xg - sg) * seen);
                        bl = al * (sb + (xb - sb) * seen);
                    }
                    float rest = 1f - al;
                    buf[i] = r + buf[i] * rest;
                    buf[i + 1] = gr + buf[i + 1] * rest;
                    buf[i + 2] = bl + buf[i + 2] * rest;
                    buf[i + 3] = al + buf[i + 3] * rest;
                }
            }
        }

        // ---- blending: the W3C's Compositing and Blending Level 1, its formulas for each way (cb under, cs over)

        static void Mix(Blend how, float br, float bg, float bb, float sr, float sg, float sb, out float r, out float g, out float b)
        {
            switch (how)
            {
                case Blend.Hue: SetSat(sr, sg, sb, Sat(br, bg, bb), out r, out g, out b); SetLum(Lum(br, bg, bb), ref r, ref g, ref b); return;
                case Blend.Saturation: SetSat(br, bg, bb, Sat(sr, sg, sb), out r, out g, out b); SetLum(Lum(br, bg, bb), ref r, ref g, ref b); return;
                case Blend.Colour: r = sr; g = sg; b = sb; SetLum(Lum(br, bg, bb), ref r, ref g, ref b); return;
                case Blend.Luminosity: r = br; g = bg; b = bb; SetLum(Lum(sr, sg, sb), ref r, ref g, ref b); return;
            }
            r = Channel(how, br, sr); g = Channel(how, bg, sg); b = Channel(how, bb, sb);
        }

        static float Channel(Blend how, float cb, float cs)
        {
            cb = Clamp01(cb); cs = Clamp01(cs);
            switch (how)
            {
                case Blend.Multiply: return cb * cs;
                case Blend.Screen: return cb + cs - cb * cs;
                case Blend.Overlay: return Hard(cs, cb);
                case Blend.Darken: return Math.Min(cb, cs);
                case Blend.Lighten: return Math.Max(cb, cs);
                case Blend.ColourDodge: return cb <= 0f ? 0f : cs >= 1f ? 1f : Math.Min(1f, cb / (1f - cs));
                case Blend.ColourBurn: return cb >= 1f ? 1f : cs <= 0f ? 0f : 1f - Math.Min(1f, (1f - cb) / cs);
                case Blend.HardLight: return Hard(cb, cs);
                case Blend.SoftLight:
                    if (cs <= 0.5f) return cb - (1f - 2f * cs) * cb * (1f - cb);
                    float dd = cb <= 0.25f ? ((16f * cb - 12f) * cb + 4f) * cb : (float)Math.Sqrt(cb);
                    return cb + (2f * cs - 1f) * (dd - cb);
                case Blend.Difference: return Math.Abs(cb - cs);
                case Blend.Exclusion: return cb + cs - 2f * cb * cs;
                default: return cs;
            }
        }

        static float Hard(float cb, float cs) => cs <= 0.5f ? cb * 2f * cs : cb + (2f * cs - 1f) - cb * (2f * cs - 1f);

        internal static float Lum(float r, float g, float b) => 0.3f * r + 0.59f * g + 0.11f * b;
        static float Sat(float r, float g, float b) => Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));

        /// <summary>A colour given another's lightness, brought back within 0 to 1 keeping its hue.</summary>
        internal static void SetLum(float l, ref float r, ref float g, ref float b)
        {
            float d = l - Lum(r, g, b);
            r += d; g += d; b += d;
            float lum = Lum(r, g, b), n = Math.Min(r, Math.Min(g, b)), x = Math.Max(r, Math.Max(g, b));
            if (n < 0f) { float k = lum / Math.Max(1e-6f, lum - n); r = lum + (r - lum) * k; g = lum + (g - lum) * k; b = lum + (b - lum) * k; }
            if (x > 1f) { float k = (1f - lum) / Math.Max(1e-6f, x - lum); r = lum + (r - lum) * k; g = lum + (g - lum) * k; b = lum + (b - lum) * k; }
        }

        /// <summary>A colour given a saturation, its hue kept.</summary>
        static void SetSat(float r, float g, float b, float s, out float or, out float og, out float ob)
        {
            // (the largest becomes s, the least 0, the middle one in proportion)
            float x = Math.Max(r, Math.Max(g, b)), n = Math.Min(r, Math.Min(g, b));
            if (x - n <= 1e-6f) { or = og = ob = 0f; return; }
            float k = s / (x - n);
            or = (r - n) * k; og = (g - n) * k; ob = (b - n) * k;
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
            internal readonly float[] vx, vy;
            readonly Paths.Field path;         // (a path's outline, its points' distances true as far as `reach`)

            public Shape(Layer l, float hw, float hh, float reach = 2f)
            {
                form = l.form;
                this.hw = hw; this.hh = hh;
                detail = l.detail;
                if (form == Form.Path) path = Paths.FieldOf(l, hw, hh, reach);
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
                    case Form.Heart:
                    {
                        // (two round lobes, and under them a square stood on its corner whose upper sides run on into the lobes'
                        // edges, as a heart is drawn: the square's corners (0, 0), (0.5, 0.5), (0, 1) and (-0.5, 0.5), the lobes
                        // round (0.25, 0.75) and (-0.25, 0.75), as wide as √2/4, all from the point at the bottom, upwards; the
                        // whole from -HeartX to HeartX across and up to HeartY, made the layer's box)
                        float sx = hw / HeartX, sy = 2f * hh / HeartY;
                        vx = new[] { 0f, 0.5f * sx, 0f, -0.5f * sx }; vy = new[] { hh, hh - 0.5f * sy, hh - sy, hh - 0.5f * sy };
                        lobeX = 0.25f * sx; lobeY = hh - 0.75f * sy;
                        lobeA = Lobe * sx; lobeB = Lobe * sy;
                        break;
                    }
                    case Form.Arrow:
                    {
                        // (pointing into the flag, as the triangle does; its shaft as thick as the setting, of the head's height;
                        // the head as long as it is high, or as half the arrow's length if that is less)
                        float t = Math.Max(0.05f, Math.Min(0.95f, l.detail)) * hh, head = Math.Min(hh, hw);
                        vx = new[] { -hw, hw - head, hw - head, hw, hw - head, hw - head, -hw }; vy = new[] { -t, -t, -hh, 0f, hh, t, t };
                        break;
                    }
                    case Form.Sun:
                    {
                        // (a disc, and round it rays: each a narrow triangle from the disc's edge out to the box's, the first
                        // straight up, each as wide at its foot as seven tenths of its share of the way round. Its sides go on
                        // into the disc past its feet, to the middle of their way through it, so that where a ray stands on the
                        // disc is well within both: its base along the disc's edge was an edge of its own there, a few points
                        // at each foot drawn lighter. Seen as a circle, the disc `disc` round and the ray's tip one out along
                        // the way 0, its side from the tip (1, 0) towards its foot, s of the way, is `disc` from the middle
                        // where (tx² + ty²) s² + 2 tx s + 1 - disc² is nothing, its foot one of those; the middle of the two,
                        // -tx / (tx² + ty²), no nearer the tip than its foot)
                        int n = Math.Max(3, Math.Min(48, l.count));
                        float disc = SunDisc(l.detail), half = 0.7f * (float)Math.PI / n;
                        double tx = disc * Math.Cos(half) - 1.0, ty = disc * Math.Sin(half), deep = Math.Max(1.0, -tx / (tx * tx + ty * ty));
                        double inX = 1.0 + deep * tx, inY = deep * ty, inTurn = Math.Atan2(inY, inX), inR = Math.Sqrt(inX * inX + inY * inY);
                        vx = new float[n * 3]; vy = new float[n * 3];
                        for (int i = 0; i < n; i++)
                        {
                            double a = -Math.PI / 2 + i * 2 * Math.PI / n;
                            vx[3 * i] = (float)Math.Cos(a) * hw; vy[3 * i] = (float)Math.Sin(a) * hh;
                            vx[3 * i + 1] = (float)(Math.Cos(a - inTurn) * inR) * hw; vy[3 * i + 1] = (float)(Math.Sin(a - inTurn) * inR) * hh;
                            vx[3 * i + 2] = (float)(Math.Cos(a + inTurn) * inR) * hw; vy[3 * i + 2] = (float)(Math.Sin(a + inTurn) * inR) * hh;
                        }
                        break;
                    }
                }
            }

            // (the heart's, as drawn from its point upwards: how far it reaches each way across, and how high)
            const float HeartX = 0.60355339f, HeartY = 1.10355339f, Lobe = 0.35355339f;
            readonly float lobeX, lobeY, lobeA, lobeB;

            /// <summary>The sun's disc, as a share of the way out to the rays' tips.</summary>
            static float SunDisc(float detail) => Math.Max(0.15f, Math.Min(0.9f, detail));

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
                    case Form.Heart:
                        return Math.Min(Polygon(x, y, vx, vy), Math.Min(Oval(x - lobeX, y - lobeY, lobeA, lobeB), Oval(x + lobeX, y - lobeY, lobeA, lobeB)));
                    case Form.Sun:
                    {
                        float disc = SunDisc(detail);
                        float d = Oval(x, y, hw * disc, hh * disc);
                        // (the ray nearest the point's way from the middle, and those either side of it: no other is nearer)
                        int n = vx.Length / 3;
                        double way = Math.Atan2(y / Math.Max(1e-6f, hh), x / Math.Max(1e-6f, hw)) + Math.PI / 2;
                        int near = (int)Math.Round(way * n / (2 * Math.PI));
                        for (int k = -1; k <= 1; k++)
                        {
                            int i = ((near + k) % n + n) % n;
                            d = Math.Min(d, Triangle(x, y, vx[3 * i], vy[3 * i], vx[3 * i + 1], vy[3 * i + 1], vx[3 * i + 2], vy[3 * i + 2]));
                        }
                        return d;
                    }
                    case Form.Path: return path != null ? path.Distance(x, y) : 1e6f;
                    default: return Polygon(x, y, vx, vy);
                }
            }
        }

        /// <summary>The corners of a shape that is a polygon (a star, a polygon, a triangle, a diamond, an arrow), from its middle,
        /// `hw` and `hh` half its width and height, as it is drawn; false for any other shape.</summary>
        public static bool Corners(Layer l, float hw, float hh, out float[] vx, out float[] vy)
        {
            vx = vy = null;
            if (l.form != Form.Star && l.form != Form.Polygon && l.form != Form.Triangle && l.form != Form.Diamond && l.form != Form.Arrow) return false;
            var s = new Shape(l, hw, hh);
            vx = s.vx;
            vy = s.vy;
            return vx != null;
        }

        /// <summary>A triangle's distance: less than nought inside.</summary>
        static float Triangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d = Math.Min(Segment(px, py, ax, ay, bx, by), Math.Min(Segment(px, py, bx, by, cx, cy), Segment(px, py, cx, cy, ax, ay)));
            float s1 = (bx - ax) * (py - ay) - (by - ay) * (px - ax);
            float s2 = (cx - bx) * (py - by) - (cy - by) * (px - bx);
            float s3 = (ax - cx) * (py - cy) - (ay - cy) * (px - cx);
            bool inside = (s1 >= 0f && s2 >= 0f && s3 >= 0f) || (s1 <= 0f && s2 <= 0f && s3 <= 0f);
            return inside ? -d : d;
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

        internal static float Bilinear(float[] f, int w, int h, float x, float y)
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
        static string ownMade;

        /// <summary>The designer's own Arial made now, if it is not yet: making it held the game up for 0.6 to 2.6 s on 2026-12-07,
        /// where 0.1 s had been measured, so it is made as the designer opens rather than at the first words drawn.</summary>
        public static void Warm() => FontOf("");

        public static bool Warmed => own != null;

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
                    long making = System.Diagnostics.Stopwatch.GetTimestamp();
                    try { own = Font.CreateDynamicFontFromOSFont("Arial", Size); }
                    catch (Exception) { own = null; }
                    if (own == null) own = Resources.GetBuiltinResource<Font>("Arial.ttf");
                    ownMade = "the designer's Arial made in " + Ms(System.Diagnostics.Stopwatch.GetTimestamp() - making) + " ms";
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

        /// <summary>The letters of words, a line of them to each line of the text (nothing for no words): their letters `spacing`
        /// of their size further apart, their lines `leading` of the font's own line apart, each to the left (`align` -1), the
        /// middle (0) or the right (1) of the widest.</summary>
        public static Glyphs Text(string text, string font, bool bold, float spacing = 0f, float leading = 1f, int align = 0)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string key = (font ?? "") + "|" + bold + "|" + spacing.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|"
                + leading.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + align + "|" + text;
            if (texts.TryGetValue(key, out Glyphs made)) return made;
            if (texts.Count > 24) texts.Clear();
            try { made = Make(text, FontOf(font), bold ? FontStyle.Bold : FontStyle.Normal, spacing, leading, align); }
            catch (Exception ex) { Keystone.Kit.Log(Studio.Name, "could not draw the words \"" + text + "\": " + ex.Message); made = null; }
            texts[key] = made;
            return made;
        }

        static Glyphs Make(string text, Font font, FontStyle style, float spacing, float leading, int align)
        {
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            string want = text.Replace("\n", "") + "H";
            font.RequestCharactersInTexture(want, Size, style);
            Ink ink = InkOf(font, want, style, out bool read);
            long inked = System.Diagnostics.Stopwatch.GetTimestamp();
            int asc = 0, desc = 0;
            if (font.GetCharacterInfo('H', out CharacterInfo cap, Size, style)) asc = cap.maxY;
            var infos = new CharacterInfo[text.Length];
            var have = new bool[text.Length];
            var at = new int[text.Length];
            var lineOf = new int[text.Length];
            var advance = new int[text.Length];
            var minX = new int[text.Length];
            var maxX = new int[text.Length];
            var hasInk = new bool[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n') continue;
                if (font.GetCharacterInfo(text[i], out infos[i], Size, style))
                {
                    have[i] = true;
                    CharacterInfo ci = infos[i];
                    advance[i] = ci.advance;
                    if (ci.maxX > ci.minX && ci.maxY > ci.minY)
                    {
                        hasInk[i] = true;
                        minX[i] = ci.minX; maxX[i] = ci.maxX;
                        asc = Math.Max(asc, ci.maxY);
                        desc = Math.Min(desc, ci.minY);
                    }
                }
                else advance[i] = Size / 3;
            }
            int lines = Lay(text, advance, minX, maxX, hasInk, (int)Math.Round(spacing * Size), align, at, lineOf, out int left, out int right);
            // (a line below another as far down as the font's line, times `leading`)
            float own = font.lineHeight;
            if (own < Size * 0.5f) own = Size * 1.15f;
            int step = Math.Max(1, (int)Math.Round(own * leading));
            int tall = Math.Max(1, asc - desc);
            int pad = Painter.Pad;
            int w = right - left + 2 * pad, h = tall + (lines - 1) * step + 2 * pad;
            if (w > 8192 || h > 8192) throw new ArgumentException("too long");
            lastWords = "\"" + text.Replace("\n", " / ") + "\": " + Ms(inked - began) + " ms for its letters (" + (read ? ink.how : "kept from before") + ")";
            int top = pad + asc - 1, across = pad - left;
            // (where the widest line ends: each line's letters set out from nought, then moved to the left, the middle or the
            // right of it)
            int widest = 0;
            for (int i = 0; i < text.Length; i++) if (text[i] != '\n') widest = Math.Max(widest, at[i] + advance[i]);
            return new Glyphs
            {
                w = w, h = h, tall = tall, start = across, end = across + widest, baseline = top + 1, step = step,
                text = text, advances = advance, apart = (int)Math.Round(spacing * Size),
                fill = () => SetOut(ink, infos, have, at, lineOf, step, w, h, top, across),
                each = () => SetEach(ink, infos, have, at, lineOf, advance, step, top, across),
            };
        }

        /// <summary>Where each letter of words goes across (`at`) and on which line (`lineOf`), given each one's advance and the
        /// reach of its ink (`hasInk` false: none): each line set out from nought, its letters `apart` further apart than their
        /// advances, and moved to the left (`align` -1), the middle (0) or the right (1) of the widest line, a line's width
        /// short of the space after its last letter. Gives how many lines, and how far the ink and the lines reach either way.</summary>
        internal static int Lay(string text, int[] advance, int[] minX, int[] maxX, bool[] hasInk, int apart, int align, int[] at, int[] lineOf,
                                out int left, out int right)
        {
            var widths = new List<int>();
            int pen = 0, lines = 0, letters = 0;
            for (int i = 0; i < text.Length; i++)
            {
                lineOf[i] = lines;
                if (text[i] == '\n')
                {
                    widths.Add(letters > 0 ? Math.Max(0, pen - apart) : 0);
                    pen = 0; letters = 0; lines++;
                    continue;
                }
                at[i] = pen;
                letters++;
                pen += advance[i] + apart;
            }
            widths.Add(letters > 0 ? Math.Max(0, pen - apart) : 0);
            lines++;
            int widest = 0;
            foreach (int wl in widths) widest = Math.Max(widest, wl);
            left = 0; right = widest;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n') continue;
                int k = lineOf[i];
                at[i] += align < 0 ? 0 : align > 0 ? widest - widths[k] : (widest - widths[k]) / 2;
                if (!hasInk[i]) continue;
                left = Math.Min(left, at[i] + minX[i]);
                right = Math.Max(right, at[i] + maxX[i]);
            }
            return lines;
        }

        /// <summary>The letters copied from the font's texture into a field of their own (on any thread).</summary>
        static float[] SetOut(Ink ink, CharacterInfo[] infos, bool[] have, int[] at, int[] lineOf, int step, int w, int h, int top, int across)
        {
            var cover = new float[w * h];
            for (int i = 0; i < infos.Length; i++)
                if (have[i]) Put(ink, infos[i], cover, w, h, top + lineOf[i] * step, across + at[i] + infos[i].minX);
            return cover;
        }

        /// <summary>Each letter of words with ink copied from the font's texture into a field of its own (on any thread), as
        /// SetOut sets them all in one: as far round its ink as the field reaches, either side of it and above and below it, so
        /// that each can be turned as its place along a path is (see Paths.Along) with none of its neighbours in it. A letter
        /// met again shares the first one's field, the same ink as far round it: made once for each letter, not each time.</summary>
        static Letter[] SetEach(Ink ink, CharacterInfo[] infos, bool[] have, int[] at, int[] lineOf, int[] advance, int step, int top, int across)
        {
            var letters = new List<Letter>();
            var made = new Dictionary<int, float[]>();
            int pad = Painter.Pad;
            for (int i = 0; i < infos.Length; i++)
            {
                if (!have[i]) continue;
                CharacterInfo ci = infos[i];
                int gw = ci.maxX - ci.minX, gh = ci.maxY - ci.minY;
                if (gw <= 0 || gh <= 0) continue;
                int left = across + at[i] + ci.minX, lw = gw + 2 * pad, lh = gh + 2 * pad, foot = top + lineOf[i] * step;
                if (!made.TryGetValue(ci.index, out float[] field))
                {
                    // (its ink `pad` points in from the field's top and left, its foot the row that puts it so)
                    var cover = new float[lw * lh];
                    Put(ink, ci, cover, lw, lh, pad + ci.maxY - 1, pad);
                    field = Painter.Distances(cover, lw, lh);
                    made[ci.index] = field;
                }
                letters.Add(new Letter
                {
                    x0 = left - pad, w = lw, top = foot + 1 - ci.maxY - pad, h = lh, line = lineOf[i], mid = across + at[i] + advance[i] * 0.5f,
                    half = advance[i] * 0.5f, index = i, baseline = foot + 1,
                    inkLeft = left, inkRight = left + gw, inkTop = foot + 1 - ci.maxY, inkBottom = foot + 1 - ci.minY, field = field,
                });
            }
            return letters.ToArray();
        }

        /// <summary>A letter copied from the font's texture into a field `w` by `h` (its top row first): `foot` the row its
        /// baseline is the foot of, `left` the column its ink begins at.</summary>
        static void Put(Ink ink, CharacterInfo ci, float[] cover, int w, int h, int foot, int left)
        {
            int gw = ci.maxX - ci.minX, gh = ci.maxY - ci.minY;
            if (gw <= 0 || gh <= 0) return;
            byte[] points = ink.alpha;
            int aw = ink.w, ah = ink.h;
            // (where each point of the letter is in the font's texture: a corner and a step along each side, in the texture's points)
            float ox = ci.uvBottomLeft.x * aw, oy = ci.uvBottomLeft.y * ah;
            float xu = (ci.uvBottomRight.x - ci.uvBottomLeft.x) * aw / gw, yu = (ci.uvBottomRight.y - ci.uvBottomLeft.y) * ah / gw;
            float xv = (ci.uvTopLeft.x - ci.uvBottomLeft.x) * aw / gh, yv = (ci.uvTopLeft.y - ci.uvBottomLeft.y) * ah / gh;
            for (int gy = 0; gy < gh; gy++)
            {
                int row = foot - (ci.minY + gy);         // (rows of the field from its top)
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
        internal static string Said() => (lastWords ?? "no words drawn yet") + "; " + (ownMade ?? "the designer's Arial not made yet") + "; " + (lastFont ?? "no other font made yet")
            + "; " + (Glyphs.lastLetters ?? "no letters made one by one yet") + "; " + (Glyphs.lastSet ?? "no words set on a path yet");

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
