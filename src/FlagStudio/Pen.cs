using System;
using System.Collections.Generic;
using System.Text;
using Keystone;
using UnityEngine;

namespace FlagStudio
{
    static partial class Designer
    {
        // ---- the pen

        // (The pen, as a paint program's: a path's points put down, moved and bent on the flag (see Paths). A click on the flag
        // puts a point down, a corner, and a drag from it pulls its handles out, the outline bending through it (Shift: the point
        // along every eighth of a turn from the last); each point goes after the last, the shape filled as it is drawn, its
        // outline back to its first point, and a click on that first point closes it (a drag from it bending the outline
        // through it). Enter, another tool or another layer chosen ends it as it is. With a path layer chosen, not being drawn:
        // a point dragged moves, its handles with it (Shift: along every eighth of a turn); a handle shown dragged bends the
        // outline, a smooth point's other handle kept in a line with it, unless Alt is held, which makes a corner of it; Alt on
        // a point takes its handles in, a corner, and a drag from a corner with Alt pulls them out again; Ctrl on a point, or
        // Delete with it chosen, takes it away; a click on the outline puts a point there, the curve as it was. Anywhere else,
        // a new path layer, in the brush's colour (with Shift, another outline in the chosen one: where they cross, a hole, or
        // as its panel's path operations set, penOp). The layer's own row colours it, outlines it, shadows it and the rest, as
        // any shape's; a path bent, warped or distorted is not edited as drawn, and its points are not shown.)
        enum PenDoing { Nothing, Put, Point, Handle, Bend }

        static Layer penDrawing;          // (the path layer being drawn: each point put goes after the last of its last outline)
        static Layer penOn;               // (the layer the pen's chosen point is of, and the one its drag changes)
        static PenDoing penDoing;
        static int penPoint = -1;         // (the point being put, dragged or bent; after, the one chosen)
        static bool penOut, penBreak;     // (the handle dragged is the one on the way out; Alt held as the drag began)
        static float[] penWas;            // (the path, its box and the pointer as the drag began: measured from those)
        static Handles.Was penBox;
        static Vector2 penFrom;
        static Paths.Op penOp;            // (how the next outline begun with Shift meets those before it: at first, a hole where they overlap)
        // (the ways an outline meets those before it, as a paint program's path operations, in the order it lists them)
        static readonly Paths.Op[] PathOps = { Paths.Op.Combine, Paths.Op.Subtract, Paths.Op.Intersect, Paths.Op.Exclude };
        static readonly string[] PathOpNames = { "Combine", "Subtract", "Intersect", "Exclude" };
        const float PenNear = 6f;         // (how near a point, a handle or the outline a click takes it, in the window's points)
        static readonly Color PenBlue = new Color(0.25f, 0.6f, 1f, 1f), PenFaint = new Color(0.25f, 0.6f, 1f, 0.6f);

        /// <summary>The chosen layer, if the pen edits its points (see Paths.Editable).</summary>
        static Layer PenLayer()
        {
            Layer l = design != null && selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            return Paths.Editable(l) ? l : null;
        }

        /// <summary>The pen's chosen point of a layer, if it has one.</summary>
        static int PenChosen(Layer l) => l != null && penOn == l && penPoint >= 0 && penPoint < Paths.Count(l.path) ? penPoint : -1;

        static Vector2 PenPoint(Layer l, Rect flag, int k) => Paths.OnFlag(l, flag, l.path[k * Paths.Stride], l.path[k * Paths.Stride + 1]);

        /// <summary>The end of a handle of point `k` (the one on the way out, with `outward`; else the one back), on the flag as
        /// drawn.</summary>
        static Vector2 PenHandle(Layer l, Rect flag, int k, bool outward)
        {
            int b = k * Paths.Stride, h = outward ? 4 : 2;
            return Paths.OnFlag(l, flag, l.path[b] + l.path[b + h], l.path[b + 1] + l.path[b + h + 1]);
        }

        /// <summary>Whether a handle of point `k` is shown, to drag: the chosen point's, and those of the points either side of
        /// it that bend the curves to it, as a paint program shows them; a handle not out at all, never.</summary>
        static bool PenShows(float[] p, int k, bool outward, int chosen)
        {
            if (chosen < 0) return false;
            int b = k * Paths.Stride + (outward ? 4 : 2);
            if (Math.Abs(p[b]) + Math.Abs(p[b + 1]) < 1e-6f) return false;
            if (k == chosen) return true;
            return outward ? Paths.Next(p, k) == chosen : Paths.Before(p, k) == chosen;
        }

        /// <summary>The point of the layer nearest `at`, within PenNear of it (-1: none).</summary>
        static int PenHitPoint(Layer l, Rect flag, Vector2 at)
        {
            int n = Paths.Count(l.path), best = -1;
            float bestD = PenNear;
            for (int k = 0; k < n; k++)
            {
                Vector2 q = PenPoint(l, flag, k);
                float d = Math.Max(Math.Abs(q.x - at.x), Math.Abs(q.y - at.y));
                if (d <= bestD) { best = k; bestD = d; }
            }
            return best;
        }

        /// <summary>The point whose handle shown is nearest `at`, within PenNear of it (-1: none), and which of its handles.</summary>
        static int PenHitHandle(Layer l, Rect flag, Vector2 at, out bool outward)
        {
            outward = false;
            int n = Paths.Count(l.path), best = -1, chosen = PenChosen(l);
            float bestD = PenNear;
            for (int k = 0; k < n; k++)
                for (int h = 0; h < 2; h++)
                {
                    if (!PenShows(l.path, k, h == 1, chosen)) continue;
                    float d = Vector2.Distance(PenHandle(l, flag, k, h == 1), at);
                    if (d <= bestD) { best = k; bestD = d; outward = h == 1; }
                }
            return best;
        }

