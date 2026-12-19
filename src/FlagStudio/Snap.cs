using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// Snapping, as a paint program's smart guides: a layer moved with the Move tool comes to rest with its box's left side,
    /// middle or right side on the flag's sides or middle, a line of the grid, or another layer's box's sides or middle, when
    /// one is near (within a few of the window's points), across and down each on its own; the line it rests on is shown while
    /// it is moved. And aligning: a layer's box put against the flag's (or what is selected's) left side, middle or right
    /// side, top, middle or bottom. The box is round what the layer paints, as a paint program aligns a layer by its points:
    /// a shape's outline and the line round it, as it is turned and slanted (a star by its tips, a turned oval by its curve);
    /// for the others, the move tool's box (what is painted, of a paint layer), as it is turned. Sized by a handle, the side
    /// it moves rests, of the box the handles are on. All in parts of the flag: across, of its width; down, of its height.
    /// </summary>
    static class Snap
    {
        /// <summary>The line the moved layer rests on, across and down (NaN: none), and what it is, in words.</summary>
        public static float lineX = float.NaN, lineY = float.NaN;
        public static string whatX, whatY;

        static readonly List<float> toX = new List<float>(), toY = new List<float>();
        static readonly List<string> nameX = new List<string>(), nameY = new List<string>();
        static readonly float[] ownX = new float[3], ownY = new float[3];
        static bool ready;

        /// <summary>The box round what a layer paints, in parts of the flag: a shape's outline and its line (see Outline); for
        /// the others, round its own box as it is turned (round what is painted, of a paint layer); false for a layer without
        /// one (an adjustment layer).</summary>
        public static bool Box(Layer l, out Rect r)
        {
            r = default(Rect);
            if (!Handles.Has(l)) return false;
            return Outline(l, out r) || Own(l, out r);
        }

        /// <summary>The box round a layer's own box as it is turned, where its handles are (round what is painted, of a paint
        /// layer), in parts of the flag; false for a layer without one. Sizing moves its sides: those rest on the lines.</summary>
        static bool Own(Layer l, out Rect r)
        {
            r = default(Rect);
            if (!Handles.Has(l)) return false;
            // (the flag in its points, as wide as it is: a turned layer's corners where they truly are, and no layer less than a
            // point across)
            Vector2[] q = Handles.Points(l, new Rect(0f, 0f, Strokes.W, Strokes.H));
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                x0 = Math.Min(x0, q[k].x); x1 = Math.Max(x1, q[k].x);
                y0 = Math.Min(y0, q[k].y); y1 = Math.Max(y1, q[k].y);
            }
            r = Rect.MinMaxRect(x0 / Strokes.W, y0 / Strokes.H, x1 / Strokes.W, y1 / Strokes.H);
            return true;
        }

        /// <summary>The box round a shape's outline (see Paths.Of) where the painter draws it, turned and slanted as the layer
        /// is, and as far out again as the line round it reaches, in parts of the flag; false for any other layer, and for a
        /// shape bent, warped or distorted (its outline not where it is drawn: its own box, as turned, is used).</summary>
        static bool Outline(Layer l, out Rect r)
        {
            r = default(Rect);
            if (l.kind != Kind.Shape || Painter.Bent(l) || Painter.Pinned(l) || Warps.Warped(l)) return false;
            float[] path = Paths.Of(l);
            if (Paths.Count(path) == 0) return false;
            int W = Strokes.W, H = Strokes.H;
            float hw = Math.Max(0.5f, l.w * H * 0.5f), hh = Math.Max(0.5f, l.h * H * 0.5f);
            var xs = new List<float>();
            var ys = new List<float>();
            var starts = new List<int>();
            Paths.Flatten(path, hw, hh, 0.25f, xs, ys, starts);
            if (xs.Count == 0) return false;
            var flag = new Rect(0f, 0f, W, H);
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (int i = 0; i < xs.Count; i++)
            {
                Vector2 p = Paths.OnFlag(l, flag, xs[i] / hw, ys[i] / hh);
                x0 = Math.Min(x0, p.x); x1 = Math.Max(x1, p.x);
                y0 = Math.Min(y0, p.y); y1 = Math.Max(y1, p.y);
            }
            // (the line round it lies outside its outline, as wide as it is)
            float ow = Math.Max(0f, l.outline * H);
            r = Rect.MinMaxRect((x0 - ow) / W, (y0 - ow) / H, (x1 + ow) / W, (y1 + ow) / H);
            return true;
        }

        /// <summary>Ready to move `moving`, one of `layers`, from where it is: the lines it may rest on (the flag's sides and middle,
        /// the lines of a grid of `grid` parts a side, if any, and the boxes of the other layers seen), and its own box's sides
        /// and middle, from its middle.</summary>
        public static void Begin(Layer moving, IList<Layer> layers, int grid)
        {
            toX.Clear(); toY.Clear(); nameX.Clear(); nameY.Clear();
            lineX = lineY = float.NaN;
            whatX = whatY = null;
            ready = Box(moving, out Rect m);
            if (!ready) return;
            ownX[0] = m.xMin - moving.x; ownX[1] = m.center.x - moving.x; ownX[2] = m.xMax - moving.x;
            ownY[0] = m.yMin - moving.y; ownY[1] = m.center.y - moving.y; ownY[2] = m.yMax - moving.y;
            Lines(new Rect(0f, 0f, 1f, 1f), "the flag's");
            for (int k = 1; k < grid; k++)
            {
                toX.Add((float)k / grid); nameX.Add("the grid");
                toY.Add((float)k / grid); nameY.Add("the grid");
            }
            if (layers == null) return;
            foreach (Layer o in layers)
                if (o != null && o != moving && !o.hidden && o.kind != Kind.Group && Box(o, out Rect b)) Lines(b, o.Title + "'s");
        }

        static void Lines(Rect b, string whose)
        {
            toX.Add(b.xMin); nameX.Add(whose + " left side");
            toX.Add(b.center.x); nameX.Add(whose + " middle");
            toX.Add(b.xMax); nameX.Add(whose + " right side");
            toY.Add(b.yMin); nameY.Add(whose + " top");
            toY.Add(b.center.y); nameY.Add(whose + " middle");
            toY.Add(b.yMax); nameY.Add(whose + " bottom");
        }

        /// <summary>Where the layer's middle goes, the pointer having taken it to `free`: moved onto the nearest line, across and
        /// down each, if one of its box's sides or its middle is within `nearX` or `nearY` of it (parts of the flag: a few of the
        /// window's points); where it was taken, with `on` false (snapping off, or Ctrl held).</summary>
        public static Vector2 To(Vector2 free, float nearX, float nearY, bool on)
        {
            lineX = lineY = float.NaN;
            whatX = whatY = null;
            if (!on || !ready) return free;
            float x = Axis(free.x, ownX, toX, nameX, nearX, out lineX, out whatX);
            float y = Axis(free.y, ownY, toY, nameY, nearY, out lineY, out whatY);
            return new Vector2(x, y);
        }

        static float Axis(float at, float[] own, List<float> to, List<string> names, float near, out float line, out string what)
        {
            line = float.NaN;
            what = null;
            float best = near, by = 0f;
            for (int i = 0; i < own.Length; i++)
                for (int k = 0; k < to.Count; k++)
                {
                    float d = to[k] - (at + own[i]);
                    if (Math.Abs(d) < best || (float.IsNaN(line) && Math.Abs(d) <= best))
                    {
                        best = Math.Abs(d);
                        by = d;
                        line = to[k];
                        what = names[k];
                    }
                }
            return at + by;
        }

        /// <summary>Where the pointer is taken as a handle of a layer not turned is dragged (see Handles.Drag: from `from` to `to`,
        /// on the flag as drawn, the layer as it was `was`), for the side the handle moves (or a corner's two sides), of the box
        /// the handles are on (a shape's too, not its outline: see Own), to rest on a line near it, as a paint program's smart
        /// guides do while sizing: the flag's sides and middle, the grid's, the other layers' boxes' (as Begin found them),
        /// within `nearX` or `nearY` (parts of the flag). A corner keeping the layer's shape brings the nearer of its two sides
        /// to rest, the other following. `to` as it is with `on` false, for a turned layer, or for turning. The layer is left
        /// as the pointer alone takes it: Handles.Drag to what this gives puts it.</summary>
        public static Vector2 Sized(Layer l, Rect flag, int handle, Handles.Was was, Vector2 from, Vector2 to, bool free, bool middle,
            float nearX, float nearY, bool on)
        {
            lineX = lineY = float.NaN;
            whatX = whatY = null;
            if (!on || !ready || handle < 0 || handle >= 8 || Math.Abs(Mathf.DeltaAngle(was.turn, 0f)) > 0.01f || was.slant != 0f || was.slantDown != 0f
                || Painter.Warp.Pins(l.kind, was.pin)) return to;
            // (its box as the drag began, and where the pointer alone takes it: worked out on the layer itself, as its painted
            // part is kept for it)
            l.x = was.x; l.y = was.y; l.w = was.w; l.h = was.h; l.turn = was.turn;
            if (!Own(l, out Rect b0)) return to;
            Handles.Drag(l, flag, handle, was, from, to, free, middle);
            Own(l, out Rect b);
            bool left = handle == 0 || handle == 3 || handle == 7, right = handle == 1 || handle == 2 || handle == 5;
            bool top = handle == 0 || handle == 1 || handle == 4, bottom = handle == 2 || handle == 3 || handle == 6;
            float dx = 0f, dy = 0f, lx = float.NaN, ly = float.NaN;
            string wx = null, wy = null;
            bool sx = (left || right) && Nearest(left ? b.xMin : b.xMax, toX, nameX, nearX, out dx, out lx, out wx);
            bool sy = (top || bottom) && Nearest(top ? b.yMin : b.yMax, toY, nameY, nearY, out dy, out ly, out wy);
            if (!sx && !sy) return to;
            if (handle >= 4 || (free && (l.kind != Kind.Text || l.Along) && l.kind != Kind.Group))
            {
                // (each side moving as the pointer does: taken as much further as its line is from it)
                if (sx) { to.x += dx * flag.width; lineX = lx; whatX = wx; }
                if (sy) { to.y += dy * flag.height; lineY = ly; whatY = wy; }
                return to;
            }
            // (a corner keeping the shape goes along the line from what stays through it: taken along it until the nearer of its
            // two sides rests on its line)
            Vector2 grip = Spot(b0, handle), anchor = middle ? b0.center : Spot(b0, (handle + 2) % 4);
            float gx = grip.x - anchor.x, gy = grip.y - anchor.y;
            bool okX = sx && Math.Abs(gx) > 1e-6f, okY = sy && Math.Abs(gy) > 1e-6f;
            if (!okX && !okY) return to;
            bool byX = okX && (!okY || Math.Abs(dx * flag.width) <= Math.Abs(dy * flag.height));
            float m = byX ? dx / gx : dy / gy;
            if (byX) { lineX = lx; whatX = wx; }
            else { lineY = ly; whatY = wy; }
            return to + new Vector2(gx * flag.width, gy * flag.height) * m;
        }

        /// <summary>A handle's place on a box (see Handles: the corners from the top left, then the sides' middles from the top).</summary>
        static Vector2 Spot(Rect b, int handle)
        {
            switch (handle)
            {
                case 0: return new Vector2(b.xMin, b.yMin);
                case 1: return new Vector2(b.xMax, b.yMin);
                case 2: return new Vector2(b.xMax, b.yMax);
                case 3: return new Vector2(b.xMin, b.yMax);
                case 4: return new Vector2(b.center.x, b.yMin);
                case 5: return new Vector2(b.xMax, b.center.y);
                case 6: return new Vector2(b.center.x, b.yMax);
                default: return new Vector2(b.xMin, b.center.y);
            }
        }

        /// <summary>The line of `to` nearest `at` within `near`: how far from it (`by`), where it is and what.</summary>
        static bool Nearest(float at, List<float> to, List<string> names, float near, out float by, out float line, out string what)
        {
            by = 0f;
            line = float.NaN;
            what = null;
            float best = near;
            for (int k = 0; k < to.Count; k++)
            {
                float d = to[k] - at;
                if (Math.Abs(d) < best || (float.IsNaN(line) && Math.Abs(d) <= best))
                {
                    best = Math.Abs(d);
                    by = d;
                    line = to[k];
                    what = names[k];
                }
            }
            return !float.IsNaN(line);
        }

        /// <summary>Where a layer's middle goes for its box to lie against `to`'s left side (0), middle across (1), right side (2),
        /// top (3), middle down (4) or bottom (5); where it is, for a layer without a box.</summary>
        public static Vector2 Aligned(Layer l, int how, Rect to)
        {
            var at = new Vector2(l.x, l.y);
            if (!Box(l, out Rect b)) return at;
            switch (how)
            {
                case 0: at.x += to.xMin - b.xMin; break;
                case 1: at.x += to.center.x - b.center.x; break;
                case 2: at.x += to.xMax - b.xMax; break;
                case 3: at.y += to.yMin - b.yMin; break;
                case 4: at.y += to.center.y - b.center.y; break;
                case 5: at.y += to.yMax - b.yMax; break;
            }
            return at;
        }
    }
}
