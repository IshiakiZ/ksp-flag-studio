using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>What the pointer does on the flag in the designer.</summary>
    enum Tool { Move, Brush, Eraser, Line, Fill, Pick, Hand, Select, Gradient, Pen, Type }

    /// <summary>What the brush does: paints, or works on what is painted (smudges it, blurs or sharpens it, lightens or darkens it,
    /// copies one part onto another, gives it the colour keeping its light and dark, gives it more colour or less, as a
    /// sponge, pushes it along, as a finger in clay, paints back how it was at a step of the history, or mends a mark: with a
    /// copy from elsewhere made to meet what is round it, or from the best match near it).</summary>
    enum Brushes { Paint, Smudge, Blur, Sharpen, Lighten, Darken, Clone, Recolour, Saturate, Desaturate, Push, Bloat, Pucker, Twirl, History, Heal, SpotHeal }

    /// <summary>The gradient's shape: along the drag; round from where it begins; both ways from there along the drag; a diamond;
    /// or around where it begins, as a clock's hand sweeps.</summary>
    enum Gradients { Straight, Round, BothWays, Diamond, Around }

    /// <summary>
    /// Painting on a paint layer. A paint layer keeps its own points (512 by 320, the top row first), drawn on the flag as a
    /// picture is, so that it can be moved, sized and turned as one. A stroke paints on a copy of the layer's points: the design
    /// remembered before it (for Undo) keeps the points as they were, and no points are ever changed while another thread paints
    /// the flag from them, but the stroke's own. Within a stroke each point takes the most the brush gave it, so that the stroke
    /// is no darker where it crosses itself, and its strength is the most it ever covers.
    /// </summary>
    static class Strokes
    {
        public const int W = 512, H = 320;          // a new paint layer's points: the larger flag's

        static int versions;
        /// <summary>A number never given before: a paint layer's points are known by it.</summary>
        public static int Next() => ++versions;

        // ---- the brush, as set in the designer

        public static float size = 16f, hardness = 0.8f, strength = 1f, tolerance = 0.2f;
        /// <summary>The brush's tip, as a paint program's brush settings shape it: how round it is (1 round; less, an oval as
        /// long as the size and this much of it across), its long way turned this many degrees from level (clockwise); how far
        /// apart its dabs are, of its size; and by chance at each dab, how far it is put to one side of the stroke or the other
        /// (of its size), how much smaller it is (of its size) and how far it is turned (of a half turn either way). The brush's
        /// paint, recolouring, clone, healing and history brushes, the eraser and the line take it; the brush's other ways keep
        /// a round tip, its dabs as far apart as they were.</summary>
        public static float roundness = 1f, tipAngle, spacing = 0.12f, scatter, sizeJitter, angleJitter;
        static System.Random chance = new System.Random(1);
        static int begun, seed;     // (the strokes begun so far, and this one's seed: a line drawn afresh as it is dragged has
                                    // the same chances each time)
        static Vector2 heading = new Vector2(1f, 0f);       // (which way the stroke was going at its last dab: scattered across it)

        /// <summary>The tip as it began: round, its dabs as far apart as they were, nothing by chance (a tip made from what is
        /// painted kept, but not used).</summary>
        public static void TipAsBegun() { roundness = 1f; tipAngle = 0f; spacing = 0.12f; scatter = 0f; sizeJitter = 0f; angleJitter = 0f; useMade = false; }

        /// <summary>The tip's settings, said.</summary>
        public static string TipSaid() => "the tip: " + (Made ? "made from what is painted, " + madeW + " by " + madeH + ", " : "")
            + "roundness " + Pc(roundness) + ", angle " + tipAngle.ToString("F0") + ", spacing " + Pc(spacing) + ", scatter "
            + Pc(scatter) + ", sizes vary " + Pc(sizeJitter) + ", angles vary " + Pc(angleJitter);

        // ---- a tip made from what is painted, as a paint program's brush made from a selection: how much each of its points
        // paints, 0 to 1, the top row first, its longest side as long as the brush is wide; with copies of it each half as big
        // as the one before, down to a point, so that a small dab's points are read from one of about their own size

        static float[][] madeLevels;
        static int[] madeWs, madeHs;
        /// <summary>The tip made from what is painted: how many of its points across and down (its largest copy).</summary>
        public static int madeW, madeH;
        /// <summary>Whether the brush's tip is the one made from what is painted, when there is one.</summary>
        public static bool useMade;
        /// <summary>Whether the tip made from what is painted is used.</summary>
        public static bool Made => useMade && madeLevels != null;
        /// <summary>Whether a tip has been made from what is painted.</summary>
        public static bool HasMade => madeLevels != null;

        /// <summary>The tip made from these points (w by h, the top row first) within x0..x1 and y0..y1 (inclusive), each as
        /// much as it is selected (`sel`, 0 to 255 a point, w by h; null, wholly): where any of them is clear, by how much is
        /// painted at each (a stamp of its shape, whatever its colours); where all of them are solid, by how dark each is
        /// (black paints, white not), as a paint program makes a brush. Its clear edges cut away, and no more than 256 points
        /// on its longest side; it is used from now. False, the tip as it was, if none of it would paint.</summary>
        public static bool TipFrom(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, byte[] sel, out bool byShape)
        {
            byShape = false;
            x0 = Math.Max(0, x0);
            y0 = Math.Max(0, y0);
            x1 = Math.Min(w - 1, x1);
            y1 = Math.Min(h - 1, y1);
            if (px == null || px.Length != w * h || (sel != null && sel.Length != w * h) || x0 > x1 || y0 > y1) return false;
            for (int y = y0; y <= y1 && !byShape; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * w + x;
                    if (px[i].a < 250 && (sel == null || sel[i] > 2)) { byShape = true; break; }
                }
            int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
            var a = new float[bw * bh];
            int left = bw, right = -1, top = bh, bottom = -1;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    int i = (y + y0) * w + x + x0;
                    Color32 p = px[i];
                    float v = byShape ? p.a / 255f : 1f - (0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b) / 255f;
                    if (sel != null) v *= sel[i] / 255f;
                    if (v < 0.004f) continue;
                    a[y * bw + x] = v;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            if (right < 0) return false;
            // (its clear edges cut away; then no more than 256 points on its longest side)
            int cw = right - left + 1, ch = bottom - top + 1;
            var c = new float[cw * ch];
            for (int y = 0; y < ch; y++) Array.Copy(a, (y + top) * bw + left, c, y * cw, cw);
            while (Math.Max(cw, ch) > 256) c = Half(c, ref cw, ref ch);
            var levels = new List<float[]> { c };
            var ws = new List<int> { cw };
            var hs = new List<int> { ch };
            int lw = cw, lh = ch;
            float[] m = c;
            while (Math.Max(lw, lh) > 1)
            {
                m = Half(m, ref lw, ref lh);
                levels.Add(m);
                ws.Add(lw);
                hs.Add(lh);
            }
            madeLevels = levels.ToArray();
            madeWs = ws.ToArray();
            madeHs = hs.ToArray();
            madeW = cw;
            madeH = ch;
            useMade = true;
            return true;
        }

        /// <summary>Points halved each way, each the average of the four it covers (past an odd last row or column, clear).</summary>
        static float[] Half(float[] m, ref int w, ref int h)
        {
            int nw = (w + 1) / 2, nh = (h + 1) / 2;
            var o = new float[nw * nh];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                {
                    float s = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        int sx = 2 * x + (k & 1), sy = 2 * y + (k >> 1);
                        if (sx < w && sy < h) s += m[sy * w + sx];
                    }
                    o[y * nw + x] = s * 0.25f;
                }
            w = nw;
            h = nh;
            return o;
        }

        /// <summary>For a dab of half-size r with the made tip: how many of the dab's points one of the tip's is (`unit`), and
        /// which of its copies to read, the smallest whose points are no smaller than half a point of the dab's.</summary>
        static int MadeLevel(float r, out float unit)
        {
            unit = 2f * r / Math.Max(madeW, madeH);
            int k = 0;
            while (k + 1 < madeLevels.Length && unit * (1 << (k + 1)) <= 1f) k++;
            return k;
        }

        /// <summary>How much of a point the made tip covers, dx and dy from a dab's middle: the tip turned to `ca` and `sa` (its
        /// across's cosine and sine), `squash` times narrower down it (its roundness), turned over top to bottom when `flip` (a
        /// mirrored dab), read between the points of its copy k (one of the tip's points `unit` of the dab's).</summary>
        static float MadeCover(float dx, float dy, float squash, float ca, float sa, bool flip, int k, float unit)
        {
            float u = dx * ca + dy * sa, v = (dy * ca - dx * sa) * squash;
            if (flip) v = -v;
            float of = 1f / (1 << k);
            float tx = (u / unit + madeW * 0.5f) * of - 0.5f, ty = (v / unit + madeH * 0.5f) * of - 0.5f;
            float[] m = madeLevels[k];
            int w = madeWs[k], h = madeHs[k];
            int ix = (int)Math.Floor(tx), iy = (int)Math.Floor(ty);
            if (ix < -1 || iy < -1 || ix >= w || iy >= h) return 0f;
            float fx = tx - ix, fy = ty - iy;
            float p00 = Read(m, w, h, ix, iy), p10 = Read(m, w, h, ix + 1, iy), p01 = Read(m, w, h, ix, iy + 1), p11 = Read(m, w, h, ix + 1, iy + 1);
            float upper = p00 + (p10 - p00) * fx, lower = p01 + (p11 - p01) * fx;
            return upper + (lower - upper) * fy;
        }

        static float Read(float[] m, int w, int h, int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0f : m[y * w + x];
        static string Pc(float v) => (v * 100f).ToString("F0") + "%";

        /// <summary>Whether a tool (the brush, as it works) takes the tip's shape, spacing and chances.</summary>
        public static bool Takes(Tool t, Brushes b) => t == Tool.Eraser || t == Tool.Line || (t == Tool.Brush && (b == Brushes.Paint
            || b == Brushes.Recolour || b == Brushes.Clone || b == Brushes.Heal || b == Brushes.History));

        /// <summary>How many times longer the tip is than it is across (1 round), for a dab of half-size r: never less than a
        /// point across.</summary>
        public static float Squash(float r) => roundness >= 0.999f ? 1f
            : 1f / Math.Min(1f, Math.Max(Mathf.Clamp(roundness, 0.02f, 1f), 0.5f / Math.Max(0.5f, r)));
        public static bool seenAll = true, smooth = true;
        public static Color ink = new Color(0.784f, 0.063f, 0.180f);
        /// <summary>The second colour: the gradient's other end, and the colour swapped in with X.</summary>
        public static Color ink2 = Color.white;
        /// <summary>The gradient's colours, the gradient tool's and the gradient map's: one of Ramp.Names to begin from (in the two
        /// colours, for those that take them), or your own, as last changed; `rampChanged` one more at any change of either.</summary>
        public static int rampPreset, rampChanged;
        public static Ramp own = Ramp.Preset(4, Color.black, Color.white);
        public static Ramp Colours => rampPreset == Ramp.Own ? own : Ramp.Preset(rampPreset, ink, ink2);
        /// <summary>The paint layer's clear parts kept clear: the brush, the line, the fill and the gradient change only the
        /// colour of what is painted already (the eraser still rubs out).</summary>
        public static bool keepClear;
        public static Brushes does;
        public static bool twirlBack;            // (the twirl the other way: anticlockwise)
        /// <summary>The fill and the wand: only the points joined to the one clicked (else every point of its colour, wherever).</summary>
        public static bool joined = true;
        /// <summary>The brush, the eraser and the line mirrored about the flag's middle: 1 left and right, 2 top and bottom, 3 both.</summary>
        public static int mirror;
        /// <summary>The brush, the eraser and the line turned round the flag's middle, painted this many times about it (a star's
        /// points, a wheel's spokes); 0 or 1 not at all. Mirrored as well, each turned copy is mirrored too.</summary>
        public static int round;
        /// <summary>The gradient's shape.</summary>
        public static Gradients gradient;
        /// <summary>How steady the brush and the eraser are, 0 to 1 (as set in the designer); and the string the stroke is pulled on
        /// as the pointer moves, in the layer's points (the designer sets it from the steadiness and the zoom as a stroke begins).</summary>
        public static float smoothing, lag;
        static Vector2 pen;          // where a steadied stroke has got to

        // ---- the clone brush: where it copies from (in the layer's points), and how far that is from where it paints, set at the
        // first stroke after Alt-click and kept from stroke to stroke after (a paint program's "aligned")
        static Layer cloneOn;
        static Vector2 cloneFrom, cloneBy;
        static bool cloneNew;

        /// <summary>Where the clone brush copies from, on this layer.</summary>
        public static void CloneFrom(Layer l, Vector2 at) { cloneOn = l; cloneFrom = at; cloneNew = true; }
        /// <summary>Whether the clone brush has somewhere to copy from on this layer.</summary>
        public static bool CloneReady(Layer l) => cloneOn != null && cloneOn == l;

        /// <summary>The history brush's points: the layer's own (or its mask's) as they were at the history brush's step, as many
        /// as the layer's, set by the designer as a stroke begins (none: all clear then).</summary>
        public static Color32[] historyPoints;

        /// <summary>A paint layer turned over, across (left for right) or down (top for bottom); within what is selected only, if
        /// something is, turned over within the box round it.</summary>
        public static void Mirror(Layer l, bool across)
        {
            if (layer == l) End();
            if (l.pixels == null) return;
            int w = l.pw, h = l.ph;
            var now = new Color32[l.pixels.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    now[y * w + x] = across ? l.pixels[y * w + (w - 1 - x)] : l.pixels[(h - 1 - y) * w + x];
            float[] sel = Within(l);
            if (sel != null)
            {
                // (turned over within the box round what is selected: what is selected put where it was, the rest kept)
                int x0 = w, y0 = h, x1 = -1, y1 = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (sel[y * w + x] > 0f) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                if (x1 < 0) return;
                var kept = (Color32[])l.pixels.Clone();
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int from = across ? y * w + (x0 + x1 - x) : (y0 + y1 - y) * w + x;
                        float k = sel[from];
                        // (the point turned over, as much as it was selected, laid on what is there with that taken away)
                        Color32 under = Erase(l.pixels[y * w + x], sel[y * w + x]);
                        Color32 moved = l.pixels[from];
                        moved.a = (byte)Mathf.RoundToInt(moved.a * k);
                        kept[y * w + x] = OverPoint(under, moved);
                    }
                now = kept;
            }
            l.pixels = now;
            l.version = Next();
        }

        /// <summary>One point laid over another, as much as it is seen.</summary>
        static Color32 OverPoint(Color32 under, Color32 top)
        {
            if (top.a == 0) return under;
            return Over(under, new Color(top.r / 255f, top.g / 255f, top.b / 255f), top.a / 255f);
        }

        public static void Swap()
        {
            Color keep = ink;
            ink = ink2;
            ink2 = keep;
        }
        public static readonly List<Color> recent = new List<Color>();

        /// <summary>A colour used: kept at the front of the ones used lately.</summary>
        public static void Used(Color c)
        {
            c.a = 1f;
            for (int i = 0; i < recent.Count; i++)
                if (Mathf.Abs(recent[i].r - c.r) < 0.002f && Mathf.Abs(recent[i].g - c.g) < 0.002f && Mathf.Abs(recent[i].b - c.b) < 0.002f) { recent.RemoveAt(i); break; }
            recent.Insert(0, c);
            if (recent.Count > 8) recent.RemoveAt(recent.Count - 1);
        }

        // ---- the stroke being painted

        static Layer layer;              // its layer
        static Tool tool;
        static Color32[] before;         // the layer's points as they were when it began (none: all clear)
        static float[] most;             // how much of each point the stroke has given it so far
        static Vector2 last, start;
        static float toNext;             // how far along the stroke to its next dab
        static Patch drawn = Patch.None;     // what the line painted last (painted afresh as the pointer moves)
        static Patch touched = Patch.None;   // the points changed since Changed was last called
        static Layer endedOn;            // the layer of the last stroke, and where it ended (for Shift: a straight line from there)
        static Vector2 endedAt;
        static float[] within;           // how much of each of the layer's points is selected (none: no selection, all of it)
        static Brushes began;            // what the brush did when the stroke began

        /// <summary>How much of each of a layer's points is selected (its middle's place on the flag, in the selection), or none
        /// when nothing is selected.</summary>
        public static float[] Within(Layer l) => Selection.Any ? OnLayer(l, Selection.At) : null;

        /// <summary>Something of the flag's (at a point of it, in its points from its top left) at the middle of each of a layer's
        /// points, as the layer lies on the flag.</summary>
        static float[] OnLayer(Layer l, Func<float, float, float> at)
        {
            var w = new float[l.pw * l.ph];
            Painter.Size(l, Selection.H, out float hw, out float hh);
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            float ux = 2f * hw / l.pw, uy = 2f * hh / l.ph, cx = l.x * Selection.W, cy = l.y * Selection.H;
            Painter.Shears(l, out float kx, out float ky);
            for (int y = 0; y < l.ph; y++)
            {
                for (int x = 0; x < l.pw; x++)
                {
                    float lx = (x + 0.5f) * ux - hw, ly = (y + 0.5f) * uy - hh;
                    Painter.Slant(kx, ky, ref lx, ref ly);
                    w[y * l.pw + x] = at(cx + lx * cos - ly * sin, cy + lx * sin + ly * cos);
                }
            }
            return w;
        }

        public static bool Painting => layer != null;
        public static Layer Target => layer;
        /// <summary>The points being painted on (the painter's copy of them is taken whole: they change while it works).</summary>
        public static Color32[] Working => layer != null ? layer.pixels : null;

        /// <summary>A stroke begun, at a point of the layer's own (in its points, from its top left). With Shift, a brush or eraser
        /// stroke is a straight line from where the last one on this layer ended.</summary>
        public static void Begin(Layer l, Vector2 at, Tool t, bool straight)
        {
            if (layer != null) End();
            layer = l;
            tool = t;
            before = l.pixels;
            if (l.pixels == null) { l.pw = W; l.ph = H; }
            l.pixels = before != null ? (Color32[])before.Clone() : new Color32[l.pw * l.ph];
            int n = l.pw * l.ph;
            if (most == null || most.Length != n) most = new float[n];
            else Array.Clear(most, 0, n);
            within = Within(l);
            drawn = Patch.None;
            touched = Patch.None;
            carry = null;
            warping = false;
            heldFor = 0f;
            toNext = Spacing;
            seed = ++begun * 7919 + 1;
            chance = new System.Random(seed);
            heading = new Vector2(1f, 0f);
            began = does;
            if (t == Tool.Brush && (does == Brushes.Clone || does == Brushes.Heal) && cloneNew && cloneOn == l)
            {
                cloneBy = cloneFrom - (straight && endedOn == l ? endedAt : at);
                cloneNew = false;
            }
            if (t == Tool.Gradient)
                start = last = at;
            else if (straight && t != Tool.Line && endedOn == l)
            {
                start = last = endedAt;
                Dab(endedAt);
                Along(at);
            }
            else
            {
                start = last = at;
                Dab(at);
            }
            pen = last;
            if ((t == Tool.Brush && (does == Brushes.Paint || does == Brushes.Recolour)) || t == Tool.Line || t == Tool.Gradient) Used(ink);
            Changed();
        }

        /// <summary>The pointer moved, with the button held.</summary>
        public static void Drag(Vector2 at, bool straight)
        {
            if (layer == null) return;
            if (tool == Tool.Gradient)
            {
                if (straight) at = Snap(start, at);
                last = at;
                GradientTo(at);
            }
            else if (tool == Tool.Line)
            {
                // (the line from where it began to the pointer, painted afresh: the points it covered are put back first)
                if (!drawn.Empty)
                    for (int y = drawn.y0; y <= drawn.y1; y++)
                        for (int x = drawn.x0; x <= drawn.x1; x++)
                        {
                            int i = y * layer.pw + x;
                            layer.pixels[i] = before != null ? before[i] : default(Color32);
                            most[i] = 0f;
                        }
                touched.Add(drawn);
                drawn = Patch.None;
                if (straight) at = Snap(start, at);
                toNext = Spacing;
                last = start;
                // (the same chances each time it is drawn afresh: a scattered line keeps still while it is dragged)
                chance = new System.Random(seed);
                Vector2 way = at - start;
                heading = way.sqrMagnitude > 1e-6f ? way.normalized : new Vector2(1f, 0f);
                Dab(start);
                Along(at);
            }
            else if (tool == Tool.Brush && InPlace(does))
                last = pen = at;    // (the warps that work where the brush is held: given their dabs by Hold, wherever it is)
            else if (lag > 0.5f)
            {
                // (steadied: the stroke follows the pointer as if pulled on a string, and is never further behind it than that)
                Vector2 d = at - pen;
                float m = d.magnitude;
                if (m > lag)
                {
                    pen += d * (1f - lag / m);
                    Along(pen);
                }
            }
            else Along(at);
            Changed();
        }

        public static void End()
        {
            if (layer == null) return;
            if (tool == Tool.Brush && (began == Brushes.Heal || began == Brushes.SpotHeal))
            {
                Healed(began);
                Changed();
            }
            endedOn = layer;
            endedAt = last;
            layer = null;
            before = null;
            within = null;
        }

        /// <summary>One stroke of the brush through points of the flag in turn (W by H, from its top left) on a paint layer, as
        /// the pointer would draw it through them, unsteadied: with `thin`, its size from nothing at its ends to the brush's in
        /// its middle (the sine of half a turn times how far along it each point is), as if pressed harder there, a paint
        /// program's simulated pressure. The brush's size as it was after.</summary>
        public static void Through(Layer onto, List<Vector2> at, bool thin)
        {
            if (onto == null || at == null || at.Count == 0) return;
            float whole = size, steady = lag, total = 0f;
            for (int i = 1; i < at.Count; i++) total += (at[i] - at[i - 1]).magnitude;
            try
            {
                lag = 0f;
                if (thin) size = 0f;
                Begin(onto, ToLayer(onto, at[0].x, at[0].y, W, H), Tool.Brush, false);
                float along = 0f;
                for (int i = 1; i < at.Count; i++)
                {
                    Vector2 a = at[i - 1], b = at[i];
                    float length = (b - a).magnitude;
                    // (thinned, a point's worth at a time: each dab as big as how far along it is)
                    int steps = thin ? Math.Max(1, Mathf.CeilToInt(length)) : 1;
                    for (int j = 1; j <= steps; j++)
                    {
                        float t = (float)j / steps;
                        if (thin) size = whole * Mathf.Sin(Mathf.PI * Mathf.Clamp01((along + length * t) / Math.Max(1e-4f, total)));
                        Vector2 p = Vector2.Lerp(a, b, t);
                        Drag(ToLayer(onto, p.x, p.y, W, H), false);
                    }
                    along += length;
                }
                End();
            }
            finally
            {
                size = whole;
                lag = steady;
            }
        }

        /// <summary>The gradient from where it began to here, laid afresh over the points as they were: the colour before its
        /// start, the second colour (or clear) beyond its end, and between them the one into the other; round, both ways, a
        /// diamond or around where it began, as its shape is.</summary>
        static void GradientTo(Vector2 b)
        {
            Vector2 a = start, d = b - a;
            float length2 = d.sqrMagnitude;
            int w = layer.pw, h = layer.ph;
            Color32[] px = layer.pixels;
            float k = Mathf.Clamp01(strength);
            // (the gradient's colours at 1024 places along it, each with how much of it is seen)
            Color[] table = Colours.Table(1024);
            for (int y = 0; y < h; y++)
            {
                float py = y + 0.5f - a.y;
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Color32 was = before != null ? before[i] : default(Color32);
                    float sel = within != null ? within[i] : 1f;
                    if (length2 < 1f || sel <= 0f) { px[i] = was; continue; }
                    // (how far along the drag, and how far to its side, a point is: as fractions of the drag's length)
                    float qx = x + 0.5f - a.x, u = (qx * d.x + py * d.y) / length2, v = (qx * d.y - py * d.x) / length2, t;
                    switch (gradient)
                    {
                        case Gradients.Round: t = (float)Math.Sqrt(u * u + v * v); break;
                        case Gradients.BothWays: t = Math.Abs(u); break;
                        case Gradients.Diamond: t = Math.Abs(u) + Math.Abs(v); break;
                        case Gradients.Around: t = (float)(Math.Atan2(v, u) / (2.0 * Math.PI)); if (t < 0f) t += 1f; break;
                        default: t = u; break;
                    }
                    t = Mathf.Clamp01(t);
                    Color c = table[(int)(t * 1023f + 0.5f)];
                    px[i] = Put(was, c, k * sel * c.a);
                }
            }
            touched.Add(0, 0, w - 1, h - 1);
        }

        /// <summary>A line at the nearest of every eighth of a turn.</summary>
        static Vector2 Snap(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            float length = d.magnitude;
            if (length < 0.001f) return to;
            float angle = Mathf.Round(Mathf.Atan2(d.y, d.x) / (Mathf.PI / 4f)) * (Mathf.PI / 4f);
            return from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length;
        }

        static float Spacing => Math.Max(0.5f, size * (Takes(tool, does) ? Mathf.Clamp(spacing, 0.01f, 3f) : 0.12f));

        /// <summary>Dabs from the last point to this one, as far apart as the brush's size gives.</summary>
        static void Along(Vector2 at)
        {
            Vector2 d = at - last;
            float length = d.magnitude;
            if (length > 1e-4f) heading = d / length;
            float step = Spacing;
            float t = toNext;
            while (t <= length)
            {
                Dab(last + d * (t / length));
                t += step;
            }
            toNext = t - length;
            last = at;
        }

        /// <summary>One dab of the brush: whole in its middle (its hardness), fading to nothing at its edge; round, or an oval as
        /// the tip is set, and put aside, made smaller and turned by chance as far as the tip's settings give.</summary>
        static void Dab(Vector2 c)
        {
            float r = Math.Max(0.5f, size * 0.5f), angle = tipAngle;
            if (Takes(tool, does))
            {
                // (by chance: put to one side of the stroke or the other, smaller, turned)
                if (scatter > 0f)
                    c += new Vector2(-heading.y, heading.x) * (((float)chance.NextDouble() * 2f - 1f) * Mathf.Clamp(scatter, 0f, 3f) * size);
                if (sizeJitter > 0f) r = Math.Max(0.5f, r * (1f - Mathf.Clamp01(sizeJitter) * (float)chance.NextDouble()));
                if (angleJitter > 0f) angle += ((float)chance.NextDouble() * 2f - 1f) * Mathf.Clamp01(angleJitter) * 180f;
            }
            if (tool == Tool.Brush && (does == Brushes.Clone || does == Brushes.Heal)) { CloneAt(c, r, angle); return; }
            if (tool == Tool.Brush && does == Brushes.SpotHeal) { MarkAt(c); return; }
            if (tool == Tool.Brush && does == Brushes.History) { CopyAt(c, historyPoints, 0, 0, r, angle); return; }
            if (tool == Tool.Brush && Warps(does)) { WarpAt(c); return; }
            if (tool == Tool.Brush && does != Brushes.Paint && does != Brushes.Recolour) { Works(c); return; }
            DabAt(c, r, angle);
            if (mirror == 0 && round < 2) return;
            // (the same dab where the flag's middle mirrors it or turns it round: found on the flag, mirrored or turned there, and
            // brought back to the layer; an oval's long way with it, by a point a little way along it, and a made tip's, turned
            // over where it is mirrored one way)
            bool oval = Squash(r) != 1f || Made;
            float rad = angle * Mathf.Deg2Rad;
            Vector2 f = ToFlag(layer, c.x, c.y, W, H);
            Vector2 fl = oval ? ToFlag(layer, c.x + Mathf.Cos(rad) * 4f, c.y + Mathf.Sin(rad) * 4f, W, H) : f;
            int turns = Math.Max(1, round);
            for (int n = 0; n < turns; n++)
            {
                Vector2 g = f, gl = fl;
                if (n > 0)
                {
                    double turn = 2.0 * Math.PI * n / turns;
                    float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                    g = TurnedRound(f, cos, sin);
                    gl = TurnedRound(fl, cos, sin);
                    DabThere(g, gl, r, angle, oval);
                }
                if ((mirror & 1) != 0) DabThere(new Vector2(W - g.x, g.y), new Vector2(W - gl.x, gl.y), r, angle, oval, true);
                if ((mirror & 2) != 0) DabThere(new Vector2(g.x, H - g.y), new Vector2(gl.x, H - gl.y), r, angle, oval, true);
                if (mirror == 3) DabThere(new Vector2(W - g.x, H - g.y), new Vector2(W - gl.x, H - gl.y), r, angle, oval);
            }
        }

        /// <summary>A point of the flag turned round its middle.</summary>
        static Vector2 TurnedRound(Vector2 f, float cos, float sin)
        {
            float dx = f.x - W * 0.5f, dy = f.y - H * 0.5f;
            return new Vector2(W * 0.5f + dx * cos - dy * sin, H * 0.5f + dx * sin + dy * cos);
        }

        /// <summary>A copy of a dab, mirrored or turned on the flag: its middle at g, an oval's long way toward gl (a made tip's
        /// turned over when `flip`).</summary>
        static void DabThere(Vector2 g, Vector2 gl, float r, float angle, bool oval, bool flip = false)
        {
            Vector2 at = ToLayer(layer, g.x, g.y, W, H);
            if (oval)
            {
                Vector2 way = ToLayer(layer, gl.x, gl.y, W, H) - at;
                angle = Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
            }
            DabAt(at, r, angle, flip);
        }

        static void DabAt(Vector2 c, float r, float angle, bool flip = false)
        {
            int w = layer.pw, h = layer.ph;
            // (a made tip as long as the dab on its longest side: its corners reach further, a square's to r times the root of 2)
            bool made = Made && Takes(tool, does);
            float reach = made ? r * 1.4143f : r;
            int x0 = Math.Max(0, (int)Math.Floor(c.x - reach - 1f)), x1 = Math.Min(w - 1, (int)Math.Ceiling(c.x + reach + 1f));
            int y0 = Math.Max(0, (int)Math.Floor(c.y - reach - 1f)), y1 = Math.Min(h - 1, (int)Math.Ceiling(c.y + reach + 1f));
            if (x0 > x1 || y0 > y1) return;
            float inner = r * Mathf.Clamp01(hardness);
            float soft = Math.Max(0.5f, r - inner);
            float squash = Squash(r), ca = Mathf.Cos(angle * Mathf.Deg2Rad), sa = Mathf.Sin(angle * Mathf.Deg2Rad);
            float k = Mathf.Clamp01(strength);
            float unit = 1f;
            int level = made ? MadeLevel(r, out unit) : 0;
            Color32[] px = layer.pixels;
            bool erase = tool == Tool.Eraser, recolour = tool == Tool.Brush && does == Brushes.Recolour;
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - c.y;
                for (int x = x0; x <= x1; x++)
                {
                    float a = made ? MadeCover(x + 0.5f - c.x, dy, squash, ca, sa, flip, level, unit) : Cover(x + 0.5f - c.x, dy, r, inner, soft, squash, ca, sa);
                    int i = y * w + x;
                    if (a <= most[i]) continue;
                    most[i] = a;
                    Color32 was = before != null ? before[i] : default(Color32);
                    float sel = within != null ? within[i] : 1f;
                    px[i] = erase ? Erase(was, a * k * sel) : recolour ? Recolour(was, a * k * sel) : Put(was, ink, a * k * sel);
                }
            }
            drawn.Add(x0, y0, x1, y1);
            touched.Add(x0, y0, x1, y1);
        }

        /// <summary>How much of a point a dab covers, dx and dy from its middle: whole within its hardness, fading to nothing at
        /// its edge, the edge smoothed over a point's width. An oval (squash more than 1) is as long as the dab is, its long way
        /// at `ca` and `sa` (that way's cosine and sine), and squash times less across: the point is measured as in a round dab
        /// squashed so, its edge's smoothing and its softest fade kept a point wide whichever way.</summary>
        static float Cover(float dx, float dy, float r, float inner, float soft, float squash, float ca, float sa)
        {
            float d, g = 1f;
            if (squash == 1f) d = (float)Math.Sqrt(dx * dx + dy * dy);
            else
            {
                float u = dx * ca + dy * sa, v = (dy * ca - dx * sa) * squash;
                d = (float)Math.Sqrt(u * u + v * v);
                // (how fast d grows here, a point at a time: how far the edge is in points is how far d is from it over this)
                if (d > 1e-4f) g = (float)Math.Sqrt(u * u + v * v * squash * squash) / d;
            }
            float edge = (r - d) / g + 0.5f;
            if (edge <= 0f) return 0f;
            float a = 1f;
            if (d > inner)
            {
                float t = Math.Min(1f, (d - inner) / Math.Max(soft, 0.5f * g));
                a = 1f - t * t * (3f - 2f * t);
            }
            return edge < 1f ? a * edge : a;
        }

        /// <summary>One dab of the clone brush: the points as they were at the stroke's start, where it copies from, laid over
        /// these as the brush lays its colour (no more than once a stroke, as the brush).</summary>
        static void CloneAt(Vector2 c, float r, float angle)
        {
            if (cloneOn != layer || cloneNew) return;
            CopyAt(c, before, Mathf.RoundToInt(cloneBy.x), Mathf.RoundToInt(cloneBy.y), r, angle);
        }

        /// <summary>One dab of points (none: all clear), from ox and oy points away, laid over these as the brush lays its colour
        /// (no more than once a stroke, as the brush): the clone brush's, from the points as they were at the stroke's start, and
        /// the history brush's, from the layer's as they were at the history brush's step, where they were then.</summary>
        static void CopyAt(Vector2 c, Color32[] source, int ox, int oy, float r, float angle)
        {
            int w = layer.pw, h = layer.ph;
            if (source != null && source.Length != w * h) return;
            bool made = Made && Takes(tool, does);
            float reach = made ? r * 1.4143f : r;
            int x0 = Math.Max(0, (int)Math.Floor(c.x - reach - 1f)), x1 = Math.Min(w - 1, (int)Math.Ceiling(c.x + reach + 1f));
            int y0 = Math.Max(0, (int)Math.Floor(c.y - reach - 1f)), y1 = Math.Min(h - 1, (int)Math.Ceiling(c.y + reach + 1f));
            if (x0 > x1 || y0 > y1) return;
            float inner = r * Mathf.Clamp01(hardness);
            float soft = Math.Max(0.5f, r - inner);
            float squash = Squash(r), ca = Mathf.Cos(angle * Mathf.Deg2Rad), sa = Mathf.Sin(angle * Mathf.Deg2Rad);
            float k = Mathf.Clamp01(strength);
            float unit = 1f;
            int level = made ? MadeLevel(r, out unit) : 0;
            Color32[] px = layer.pixels;
            for (int y = y0; y <= y1; y++)
            {
                int sy = y + oy;
                if (sy < 0 || sy >= h) continue;
                float dy = y + 0.5f - c.y;
                for (int x = x0; x <= x1; x++)
                {
                    int sx = x + ox;
                    if (sx < 0 || sx >= w) continue;
                    float a = made ? MadeCover(x + 0.5f - c.x, dy, squash, ca, sa, false, level, unit) : Cover(x + 0.5f - c.x, dy, r, inner, soft, squash, ca, sa);
                    int i = y * w + x;
                    if (a <= most[i]) continue;
                    most[i] = a;
                    Color32 was = before != null ? before[i] : default(Color32);
                    Color32 from = source != null ? source[sy * w + sx] : default(Color32);
                    Color32 m = Adjust.Mix(was, from, a * k * (within != null ? within[i] : 1f));
                    // (clear parts kept clear: its colour changed, not how much of it is seen; nothing from where it is all clear)
                    px[i] = !keepClear ? m : m.a == 0 ? was : new Color32(m.r, m.g, m.b, was.a);
                }
            }
            drawn.Add(x0, y0, x1, y1);
            touched.Add(x0, y0, x1, y1);
        }

        // ---- the healing brushes: the healing brush's copy (from where it copies, as the clone brush's) or the spot healing
        // brush's (from the best match near the mark, found for itself) made to meet what is round the mark when the stroke is
        // let go; while it is held, the copy is seen as it is, and the spot healing brush's stroke as a grey

        static readonly Color Marked = new Color(0.12f, 0.12f, 0.12f);

        /// <summary>Where the spot healing brush took its copy from at its last stroke, how far across and down from the mark (in
        /// the layer's points), and whether it found one (if not, the mark was filled from what is round it alone).</summary>
        public static Vector2 spotBy;
        public static bool spotFound;

        /// <summary>How many healing strokes have been let go, how long the longest took to mend (in the stopwatch's ticks), and
        /// of that how long the spot healing brush looked for where to copy from; for the test calls.</summary>
        public static int heals;
        public static long healWorst, healSearch;
        static long searched;

        /// <summary>One dab of the spot healing brush while it is held: a grey laid lightly over what it covers, where it will
        /// mend (no more than once a stroke, as the brush).</summary>
        static void MarkAt(Vector2 c)
        {
            float r = Math.Max(0.5f, size * 0.5f);
            int w = layer.pw, h = layer.ph;
            int x0 = Math.Max(0, (int)Math.Floor(c.x - r - 1f)), x1 = Math.Min(w - 1, (int)Math.Ceiling(c.x + r + 1f));
            int y0 = Math.Max(0, (int)Math.Floor(c.y - r - 1f)), y1 = Math.Min(h - 1, (int)Math.Ceiling(c.y + r + 1f));
            if (x0 > x1 || y0 > y1) return;
            float inner = r * Mathf.Clamp01(hardness);
            float soft = Math.Max(0.5f, r - inner);
            Color32[] px = layer.pixels;
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - c.y;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - c.x;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d >= r + 0.5f) continue;
                    float a = 1f;
                    if (d > inner)
                    {
                        float t = Math.Min(1f, (d - inner) / soft);
                        a = 1f - t * t * (3f - 2f * t);
                    }
                    a *= Mathf.Clamp01(r + 0.5f - d);
                    int i = y * w + x;
                    if (a <= most[i]) continue;
                    most[i] = a;
                    px[i] = Put(before != null ? before[i] : default(Color32), Marked, 0.5f * a);
                }
            }
            drawn.Add(x0, y0, x1, y1);
            touched.Add(x0, y0, x1, y1);
        }

        /// <summary>A healing brush's stroke let go: the points it covered made again from the copy (the healing brush's, from
        /// where it copies; the spot healing brush's, from the best place near them, or none) and the difference between what
        /// is round them and what is round the copy, spread over them smoothly (Heal.Membrane); laid over them as the brush lays
        /// its colour, and within what is selected. Timed, for the test calls.</summary>
        static void Healed(Brushes how)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            searched = 0;
            if (HealNow(how, cloneBy, how == Brushes.Heal && cloneOn == layer && !cloneNew, Mathf.Clamp01(strength), size, keepClear)) Timed(clock);
        }

        static void Timed(System.Diagnostics.Stopwatch clock)
        {
            heals++;
            if (clock.ElapsedTicks > healWorst)
            {
                healWorst = clock.ElapsedTicks;
                healSearch = searched;
            }
        }

        /// <summary>The points of `most` mended (the layer, its points as they were and what is selected as a stroke has them):
        /// the healing brush's way (Heal) from `offset` across and down, if there is one (`hasOffset`), or the spot healing
        /// brush's (SpotHeal) from the best place near them, looked for as a brush `across` wide looks; laid over them as much
        /// as `k`, keeping clear parts clear if `clear`. False if nothing was mended (nowhere to copy from, or nothing round
        /// them to meet).</summary>
        static bool HealNow(Brushes how, Vector2 offset, bool hasOffset, float k, float across, bool clear)
        {
            int w = layer.pw, h = layer.ph;
            Color32[] px = layer.pixels;
            int x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (most[y * w + x] > 0f)
                    {
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        y1 = y;
                    }
            if (x1 < 0) return false;
            // (as they were, first: the spot healing brush's grey taken away, the healing brush's copy laid again below)
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    px[y * w + x] = before != null ? before[y * w + x] : default(Color32);
            touched.Add(x0, y0, x1, y1);
            if (before == null || before.Length != w * h) return false;
            int ox = 0, oy = 0;
            bool copy = false;
            if (how == Brushes.Heal)
            {
                if (!hasOffset) return false;
                ox = Mathf.RoundToInt(offset.x);
                oy = Mathf.RoundToInt(offset.y);
                copy = true;
            }
            // (a box round them, four points wider; in it, the points to mend (2) and those just round them (1))
            int bx = Math.Max(0, x0 - 4), by = Math.Max(0, y0 - 4);
            int bw = Math.Min(w - 1, x1 + 4) - bx + 1, bh = Math.Min(h - 1, y1 + 4) - by + 1;
            var kind = new byte[bw * bh];
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                    if (most[(by + y) * w + bx + x] > 0f) kind[y * bw + x] = 2;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    int j = y * bw + x;
                    if (kind[j] == 0 && ((x > 0 && kind[j - 1] == 2) || (x < bw - 1 && kind[j + 1] == 2) || (y > 0 && kind[j - bw] == 2)
                        || (y < bh - 1 && kind[j + bw] == 2))) kind[j] = 1;
                }
            // (nothing round them, all of the layer to mend: nothing to meet, and nothing done)
            if (Array.IndexOf(kind, (byte)1) < 0) return false;
            if (how == Brushes.SpotHeal)
            {
                var look = System.Diagnostics.Stopwatch.StartNew();
                copy = Heal.Spot(before, w, h, kind, bx, by, bw, bh, across, out ox, out oy);
                searched = look.ElapsedTicks;
                spotFound = copy;
                spotBy = new Vector2(ox, oy);
            }
            // (just round them: what is there, less what is round the copy; spread over them)
            var v = new float[bw * bh * 4];
            var s = new float[4];
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    int j = y * bw + x;
                    if (kind[j] != 1) continue;
                    int lx = bx + x, ly = by + y;
                    Heal.Weighed(before[ly * w + lx], v, j * 4);
                    if (!copy) continue;
                    Heal.Weighed(before[OnIt(ly + oy, h) * w + OnIt(lx + ox, w)], s, 0);
                    for (int c = 0; c < 4; c++) v[j * 4 + c] -= s[c];
                }
            Heal.Membrane(v, kind, bw, bh);
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    int j = y * bw + x;
                    if (kind[j] != 2) continue;
                    int lx = bx + x, ly = by + y, i = ly * w + lx;
                    float r = v[j * 4], g = v[j * 4 + 1], b = v[j * 4 + 2], a = v[j * 4 + 3];
                    if (copy)
                    {
                        Heal.Weighed(before[OnIt(ly + oy, h) * w + OnIt(lx + ox, w)], s, 0);
                        r += s[0]; g += s[1]; b += s[2]; a += s[3];
                    }
                    Color32 was = before[i];
                    Color32 m = Adjust.Mix(was, Heal.Point(r, g, b, a), most[i] * k * (within != null ? within[i] : 1f));
                    px[i] = !clear ? m : m.a == 0 ? was : new Color32(m.r, m.g, m.b, was.a);
                }
            return true;
        }

        /// <summary>What is selected of a paint layer (or of a mask) mended at once, as the healing brushes mend a stroke: from
        /// the best match near it (a paint program's content-aware fill, found as its spot healing brush finds one), or from a
        /// place chosen (its patch tool: `from`, the layer's point the middle of what is selected is copied from); the copy made
        /// to meet what is round it without a seam, each point as much as it is selected. What was done, or why not, said
        /// back; `done`, whether anything was mended.</summary>
        public static string Mend(Layer l, Vector2? from) => Mend(l, from, out _);

        public static string Mend(Layer l, Vector2? from, out bool done)
        {
            done = false;
            if (layer != null) End();
            if (l == null || l.pixels == null) return "There is no paint on it to mend.";
            float[] sel = Within(l);
            if (sel == null) return "Select what is to be mended first.";
            int w = l.pw, h = l.ph, n = w * h, count = 0, edge = 0;
            double sx = 0.0, sy = 0.0, all = 0.0;
            if (most == null || most.Length != n) most = new float[n];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float s = sel[i];
                    most[i] = s;
                    if (s <= 0f) continue;
                    sx += s * (x + 0.5); sy += s * (y + 0.5); all += s;
                    if (s < 0.5f) continue;
                    count++;
                    if (x == 0 || y == 0 || x == w - 1 || y == h - 1 || sel[i - 1] < 0.5f || sel[i + 1] < 0.5f || sel[i - w] < 0.5f || sel[i + w] < 0.5f) edge++;
                }
            if (all <= 0.0) return "Nothing of the chosen layer is selected.";
            // (how wide what is selected is, about (four times its points over its edge's, a disk's width): the spot healing
            // brush's search made as for a brush as wide)
            float across = Mathf.Clamp(4f * count / Math.Max(1, edge), 6f, 160f);
            Vector2 offset = from.HasValue ? from.Value - new Vector2((float)(sx / all), (float)(sy / all)) : Vector2.zero;
            layer = l;
            tool = Tool.Brush;
            before = l.pixels;
            l.pixels = (Color32[])before.Clone();
            within = null;
            drawn = Patch.None;
            touched = Patch.None;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            searched = 0;
            done = HealNow(from.HasValue ? Brushes.Heal : Brushes.SpotHeal, offset, from.HasValue, 1f, across, false);
            if (done) Timed(clock);
            Changed();
            layer = null;
            before = null;
            if (!done) return "Nothing round what is selected to mend it from: select less of the layer.";
            if (from.HasValue)
                return "Mended from there (" + offset.x.ToString("F0") + " across, " + offset.y.ToString("F0") + " down), made to meet what is round it.";
            return spotFound ? "Mended from the best match near it (" + spotBy.x.ToString("F0") + " across, " + spotBy.y.ToString("F0") + " down)."
                : "Nowhere near it was free to copy from: mended from what is round it alone.";
        }

        /// <summary>A place across (or down) kept on the layer, n points wide.</summary>
        static int OnIt(int at, int n) => at < 0 ? 0 : at >= n ? n - 1 : at;

        // ---- the brush working on what is painted: each dab on the points as they are now, so that strokes add up

        static Color32[] carry;     // the smudge's colours, under the brush, carried along
        static int carryN;
        static Color32[] under;     // the points under a dab as they were before it, for the blur and the sharpening

        static void Works(Vector2 c)
        {
            float r = Math.Max(0.5f, size * 0.5f);
            int w = layer.pw, h = layer.ph;
            int x0 = Math.Max(0, (int)Math.Floor(c.x - r - 1f)), x1 = Math.Min(w - 1, (int)Math.Ceiling(c.x + r + 1f));
            int y0 = Math.Max(0, (int)Math.Floor(c.y - r - 1f)), y1 = Math.Min(h - 1, (int)Math.Ceiling(c.y + r + 1f));
            if (x0 > x1 || y0 > y1) return;
            float inner = r * Mathf.Clamp01(hardness);
            float soft = Math.Max(0.5f, r - inner);
            float k = Mathf.Clamp01(strength);
            Color32[] px = layer.pixels;
            // (the smudge's colours: a square the brush's size, about its middle, taken from the points under it at the first dab)
            int R = (int)Math.Ceiling(r) + 1, n = R * 2 + 1, cx = (int)Math.Floor(c.x), cy = (int)Math.Floor(c.y);
            if (does == Brushes.Smudge && (carry == null || carryN != n))
            {
                carry = new Color32[n * n];
                carryN = n;
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        int x = Mathf.Clamp(cx - R + i, 0, w - 1), y = Mathf.Clamp(cy - R + j, 0, h - 1);
                        carry[j * n + i] = px[y * w + x];
                    }
            }
            // (for the blur and the sharpening: the points about the dab as they were before it)
            int ux0 = Math.Max(0, x0 - 1), uy0 = Math.Max(0, y0 - 1), ux1 = Math.Min(w - 1, x1 + 1), uy1 = Math.Min(h - 1, y1 + 1), uw = ux1 - ux0 + 1;
            if (does == Brushes.Blur || does == Brushes.Sharpen)
            {
                int need = uw * (uy1 - uy0 + 1);
                if (under == null || under.Length < need) under = new Color32[need];
                for (int y = uy0; y <= uy1; y++) Array.Copy(px, y * w + ux0, under, (y - uy0) * uw, uw);
            }
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - c.y;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - c.x;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d >= r + 0.5f) continue;
                    float a = 1f;
                    if (d > inner)
                    {
                        float t = Math.Min(1f, (d - inner) / soft);
                        a = 1f - t * t * (3f - 2f * t);
                    }
                    a *= Mathf.Clamp01(r + 0.5f - d);
                    int i = y * w + x;
                    float wgt = a * (within != null ? within[i] : 1f);
                    if (wgt <= 0f) continue;
                    Color32 p = px[i];
                    switch (does)
                    {
                        case Brushes.Smudge:
                        {
                            int j = (y - cy + R) * n + (x - cx + R);
                            if (j < 0 || j >= carry.Length) break;
                            Color32 q = carry[j];
                            px[i] = Adjust.Mix(p, q, wgt * k);
                            // (what is carried takes up some of what it passes over: all of it at no strength, none at the most)
                            carry[j] = Adjust.Mix(q, p, (1f - k) * a);
                            break;
                        }
                        case Brushes.Blur:
                        case Brushes.Sharpen:
                        {
                            float sr = 0f, sg = 0f, sb = 0f, sa = 0f;
                            for (int yy = Math.Max(uy0, y - 1); yy <= Math.Min(uy1, y + 1); yy++)
                                for (int xx = Math.Max(ux0, x - 1); xx <= Math.Min(ux1, x + 1); xx++)
                                {
                                    Color32 u = under[(yy - uy0) * uw + (xx - ux0)];
                                    float ua = u.a / 255f;
                                    sr += u.r * ua; sg += u.g * ua; sb += u.b * ua; sa += ua;
                                }
                            if (sa <= 0.0001f) break;
                            if (does == Brushes.Blur)
                            {
                                int cnt = (Math.Min(uy1, y + 1) - Math.Max(uy0, y - 1) + 1) * (Math.Min(ux1, x + 1) - Math.Max(ux0, x - 1) + 1);
                                var avg = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(sr / sa), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(sg / sa), 0, 255),
                                    (byte)Mathf.Clamp(Mathf.RoundToInt(sb / sa), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(sa / cnt * 255f), 0, 255));
                                px[i] = Adjust.Mix(p, avg, wgt * k);
                            }
                            else if (p.a > 0)
                            {
                                float m = wgt * k;
                                px[i] = new Color32(Sharp(p.r, sr / sa, m), Sharp(p.g, sg / sa, m), Sharp(p.b, sb / sa, m), p.a);
                            }
                            break;
                        }
                        case Brushes.Lighten:
                        {
                            float m = wgt * k * 0.15f;
                            px[i] = new Color32((byte)Mathf.RoundToInt(p.r + (255 - p.r) * m), (byte)Mathf.RoundToInt(p.g + (255 - p.g) * m), (byte)Mathf.RoundToInt(p.b + (255 - p.b) * m), p.a);
                            break;
                        }
                        case Brushes.Darken:
                        {
                            float m = 1f - wgt * k * 0.15f;
                            px[i] = new Color32((byte)Mathf.RoundToInt(p.r * m), (byte)Mathf.RoundToInt(p.g * m), (byte)Mathf.RoundToInt(p.b * m), p.a);
                            break;
                        }
                        case Brushes.Saturate:
                        case Brushes.Desaturate:
                        {
                            // (the sponge: each point away from its own grey, or toward it, its lightness kept: red and blue moved, and
                            // green, which counts the most toward lightness, made what keeps it as it was before the stroke, so that the
                            // rounding of each dab does not add up; a colour already strong given more of it less, so that it is not
                            // pushed past what can be shown)
                            if (p.a == 0) break;
                            Color32 o = before != null ? before[i] : p;
                            float l = 0.2126f * o.r + 0.7152f * o.g + 0.0722f * o.b;
                            float m = wgt * k * 0.15f;
                            if (does == Brushes.Saturate) m *= -(1f - 0.8f * (Math.Max(p.r, Math.Max(p.g, p.b)) - Math.Min(p.r, Math.Min(p.g, p.b))) / 255f);
                            byte nr = Toward(p.r, l, m), nb = Toward(p.b, l, m);
                            byte ng = (byte)Mathf.Clamp(Mathf.RoundToInt((l - 0.2126f * nr - 0.0722f * nb) / 0.7152f), 0, 255);
                            px[i] = new Color32(nr, ng, nb, p.a);
                            break;
                        }
                    }
                }
            }
            drawn.Add(x0, y0, x1, y1);
            touched.Add(x0, y0, x1, y1);
        }

        static byte Sharp(byte v, float around, float m) => (byte)Mathf.Clamp(Mathf.RoundToInt(v + (v - around) * m), 0, 255);

        static Vector2 pushedFrom;      // the push's last dab, for which way it goes
        static bool warping;            // (the stroke's warp begun: where each point came from cleared at its first dab)
        static float[] cameX, cameY;    // the warps: where each point's colour has come from in this stroke, as a way from the point
        static float[] wasX, wasY;      // (those under a dab as they were before it)
        static float[] pushedBy;        // (how much each point under a dab is moved by it, from none to all of it)
        static float heldFor;           // (how long the brush has been held since the last dab of a warp that works where it is)
        const float Swell = 0.03f;      // the bloat's and the pucker's dab: each point moved this share of its way from the middle
        const float Turn = 0.05f;       // the twirl's dab: this far round (of a turn's 6.28), in the middle

        /// <summary>The brushes that move what is painted, as a paint program's liquify does: the push along the stroke, and the
        /// bloat, pucker and twirl where the brush is.</summary>
        static bool Warps(Brushes b) => b == Brushes.Push || InPlace(b);
        static bool InPlace(Brushes b) => b == Brushes.Bloat || b == Brushes.Pucker || b == Brushes.Twirl;

        /// <summary>The button held this long, still or not: the warps that work where the brush is (the bloat, the pucker and
        /// the twirl) given their dabs for it at the pointer, thirty a second, as a paint program's liquify works while its
        /// button is down (at most a third of a second's at once, so that a long frame does not jump).</summary>
        public static void Hold(float seconds)
        {
            if (layer == null || tool != Tool.Brush || !InPlace(does)) return;
            heldFor = Math.Min(heldFor + Math.Max(0f, seconds), 1f / 3f);
            bool any = false;
            while (heldFor >= 1f / 30f)
            {
                heldFor -= 1f / 30f;
                WarpAt(last);
                any = true;
            }
            if (any) Changed();
        }

        /// <summary>One dab of a warp. The push (a paint program's forward warp) moves the points under the brush along the stroke
        /// as far as this dab is from the last; the bloat moves them out from its middle, the pucker in toward it, and the twirl
        /// round it (clockwise, or the other way); all of it in the brush's middle, less toward its edge, times its strength.
        /// Where each point's colour has come from is kept for the whole stroke, and its colour taken afresh from the points as
        /// they were when the stroke began, between the four about that place: so that what is moved far is moved, never
        /// smeared or blurred by being taken again and again. A point in the push's middle is carried along with it, as clay
        /// under a finger; what lies ahead of it is pressed together there (seen together, not as specks of it), and what it
        /// leaves stretched out behind.</summary>
        static void WarpAt(Vector2 c)
        {
            int w = layer.pw, h = layer.ph;
            if (!warping)
            {
                int n = w * h;
                if (cameX == null || cameX.Length != n) { cameX = new float[n]; cameY = new float[n]; }
                else { Array.Clear(cameX, 0, n); Array.Clear(cameY, 0, n); }
            }
            bool along = does == Brushes.Push;
            Vector2 d = along && warping ? c - pushedFrom : Vector2.zero;
            pushedFrom = c;
            warping = true;
            if ((along && d.sqrMagnitude < 1e-6f) || before == null) return;
            float r = Math.Max(0.5f, size * 0.5f);
            int x0 = Math.Max(0, (int)Math.Floor(c.x - r - 1f)), x1 = Math.Min(w - 1, (int)Math.Ceiling(c.x + r + 1f));
            int y0 = Math.Max(0, (int)Math.Floor(c.y - r - 1f)), y1 = Math.Min(h - 1, (int)Math.Ceiling(c.y + r + 1f));
            if (x0 > x1 || y0 > y1) return;
            float turn = (twirlBack ? -Turn : Turn);
            // (where the points it takes from had come from, as they were before this dab: the dab's and as far again as it moves
            // them)
            float reach = along ? d.magnitude : does == Brushes.Twirl ? Turn * r : Swell * r;
            int m = (int)Math.Ceiling(reach) + 2;
            int ux0 = Math.Max(0, x0 - m), uy0 = Math.Max(0, y0 - m), ux1 = Math.Min(w - 1, x1 + m), uy1 = Math.Min(h - 1, y1 + m);
            int uw = ux1 - ux0 + 1, uh = uy1 - uy0 + 1;
            if (wasX == null || wasX.Length < uw * uh) { wasX = new float[uw * uh]; wasY = new float[uw * uh]; }
            for (int y = uy0; y <= uy1; y++)
            {
                Array.Copy(cameX, y * w + ux0, wasX, (y - uy0) * uw, uw);
                Array.Copy(cameY, y * w + ux0, wasY, (y - uy0) * uw, uw);
            }
            Color32[] px = layer.pixels;
            int bw = x1 - x0 + 1;
            if (pushedBy == null || pushedBy.Length < bw * (y1 - y0 + 1)) pushedBy = new float[bw * (y1 - y0 + 1)];
            // (never harder than half: what is pushed against a hard edge would be pressed into nothing there at once, and what is
            // swollen or turned would tear there)
            float inner = r * Math.Min(0.5f, Mathf.Clamp01(hardness)), soft = Math.Max(0.5f, r - inner), k = Mathf.Clamp01(strength);
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - c.y;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - c.x;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float wgt = 0f;
                    int i = y * w + x;
                    if (dist < r + 0.5f)
                    {
                        float a = 1f;
                        if (dist > inner)
                        {
                            float t = Math.Min(1f, (dist - inner) / soft);
                            a = 1f - t * t * (3f - 2f * t);
                        }
                        a *= Mathf.Clamp01(r + 0.5f - dist);
                        wgt = a * k * (within != null ? within[i] : 1f);
                    }
                    pushedBy[(y - y0) * bw + (x - x0)] = wgt;
                    if (wgt <= 0f) continue;
                    // (it shows what was at sx, sy before the dab, which itself had come from as far again)
                    float sx, sy;
                    switch (does)
                    {
                        case Brushes.Bloat: sx = x - dx * Swell * wgt; sy = y - dy * Swell * wgt; break;
                        case Brushes.Pucker: sx = x + dx * Swell * wgt; sy = y + dy * Swell * wgt; break;
                        case Brushes.Twirl:
                        {
                            // (from where it was before it was turned: as far round the other way; the layer's points run down from
                            // its top, so that a turn from across toward down is clockwise as it is seen)
                            float angle = turn * wgt, cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                            sx = x + (dx * cos + dy * sin - dx);
                            sy = y + (-dx * sin + dy * cos - dy);
                            break;
                        }
                        default: sx = x - d.x * wgt; sy = y - d.y * wgt; break;
                    }
                    cameX[i] = sx + Between(wasX, uw, uh, sx - ux0, sy - uy0) - x;
                    cameY[i] = sy + Between(wasY, uw, uh, sx - ux0, sy - uy0) - y;
                }
            }
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (pushedBy[(y - y0) * bw + (x - x0)] <= 0f) continue;
                    int i = y * w + x;
                    Color32 got = Pushed(x, y, w, h);
                    // (keeping clear parts clear: the colours moved within what is painted, each point as seen as it was)
                    if (keepClear) { if (got.a > 0) px[i] = new Color32(got.r, got.g, got.b, before[i].a); }
                    else px[i] = got;
                }
            drawn.Add(x0, y0, x1, y1);
            touched.Add(x0, y0, x1, y1);
        }

        /// <summary>A warped point's colour, from the points as they were when the stroke began about where it has come from: over
        /// as much of them as it now covers, so that where the push has pressed them together they are seen together (as a line
        /// pressed thin is still seen as a line, and not as specks of it).</summary>
        static Color32 Pushed(int x, int y, int w, int h)
        {
            int i = y * w + x;
            float fx = x + cameX[i], fy = y + cameY[i];
            // (how far across them it reaches one point across, and one down: half the way from the point before it to the one
            // after)
            int xl = Math.Max(0, x - 1), xr = Math.Min(w - 1, x + 1), yu = Math.Max(0, y - 1), yd = Math.Min(h - 1, y + 1);
            float sideX = Math.Max(1, xr - xl), sideY = Math.Max(1, yd - yu);
            float ax = (xr - xl + cameX[y * w + xr] - cameX[y * w + xl]) / sideX, ay = (cameY[y * w + xr] - cameY[y * w + xl]) / sideX;
            float bx = (cameX[yd * w + x] - cameX[yu * w + x]) / sideY, by = (yd - yu + cameY[yd * w + x] - cameY[yu * w + x]) / sideY;
            int nx = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(ax * ax + ay * ay) - 0.25f), 1, 24);
            int ny = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(bx * bx + by * by) - 0.25f), 1, 24);
            if (nx == 1 && ny == 1) return Between(before, w, h, fx, fy);
            if (nx * ny > 96)
            {
                float fewer = Mathf.Sqrt(96f / (nx * ny));
                nx = Math.Max(1, (int)(nx * fewer));
                ny = Math.Max(1, (int)(ny * fewer));
            }
            float sr = 0f, sg = 0f, sb = 0f, sa = 0f;
            for (int j = 0; j < ny; j++)
                for (int q = 0; q < nx; q++)
                {
                    float u = (q + 0.5f) / nx - 0.5f, v = (j + 0.5f) / ny - 0.5f;
                    Color32 c = Between(before, w, h, fx + u * ax + v * bx, fy + u * ay + v * by);
                    float ca = c.a;
                    sr += c.r * ca; sg += c.g * ca; sb += c.b * ca; sa += ca;
                }
            if (sa <= 0.0001f) return new Color32(0, 0, 0, 0);
            return new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(sr / sa), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(sg / sa), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(sb / sa), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(sa / (nx * ny)), 0, 255));
        }

        /// <summary>A number at a place among points whose own places are whole numbers, between the four about it; beyond the
        /// edges, as at them.</summary>
        static float Between(float[] p, int w, int h, float x, float y)
        {
            x = Mathf.Clamp(x, 0f, w - 1); y = Mathf.Clamp(y, 0f, h - 1);
            int ix = Math.Min(w - 1, (int)x), iy = Math.Min(h - 1, (int)y), jx = Math.Min(w - 1, ix + 1), jy = Math.Min(h - 1, iy + 1);
            float fx = x - ix, fy = y - iy;
            return (p[iy * w + ix] * (1f - fx) + p[iy * w + jx] * fx) * (1f - fy) + (p[jy * w + ix] * (1f - fx) + p[jy * w + jx] * fx) * fy;
        }

        /// <summary>The colour at a place among points whose own places are whole numbers: of the four about it, weighed by how
        /// near each is and how much of it is seen; beyond the edges, as at them.</summary>
        static Color32 Between(Color32[] p, int w, int h, float x, float y)
        {
            x = Mathf.Clamp(x, 0f, w - 1); y = Mathf.Clamp(y, 0f, h - 1);
            int ix = Math.Min(w - 1, (int)x), iy = Math.Min(h - 1, (int)y), jx = Math.Min(w - 1, ix + 1), jy = Math.Min(h - 1, iy + 1);
            float fx = x - ix, fy = y - iy;
            Color32 a = p[iy * w + ix], b = p[iy * w + jx], c = p[jy * w + ix], e = p[jy * w + jx];
            float wa = (1f - fx) * (1f - fy) * a.a, wb = fx * (1f - fy) * b.a, wc = (1f - fx) * fy * c.a, we = fx * fy * e.a;
            float seen = wa + wb + wc + we;
            if (seen <= 0.0001f) return new Color32(0, 0, 0, 0);
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt((a.r * wa + b.r * wb + c.r * wc + e.r * we) / seen), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((a.g * wa + b.g * wb + c.g * wc + e.g * we) / seen), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((a.b * wa + b.b * wb + c.b * wc + e.b * we) / seen), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(seen), 0, 255));
        }

        /// <summary>A channel moved toward a grey by this share of the way (away from it, if less than none): a step at the least
        /// while it is a step or more from it, so that a stroke goes all the way in time.</summary>
        static byte Toward(byte v, float grey, float m)
        {
            float d = (grey - v) * m;
            if (Math.Abs(d) < 1f && Math.Abs(grey - v) >= 1f && Math.Abs(m) > 0.01f) d = Math.Sign(grey - v) * Math.Sign(m);
            return (byte)Mathf.Clamp(Mathf.RoundToInt(v + d), 0, 255);
        }

        /// <summary>A colour laid on a point: over it, or (keeping clear parts clear) changing its colour only.</summary>
        static Color32 Put(Color32 was, Color c, float k)
        {
            if (!keepClear) return Over(was, c, k);
            if (k <= 0f || was.a == 0) return was;
            k = Mathf.Clamp01(k);
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(was.r + (c.r * 255f - was.r) * k), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(was.g + (c.g * 255f - was.g) * k), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(was.b + (c.b * 255f - was.b) * k), 0, 255),
                was.a);
        }

        /// <summary>A point given the colour's hue and saturation, its own lightness kept (a paint program's "colour" way), this much:
        /// what is clear stays clear.</summary>
        static Color32 Recolour(Color32 was, float k)
        {
            if (k <= 0f || was.a == 0) return was;
            float r = ink.r, g = ink.g, b = ink.b;
            Painter.SetLum(Painter.Lum(was.r / 255f, was.g / 255f, was.b / 255f), ref r, ref g, ref b);
            k = Mathf.Clamp01(k);
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(was.r + (r * 255f - was.r) * k), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(was.g + (g * 255f - was.g) * k), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(was.b + (b * 255f - was.b) * k), 0, 255),
                was.a);
        }

        /// <summary>A colour laid over a point, covering this much of it.</summary>
        static Color32 Over(Color32 was, Color c, float k)
        {
            if (k <= 0f) return was;
            float wa = was.a / 255f;
            float a = k + wa * (1f - k);
            if (a <= 0f) return default(Color32);
            float keep = wa * (1f - k) / a, put = k / a;
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f * put + was.r * keep), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f * put + was.g * keep), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f * put + was.b * keep), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
        }

        static Color32 Erase(Color32 was, float k)
        {
            int a = Mathf.Clamp(Mathf.RoundToInt(was.a * (1f - k)), 0, 255);
            return a == 0 ? default(Color32) : new Color32(was.r, was.g, was.b, (byte)a);
        }

        // ---- what has changed since the flag was last painted

        // (a stroke changes a few points at a time, and the flag is painted again only where they are: the points changed since the
        // layer's points were `pendingFrom`, up to `pendingTail`, the newest; anything else changed, and the flag is painted whole)
        static int pendingFrom = -1, pendingTail = -1;
        static Patch pending = Patch.None;

        /// <summary>The layer's points changed, in `touched`: a new number for them.</summary>
        static void Changed()
        {
            if (touched.Empty) return;
            if (layer.version != pendingTail)
            {
                pendingFrom = layer.version;
                pending = Patch.None;
            }
            layer.version = Next();
            pendingTail = layer.version;
            pending.Add(touched);
            touched = Patch.None;
        }

        /// <summary>Everything in the design painted on, in order: the paint layers and the masks (a mask is a paint layer over the
        /// whole flag, kept by the layer it hides).</summary>
        public static List<Layer> Targets(Design d)
        {
            var all = new List<Layer>();
            foreach (Layer l in d.layers)
            {
                if (l.kind == Kind.Paint) all.Add(l);
                if (l.mask != null) all.Add(l.mask);
            }
            return all;
        }

        /// <summary>Their numbers, in order.</summary>
        public static int[] Versions(Design d)
        {
            List<Layer> all = Targets(d);
            var v = new int[all.Count];
            for (int i = 0; i < v.Length; i++) v[i] = all[i].version;
            return v;
        }

        /// <summary>
        /// Whether the flag as last painted (its paint layers' numbers `then`; all else in the design as it is now) differs from
        /// the design now only where strokes have been since: if so, the part to paint again, in the points of a flag W by H.
        /// </summary>
        public static bool Pending(Design d, int[] then, int[] now, int fw, int fh, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = y0 = 0; x1 = fw; y1 = fh;
            if (then == null || now == null || then.Length != now.Length) return false;
            int changed = -1;
            for (int i = 0; i < now.Length; i++)
                if (now[i] != then[i])
                {
                    if (changed >= 0) return false;
                    changed = i;
                }
            if (changed < 0 || then[changed] != pendingFrom || now[changed] != pendingTail || pending.Empty) return false;
            Layer l = Targets(d)[changed];
            float ax = float.MaxValue, ay = float.MaxValue, bx = float.MinValue, by = float.MinValue;
            for (int c = 0; c < 4; c++)
            {
                Vector2 p = ToFlag(l, (c & 1) == 0 ? pending.x0 : pending.x1 + 1, (c & 2) == 0 ? pending.y0 : pending.y1 + 1, fw, fh);
                ax = Math.Min(ax, p.x); ay = Math.Min(ay, p.y); bx = Math.Max(bx, p.x); by = Math.Max(by, p.y);
            }
            // (and a point more each way, for the points between two of the layer's, which take something of each)
            x0 = Mathf.Clamp((int)Math.Floor(ax) - 2, 0, fw);
            y0 = Mathf.Clamp((int)Math.Floor(ay) - 2, 0, fh);
            x1 = Mathf.Clamp((int)Math.Ceiling(bx) + 2, 0, fw);
            y1 = Mathf.Clamp((int)Math.Ceiling(by) + 2, 0, fh);
            pendingFrom = pendingTail;
            pending = Patch.None;
            return true;
        }

        /// <summary>The flag is painted whole: nothing is pending.</summary>
        public static void Painted()
        {
            pendingFrom = pendingTail = -1;
            pending = Patch.None;
        }

        // ---- between the flag and a layer's own points

        /// <summary>A point of a paint layer (in its own points, from its top left) on a flag fw by fh (from its top left).</summary>
        public static Vector2 ToFlag(Layer l, float cx, float cy, float fw, float fh)
        {
            Painter.Size(l, fh, out float hw, out float hh);
            float lx = cx / l.pw * 2f * hw - hw, ly = cy / l.ph * 2f * hh - hh;
            Painter.Shears(l, out float kx, out float ky);
            Painter.Slant(kx, ky, ref lx, ref ly);
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            return new Vector2(l.x * fw + lx * cos - ly * sin, l.y * fh + lx * sin + ly * cos);
        }

        /// <summary>How much a paint layer covers each of the flag's points (W by H, the top row first), as it lies on the flag: for
        /// selecting what is painted.</summary>
        public static float[] Covers(Layer l)
        {
            var cover = new float[W * H];
            if (l.pixels == null) return cover;
            int w = l.pw, h = l.ph;
            float A(int ax, int ay) => ax < 0 || ay < 0 || ax >= w || ay >= h ? 0f : l.pixels[ay * w + ax].a / 255f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // (between the four nearest of the layer's points)
                    Vector2 p = ToLayer(l, x + 0.5f, y + 0.5f, W, H);
                    float sx = p.x - 0.5f, sy = p.y - 0.5f;
                    int x0 = (int)Math.Floor(sx), y0 = (int)Math.Floor(sy);
                    if (x0 < -1 || y0 < -1 || x0 >= w || y0 >= h) continue;
                    float fx = sx - x0, fy = sy - y0;
                    float top = A(x0, y0) + (A(x0 + 1, y0) - A(x0, y0)) * fx, foot = A(x0, y0 + 1) + (A(x0 + 1, y0 + 1) - A(x0, y0 + 1)) * fx;
                    cover[y * W + x] = top + (foot - top) * fy;
                }
            return cover;
        }

        /// <summary>A point of a flag fw by fh (from its top left) in a paint layer's own points (from its top left).</summary>
        public static Vector2 ToLayer(Layer l, float fx, float fy, float fw, float fh)
        {
            Painter.Size(l, fh, out float hw, out float hh);
            float dx = fx - l.x * fw, dy = fy - l.y * fh;
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            float lx = dx * cos + dy * sin, ly = -dx * sin + dy * cos;
            Painter.Shears(l, out float kx, out float ky);
            Painter.Unslant(kx, ky, ref lx, ref ly);
            return new Vector2((lx + hw) / (2f * hw) * l.pw, (ly + hh) / (2f * hh) * l.ph);
        }

        /// <summary>How much of a paint layer's point is seen (0 to 255), at a point of it; nothing outside it.</summary>
        public static int Alpha(Layer l, Vector2 at)
        {
            if (l.pixels == null) return 0;
            int x = (int)Math.Floor(at.x), y = (int)Math.Floor(at.y);
            if (x < 0 || y < 0 || x >= l.pw || y >= l.ph) return 0;
            return l.pixels[y * l.pw + x].a;
        }

        // ---- the fill and the colour picker

        /// <summary>
        /// The fill, from a point: every point joined to it whose colour is near enough its own (as the flag is seen, `seen` its
        /// points W by H, rows from the bottom; or, with seenAll off, as this layer alone has it), painted with the brush's
        /// colour. Smooth edges: the points round the edge take some of the colour, as much as they are like the point filled from.
        /// </summary>
        public static bool Fill(Layer l, Vector2 flagAt, byte[] seen, int fw, int fh)
        {
            if (l.pixels == null) { l.pw = W; l.ph = H; }
            Color32[] was = l.pixels;
            var now = was != null ? (Color32[])was.Clone() : new Color32[l.pw * l.ph];
            float k = Mathf.Clamp01(strength);
            float[] sel = Within(l);
            if (seenAll && seen != null && seen.Length == fw * fh * 4)
            {
                int sx = (int)Math.Floor(flagAt.x), sy = (int)Math.Floor(flagAt.y);
                if (sx < 0 || sy < 0 || sx >= fw || sy >= fh) return false;
                var colours = new Color32[fw * fh];
                for (int y = 0; y < fh; y++)
                {
                    int o = (fh - 1 - y) * fw * 4;
                    for (int x = 0; x < fw; x++, o += 4) colours[y * fw + x] = new Color32(seen[o], seen[o + 1], seen[o + 2], seen[o + 3]);
                }
                float[] cover = Region(colours, fw, fh, sx, sy);
                // (each of the layer's points takes the cover of the flag's point its middle is on)
                Painter.Size(l, fh, out float hw, out float hh);
                float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
                float ux = 2f * hw / l.pw, uy = 2f * hh / l.ph;
                Painter.Shears(l, out float kx, out float ky);
                for (int y = 0; y < l.ph; y++)
                {
                    for (int x = 0; x < l.pw; x++)
                    {
                        float lx = (x + 0.5f) * ux - hw, ly = (y + 0.5f) * uy - hh;
                        Painter.Slant(kx, ky, ref lx, ref ly);
                        int fx = (int)Math.Floor(l.x * fw + lx * cos - ly * sin), fy = (int)Math.Floor(l.y * fh + lx * sin + ly * cos);
                        if (fx < 0 || fy < 0 || fx >= fw || fy >= fh) continue;
                        int i = y * l.pw + x;
                        float c = cover[fy * fw + fx] * (sel != null ? sel[i] : 1f);
                        if (c <= 0f) continue;
                        now[i] = Put(now[i], ink, c * k);
                    }
                }
            }
            else
            {
                Vector2 at = ToLayer(l, flagAt.x, flagAt.y, fw, fh);
                int sx = (int)Math.Floor(at.x), sy = (int)Math.Floor(at.y);
                if (sx < 0 || sy < 0 || sx >= l.pw || sy >= l.ph) return false;
                float[] cover = Region(was ?? new Color32[l.pw * l.ph], l.pw, l.ph, sx, sy);
                for (int i = 0; i < cover.Length; i++)
                {
                    float c = cover[i] * (sel != null ? sel[i] : 1f);
                    if (c > 0f) now[i] = Put(now[i], ink, c * k);
                }
            }
            l.pixels = now;
            l.version = Next();
            Used(ink);
            return true;
        }

        /// <summary>The region the wand selects: from the flag as seen (its points fw by fh, rows from the bottom), from a point of it.</summary>
        public static float[] RegionSeen(byte[] seen, int fw, int fh, Vector2 flagAt)
        {
            int sx = (int)Math.Floor(flagAt.x), sy = (int)Math.Floor(flagAt.y);
            if (seen == null || seen.Length != fw * fh * 4 || sx < 0 || sy < 0 || sx >= fw || sy >= fh) return null;
            var colours = new Color32[fw * fh];
            for (int y = 0; y < fh; y++)
            {
                int o = (fh - 1 - y) * fw * 4;
                for (int x = 0; x < fw; x++, o += 4) colours[y * fw + x] = new Color32(seen[o], seen[o + 1], seen[o + 2], seen[o + 3]);
            }
            return Region(colours, fw, fh, sx, sy);
        }

        /// <summary>How much of each point the fill from (sx, sy) covers: 1 within the tolerance of its colour, joined to it side by
        /// side (or, with `joined` off, wherever it is).</summary>
        static float[] Region(Color32[] px, int w, int h, int sx, int sy)
        {
            var cover = new float[w * h];
            Color32 from = px[sy * w + sx];
            int limit = Mathf.RoundToInt(Mathf.Clamp01(tolerance) * 255f);
            if (joined)
            {
                var stack = new Stack<int>();
                stack.Push(sy * w + sx);
                cover[sy * w + sx] = 1f;
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    int x = i % w, y = i / w;
                    if (x > 0) Try(i - 1);
                    if (x < w - 1) Try(i + 1);
                    if (y > 0) Try(i - w);
                    if (y < h - 1) Try(i + w);
                }
                void Try(int j)
                {
                    if (cover[j] > 0f || Far(px[j], from) > limit) return;
                    cover[j] = 1f;
                    stack.Push(j);
                }
            }
            else
                for (int i = 0; i < px.Length; i++)
                    if (Far(px[i], from) <= limit) cover[i] = 1f;
            if (smooth)
            {
                // (the points just outside: as much as they are like it, out to half the colours' whole range past the tolerance)
                var edge = new List<KeyValuePair<int, float>>();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (cover[i] > 0f) continue;
                        bool next = false;
                        for (int dy = -1; dy <= 1 && !next; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                                if (cover[ny * w + nx] >= 1f) { next = true; break; }
                            }
                        if (!next) continue;
                        float c = Mathf.Clamp01((limit + 127.5f - Far(px[i], from)) / 127.5f);
                        if (c > 0f) edge.Add(new KeyValuePair<int, float>(i, c));
                    }
                foreach (var e in edge) cover[e.Key] = e.Value;
            }
            return cover;
        }

        static int Far(Color32 a, Color32 b) => Math.Max(Math.Max(Math.Abs(a.r - b.r), Math.Abs(a.g - b.g)), Math.Max(Math.Abs(a.b - b.b), Math.Abs(a.a - b.a)));

        /// <summary>The colour of the flag as seen at a point (its points W by H, rows from the bottom): the brush's colour from now.</summary>
        public static bool Pick(byte[] seen, int fw, int fh, Vector2 flagAt)
        {
            int x = (int)Math.Floor(flagAt.x), y = (int)Math.Floor(flagAt.y);
            if (seen == null || seen.Length != fw * fh * 4 || x < 0 || y < 0 || x >= fw || y >= fh) return false;
            int o = ((fh - 1 - y) * fw + x) * 4;
            if (seen[o + 3] == 0) return false;
            ink = new Color(seen[o] / 255f, seen[o + 1] / 255f, seen[o + 2] / 255f, 1f);
            return true;
        }

        /// <summary>A paint layer emptied, or painted all over with the brush's colour.</summary>
        public static void Clear(Layer l)
        {
            if (layer == l) End();
            float[] sel = Within(l);
            if (sel == null || l.pixels == null) l.pixels = sel == null ? null : l.pixels;
            else
            {
                var now = (Color32[])l.pixels.Clone();
                for (int i = 0; i < now.Length; i++) now[i] = Erase(now[i], sel[i]);
                l.pixels = now;
            }
            l.version = Next();
        }

        public static void FillAll(Layer l, bool second = false)
        {
            if (layer == l) End();
            if (l.pixels == null) { l.pw = W; l.ph = H; }
            var now = l.pixels != null ? (Color32[])l.pixels.Clone() : new Color32[l.pw * l.ph];
            float k = Mathf.Clamp01(strength);
            float[] sel = Within(l);
            Color c = second ? ink2 : ink;
            for (int i = 0; i < now.Length; i++) now[i] = Put(now[i], c, k * (sel != null ? sel[i] : 1f));
            l.pixels = now;
            l.version = Next();
            Used(c);
        }

        /// <summary>The selection's edge painted on a paint layer in the colour, this many of the flag's points wide, inside it, on
        /// it or outside it (a paint program's Edit, Stroke): wherever the band lies, not only within what is selected.</summary>
        public static bool Outline(Layer l, float width, int where)
        {
            float[] band = Selection.Edge(width, where);
            if (band == null) return false;
            if (layer == l) End();
            if (l.pixels == null) { l.pw = W; l.ph = H; }
            var now = l.pixels != null ? (Color32[])l.pixels.Clone() : new Color32[l.pw * l.ph];
            float k = Mathf.Clamp01(strength);
            float[] on = OnLayer(l, (x, y) =>
            {
                int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
                return ix < 0 || iy < 0 || ix >= W || iy >= H ? 0f : band[iy * W + ix];
            });
            for (int i = 0; i < now.Length; i++) now[i] = Put(now[i], ink, k * on[i]);
            l.pixels = now;
            l.version = Next();
            Used(ink);
            return true;
        }

        // ---- points to and from pictures

        /// <summary>A flag's points as the painter gives them (four bytes a point, rows from the bottom) as a layer's (the top row first).</summary>
        public static Color32[] FromRaw(byte[] raw, int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int o = (h - 1 - y) * w * 4;
                for (int x = 0; x < w; x++, o += 4) px[y * w + x] = new Color32(raw[o], raw[o + 1], raw[o + 2], raw[o + 3]);
            }
            return px;
        }

        static Color32[] Flip(Color32[] px, int w, int h)
        {
            var flipped = new Color32[w * h];
            for (int y = 0; y < h; y++) Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
            return flipped;
        }

        /// <summary>
        /// The design's paint layers kept beside it, each as a PNG named for the design and its place among them
        /// ("My flag.paint.0.png"), and the layer told its file; those of an earlier save that are no longer wanted deleted.
        /// </summary>
        public static void Keep(Design d, string folder, string name)
        {
            Directory.CreateDirectory(folder);
            KeepSelections(d, folder, name);
            foreach (string old in Directory.GetFiles(folder, name + ".paint.*.png"))
                try { File.Delete(old); } catch (Exception) { }
            int k = 0;
            foreach (Layer l in Targets(d))
            {
                if (l.pixels == null) { l.file = ""; continue; }
                l.file = name + ".paint." + k++ + ".png";
                var texture = new Texture2D(l.pw, l.ph, TextureFormat.RGBA32, false);
                try
                {
                    texture.SetPixels32(Flip(l.pixels, l.pw, l.ph));
                    File.WriteAllBytes(Path.Combine(folder, l.file), texture.EncodeToPNG());
                }
                finally { UnityEngine.Object.Destroy(texture); }
            }
        }

        /// <summary>The design's paint layers' points read back from their files (one missing: an empty layer).</summary>
        public static void Read(Design d, string folder)
        {
            ReadSelections(d, folder);
            foreach (Layer l in Targets(d))
            {
                l.pixels = null;
                l.version = Next();
                if (string.IsNullOrEmpty(l.file)) continue;
                string path = Path.Combine(folder, l.file);
                if (!File.Exists(path)) continue;
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (texture.LoadImage(File.ReadAllBytes(path)))
                    {
                        l.pw = texture.width;
                        l.ph = texture.height;
                        l.pixels = Flip(texture.GetPixels32(), l.pw, l.ph);
                    }
                }
                catch (Exception ex) { Keystone.Kit.Log(Studio.Name, "could not read the paint layer " + l.file + ": " + ex.Message); }
                finally { UnityEngine.Object.Destroy(texture); }
            }
        }

        /// <summary>The design's kept selections beside it, each a grey picture named for the design and its place among them
        /// ("My flag.selection.0.png": white where it selects, black where not), and each told its file; those of an earlier save
        /// no longer wanted deleted.</summary>
        static void KeepSelections(Design d, string folder, string name)
        {
            foreach (string old in Directory.GetFiles(folder, name + ".selection.*.png"))
                try { File.Delete(old); } catch (Exception) { }
            int k = 0;
            foreach (KeptSelection s in d.kept)
            {
                if (s.mask == null || s.mask.Length != Selection.W * Selection.H) { s.file = ""; continue; }
                s.file = name + ".selection." + k++ + ".png";
                // (the picture's rows from the bottom)
                var px = new Color32[Selection.W * Selection.H];
                for (int y = 0; y < Selection.H; y++)
                    for (int x = 0; x < Selection.W; x++)
                    {
                        byte v = s.mask[y * Selection.W + x];
                        px[(Selection.H - 1 - y) * Selection.W + x] = new Color32(v, v, v, 255);
                    }
                var texture = new Texture2D(Selection.W, Selection.H, TextureFormat.RGBA32, false);
                try
                {
                    texture.SetPixels32(px);
                    File.WriteAllBytes(Path.Combine(folder, s.file), texture.EncodeToPNG());
                }
                finally { UnityEngine.Object.Destroy(texture); }
            }
        }

        /// <summary>The design's kept selections read back from their pictures (one missing, or not the flag's size: let go).</summary>
        static void ReadSelections(Design d, string folder)
        {
            foreach (KeptSelection s in d.kept)
            {
                s.mask = null;
                if (string.IsNullOrEmpty(s.file)) continue;
                string path = Path.Combine(folder, s.file);
                if (!File.Exists(path)) continue;
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (texture.LoadImage(File.ReadAllBytes(path)) && texture.width == Selection.W && texture.height == Selection.H)
                    {
                        Color32[] px = texture.GetPixels32();
                        var m = new byte[Selection.W * Selection.H];
                        for (int y = 0; y < Selection.H; y++)
                            for (int x = 0; x < Selection.W; x++) m[y * Selection.W + x] = px[(Selection.H - 1 - y) * Selection.W + x].r;
                        s.mask = m;
                    }
                }
                catch (Exception ex) { Keystone.Kit.Log(Studio.Name, "could not read the kept selection " + s.file + ": " + ex.Message); }
                finally { UnityEngine.Object.Destroy(texture); }
            }
            d.kept.RemoveAll(s => s.mask == null);
        }

        /// <summary>A design's kept paint layers forgotten with it.</summary>
        public static void Forget(string folder, string name)
        {
            try
            {
                if (Directory.Exists(folder))
                {
                    foreach (string old in Directory.GetFiles(folder, name + ".paint.*.png")) File.Delete(old);
                    foreach (string old in Directory.GetFiles(folder, name + ".selection.*.png")) File.Delete(old);
                }
            }
            catch (Exception) { }
        }
    }

    /// <summary>A box of points, both corners in it (empty: the far corner before the near).</summary>
    struct Patch
    {
        public int x0, y0, x1, y1;
        public static Patch None => new Patch { x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue };
        public bool Empty => x1 < x0 || y1 < y0;

        public void Add(int ax0, int ay0, int ax1, int ay1)
        {
            if (ax1 < ax0 || ay1 < ay0) return;
            x0 = Math.Min(x0, ax0); y0 = Math.Min(y0, ay0); x1 = Math.Max(x1, ax1); y1 = Math.Max(y1, ay1);
        }

        public void Add(Patch b)
        {
            if (!b.Empty) Add(b.x0, b.y0, b.x1, b.y1);
        }
    }
}