        /// <summary>The curve of the layer's outline nearest `at`, within PenNear of it, and how far along it (false if none, or
        /// so near its ends that a point is there): found among 32 points along each, then nearer by thirds either side of the
        /// nearest. The last outline's way back to its first point not, while it is drawn.</summary>
        static bool PenHitCurve(Layer l, Rect flag, Vector2 at, out int curve, out float along)
        {
            curve = -1;
            along = 0f;
            float[] p = l.path;
            int n = Paths.Count(p);
            float bestD = PenNear;
            for (int k = 0; k < n; k++)
            {
                if (penDrawing == l && k == n - 1) continue;
                if (!Paths.Curve(p, k, out float x0, out float y0, out float x1, out float y1, out float x2, out float y2, out float x3, out float y3)) continue;
                Func<float, Vector2> on = t => Paths.OnFlag(l, flag, Paths.At(x0, x1, x2, x3, t), Paths.At(y0, y1, y2, y3, t));
                float bt = 0f, bd = float.MaxValue;
                for (int i = 0; i <= 32; i++)
                {
                    float d = (on(i / 32f) - at).sqrMagnitude;
                    if (d < bd) { bd = d; bt = i / 32f; }
                }
                float lo = Math.Max(0f, bt - 1f / 32f), hi = Math.Min(1f, bt + 1f / 32f);
                for (int it = 0; it < 20; it++)
                {
                    float m1 = lo + (hi - lo) / 3f, m2 = hi - (hi - lo) / 3f;
                    if ((on(m1) - at).sqrMagnitude < (on(m2) - at).sqrMagnitude) hi = m2; else lo = m1;
                }
                float tt = (lo + hi) * 0.5f, dd = Vector2.Distance(on(tt), at);
                if (dd <= bestD) { bestD = dd; curve = k; along = tt; }
            }
            return curve >= 0 && along > 0.02f && along < 0.98f;
        }

        /// <summary>The pen pressed on the flag (at a point of the window as drawn): see the pen's note above. `direct`: a new
        /// layer added at once (a test call's), not once the window's event is drawn.</summary>
        static void PenDown(Rect flag, Vector2 at, bool shift, bool alt, bool ctrl, bool direct = false)
        {
            penDoing = PenDoing.Nothing;
            Layer l = PenLayer();
            if (penDrawing != null && penDrawing != l) penDrawing = null;
            if (penOn != l) { penOn = l; penPoint = -1; }
            if (l != null)
            {
                float[] p = l.path;
                int n = Paths.Count(p);
                if (penPoint >= n) penPoint = -1;
                if (penDrawing == l)
                {
                    // (drawing: its first point closes it, a drag from there bending the outline through it; anywhere else, a
                    // point put after the last, with Shift along every eighth of a turn from it)
                    Paths.Outline(p, n - 1, out int first, out int count);
                    Vector2 start = PenPoint(l, flag, first);
                    if (count >= 2 && Math.Max(Math.Abs(start.x - at.x), Math.Abs(start.y - at.y)) <= PenNear)
                    {
                        penDrawing = null;
                        PenStart(l, PenDoing.Bend, first, at);
                        Say("Closed: the pen's next point begins a new path layer (Shift: another outline in this one).");
                        return;
                    }
                    if (shift) at = Eighth(PenPoint(l, flag, n - 1), at);
                    PenPut(l, flag, at, false);
                    return;
                }
                int h = PenHitHandle(l, flag, at, out bool outward);
                if (h >= 0)
                {
                    PenStart(l, PenDoing.Handle, h, at);
                    penOut = outward;
                    penBreak = alt;
                    return;
                }
                int k = PenHitPoint(l, flag, at);
                if (k >= 0)
                {
                    if (ctrl) { PenRemove(l, k); return; }
                    if (alt && Paths.Handled(p, k))
                    {
                        // (Alt on a point with its handles out: a corner, its handles taken in)
                        l.path = Paths.Cornered(p, k);
                        Paths.Refit(l);
                        penPoint = k;
                        return;
                    }
                    PenStart(l, alt ? PenDoing.Bend : PenDoing.Point, k, at);
                    return;
                }
                if (PenHitCurve(l, flag, at, out int curve, out float along))
                {
                    // (on its outline: a point put there, the curve as it was, and dragged)
                    l.path = Paths.Split(p, curve, along);
                    PenStart(l, PenDoing.Point, curve + 1, at);
                    return;
                }
                if (shift)
                {
                    // (another outline in the same layer, begun here)
                    penDrawing = l;
                    PenPut(l, flag, at, true);
                    return;
                }
            }
            // (a new path layer, its first point where the pen is, in the brush's colour, over the chosen layer)
            var nl = new Layer
            {
                kind = Kind.Shape, form = Form.Path, a = Strokes.ink, outline = 0f, w = Paths.Least, h = Paths.Least,
                x = (at.x - flag.x) / flag.width, y = (at.y - flag.y) / flag.height,
                path = new float[] { 0f, 0f, 0f, 0f, 0f, 0f, Paths.Begins },
            };
            penDrawing = nl;
            PenStart(nl, PenDoing.Put, 0, at);
            if (direct) Add(nl, Form.Path);
            else Later(() => Add(nl, Form.Path));
        }

        /// <summary>A point put after the last of the layer's points (`another`: beginning another outline), where the pen is.</summary>
        static void PenPut(Layer l, Rect flag, Vector2 at, bool another)
        {
            float[] p = l.path;
            int n = Paths.Count(p);
            Vector2 o = Paths.Own(l, flag, at);
            var q = new float[(n + 1) * Paths.Stride];
            Array.Copy(p, q, p.Length);
            int b = n * Paths.Stride;
            q[b] = o.x;
            q[b + 1] = o.y;
            q[b + 6] = another ? Paths.BeginsAs(penOp) : 0;
            l.path = q;
            Paths.Refit(l);
            PenStart(l, PenDoing.Put, n, at);
        }

        /// <summary>A drag of the pen's begun: point `k` of the layer chosen, and the layer as it is kept to measure from.</summary>
        static void PenStart(Layer l, PenDoing doing, int k, Vector2 at)
        {
            penOn = l;
            penDoing = doing;
            penPoint = k;
            penWas = l.path;
            penBox = Handles.Keep(l);
            penFrom = at;
            penBreak = false;
        }

        /// <summary>The pointer moved on the flag with the pen's button held.</summary>
        static void PenDragged(Rect flag, Vector2 at, bool shift, bool alt)
        {
            Layer l = penOn;
            if (penDoing == PenDoing.Nothing || l == null || penWas == null || penPoint < 0 || penPoint >= Paths.Count(penWas)) return;
            // (from the layer as the drag began: its box as it was, the path as it was changed, the box fitted round it again)
            l.x = penBox.x; l.y = penBox.y; l.w = penBox.w; l.h = penBox.h;
            float[] q = (float[])penWas.Clone();
            int b = penPoint * Paths.Stride;
            Vector2 now = Paths.Own(l, flag, at);
            switch (penDoing)
            {
                case PenDoing.Put:
                case PenDoing.Bend:
                {
                    // (its handles pulled out, the one on the way out to the pointer and the one back as far the other way: a
                    // smooth point; back where it began, a corner)
                    bool still = Vector2.Distance(at, penFrom) < 2f;
                    float ox = still ? 0f : now.x - q[b], oy = still ? 0f : now.y - q[b + 1];
                    q[b + 4] = ox; q[b + 5] = oy;
                    q[b + 2] = -ox; q[b + 3] = -oy;
                    q[b + 6] = still ? (int)q[b + 6] & ~Paths.Smooth : (int)q[b + 6] | Paths.Smooth;
                    break;
                }
                case PenDoing.Point:
                {
                    // (moved as far as the pointer, its handles with it; Shift: along every eighth of a turn from where it was)
                    Vector2 from = Paths.Own(l, flag, penFrom), to = shift ? Paths.Own(l, flag, Eighth(penFrom, at)) : now;
                    q[b] += to.x - from.x;
                    q[b + 1] += to.y - from.y;
                    break;
                }
                case PenDoing.Handle:
                {
                    // (the handle to the pointer; a smooth point's other one kept in a line with it, the other way, as long as it
                    // was; with Alt, a corner made of the point, its other handle left as it is)
                    int h = penOut ? 4 : 2, other = penOut ? 2 : 4;
                    float hx = now.x - q[b], hy = now.y - q[b + 1];
                    q[b + h] = hx;
                    q[b + h + 1] = hy;
                    if (penBreak || alt) q[b + 6] = (int)q[b + 6] & ~Paths.Smooth;
                    else if (Paths.Smoothed(q, penPoint))
                    {
                        float len = (float)Math.Sqrt(hx * hx + hy * hy);
                        float keep = (float)Math.Sqrt(q[b + other] * q[b + other] + q[b + other + 1] * q[b + other + 1]);
                        if (len > 1e-6f && keep > 1e-6f)
                        {
                            q[b + other] = -hx / len * keep;
                            q[b + other + 1] = -hy / len * keep;
                        }
                    }
                    break;
                }
            }
            l.path = q;
            Paths.Refit(l);
        }

        /// <summary>The pen's button let go: its drag over, its point still chosen.</summary>
        static void PenUp()
        {
            penDoing = PenDoing.Nothing;
            penWas = null;
        }

        /// <summary>Point `k` taken away (an outline of two points, all of that outline; the only outline, never fewer than two).</summary>
        static bool PenRemove(Layer l, int k)
        {
            float[] p = l.path;
            Paths.Outline(p, k, out _, out int count);
            if (count > 2) l.path = Paths.Remove(p, k);
            else if (Paths.Outlines(p) > 1) l.path = Paths.RemoveOutline(p, k);
            else
            {
                Say("A path keeps two points at least: delete its layer to take it all away.");
                return false;
            }
            Paths.Refit(l);
            penPoint = -1;
            return true;
        }

        /// <summary>Delete with the pen: its chosen point taken away (false if none is chosen).</summary>
        static bool PenKeyDelete()
        {
            Layer l = PenLayer();
            int k = PenChosen(l);
            if (k < 0) return false;
            Remember();
            PenRemove(l, k);
            return true;
        }

        /// <summary>Enter with the pen: the path being drawn ended as it is (false if none is).</summary>
        static bool PenDone()
        {
            if (penDrawing == null) return false;
            penDrawing = null;
            Say("Done: the pen's next point begins a new path layer (Shift: another outline in this one).");
            return true;
        }

        /// <summary>`to` taken along the nearest of every eighth of a turn from `from` (on the flag as drawn), as far as it goes
        /// that way.</summary>
        static Vector2 Eighth(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            if (d.sqrMagnitude < 1e-8f) return to;
            float a = Mathf.Round(Mathf.Atan2(d.y, d.x) / (Mathf.PI / 4f)) * (Mathf.PI / 4f);
            var u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            return from + u * Vector2.Dot(d, u);
        }

        /// <summary>The chosen path's outlines, points and handles over the flag, as a paint program shows a path: its outlines
        /// thin and blue (the last, while it is drawn, not back to its first point, and a faint line on to the pointer), the
        /// handles shown to round ends, and its points small squares, the chosen one filled; while it is drawn, a ring round its
        /// first point with the pointer on it, to close it.</summary>
        static void PenMarks(Rect area, Rect flag, Vector2 pointer)
        {
            Layer l = PenLayer();
            if (l == null) return;
            White();
            Color was = GUI.color;
            float[] p = l.path;
            int n = Paths.Count(p), chosen = PenChosen(l);
            bool drawing = penDrawing == l;
            PathLines(area, flag, l, drawing, PenBlue);
            if (drawing && n > 0 && area.Contains(pointer)) PenLine(area, PenPoint(l, flag, n - 1), pointer, PenFaint, 3f);
            for (int k = 0; k < n; k++)
                for (int h = 0; h < 2; h++)
                {
                    if (!PenShows(p, k, h == 1, chosen)) continue;
                    Vector2 a = PenPoint(l, flag, k), end = PenHandle(l, flag, k, h == 1);
                    PenLine(area, a, end, PenFaint, 1.5f);
                    PenDot(area, end, 3.5f, PenBlue);
                }
            for (int k = 0; k < n; k++)
            {
                Vector2 q = PenPoint(l, flag, k);
                if (!area.Contains(q)) continue;
                GUI.color = PenBlue;
                GUI.DrawTexture(new Rect(q.x - 3.5f, q.y - 3.5f, 7f, 7f), white);
                if (k != chosen)
                {
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(q.x - 2.5f, q.y - 2.5f, 5f, 5f), white);
                }
            }
            if (drawing && n > 1)
            {
                Paths.Outline(p, n - 1, out int first, out int count);
                Vector2 start = PenPoint(l, flag, first);
                if (count >= 2 && Math.Max(Math.Abs(start.x - pointer.x), Math.Abs(start.y - pointer.y)) <= PenNear) PenRing(area, start, 7f, PenBlue);
            }
            GUI.color = was;
        }

        /// <summary>A path layer's outlines on the flag as drawn (with `drawing`, its last only as far as its last point), a line
        /// of small squares in `colour`.</summary>
        static void PathLines(Rect area, Rect flag, Layer l, bool drawing, Color colour)
        {
            float hw = Math.Max(0.5f, l.w * flag.height * 0.5f), hh = Math.Max(0.5f, l.h * flag.height * 0.5f);
            var xs = new List<float>();
            var ys = new List<float>();
            var starts = new List<int>();
            Paths.Flatten(l.path, hw, hh, 0.5f, xs, ys, starts, drawing);
            for (int c = 0; c + 1 < starts.Count; c++)
            {
                int s = starts[c], e = starts[c + 1];
                bool back = !(drawing && c == starts.Count - 2) && e - s > 2;
                Vector2 firstAt = Paths.OnFlag(l, flag, xs[s] / hw, ys[s] / hh), last = firstAt;
                for (int i = s + 1; i < e; i++)
                {
                    Vector2 next = Paths.OnFlag(l, flag, xs[i] / hw, ys[i] / hh);
                    PenLine(area, last, next, colour, 1.5f);
                    last = next;
                }
                if (back) PenLine(area, last, firstAt, colour, 1.5f);
            }
        }

        /// <summary>Words along a path, chosen: the path they are set along, faint (`line`; the pen draws its own), and a ring
        /// where on it they are set (their middle, start or end, as they are aligned), a short line from it the way they read,
        /// as a paint program shows type's path and where the type on it begins.</summary>
        static void AlongMarks(Rect area, Rect flag, Layer l, bool line)
        {
            White();
            Color was = GUI.color;
            if (line) PathLines(area, flag, l, false, PenFaint);
            int W = design.width, H = design.Height;
            // (inside it, in lines: no one place on it where they are set)
            Paths.Course c = l.inside ? null : Paths.CourseOf(l, W, H);
            if (c != null)
            {
                Vector2 at = c.At((l.alongAt - Mathf.Floor(l.alongAt)) * c.length, out Vector2 way);
                if (l.alongUnder) way = -way;
                var q = new Vector2(flag.x + at.x * flag.width / W, flag.y + at.y * flag.height / H);
                Vector2 to = q + new Vector2(way.x * flag.width / W, way.y * flag.height / H).normalized * 14f;
                PenRing(area, q, 6f, PenBlue);
                PenLine(area, q, to, PenBlue, 1.5f);
            }
            GUI.color = was;
        }

        /// <summary>A line from `a` to `b` on the flag as drawn, of small squares `apart` points apart, those in `area` alone (none
        /// at all if it is all to one side of it).</summary>
        static void PenLine(Rect area, Vector2 a, Vector2 b, Color colour, float apart)
        {
            if ((a.x < area.xMin && b.x < area.xMin) || (a.x > area.xMax && b.x > area.xMax) || (a.y < area.yMin && b.y < area.yMin)
                || (a.y > area.yMax && b.y > area.yMax)) return;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a, b) / apart), 1, 4000);
            GUI.color = colour;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 q = Vector2.Lerp(a, b, i / (float)steps);
                if (area.Contains(q)) GUI.DrawTexture(new Rect(q.x - 1f, q.y - 1f, 2f, 2f), white);
            }
        }

        /// <summary>A round dot, a row at a time.</summary>
        static void PenDot(Rect area, Vector2 at, float r, Color colour)
        {
            if (!area.Contains(at)) return;
            GUI.color = colour;
            int rows = Mathf.CeilToInt(r);
            for (int row = -rows; row <= rows; row++)
            {
                float half = r * r - row * row;
                if (half <= 0f) continue;
                half = Mathf.Sqrt(half);
                GUI.DrawTexture(new Rect(at.x - half, at.y + row - 0.5f, 2f * half, 1f), white);
            }
        }

        /// <summary>A ring round a point, of small squares.</summary>
        static void PenRing(Rect area, Vector2 at, float r, Color colour)
        {
            GUI.color = colour;
            for (int i = 0; i < 24; i++)
            {
                float t = i * Mathf.PI / 12f;
                var q = new Vector2(at.x + r * Mathf.Cos(t), at.y + r * Mathf.Sin(t));
                if (area.Contains(q)) GUI.DrawTexture(new Rect(q.x - 1f, q.y - 1f, 2f, 2f), white);
            }
        }

        /// <summary>The chosen path layer's row's words on its points.</summary>
        static string PenAbout(Layer l)
        {
            int n = Paths.Count(l.path), m = Paths.Outlines(l.path);
            string has = n + (n == 1 ? " point" : " points") + (m > 1 ? " in " + m + " outlines" : "");
            if (Painter.Bent(l) || Painter.Pinned(l) || Warps.Warped(l))
                return "Its outline: " + has + ". Bent, warped or distorted, its points are not moved as it is drawn: take those off to edit them with the pen"
                    + " or stroke it. Ctrl+Enter selects what it takes in.";
            return "Its outline: " + has + ". The pen (Shift+P) moves and bends them: drag a point or a handle; Alt on a point makes it a corner or pulls its handles"
                + " out; Ctrl on it takes it away; a click on the outline adds one. Ctrl+Enter selects what it takes in (with Shift, adds it; with Alt, takes it away)."
                + " Words along it sets words on its outline; Words inside it, in lines inside it.";
        }

        // ---- a path made a selection, and stroked with the brush

        static bool pathThin;             // (a path stroked thin at its ends, as if pressed harder in its middle)

        /// <summary>The chosen layer, if it is a path (bent, warped or distorted too).</summary>
        static Layer ChosenPath()
        {
            Layer l = design != null && selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            return l != null && l.kind == Kind.Shape && l.form == Form.Path && Paths.Count(l.path) > 0 ? l : null;
        }

        /// <summary>How much of each of the flag's points a layer covers (Strokes.W by Strokes.H, the top row first, 0 to 1):
        /// the layer painted alone and whole as it is drawn, in one colour seen through nowhere, its outline with it only if
        /// `outlined`, none of its styles (see Painter.Bare).</summary>
        static float[] Covered(Layer l, bool outlined)
        {
            var one = new Design { width = Strokes.W };
            one.layers.Add(Painter.Bare(l, outlined));
            return Painter.Covers(Painter.Paint(Snapshot(one), Strokes.W, Strokes.H), Strokes.W, Strokes.H);
        }

        /// <summary>What the chosen path takes in, selected, as a paint program's Ctrl+Enter makes a path a selection: as it is
        /// drawn, its holes left out, its outline and styles no part of it; with `how`, added to what is selected or taken from
        /// it. A path being drawn is ended as it is.</summary>
        static bool PathSelected(Selection.How how)
        {
            Layer l = ChosenPath();
            if (l == null) { Say("Choose a path (a shape drawn with the pen, or made a path in its row) to select what it takes in."); return false; }
            if (penDrawing == l) penDrawing = null;
            Selection.Wand(Covered(l, false), Strokes.W, Strokes.H, how);
            Say(!Selection.Any ? (how == Selection.How.Take ? "Nothing is left selected: the path takes in all that was."
                    : how == Selection.How.Within ? "Nothing is selected: what the path takes in and what was selected do not meet."
                    : "Nothing is selected: the path takes nothing in.")
                : how == Selection.How.Add ? "What the path takes in, added to what is selected."
                : how == Selection.How.Take ? "What the path takes in, taken from what is selected."
                : how == Selection.How.Within ? "Selected only where the path takes in what was selected." : "Selected: what the path takes in.");
            return true;
        }

        /// <summary>The chosen path's outlines painted with the brush as it paints (its colour, size, hardness, strength and tip)
        /// along each, from its first point round to it again (one being drawn, to its last), on a new paint layer over it, as a
        /// paint program strokes a path; with `thin`, from nothing at each one's ends to the brush's size in its middle, as if
        /// pressed harder there (its simulated pressure). Within what is selected, as any stroke is. One step for Undo. Not while
        /// it is bent, warped or distorted: its points are not then where it is drawn. The layer painted on, or none.</summary>
        static Layer PathStroked(bool thin)
        {
            Layer l = ChosenPath();
            if (l == null) { Say("Choose a path (a shape drawn with the pen, or made a path in its row) to stroke it with the brush."); return null; }
            if (!Paths.Editable(l)) { Say("Bent, warped or distorted, a path's points are not where it is drawn: take that off to stroke it."); return null; }
            List<List<Vector2>> ways = Paths.Traced(l, Strokes.W, Strokes.H, penDrawing == l);
            if (ways.Count == 0) { Say("Nothing to stroke: the path is only a point."); return null; }
            Remember();
            Layer onto = PaintLayer(false);
            if (onto == null) return null;
            Brushes was = Strokes.does;
            Strokes.does = Brushes.Paint;
            try
            {
                foreach (List<Vector2> way in ways) Strokes.Through(onto, way, thin);
            }
            finally
            {
                Strokes.does = was;
            }
            Say("Stroked with the brush" + (thin ? ", thin at its ends" : "") + ": " + (ways.Count == 1 ? "its outline" : ways.Count + " outlines") + ", on "
                + (onto == design.quick ? "the quick mask." : onto == l.mask ? "its mask." : "a new paint layer over it."));
            return onto;
        }

        /// <summary>What is selected, in words: how many points wholly and in part (and the most one in part is), and from where
        /// to where.</summary>
        static string SelectedSaid()
        {
            if (!Selection.Bounds(out int x0, out int y0, out int x1, out int y1)) return "nothing selected";
            int whole = 0, part = 0, most = 0;
            foreach (byte b in Selection.Mask)
            {
                if (b == 255) whole++;
                else if (b > 0)
                {
                    part++;
                    most = Math.Max(most, b);
                }
            }
            return "selected " + whole + " points wholly and " + part + " in part (the most " + most + " of 255), from " + x0 + "," + y0
                + " to " + x1 + "," + y1;
        }

        // ---- words along a path

        /// <summary>Words set along the chosen path (see Layer.along), as a paint program sets type on one, or (`inside`) inside
        /// it, as one sets type in a shape: a new words layer over it with a copy of its outline, its box the path's (where it is,
        /// its size, turn and slants), chosen; in the brush's colour, their letters sized for the path, their middle at its top
        /// (or in lines down it from its top, each in its middle).</summary>
        static Layer WordsAlong(bool inside)
        {
            string how = inside ? "inside it" : "along it";
            Layer l = ChosenPath();
            if (l == null) { Say("Choose a path (a shape drawn with the pen, or made a path in its row) to set words " + how + "."); return null; }
            if (!Paths.Editable(l)) { Say("Bent, warped or distorted, a path's points are not where it is drawn: take that off to set words " + how + "."); return null; }
            if (penDrawing == l) penDrawing = null;
            Remember();
            var words = new Layer
            {
                kind = Kind.Text, text = inside ? "TO THE MUN AND BACK" : "KERBAL SPACE PROGRAM", bold = true, a = Strokes.ink, along = true, inside = inside,
                wordSize = inside ? Mathf.Clamp(Mathf.Round(Math.Min(l.w, l.h) * 12f) / 100f, 0.03f, 0.1f)
                    : Mathf.Clamp(Mathf.Round(Math.Min(l.w, l.h) * 18f) / 100f, 0.04f, 0.16f),
                path = (float[])l.path.Clone(), x = l.x, y = l.y, w = l.w, h = l.h, turn = l.turn, slant = l.slant, slantDown = l.slantDown,
            };
            Add(words, Form.Rectangle);
            Say(inside ? "Words set inside the path, in lines as wide as it is where each lies: type them in the panel. The pen moves the path's points."
                : "Words set along the path, their middle at its top: type them in the panel. The pen moves the path's points; Round it moves the words round it.");
            return words;
        }

        /// <summary>Words along a path set in a line again where its box's middle is, as big as their letters were: the path let go.
        /// Words inside one are set at a point where they were, each line as it was set a line of its own (those left over below
        /// its last line in lines as wide as its widest), as a paint program makes paragraph type point type.</summary>
        static void WordsStraight(Layer l)
        {
            if (l == null || !l.Along) return;
            Remember();
            bool inside = l.inside;
            if (inside)
            {
                int W = design.width, H = design.Height;
                Glyphs g = Sources.Text(l.text, l.font, l.bold, l.spacing, l.leading, l.align);
                if (g != null)
                {
                    string lined = Paths.Lined(l.text, Paths.Along.Of(l, g, l.wordSize * H / Math.Max(1f, g.tall), W, H, 2f).Broke());
                    Glyphs now = Sources.Text(lined, l.font, l.bold, l.spacing, l.leading, l.align);
                    if (now != null && now.w > 0)
                    {
                        // (their middle from the box's, so that each line is where it was set: along the box's turn)
                        Vector2 d = Paths.PointOf(now, l.wordSize * H / Math.Max(1f, now.tall), l.align, l.w * H, l.h * H);
                        float t = l.turn * Mathf.Deg2Rad, c = Mathf.Cos(t), sn = Mathf.Sin(t);
                        l.x += (d.x * c - d.y * sn) / W;
                        l.y += (d.x * sn + d.y * c) / H;
                    }
                    l.text = lined;
                }
            }
            l.along = l.inside = l.justify = false;
            l.path = null;
            l.h = l.wordSize;
            l.slant = l.slantDown = 0f;
            Say(inside ? "At a point again, each line as it was set (Undo sets them inside the path once more)."
                : "In a line again (Undo sets them along the path once more).");
        }

        /// <summary>Point words set inside a box round their lines, where they were, as a paint program makes point type paragraph
        /// type: the box made a path they are set inside (the Move tool sizes it, the lines set again), the letters their size,
        /// each line as it was. Never bent, warped nor distorted, as no words on a path are.</summary>
        static void WordsInBox(Layer l)
        {
            if (l == null || l.kind != Kind.Text || l.Along) return;
            Glyphs g = Sources.Text(l.text, l.font, l.bold, l.spacing, l.leading, l.align);
            if (g == null || g.w <= 0) return;
            Remember();
            int W = design.width, H = design.Height;
            Vector2 d = Paths.BoxOf(g, l.h * H / Math.Max(1f, g.tall), l.align, out float bw, out float bh);
            float t = l.turn * Mathf.Deg2Rad, c = Mathf.Cos(t), sn = Mathf.Sin(t);
            var box = new Layer
            {
                kind = Kind.Shape, x = l.x + (d.x * c - d.y * sn) / W, y = l.y + (d.x * sn + d.y * c) / H, w = bw / H, h = bh / H, turn = l.turn,
            };
            box.Begin(Form.Rectangle);
            box.Begin(Form.Path);
            l.wordSize = l.h;
            l.along = l.inside = true;
            l.justify = false;
            l.path = box.path;
            l.x = box.x;
            l.y = box.y;
            l.w = box.w;
            l.h = box.h;
            l.bend = 0f;
            l.warp = Warps.Style.None;
            l.grid = null;
            l.pin = null;
            Say("In a box, as a paint program's paragraph type: the Move tool sizes it, the lines set again (Undo sets them at a point once more).");
        }

        /// <summary>The settings of words along a path, in their panel: their letters' size, where round it they are set, on which
        /// side of it, and a way back to a line.</summary>
        static void AlongRows(Layer l)
        {
            GUILayout.Space(4f);
            GUILayout.Label(shownInside ? "<b>Inside a path</b>" : "<b>Along a path</b>", Host.Rich);
            GUILayout.Label("The pen (Shift+P) moves, adds and takes away its points, as a path's; the Move tool moves, sizes and turns its box, the "
                + "letters keeping their size.", Host.Small);
            // (along its outline, or inside it in lines, as a paint program's type on a path or in a shape)
            int where = GUILayout.Toolbar(l.inside ? 1 : 0, AlongWays);
            if (where != (l.inside ? 1 : 0)) l.inside = where == 1;
            l.wordSize = Row("Letters' size", l.wordSize, 0.02f, 0.4f, Percent(l.wordSize));
            if (shownLeft > 0)
                GUILayout.Label(shownLeft + (shownLeft == 1 ? " letter does" : " letters do") + " not fit, and " + (shownLeft == 1 ? "is" : "are")
                    + " left out (the plus on the box): a bigger box, or smaller letters, sets " + (shownLeft == 1 ? "it." : "them."), Host.Small);
            if (!shownInside)
            {
                bool top = Math.Abs(l.alongAt) < 0.004f;
                float at = Row(top ? "Round it" : l.alongAt > 0f ? "Right of top" : "Left of top", l.alongAt, -0.5f, 0.5f, top ? "its top" : Percent(Math.Abs(l.alongAt)));
                l.alongAt = Math.Abs(at) < 0.004f ? 0f : at;
                l.alongUnder = GUILayout.Toggle(l.alongUnder, "On its inner side, reading the other way round");
            }
            // (as a paint program justifies type in a shape: the last line of each paragraph as aligned above)
            else l.justify = GUILayout.Toggle(l.justify, "Justified: each line its edge breaks spread to it");
            if (GUILayout.Button(shownInside ? "At a point again, each line as set" : "In a line again")) Later(() => WordsStraight(l));
        }

        static readonly string[] AlongWays = { "Along it", "Inside it" };

        // ---- the pen, by the test call

        /// <summary>Words along a path, said: how many of their letters are set along it, where the first and the last are and
        /// which way they read (in degrees from across, down more than nought), and its settings.</summary>
        static string AlongSaid(Layer l)
        {
            if (l == null || !l.Along) return "no words along a path chosen";
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            Glyphs g = Sources.Text(l.text, l.font, l.bold, l.spacing, l.leading, l.align);
            if (g == null) return "words along a path with no letters";
            int W = Strokes.W, H = Strokes.H;
            Paths.Along placed = Paths.Along.Of(l, g, l.wordSize * H / Math.Max(1f, g.tall), W, H, 2f);
            Func<Vector2, string> at = v => "(" + (v.x / W).ToString("F3", ci) + ", " + (v.y / H).ToString("F3", ci) + ")";
            Func<Vector2, string> reads = v => (Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg).ToString("F0", ci) + "°";
            var s = new StringBuilder((placed.Inked - placed.Out) + " of " + placed.Inked + " letters set "
                + (l.inside ? "inside it, on " + placed.Lines + (placed.Lines == 1 ? " line" : " lines") : "along it"));
            if (placed.Count > 0)
                s.Append(", the first at ").Append(at(placed.Place(0))).Append(" reading ").Append(reads(placed.Way(0))).Append(", the last at ")
                 .Append(at(placed.Place(placed.Count - 1))).Append(" reading ").Append(reads(placed.Way(placed.Count - 1)));
            s.Append("; ").Append(l.leftOut).Append(" left out as last painted");
            s.Append("; letters ").Append(l.wordSize.ToString("F3", ci)).Append(" high");
            if (l.inside)
                s.Append(l.align < 0 ? ", each line to the left" : l.align > 0 ? ", each line to the right" : ", each line in the middle")
                 .Append(l.justify ? ", justified" : "");
            else
                s.Append(", round it ").Append(l.alongAt.ToString("F3", ci)).Append(l.alongUnder ? ", on its inner side" : ", on its outer side")
                 .Append(l.align < 0 ? ", on from there" : l.align > 0 ? ", up to there" : ", their middle there");
            s.Append("; its box at ").Append(l.x.ToString("F3", ci)).Append(", ").Append(l.y.ToString("F3", ci)).Append(", ").Append(l.w.ToString("F3", ci))
             .Append(" by ").Append(l.h.ToString("F3", ci)).Append(", turned ").Append(l.turn.ToString("F1", ci));
            return s.ToString();
        }

        /// <summary>The chosen words along a path changed by the test call ("pen along at X | under [off] | inside [off] | justify
        /// [off] | size X | align A | straight"), then said; with nothing more, said.</summary>
        static string AlongTest(string[] pp)
        {
            Layer l = design != null && selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            if (l == null || !l.Along) return "no words along a path chosen";
            string what = pp.Length > 1 ? pp[1] : "";
            float[] v = Floats(string.Join(" ", pp, Math.Min(2, pp.Length), Math.Max(0, pp.Length - 2)));
            switch (what)
            {
                case "":
                    break;
                case "at":
                    if (v.Length < 1) return PenUse;
                    Remember();
                    // (any way round: no further from its top than half way round either way, as its row in the panel has it)
                    l.alongAt = Mathf.Clamp(v[0], -4f, 4f) - Mathf.Round(Mathf.Clamp(v[0], -4f, 4f));
                    break;
                case "under":
                    Remember();
                    l.alongUnder = Array.IndexOf(pp, "off") < 0;
                    break;
                case "inside":
                    Remember();
                    l.inside = Array.IndexOf(pp, "off") < 0;
                    break;
                case "justify":
                    Remember();
                    l.justify = Array.IndexOf(pp, "off") < 0;
                    break;
                case "size":
                    if (v.Length < 1) return PenUse;
                    Remember();
                    l.wordSize = Mathf.Clamp(v[0], 0.02f, 0.4f);
                    break;
                case "align":
                    if (v.Length < 1) return PenUse;
                    Remember();
                    l.align = Mathf.Clamp(Mathf.RoundToInt(v[0]), -1, 1);
                    break;
                case "straight":
                    WordsStraight(l);
                    return "in a line again: \"" + l.text.Replace("\n", " / ") + "\", " + l.h.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)
                        + " high" + Sides(l) + "; " + said;
                default:
                    return PenUse;
            }
            return AlongSaid(l);
        }

        const string PenUse = "pen down|click X Y [shift] [alt] [ctrl] | pen drag X Y [shift] [alt] | pen up | pen done | pen delete | pen points"
            + " | pen select [add|take|within] | pen stroke [thin] | pen words [inside] | pen along [at X | under [off] | inside [off] | justify [off]"
            + " | size X | align -1|0|1 | straight] | pen box | pen op combine|subtract|intersect|exclude | pen merge"
            + " (X Y fractions of the flag, as drawn 320 points high)";

        /// <summary>The pen worked by the test call, as the pointer works it (see the test call's "pen").</summary>
        static string PenTest(string rest)
        {
            string[] pp = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (pp.Length < 1) return PenUse;
            Rect pf = TestFlag();
            float[] pv = Floats(string.Join(" ", pp, 1, pp.Length - 1));
            bool ps = Array.IndexOf(pp, "shift") >= 0, pa = Array.IndexOf(pp, "alt") >= 0, pc = Array.IndexOf(pp, "ctrl") >= 0;
            switch (pp[0])
            {
                case "down":
                case "click":
                    if (pv.Length < 2) return PenUse;
                    Remember();
                    tool = Tool.Pen;
                    PenDown(pf, new Vector2(pv[0] * pf.width, pv[1] * pf.height), ps, pa, pc, true);
                    if (pp[0] == "click") PenUp();
                    return "pen " + pp[0] + ": " + PenSaid(false);
                case "drag":
                    if (pv.Length < 2) return PenUse;
                    PenDragged(pf, new Vector2(pv[0] * pf.width, pv[1] * pf.height), ps, pa);
                    return "pen dragged: " + PenSaid(false);
                case "up":
                    PenUp();
                    return "pen up: " + PenSaid(false);
                case "done":
                    return (PenDone() ? "done: " : "nothing being drawn: ") + PenSaid(false);
                case "delete":
                    return (PenKeyDelete() ? "deleted: " : "no point chosen: ") + PenSaid(false);
                case "points":
                    return PenSaid(true);
                case "merge":
                    Remember();
                    return PathMerge() + " " + PenSaid(false);
                case "op":
                {
                    int w = pp.Length > 1 ? Array.IndexOf(new[] { "combine", "subtract", "intersect", "exclude" }, pp[1]) : -1;
                    if (w < 0) return PenUse;
                    Remember();
                    return "path operation: " + PathOpSet(PathOps[w]) + " " + PenSaid(false);
                }
                case "select":
                {
                    var how = Array.IndexOf(pp, "add") >= 0 ? Selection.How.Add : Array.IndexOf(pp, "take") >= 0 ? Selection.How.Take
                        : Array.IndexOf(pp, "within") >= 0 ? Selection.How.Within : Selection.How.New;
                    return (PathSelected(how) ? "" : "not selected: ") + SelectedSaid() + "; " + said;
                }
                case "stroke":
                {
                    Layer onto = PathStroked(Array.IndexOf(pp, "thin") >= 0);
                    if (onto == null || onto.pixels == null) return "not stroked: " + said;
                    int seen = 0, whole = 0;
                    foreach (Color32 c in onto.pixels)
                    {
                        if (c.a > 0) seen++;
                        if (c.a >= 250) whole++;
                    }
                    return "stroked: " + seen + " points painted on it (" + whole + " wholly); " + said;
                }
                case "words":
                {
                    Layer words = WordsAlong(pp.Length > 1 && pp[1] == "inside");
                    return (words != null ? (words.inside ? "words inside it: " : "words along it: ") + AlongSaid(words) : "not set on it")
                        + "; " + said;
                }
                case "box":
                {
                    Layer bl = design != null && selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
                    if (bl == null || bl.kind != Kind.Text || bl.Along) return "no words at a point chosen; " + said;
                    WordsInBox(bl);
                    return "in a box: " + AlongSaid(bl) + "; " + said;
                }
                case "along":
                    return AlongTest(pp);
            }
            return PenUse;
        }

        /// <summary>The first point of the outline whose way the path operations set: the one the pen's chosen point is on, as a
        /// paint program sets the selected part of a path; none, with no point chosen or one of the first outline (nothing is
        /// before it), and they set only how the next one begun with Shift will meet those before it.</summary>
        static int PathOpOutline(Layer l)
        {
            int k = PenChosen(l);
            if (k < 0) return -1;
            Paths.Outline(l.path, k, out int first, out _);
            return first > 0 ? first : -1;
        }

        /// <summary>The path operation a path layer's panel shows (its place among PathOps): how the chosen point's outline meets
        /// those before it; with none, how the next begun with Shift will.</summary>
        static int PathOpShown(Layer l)
        {
            int k = PathOpOutline(l);
            return Array.IndexOf(PathOps, k >= 0 ? Paths.OpOf(l.path, k) : penOp);
        }

        static string PathOpWords(Paths.Op op) => op == Paths.Op.Combine ? "added to those before it" : op == Paths.Op.Subtract
            ? "taken away from those before it" : op == Paths.Op.Intersect ? "kept only where it overlaps those before it"
            : "a hole where it overlaps those before it";

        /// <summary>A path layer's panel's words over its path operations.</summary>
        static string PathOpAbout(Layer l)
        {
            int k = PathOpOutline(l), m = Paths.Outlines(l.path);
            string next = "another outline begun with Shift is " + PathOpWords(penOp);
            if (k < 0)
                return "As a paint program's path operations, " + next + (m > 1 ? "; with the pen, a point chosen sets its own outline's way." : ".");
            int which = 0;
            for (int i = 1; i <= k; i++) if (Paths.Begun(l.path, i)) which++;
            return "Outline " + (which + 1) + " of " + m + " (the chosen point's): " + PathOpWords(Paths.OpOf(l.path, k)) + "; " + next + ".";
        }

        /// <summary>A path operation chosen: the chosen layer's chosen point's outline (not the first) meets those before it as
        /// `op`, and so will the next begun with Shift.</summary>
        static string PathOpSet(Paths.Op op)
        {
            penOp = op;
            Layer l = design != null && selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            string next = "another outline begun with Shift (the pen) is " + PathOpWords(op) + ".";
            int k = l != null && l.kind == Kind.Shape && l.form == Form.Path ? PathOpOutline(l) : -1;
            if (k < 0) return "From now on, " + next;
            l.path = Paths.WithOp(l.path, k, op);
            return "Its outline is " + PathOpWords(op) + "; " + next;
        }

        /// <summary>The chosen path's outlines merged into the outlines of what they cover together as their ways put them, as a
        /// paint program's Merge Shape Components (see Paths.Merged): each then a hole where it overlaps those before it, as at
        /// first, none crossing another; its box kept round them.</summary>
        static string PathMerge()
        {
            Layer l = ChosenPath();
            if (l == null) return "Choose a path (a shape drawn with the pen, or made a path in its row) to merge its outlines.";
            int was = Paths.Outlines(l.path), wasPoints = Paths.Count(l.path);
            if (was < 2) return "It has only one outline: nothing to merge it with.";
            float hw = Math.Max(0.5f, l.w * Strokes.H * 0.5f), hh = Math.Max(0.5f, l.h * Strokes.H * 0.5f);
            float[] merged = Paths.Merged(l.path, hw, hh);
            if (merged == null) return "Its outlines cover nothing together, as they are set to meet: nothing to merge them into.";
            if (penDrawing == l) penDrawing = null;
            l.path = merged;
            Paths.Refit(l);
            penPoint = -1;
            int now = Paths.Outlines(merged);
            return "Its " + was + " outlines (" + wasPoints + " points) merged into " + (now == 1 ? "one" : now.ToString()) + " (" + Paths.Count(merged)
                + " points), covering what they did together, each a hole where it overlaps those before it, as at first.";
        }

        /// <summary>The chosen layer's path, in words: its points, outlines and box, and (with `points`) each point and its
        /// handles' ends as fractions of the flag.</summary>
        static string PenSaid(bool points)
        {
            Layer l = design != null && selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            if (l == null) return "no layer chosen";
            if (!l.Along && (l.kind != Kind.Shape || l.form != Form.Path)) return "chosen: " + l.Title + " (not a path)";
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            float[] p = l.path;
            int n = Paths.Count(p);
            var s = new StringBuilder(l.Title + ", " + n + " points in " + Paths.Outlines(p) + " outlines, its box at " + l.x.ToString("F3", ci) + ", "
                + l.y.ToString("F3", ci) + ", " + l.w.ToString("F3", ci) + " by " + l.h.ToString("F3", ci) + ", turned " + l.turn.ToString("F1", ci));
            if (Paths.Outlines(p) > 1)
            {
                var ways = new List<string>();
                for (int k = 1; k < n; k++) if (Paths.Begun(p, k)) ways.Add(Paths.OpOf(p, k).ToString().ToLowerInvariant());
                s.Append("; the outlines after the first: " + string.Join(", ", ways.ToArray()));
            }
            if (penOp != Paths.Op.Exclude) s.Append("; another begun: " + penOp.ToString().ToLowerInvariant());
            if (!Paths.Editable(l)) s.Append("; bent, warped or distorted: not edited as drawn");
            if (penDrawing == l) s.Append("; being drawn");
            if (PenChosen(l) >= 0) s.Append("; point " + penPoint + " chosen");
            if (!points) return s.ToString();
            Rect tf = TestFlag();
            Func<Vector2, string> at = v => "(" + (v.x / tf.width).ToString("F4", ci) + ", " + (v.y / tf.height).ToString("F4", ci) + ")";
            for (int k = 0; k < n; k++)
            {
                s.Append(" | ").Append(k).Append(' ').Append(at(PenPoint(l, tf, k)));
                if (Paths.Handled(p, k)) s.Append(" back ").Append(at(PenHandle(l, tf, k, false))).Append(" on ").Append(at(PenHandle(l, tf, k, true)));
                if (Paths.Smoothed(p, k)) s.Append(" smooth");
                if (k > 0 && Paths.Begun(p, k)) s.Append(" begins");
            }
            return s.ToString();
        }
    }
}
