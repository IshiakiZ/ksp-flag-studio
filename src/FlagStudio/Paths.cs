using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// A shape of any outline, as a paint program's pen draws one (see the designer's pen): its points, each with a handle each
    /// way that bends the outline into it and out of it (both none: a corner between straight sides), the outline running
    /// through them in turn and back to the first, a cubic Bézier curve from each to the next. A layer may have several
    /// outlines, each begun anew; where they lie over each other, a hole (a point is within if a line from it crosses them an
    /// odd number of times), unless one is set to meet those before it another way, as a paint program's path operations
    /// (Op: added to them, taken away from them, or kept only where it overlaps them). Kept in a shape layer's `path`, seven
    /// numbers to a point: where it is across and down from the layer's middle, in parts of half its width and half its
    /// height (so the outline is sized, turned and slanted with its box); its handle back the way the outline comes into it
    /// and its handle on the way out, each from the point, in the same parts; and what the point is (Begins: the first of an
    /// outline; Smooth: its handles kept in a line, the outline bending through it without a corner; on an outline's first
    /// point, in the bits above those, how the outline meets those before it). Its box is kept round its outlines as they are
    /// drawn (Refit), so the move tool's handles go round them. Each change to a path is a new array, never the one that was
    /// changed where it lies: a copy of the layer, for Undo or for the painter, keeps it as it was.
    /// </summary>
    static class Paths
    {
        public const int Stride = 7, Begins = 1, Smooth = 2;
        const int OpBits = 12, OpShift = 2;  // (how an outline meets those before it: two bits of its first point's, above those)

        /// <summary>How an outline meets the outlines before it, as a paint program's path operations: a hole where they overlap
        /// (as every outline did at first, and does unless set otherwise), added to them, taken away from them, or kept only
        /// where it overlaps them. The first outline's own is not used: nothing is before it.</summary>
        public enum Op { Exclude = 0, Combine = 1, Subtract = 2, Intersect = 3 }

        const int MostEdges = 8192;          // (all its curves made straight edges: no more than so many)
        const float HalfPi = (float)(Math.PI / 2), Pi = (float)Math.PI, TwoPi = (float)(2 * Math.PI);

        /// <summary>How many points a path has (none, if there is none).</summary>
        public static int Count(float[] path) => path == null ? 0 : path.Length / Stride;

        /// <summary>Whether point `k` begins an outline.</summary>
        public static bool Begun(float[] path, int k) => k == 0 || ((int)path[k * Stride + 6] & Begins) != 0;

        /// <summary>Whether point `k` is smooth: its handles kept in a line.</summary>
        public static bool Smoothed(float[] path, int k) => ((int)path[k * Stride + 6] & Smooth) != 0;

        /// <summary>How the outline that point `k` is on meets the outlines before it.</summary>
        public static Op OpOf(float[] path, int k)
        {
            Outline(path, k, out int first, out _);
            return (Op)(((int)path[first * Stride + 6] & OpBits) >> OpShift);
        }

        /// <summary>What the first point of an outline that meets those before it as `op` is.</summary>
        public static int BeginsAs(Op op) => Begins | ((int)op << OpShift);

        /// <summary>A copy of the path, the outline that point `k` is on meeting those before it as `op`.</summary>
        public static float[] WithOp(float[] p, int k, Op op)
        {
            Outline(p, k, out int first, out _);
            var q = (float[])p.Clone();
            int b = first * Stride + 6;
            q[b] = ((int)q[b] & ~OpBits) | ((int)op << OpShift);
            return q;
        }

        /// <summary>How each of a path's outlines, as Flatten gives them (`xs`, `ys` and `starts`), meets those before it: the
        /// way it is set (an Op), the first with room in it added to nothing; -1, one left out, a point or a line with no room in
        /// it (see Field.Flat), whatever its way. None, if every one with room in it after the first is a hole where they
        /// overlap: a point within if a line from it crosses them all an odd number of times, as at first.</summary>
        public static int[] Meets(float[] path, List<float> xs, List<float> ys, List<int> starts)
        {
            int outlines = starts.Count - 1;
            if (outlines < 2) return null;
            var meet = new int[outlines];
            int at = 0, counted = 0;
            bool other = false;
            for (int k = 0, n = Count(path); k < n && at < outlines; k++)
            {
                if (!Begun(path, k)) continue;
                int s = starts[at], m = starts[at + 1] - s;
                if (m < 2 || Field.Flat(xs, ys, s, m)) meet[at] = -1;
                else
                {
                    Op op = counted == 0 ? Op.Combine : (Op)(((int)path[k * Stride + 6] & OpBits) >> OpShift);
                    if (counted > 0 && op != Op.Exclude) other = true;
                    meet[at] = (int)op;
                    counted++;
                }
                at++;
            }
            return other ? meet : null;
        }

        /// <summary>The first point of the outline that point `k` is on, and how many points that outline has.</summary>
        public static void Outline(float[] path, int k, out int first, out int count)
        {
            int n = Count(path);
            first = k;
            while (first > 0 && !Begun(path, first)) first--;
            int end = k + 1;
            while (end < n && !Begun(path, end)) end++;
            count = end - first;
        }

        /// <summary>How many outlines a path has.</summary>
        public static int Outlines(float[] path)
        {
            int n = Count(path), m = 0;
            for (int k = 0; k < n; k++) if (Begun(path, k)) m++;
            return m;
        }

        /// <summary>The point after `k` along its outline (after its last, its first again).</summary>
        public static int Next(float[] path, int k)
        {
            Outline(path, k, out int first, out int count);
            return first + (k - first + 1) % count;
        }

        /// <summary>The point before `k` along its outline (before its first, its last).</summary>
        public static int Before(float[] path, int k)
        {
            Outline(path, k, out int first, out int count);
            return first + (k - first + count - 1) % count;
        }

        /// <summary>Whether a layer's path is one the pen edits as it is drawn: a shape made a path, neither bent, warped nor
        /// distorted (whose drawing its box's size changes, so that its box could not be kept round it; turned and slanted, it
        /// is edited as it is drawn), or words set along a path (which are never bent, warped nor distorted).</summary>
        public static bool Editable(Layer l) => l != null && Count(l.path) > 0 && (l.Along || (l.kind == Kind.Shape && l.form == Form.Path
            && !Painter.Bent(l) && !Painter.Pinned(l) && !Warps.Warped(l)));

        // ---- its curves

        /// <summary>The curve from point `k` to the next along its outline: its four control points' numbers across (`x0` to
        /// `x3`) and down, in the path's own parts. False for an outline of one point.</summary>
        public static bool Curve(float[] p, int k, out float x0, out float y0, out float x1, out float y1, out float x2, out float y2,
            out float x3, out float y3)
        {
            int j = Next(p, k), a = k * Stride, b = j * Stride;
            x0 = p[a]; y0 = p[a + 1];
            x1 = x0 + p[a + 4]; y1 = y0 + p[a + 5];
            x3 = p[b]; y3 = p[b + 1];
            x2 = x3 + p[b + 2]; y2 = y3 + p[b + 3];
            return j != k;
        }

        /// <summary>A cubic's point `t` of the way along (0 to 1) from its four numbers.</summary>
        public static float At(float a, float b, float c, float d, float t)
        {
            float r = 1f - t;
            return r * r * r * a + 3f * r * r * t * b + 3f * r * t * t * c + t * t * t * d;
        }

        /// <summary>A path's outlines as short straight edges, in the layer's own points from its middle (`hw` and `hh` half its
        /// width and height): each curve halved and halved again until it is within `tolerance` points of straight. `xs` and
        /// `ys` get each outline's corners in turn, `starts` where each outline's begin and, last, how many there are. With
        /// `open`, the last outline as it is being drawn: not back to its first point.</summary>
        public static void Flatten(float[] path, float hw, float hh, float tolerance, List<float> xs, List<float> ys, List<int> starts,
            bool open = false)
        {
            xs.Clear(); ys.Clear(); starts.Clear();
            int n = Count(path);
            float tol16 = 16f * tolerance * tolerance;
            for (int k = 0; k < n;)
            {
                Outline(path, k, out int first, out int count);
                starts.Add(xs.Count);
                xs.Add(path[first * Stride] * hw);
                ys.Add(path[first * Stride + 1] * hh);
                bool last = first + count >= n;
                int curves = count < 2 ? 0 : open && last ? count - 1 : count;
                for (int i = 0; i < curves; i++)
                {
                    Curve(path, first + i, out float x0, out float y0, out float x1, out float y1, out float x2, out float y2, out float x3, out float y3);
                    Cubic(x0 * hw, y0 * hh, x1 * hw, y1 * hh, x2 * hw, y2 * hh, x3 * hw, y3 * hh, tol16, 0, xs, ys);
                }
                // (closed: the last corner made is its first again, which it goes back to)
                if (curves == count && count >= 2)
                {
                    xs.RemoveAt(xs.Count - 1);
                    ys.RemoveAt(ys.Count - 1);
                }
                k = first + count;
            }
            starts.Add(xs.Count);
        }

        /// <summary>A cubic's corners after its first, halved until each half is near enough straight (Willcocks' measure: the
        /// furthest it strays from the line between its ends, four times over, squared, no more than `tol16`). One whose
        /// handles' ends lie along that line, between its ends and within the tolerance of it, is that line at once: the curve
        /// keeps within them, so within the tolerance of the line, however its points are spaced along it (Willcocks' measure,
        /// which is of how far each point is from where it would be along the line evenly, halved a straight side with its
        /// handles in, a corner's, some thirty times).</summary>
        static void Cubic(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, float tol16, int depth,
            List<float> xs, List<float> ys)
        {
            float sx = x3 - x0, sy = y3 - y0, s2 = sx * sx + sy * sy;
            if (s2 > 1e-8f)
            {
                float t1 = (x1 - x0) * sx + (y1 - y0) * sy, t2 = (x2 - x0) * sx + (y2 - y0) * sy;
                float c1 = (x1 - x0) * sy - (y1 - y0) * sx, c2 = (x2 - x0) * sy - (y2 - y0) * sx, near = tol16 * 0.0625f * s2;
                if (t1 >= 0f && t1 <= s2 && t2 >= 0f && t2 <= s2 && c1 * c1 <= near && c2 * c2 <= near)
                {
                    xs.Add(x3);
                    ys.Add(y3);
                    return;
                }
            }
            float ux = 3f * x1 - 2f * x0 - x3, uy = 3f * y1 - 2f * y0 - y3;
            float vx = 3f * x2 - x0 - 2f * x3, vy = 3f * y2 - y0 - 2f * y3;
            if (depth >= 10 || xs.Count >= MostEdges || Math.Max(ux * ux, vx * vx) + Math.Max(uy * uy, vy * vy) <= tol16)
            {
                xs.Add(x3);
                ys.Add(y3);
                return;
            }
            float ax = (x0 + x1) * 0.5f, ay = (y0 + y1) * 0.5f, bx = (x1 + x2) * 0.5f, by = (y1 + y2) * 0.5f;
            float cx = (x2 + x3) * 0.5f, cy = (y2 + y3) * 0.5f;
            float dx = (ax + bx) * 0.5f, dy = (ay + by) * 0.5f, ex = (bx + cx) * 0.5f, ey = (by + cy) * 0.5f;
            float mx = (dx + ex) * 0.5f, my = (dy + ey) * 0.5f;
            Cubic(x0, y0, ax, ay, dx, dy, mx, my, tol16, depth + 1, xs, ys);
            Cubic(mx, my, ex, ey, cx, cy, x3, y3, tol16, depth + 1, xs, ys);
        }

        /// <summary>How far a path's outlines reach each way, in its own parts: their points, and their curves where they turn
        /// back (where each cubic stops going one way, its slope's roots).</summary>
        public static void Bounds(float[] p, out float x0, out float y0, out float x1, out float y1)
        {
            x0 = y0 = float.MaxValue;
            x1 = y1 = float.MinValue;
            int n = Count(p);
            for (int k = 0; k < n; k++)
            {
                int a = k * Stride;
                Extend(p[a], ref x0, ref x1);
                Extend(p[a + 1], ref y0, ref y1);
                if (!Curve(p, k, out float cx0, out float cy0, out float cx1, out float cy1, out float cx2, out float cy2, out float cx3, out float cy3))
                    continue;
                Extent(cx0, cx1, cx2, cx3, ref x0, ref x1);
                Extent(cy0, cy1, cy2, cy3, ref y0, ref y1);
            }
            if (n == 0) x0 = y0 = x1 = y1 = 0f;
        }

        static void Extend(float v, ref float lo, ref float hi)
        {
            if (v < lo) lo = v;
            if (v > hi) hi = v;
        }

        /// <summary>A cubic's furthest either way between its ends: where its slope is nothing, a root of the quadratic its slope
        /// is (its slope over three: e + 2(f - e) t + (e - 2f + g) t², e, f and g the steps between its numbers).</summary>
        static void Extent(float a, float b, float c, float d, ref float lo, ref float hi)
        {
            float e = b - a, f = c - b, g = d - c;
            float qa = e - 2f * f + g, qb = 2f * (f - e), qc = e;
            if (Math.Abs(qa) < 1e-9f)
            {
                if (Math.Abs(qb) > 1e-9f) Root(-qc / qb, a, b, c, d, ref lo, ref hi);
                return;
            }
            float disc = qb * qb - 4f * qa * qc;
            if (disc < 0f) return;
            float s = (float)Math.Sqrt(disc);
            Root((-qb + s) / (2f * qa), a, b, c, d, ref lo, ref hi);
            Root((-qb - s) / (2f * qa), a, b, c, d, ref lo, ref hi);
        }

        static void Root(float t, float a, float b, float c, float d, ref float lo, ref float hi)
        {
            if (t > 0f && t < 1f) Extend(At(a, b, c, d, t), ref lo, ref hi);
        }

        // ---- its box

        /// <summary>A path layer's box made to fit its outlines (its points measured again from its new middle, in parts of its
        /// new size), its outlines staying where they are on the flag, slanted and turned as they are: as a paint program's box
        /// goes round a path. Never thinner than a flag 160 points high has one of its points either way. Not a layer bent,
        /// warped or distorted (see Editable).</summary>
        public static void Refit(Layer l)
        {
            float[] p = l.path;
            int n = Count(p);
            if (n == 0 || !Editable(l)) return;
            Bounds(p, out float x0, out float y0, out float x1, out float y1);
            float mu = (x0 + x1) * 0.5f, mv = (y0 + y1) * 0.5f;
            float su = Math.Max((x1 - x0) * 0.5f, Least / Math.Max(1e-4f, l.w));
            float sv = Math.Max((y1 - y0) * 0.5f, Least / Math.Max(1e-4f, l.h));
            if (Math.Abs(mu) < 1e-6f && Math.Abs(mv) < 1e-6f && Math.Abs(su - 1f) < 1e-6f && Math.Abs(sv - 1f) < 1e-6f) return;
            var q = new float[n * Stride];
            for (int k = 0; k < n; k++)
            {
                int b = k * Stride;
                q[b] = (p[b] - mu) / su;
                q[b + 1] = (p[b + 1] - mv) / sv;
                q[b + 2] = p[b + 2] / su;
                q[b + 3] = p[b + 3] / sv;
                q[b + 4] = p[b + 4] / su;
                q[b + 5] = p[b + 5] / sv;
                q[b + 6] = p[b + 6];
            }
            // (its middle moved as far, in its own points, slanted and turned as it is drawn: in parts of the flag's height,
            // whatever that is, its width Design.Aspect of them)
            float dx = mu * l.w * 0.5f, dy = mv * l.h * 0.5f;
            if (Painter.Slanted(l))
            {
                Painter.Shears(l, out float kx, out float ky);
                Painter.Slant(kx, ky, ref dx, ref dy);
            }
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            l.x += (dx * cos - dy * sin) / Design.Aspect;
            l.y += dx * sin + dy * cos;
            l.w *= su;
            l.h *= sv;
            l.path = q;
        }

        /// <summary>A path's box never narrower nor lower than this part of the flag's height: a point of a flag 160 high, at
        /// least half a point either way of its middle, as the painter keeps any shape (see Painter.Size).</summary>
        public const float Least = 0.0065f;

        /// <summary>A point of a path layer (in its own parts: half its width and height from its middle) where it is drawn on
        /// the flag as drawn (`flag`: its top left and its size), slanted and turned as the layer is (as the painter draws it;
        /// not bent, warped nor distorted).</summary>
        public static Vector2 OnFlag(Layer l, Rect flag, float u, float v)
        {
            float x = u * Math.Max(0.5f, l.w * flag.height * 0.5f), y = v * Math.Max(0.5f, l.h * flag.height * 0.5f);
            if (Painter.Slanted(l))
            {
                Painter.Shears(l, out float kx, out float ky);
                Painter.Slant(kx, ky, ref x, ref y);
            }
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            return new Vector2(flag.x + l.x * flag.width + x * cos - y * sin, flag.y + l.y * flag.height + x * sin + y * cos);
        }

        /// <summary>A point on the flag as drawn in a path layer's own parts: OnFlag undone.</summary>
        public static Vector2 Own(Layer l, Rect flag, Vector2 at)
        {
            float dx = at.x - (flag.x + l.x * flag.width), dy = at.y - (flag.y + l.y * flag.height);
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            float x = dx * cos + dy * sin, y = -dx * sin + dy * cos;
            if (Painter.Slanted(l))
            {
                Painter.Shears(l, out float kx, out float ky);
                Painter.Unslant(kx, ky, ref x, ref y);
            }
            return new Vector2(x / Math.Max(0.5f, l.w * flag.height * 0.5f), y / Math.Max(0.5f, l.h * flag.height * 0.5f));
        }

        /// <summary>A path layer's outlines on a flag W by H as drawn (from its top left; turned and slanted as the layer is, not
        /// bent, warped nor distorted), each as the points a stroke goes through: from its first point round to it again (with
        /// `open`, the last outline, as it is being drawn, only to its last); an outline of a single point, none.</summary>
        public static List<List<Vector2>> Traced(Layer l, int W, int H, bool open)
        {
            var xs = new List<float>();
            var ys = new List<float>();
            var starts = new List<int>();
            float hw = Math.Max(0.5f, l.w * H * 0.5f), hh = Math.Max(0.5f, l.h * H * 0.5f);
            Flatten(l.path, hw, hh, 0.1f, xs, ys, starts, open);
            var flag = new Rect(0f, 0f, W, H);
            var ways = new List<List<Vector2>>();
            for (int c = 0; c + 1 < starts.Count; c++)
            {
                int s = starts[c], m = starts[c + 1] - s;
                if (m < 2) continue;
                var at = new List<Vector2>(m + 1);
                for (int i = 0; i < m; i++) at.Add(OnFlag(l, flag, xs[s + i] / hw, ys[s + i] / hh));
                if (!(open && c == starts.Count - 2)) at.Add(at[0]);
                ways.Add(at);
            }
            return ways;
        }

        // ---- words along a path

        /// <summary>A path layer's first outline on a flag W by H as drawn (see Traced), gone round clockwise as seen, from its
        /// top: where a line up from its box's middle (up as the box is turned) last leaves it, or, if none does, its point
        /// furthest up. Its points from there round to there again, and how far along it each is, in points. None for a path of
        /// no outline of two points or more, or of no length.</summary>
        public sealed class Course
        {
            public readonly List<Vector2> at = new List<Vector2>();
            public readonly List<float> along = new List<float>();
            public float length;

            /// <summary>The place on it `s` along it (any `s`: once round is its length), and which way it goes there, as a unit.</summary>
            public Vector2 At(float s, out Vector2 way)
            {
                int n = at.Count;
                way = new Vector2(1f, 0f);
                if (n == 0) return Vector2.zero;
                if (n == 1 || length <= 0f) return at[0];
                s -= (float)Math.Floor(s / length) * length;
                // (the side it is on: the last to begin no further along than it, or the next with any length)
                int lo = 0, hi = n - 2;
                while (lo < hi)
                {
                    int m = (lo + hi + 1) / 2;
                    if (along[m] <= s) lo = m;
                    else hi = m - 1;
                }
                int k = lo;
                while (k < n - 2 && along[k + 1] - along[k] < 1e-6f) k++;
                float span = along[k + 1] - along[k];
                Vector2 a = at[k], b = at[k + 1];
                if (span < 1e-6f) return a;
                way = (b - a) / span;
                return a + (b - a) * Mathf.Clamp01((s - along[k]) / span);
            }
        }

        /// <summary>A path layer's first outline as words are set along it (see Course).</summary>
        public static Course CourseOf(Layer l, int W, int H)
        {
            List<List<Vector2>> ways = Traced(l, W, H, false);
            if (ways.Count == 0) return null;
            List<Vector2> o = ways[0];
            int n = o.Count - 1;                       // (its last point its first again)
            if (n < 2) return null;
            // (clockwise as seen, its rows going down: the sides sweeping round more than nought)
            double swept = 0.0;
            for (int i = 0; i < n; i++) swept += (double)o[i].x * o[i + 1].y - (double)o[i + 1].x * o[i].y;
            var p = new List<Vector2>(n);
            for (int i = 0; i < n; i++) p.Add(swept >= 0.0 ? o[i] : o[(n - i) % n]);
            // (its top: where the line up from its box's middle last leaves it, c + up times `far` on side k, `cut` of the way along it)
            var c = new Vector2(l.x * W, l.y * H);
            float t = l.turn * Mathf.Deg2Rad;
            var up = new Vector2(Mathf.Sin(t), -Mathf.Cos(t));
            int side = -1;
            float far = float.NegativeInfinity, cut = 0f;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = p[k], e = p[(k + 1) % n] - a, ac = a - c;
                float den = up.x * e.y - up.y * e.x;
                if (Math.Abs(den) < 1e-9f) continue;
                float reach = (ac.x * e.y - ac.y * e.x) / den, mu = (ac.x * up.y - ac.y * up.x) / den;
                if (reach >= 0f && mu >= 0f && mu < 1f && reach > far) { far = reach; side = k; cut = mu; }
            }
            if (side < 0)
            {
                for (int k = 0; k < n; k++)
                {
                    float upward = Vector2.Dot(p[k] - c, up);
                    if (upward > far) { far = upward; side = k; cut = 0f; }
                }
            }
            var course = new Course();
            Vector2 top = p[side] + (p[(side + 1) % n] - p[side]) * cut;
            course.at.Add(top);
            for (int j = 1; j <= n; j++) course.at.Add(p[(side + j) % n]);
            course.at.Add(top);
            float sum = 0f;
            course.along.Add(0f);
            for (int i = 1; i < course.at.Count; i++)
            {
                sum += (course.at[i] - course.at[i - 1]).magnitude;
                course.along.Add(sum);
            }
            course.length = sum;
            return sum > 1e-3f ? course : null;
        }

        /// <summary>
        /// Words set on a path, as a paint program sets type on one (see Layer.along). Along it: each letter upright on the
        /// path's first outline (see Course) where the middle of its advance comes to on it, turned as the outline runs there
        /// (along the line between where its advance begins and ends on it), its foot (the words' baseline) on the outline; on
        /// its outer side as the outline is gone round clockwise, as seen, or, with `alongUnder`, on its inner side, gone round
        /// the other way. A line of the words under another stands a line further in. The words' middle (or their start or end,
        /// as they are aligned) is `alongAt` of the way round from the outline's top; a letter that would go round past where
        /// the words began is left out, as a paint program leaves out type too long for its path. Inside it (`inside`), as a
        /// paint program sets type in a shape: in lines across its box (as the box is turned), a line's foot below the last as
        /// far as the words' lines are apart, the first's capitals' tops at the top of its outlines; each line's words as many as
        /// fit in the widest stretch of the room that the path takes in all the way down the line, set to its left, its middle
        /// or its right as they are aligned (or, `justify`, a line the path's edge broke spread to fill it, the spaces between
        /// its words wider, as a paint program justifies type; the last line of each paragraph as aligned); the words broken
        /// at their spaces and new lines, a word too long for any of the lines between its letters, a word waiting for a line
        /// with room for it, and what does not fit left out. Each letter has a field of its own (see Glyphs.Letters), so that
        /// one turned or moved as its neighbours are not has none of them in it.
        /// </summary>
        public sealed class Along
        {
            const int Cell = 16;                           // (the squares of the grid of which letters may reach a point)
            readonly List<Letter> of = new List<Letter>();
            readonly List<Vector2> place = new List<Vector2>(), way = new List<Vector2>();
            readonly List<float> rows = new List<float>(), reach2 = new List<float>();
            readonly List<int> broke = new List<int>();
            readonly float s;
            int gx, gy, gw, gh, lines, left, inked;
            int[][] cells;
            /// <summary>The box on the flag round all its letters, as far out as they reach.</summary>
            public float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;

            Along(float s)
            {
                this.s = s;
            }

            /// <summary>How many letters are set on it.</summary>
            public int Count => of.Count;

            /// <summary>How many of the words' letters did not fit (inside it, below its last line; along it, past where they
            /// began), their spaces not counted, for the mark on their box (see Layer.leftOut).</summary>
            public int Out => left;

            /// <summary>How many letters the words have, their spaces not counted (a space where a line breaks is never set).</summary>
            public int Inked => inked;

            static bool Blank(string text, int i) => text != null && i >= 0 && i < text.Length && char.IsWhiteSpace(text[i]);

            /// <summary>Inside it, where its edge broke a line of the words (not a new line in them, nor their end): the letter
            /// that began the next line, each in order; the words left over below its last line broken as if it went on down, in
            /// lines as wide as its widest (see Lined).</summary>
            public int[] Broke() => broke.ToArray();

            /// <summary>Inside a path, how many of the lines down it have letters set on them.</summary>
            public int Lines => lines;

            /// <summary>Where letter `i` is set on the flag: the middle of its advance, on its foot.</summary>
            public Vector2 Place(int i) => place[i];

            /// <summary>Which way letter `i` reads on the flag, as a unit.</summary>
            public Vector2 Way(int i) => way[i];

            /// <summary>Words `g` set on layer `l`'s path on a flag W by H, a point of their own `s` points of the flag, each letter
            /// reaching `reach` points beyond its ink (its outline and its edge); no letters if it has no path or none.</summary>
            public static Along Of(Layer l, Glyphs g, float s, int W, int H, float reach)
            {
                var made = new Along(s);
                Letter[] letters = g != null && l.Along ? g.Letters : null;
                if (letters == null || letters.Length == 0) return made;
                long began = System.Diagnostics.Stopwatch.GetTimestamp();
                if (l.inside) made.SetInside(l, g, letters, W, H, reach);
                else made.SetAlong(l, g, letters, W, H, reach);
                // (how many letters did not fit, the spaces among them not counted: the font gives a space a letter of its own,
                // and one where a line breaks is left out, as a paint program leaves it)
                int setInk = 0;
                foreach (Letter one in letters) if (!Blank(g.text, one.index)) made.inked++;
                foreach (Letter one in made.of) if (!Blank(g.text, one.index)) setInk++;
                made.left = Math.Max(0, made.inked - setInk);
                if (made.of.Count > 0) made.Grid(W, H);
                Glyphs.lastSet = made.of.Count + " letters set " + (l.inside ? "inside a path, on " + made.lines + " lines," : "along a path") + " in "
                    + ((System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("F2") + " ms";
                return made;
            }

            /// <summary>A letter set: the middle of its advance at `p` on the flag, reading `w` (a unit), its own field's row
            /// `row` there (its foot, or a line further in), reaching `reach` points beyond its ink.</summary>
            void Set(Letter letter, Vector2 p, Vector2 w, float row, float reach)
            {
                float rx = Math.Max(letter.mid - letter.inkLeft, letter.inkRight - letter.mid) * s + reach;
                float ry = Math.Max(row - letter.inkTop, letter.inkBottom - row) * s + reach;
                float r = (float)Math.Sqrt(rx * rx + ry * ry);
                of.Add(letter);
                place.Add(p);
                way.Add(w);
                rows.Add(row);
                reach2.Add(r * r);
                x0 = Math.Min(x0, p.x - r);
                x1 = Math.Max(x1, p.x + r);
                y0 = Math.Min(y0, p.y - r);
                y1 = Math.Max(y1, p.y + r);
            }

            /// <summary>The words along the path's first outline (see above).</summary>
            void SetAlong(Layer l, Glyphs g, Letter[] letters, int W, int H, float reach)
            {
                Course c = CourseOf(l, W, H);
                if (c == null) return;
                float anchor = l.align < 0 ? g.start : l.align > 0 ? g.end : (g.start + g.end) * 0.5f;
                float at = (l.alongAt - (float)Math.Floor(l.alongAt)) * c.length, dir = l.alongUnder ? -1f : 1f;
                float first = (g.start - anchor) * s;
                foreach (Letter letter in letters)
                {
                    float o = (letter.mid - anchor) * s;
                    // (round past where the words began: left out)
                    if (o - first > c.length) continue;
                    float half = Math.Max(0.5f, letter.half * s), here = at + dir * o;
                    Vector2 p = c.At(here, out Vector2 side);
                    Vector2 w = c.At(here + dir * half, out _) - c.At(here - dir * half, out _);
                    w = w.sqrMagnitude > 1e-8f ? w.normalized : side * dir;
                    // (the first line's foot on the path: a letter of a line under it lower in its own field, so further in)
                    Set(letter, p, w, g.baseline, reach);
                }
            }

            /// <summary>The words inside the path (see above): laid out in the path's own points across and down from its box's
            /// middle, as the painter draws it before it is slanted and turned, then each letter onto the flag.</summary>
            void SetInside(Layer l, Glyphs g, Letter[] letters, int W, int H, float reach)
            {
                string text = g.text;
                int[] adv = g.advances;
                if (text == null || adv == null || adv.Length != text.Length) return;
                float hw = Math.Max(0.5f, l.w * H * 0.5f), hh = Math.Max(0.5f, l.h * H * 0.5f);
                var xs = new List<float>();
                var ys = new List<float>();
                var starts = new List<int>();
                Flatten(l.path, hw, hh, 0.25f, xs, ys, starts, false);
                if (xs.Count < 3) return;
                int[] meet = Meets(l.path, xs, ys, starts);
                float top = float.MaxValue, bottom = float.MinValue;
                foreach (float y in ys)
                {
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
                var byIndex = new Letter[text.Length];
                foreach (Letter letter in letters) if (letter.index >= 0 && letter.index < text.Length) byIndex[letter.index] = letter;
                // (the words' heights, in the flag's points: from a line's foot up to a capital's top, down to the lowest
                // letter's foot, and on to the next line's foot)
                float asc = Math.Max(1f, g.baseline - Painter.Pad) * s, desc = Math.Max(0f, g.tall * s - asc), step = Math.Max(1, g.step) * s;
                // (the lines down its box, and the room each has: the widest stretch the path takes in all the way down it)
                var feet = new List<float>();
                var lefts = new List<float>();
                var rights = new List<float>();
                float widest = 0f;
                for (float foot = top + asc; foot - asc <= bottom && feet.Count < 2000; foot += step)
                {
                    Room(xs, ys, starts, meet, foot - asc, foot + desc, out float left, out float right);
                    feet.Add(foot);
                    lefts.Add(left);
                    rights.Add(right);
                    widest = Math.Max(widest, (right - left) / s);
                }
                var flag = new Rect(0f, 0f, W, H);
                Vector2 o0 = OnFlag(l, flag, 0f, 0f), w = OnFlag(l, flag, 1f / hw, 0f) - o0;
                w = w.sqrMagnitude > 1e-10f ? w.normalized : new Vector2(1f, 0f);
                int i = 0, n = text.Length;
                for (int line = 0; line < feet.Count && i < n; line++)
                {
                    float room = (rights[line] - lefts[line]) / s;
                    int end = Fit(text, adv, g.apart, i, room, widest, out float width, out int next);
                    if (next == i) continue;                  // (nothing fits on this line: the next)
                    // (justified: a line the path's edge broke, not a new line in the words nor their end, spread to fill its room,
                    // the spaces between its words wider; the last line of each paragraph, and one of a single word, as aligned)
                    int first = i, gaps = 0;
                    while (first < end && text[first] == ' ') first++;
                    for (int k = first; k < end; k++) if (text[k] == ' ') gaps++;
                    bool spread = l.justify && gaps > 0 && next < n && text[next - 1] != '\n';
                    float wider = spread ? Math.Max(0f, room - width) / gaps : 0f;
                    float start = spread || l.align < 0 ? lefts[line] : l.align > 0 ? rights[line] - width * s : (lefts[line] + rights[line] - width * s) * 0.5f;
                    float pen = 0f;
                    int before = of.Count;
                    for (int k = i; k < end; k++)
                    {
                        Letter letter = byIndex[k];
                        if (letter != null)
                        {
                            float x = start + (pen + adv[k] * 0.5f) * s;
                            Set(letter, OnFlag(l, flag, x / hw, feet[line] / hh), w, letter.baseline, reach);
                        }
                        pen += adv[k] + g.apart + (k >= first && text[k] == ' ' ? wider : 0f);
                    }
                    if (of.Count > before) lines++;
                    if (of.Count > before && next < n && text[next - 1] != '\n') broke.Add(next);
                    i = next;
                }
                // (words left over below its last line: broken as if it went on down, in lines as wide as its widest, none of them
                // set, for the words made point words once more with nothing left out; see Lined)
                for (int guard = 0; i < n && guard < n; guard++)
                {
                    Fit(text, adv, g.apart, i, widest, widest, out _, out int nx);
                    if (nx <= i) break;
                    if (nx < n && text[nx - 1] != '\n') broke.Add(nx);
                    i = nx;
                }
            }

            /// <summary>How much of words `text` from letter `i` fits in a line `room` of their own points wide (`adv` each
            /// letter's advance, `apart` more between letters): whole words, broken at their spaces, as many as fit, the line ended
            /// by a new line in them; the first word too long for this line waits for another, unless it is too long for any
            /// (`widest`), when as many of its letters as fit go. Gives the end of what fits, how wide it is (to its last letter's
            /// advance's end), and where the next line begins (past the spaces after it and a new line); nothing fitting, `i`.</summary>
            static int Fit(string text, int[] adv, int apart, int i, float room, float widest, out float width, out int next)
            {
                int n = text.Length;
                width = 0f;
                next = i;
                if (i >= n) return i;
                if (text[i] == '\n')
                {
                    // (a line of nothing: a new line straight after another)
                    next = i + 1;
                    return i;
                }
                int end = i, k = i;
                float pen = 0f;                               // (where the next letter would begin on the line)
                while (true)
                {
                    int w0 = k;
                    float after = pen;
                    while (k < n && text[k] != ' ' && text[k] != '\n')
                    {
                        after += adv[k] + apart;
                        k++;
                    }
                    if (k > w0)
                    {
                        float wide = after - apart;
                        if (wide > room)
                        {
                            if (end > i) break;               // (the line as far as the word before it)
                            if (after - pen - apart <= widest) return i;
                            // (too long for any line: as many of its letters as fit)
                            float p2 = pen;
                            int m = w0;
                            while (m < k && p2 + adv[m] <= room)
                            {
                                p2 += adv[m] + apart;
                                m++;
                            }
                            if (m == w0) return i;
                            width = p2 - apart;
                            next = m;
                            return m;
                        }
                        end = k;
                        width = wide;
                    }
                    pen = after;
                    while (k < n && text[k] == ' ')
                    {
                        pen += adv[k] + apart;
                        k++;
                    }
                    if (k >= n || text[k] == '\n') break;
                }
                if (end == i)
                {
                    // (nothing but spaces up to a new line or the words' end: a line of nothing)
                    next = k < n ? k + 1 : k;
                    return i;
                }
                int j = end;
                while (j < n && text[j] == ' ') j++;
                if (j < n && text[j] == '\n') j++;
                next = j;
                return end;
            }

            /// <summary>The widest stretch across that a path's outlines (as Flatten gives them) take in all the way from `top`
            /// down to `foot` (a point within them if a line from it crosses them an odd number of times; with `meet`, as each
            /// meets those before it, see Meets): its left and right; both nought, if there is none.</summary>
            static void Room(List<float> xs, List<float> ys, List<int> starts, int[] meet, float top, float foot, out float left, out float right)
            {
                left = right = 0f;
                // (what is within at rows down it, a point apart at most, and what all of them have)
                int count = Math.Max(2, Math.Min(64, (int)Math.Ceiling(foot - top) + 1));
                List<float> have = null;
                var cuts = new List<float>();
                for (int r = 0; r < count; r++)
                {
                    float y = top + (foot - top) * (r + 0.5f) / count;
                    cuts.Clear();
                    List<float> now = meet != null ? new List<float>() : null;
                    for (int c = 0; c + 1 < starts.Count; c++)
                    {
                        if (meet != null && meet[c] < 0) continue;
                        int first = starts[c], last = starts[c + 1];
                        for (int a = first; a < last; a++)
                        {
                            int b = a + 1 < last ? a + 1 : first;
                            float ya = ys[a], yb = ys[b];
                            if ((ya <= y) == (yb <= y)) continue;
                            cuts.Add(xs[a] + (y - ya) / (yb - ya) * (xs[b] - xs[a]));
                        }
                        // (with `meet`: each outline's own stretches put with those of the ones before it, as it meets them)
                        if (meet != null)
                        {
                            now = Joined(now, Stretches(cuts), (Op)meet[c]);
                            cuts.Clear();
                        }
                    }
                    if (now == null) now = Stretches(cuts);
                    have = have == null ? now : Both(have, now);
                    if (have.Count == 0) return;
                }
                for (int k = 0; k + 1 < have.Count; k += 2)
                {
                    if (have[k + 1] - have[k] > right - left)
                    {
                        left = have[k];
                        right = have[k + 1];
                    }
                }
            }

            /// <summary>Where two sets of stretches overlap (each its lefts and rights in turn, from the left).</summary>
            static List<float> Both(List<float> a, List<float> b)
            {
                var o = new List<float>();
                int i = 0, j = 0;
                while (i + 1 < a.Count && j + 1 < b.Count)
                {
                    float l = Math.Max(a[i], b[j]), r = Math.Min(a[i + 1], b[j + 1]);
                    if (r > l)
                    {
                        o.Add(l);
                        o.Add(r);
                    }
                    if (a[i + 1] < b[j + 1]) i += 2;
                    else j += 2;
                }
                return o;
            }

            /// <summary>Where a line across crosses outlines (`cuts`, in any order: sorted, itself): the stretches within them, each
            /// its left and right in turn, from the left.</summary>
            static List<float> Stretches(List<float> cuts)
            {
                cuts.Sort();
                var o = new List<float>(cuts.Count);
                for (int k = 0; k + 1 < cuts.Count; k += 2)
                {
                    o.Add(cuts[k]);
                    o.Add(cuts[k + 1]);
                }
                return o;
            }

            /// <summary>The stretches of the outlines before (`a`) and of one more (`b`) put together as it meets them (see Op):
            /// within one but not both, within either, within the first and not the other, or within both. Stretches that touch
            /// are made one.</summary>
            static List<float> Joined(List<float> a, List<float> b, Op op)
            {
                var o = new List<float>();
                int i = 0, j = 0;
                bool inA = false, inB = false, was = false;
                float from = 0f;
                while (i < a.Count || j < b.Count)
                {
                    float x;
                    if (j >= b.Count || (i < a.Count && a[i] <= b[j])) { x = a[i]; inA = i % 2 == 0; i++; }
                    else { x = b[j]; inB = j % 2 == 0; j++; }
                    bool now = op == Op.Combine ? inA || inB : op == Op.Subtract ? inA && !inB : op == Op.Intersect ? inA && inB : inA != inB;
                    if (now && !was)
                    {
                        if (o.Count >= 2 && o[o.Count - 1] >= x) { from = o[o.Count - 2]; o.RemoveRange(o.Count - 2, 2); }
                        else from = x;
                    }
                    else if (!now && was && x > from)
                    {
                        o.Add(from);
                        o.Add(x);
                    }
                    was = now;
                }
                return o;
            }

            /// <summary>Which letters may reach each square of the grid round them (no further off the flag than its own size: a
            /// shadow may be painted from a little way off it).</summary>
            void Grid(int W, int H)
            {
                float fx0 = Math.Max(x0, -W), fy0 = Math.Max(y0, -H), fx1 = Math.Min(x1, 2f * W), fy1 = Math.Min(y1, 2f * H);
                gx = (int)Math.Floor(fx0);
                gy = (int)Math.Floor(fy0);
                gw = Math.Max(1, (int)Math.Ceiling((fx1 - gx) / Cell));
                gh = Math.Max(1, (int)Math.Ceiling((fy1 - gy) / Cell));
                var lists = new List<int>[gw * gh];
                for (int i = 0; i < of.Count; i++)
                {
                    float r = (float)Math.Sqrt(reach2[i]);
                    int cx0 = Math.Max(0, (int)Math.Floor((place[i].x - r - gx) / Cell)), cx1 = Math.Min(gw - 1, (int)Math.Floor((place[i].x + r - gx) / Cell));
                    int cy0 = Math.Max(0, (int)Math.Floor((place[i].y - r - gy) / Cell)), cy1 = Math.Min(gh - 1, (int)Math.Floor((place[i].y + r - gy) / Cell));
                    for (int cy = cy0; cy <= cy1; cy++)
                        for (int cx = cx0; cx <= cx1; cx++)
                        {
                            int k = cy * gw + cx;
                            if (lists[k] == null) lists[k] = new List<int>();
                            lists[k].Add(i);
                        }
                }
                cells = new int[gw * gh][];
                for (int k = 0; k < lists.Length; k++) if (lists[k] != null) cells[k] = lists[k].ToArray();
            }

            /// <summary>How far a point of the flag is from the nearest edge of a letter, in points: less than nought inside one;
            /// far, out of reach of them all.</summary>
            public float Distance(float x, float y)
            {
                if (cells == null) return 1e6f;
                int cx = (int)Math.Floor((x - gx) / Cell), cy = (int)Math.Floor((y - gy) / Cell);
                if (cx < 0 || cy < 0 || cx >= gw || cy >= gh) return 1e6f;
                int[] near = cells[cy * gw + cx];
                if (near == null) return 1e6f;
                float best = 1e6f;
                foreach (int i in near)
                {
                    Vector2 p = place[i], u = way[i];
                    float dx = x - p.x, dy = y - p.y;
                    if (dx * dx + dy * dy > reach2[i]) continue;
                    // (the point in the letter's own field: along the way it reads, and down from its foot)
                    Letter letter = of[i];
                    float col = letter.mid - letter.x0 + (dx * u.x + dy * u.y) / s, row = rows[i] - letter.top + (dy * u.x - dx * u.y) / s;
                    if (col < -1f || row < -1f || col > letter.w + 1f || row > letter.h + 1f) continue;
                    float d = Painter.Bilinear(letter.field, letter.w, letter.h, col - 0.5f, row - 0.5f) * s;
                    if (d < best) best = d;
                }
                return best;
            }
        }

        // ---- changing it

        /// <summary>A point put on the curve from point `k` to the next, `t` of the way along it (0 to 1), the curve as it was:
        /// both halves of it, as de Casteljau halves it, its handles in a line (smooth). The new point is `k` + 1.</summary>
        public static float[] Split(float[] p, int k, float t)
        {
            int n = Count(p), j = Next(p, k);
            Curve(p, k, out float x0, out float y0, out float x1, out float y1, out float x2, out float y2, out float x3, out float y3);
            float ax = Mathf.Lerp(x0, x1, t), ay = Mathf.Lerp(y0, y1, t), bx = Mathf.Lerp(x1, x2, t), by = Mathf.Lerp(y1, y2, t);
            float cx = Mathf.Lerp(x2, x3, t), cy = Mathf.Lerp(y2, y3, t);
            float dx = Mathf.Lerp(ax, bx, t), dy = Mathf.Lerp(ay, by, t), ex = Mathf.Lerp(bx, cx, t), ey = Mathf.Lerp(by, cy, t);
            float mx = Mathf.Lerp(dx, ex, t), my = Mathf.Lerp(dy, ey, t);
            var q = new float[(n + 1) * Stride];
            int at = (k + 1) * Stride;
            Array.Copy(p, 0, q, 0, at);
            Array.Copy(p, at, q, at + Stride, p.Length - at);
            q[k * Stride + 4] = ax - x0;
            q[k * Stride + 5] = ay - y0;
            int nj = (j > k ? j + 1 : j) * Stride;
            q[nj + 2] = cx - x3;
            q[nj + 3] = cy - y3;
            q[at] = mx;
            q[at + 1] = my;
            q[at + 2] = dx - mx;
            q[at + 3] = dy - my;
            q[at + 4] = ex - mx;
            q[at + 5] = ey - my;
            q[at + 6] = Smooth;
            return q;
        }

        /// <summary>The path without point `k`, its outline going straight on from the point before it to the point after it, by
        /// their own handles; if `k` began its outline, the point after it begins it now, meeting those before it as it did.</summary>
        public static float[] Remove(float[] p, int k)
        {
            int n = Count(p);
            Outline(p, k, out int first, out int count);
            var q = new float[(n - 1) * Stride];
            Array.Copy(p, 0, q, 0, k * Stride);
            Array.Copy(p, (k + 1) * Stride, q, k * Stride, p.Length - (k + 1) * Stride);
            if (k == first && count > 1) q[k * Stride + 6] = (int)q[k * Stride + 6] | Begins | ((int)p[k * Stride + 6] & OpBits);
            return q;
        }

        /// <summary>The path without the outline that point `k` is on.</summary>
        public static float[] RemoveOutline(float[] p, int k)
        {
            Outline(p, k, out int first, out int count);
            var q = new float[p.Length - count * Stride];
            Array.Copy(p, 0, q, 0, first * Stride);
            Array.Copy(p, (first + count) * Stride, q, first * Stride, p.Length - (first + count) * Stride);
            if (q.Length > 0) q[6] = (int)q[6] | Begins;
            return q;
        }

        // ---- its outlines merged

        /// <summary>A path's outlines merged into the outlines of what they cover together as their ways put them (see Op), as a
        /// paint program's Merge Shape Components: each curve cut where another outline (or its own) crosses it or meets it, the
        /// pieces with what they cover on one side and not on the other kept (one of two lying along each other), and joined end
        /// to end into new outlines; each piece the part of its curve it was (a straight side still straight, a curve bent as it
        /// was), and a straight side going straight on along the next made one with it. Each new outline is a hole where it
        /// overlaps those before it, as at first: they never cross, so they cover just what the old ones did together. An
        /// outline only a line or a point is left out: it covers nothing. `hw` and `hh` are half the layer's width and height, in
        /// points. None, if they cover nothing together.</summary>
        public static float[] Merged(float[] p, float hw, float hh) => Count(p) == 0 ? null : new Merging(p, hw, hh).Result();

        /// <summary>The part of a cubic (`c`: its four points' numbers across and down in turn) from `a` to `b` of the way along
        /// it (`a` before `b`), as de Casteljau cuts it: cut at `b`, its first part kept, then that cut again where `a` falls on
        /// it, its second part kept.</summary>
        static double[] Part(double[] c, double a, double b)
        {
            var q = new double[8];
            var o = new double[8];
            Cut(c, b, q, true);
            Cut(q, b > 1e-12 ? a / b : 0.0, o, false);
            return o;
        }

        static void Cut(double[] c, double t, double[] o, bool first)
        {
            for (int d = 0; d < 2; d++)
            {
                double p0 = c[d], p1 = c[2 + d], p2 = c[4 + d], p3 = c[6 + d];
                double a = p0 + (p1 - p0) * t, b = p1 + (p2 - p1) * t, e = p2 + (p3 - p2) * t;
                double ab = a + (b - a) * t, be = b + (e - b) * t, m = ab + (be - ab) * t;
                if (first)
                {
                    o[d] = p0;
                    o[2 + d] = a;
                    o[4 + d] = ab;
                    o[6 + d] = m;
                }
                else
                {
                    o[d] = m;
                    o[2 + d] = be;
                    o[4 + d] = e;
                    o[6 + d] = p3;
                }
            }
        }

        /// <summary>Whether the curve from point `k` to the next is straight: neither has a handle along it.</summary>
        static bool Straight(float[] p, int k)
        {
            int a = k * Stride, b = Next(p, k) * Stride;
            return p[a + 4] == 0f && p[a + 5] == 0f && p[b + 2] == 0f && p[b + 3] == 0f;
        }

        /// <summary>A path's outlines being merged (see Merged), in the layer's own points from its middle.</summary>
        sealed class Merging
        {
            const double Near = 0.02;      // (its curves made straight edges this near them, to find where they cross)
            const double WeldNear = 1e-4;  // (corners this near each other are one)
            const double Side = 0.01;      // (how far either side of a piece it is asked what is covered there)
            const double T = 1e-9;

            sealed class Piece
            {
                public int v0, v1, k;
                public double t0, t1, outX, outY, inX, inY;
                public bool straight;
            }

            readonly float[] p;
            readonly float hw, hh;
            // (the outlines' corners: where, on which curve (its first point) and how far along it; where each outline's begin
            // and, last, how many; each outline's way, and how far it reaches each way)
            readonly List<double> cx = new List<double>(), cy = new List<double>(), ct = new List<double>();
            readonly List<int> ck = new List<int>(), cs = new List<int>();
            readonly List<Op> cop = new List<Op>();
            readonly List<double> ox0 = new List<double>(), oy0 = new List<double>(), ox1 = new List<double>(), oy1 = new List<double>();
            // (each edge, from its corner: the corner it goes to, how far along its curve it ends, where it is cut and into which
            // corner; each corner as one of those made one)
            int[] eb, cv;
            double[] et;
            List<double>[] cutAt;
            List<int>[] cutTo;
            // (the corners made one, where they are; the pieces kept: from and to which, on which curve, from how far along it
            // to how far)
            readonly List<double> wx = new List<double>(), wy = new List<double>();
            readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
            readonly List<int> ba = new List<int>(), bb = new List<int>(), bk = new List<int>();
            readonly List<double> b0 = new List<double>(), b1 = new List<double>();

            public Merging(float[] p, float hw, float hh)
            {
                this.p = p;
                this.hw = hw;
                this.hh = hh;
            }

            double[] CurveAt(int k)
            {
                Curve(p, k, out float x0, out float y0, out float x1, out float y1, out float x2, out float y2, out float x3, out float y3);
                return new double[] { x0 * hw, y0 * hh, x1 * hw, y1 * hh, x2 * hw, y2 * hh, x3 * hw, y3 * hh };
            }

            static double On(double a, double b, double c, double d, double t)
            {
                double r = 1 - t;
                return r * r * r * a + 3 * r * r * t * b + 3 * r * t * t * c + t * t * t * d;
            }

            public float[] Result()
            {
                Corners();
                if (cs.Count < 2) return null;
                int E = cx.Count;
                Edges(E);
                Crossings(E);
                Kept(E);
                if (ba.Count == 0) return null;
                List<List<Piece>> made = Joined();
                int total = 0;
                foreach (List<Piece> o in made) total += o.Count;
                if (total == 0) return null;
                var r = new float[total * Stride];
                int at = 0;
                foreach (List<Piece> o in made)
                {
                    int m = o.Count;
                    foreach (Piece pc in o) Hands(pc);
                    for (int i = 0; i < m; i++)
                    {
                        Piece pc = o[i], before = o[(i + m - 1) % m];
                        int b = at * Stride, flags = i == 0 ? Begins : 0;
                        r[b] = (float)(wx[pc.v0] / hw);
                        r[b + 1] = (float)(wy[pc.v0] / hh);
                        r[b + 2] = (float)(before.inX / hw);
                        r[b + 3] = (float)(before.inY / hh);
                        r[b + 4] = (float)(pc.outX / hw);
                        r[b + 5] = (float)(pc.outY / hh);
                        // (smooth where its handles lie in a line, as where a curve went on through a smooth point)
                        double il = Math.Sqrt(before.inX * before.inX + before.inY * before.inY), ol = Math.Sqrt(pc.outX * pc.outX + pc.outY * pc.outY);
                        if (il > 1e-6 && ol > 1e-6 && before.inX * pc.outX + before.inY * pc.outY < 0
                            && Math.Abs(before.inX * pc.outY - before.inY * pc.outX) <= 1e-3 * il * ol) flags |= Smooth;
                        r[b + 6] = flags;
                        at++;
                    }
                }
                return r;
            }

            /// <summary>Each outline's curves as short straight edges, evenly along each curve (so that where an edge is cut tells
            /// how far along its curve), each within Near of it, as Flatten measures; an outline only a line or a point left
            /// out.</summary>
            void Corners()
            {
                int n = Count(p);
                var fx = new List<float>();
                var fy = new List<float>();
                for (int k = 0; k < n;)
                {
                    Outline(p, k, out int first, out int count);
                    k = first + count;
                    if (count < 2) continue;
                    int s = cx.Count;
                    for (int i = 0; i < count; i++)
                    {
                        int a = first + i;
                        double[] c = CurveAt(a);
                        int m = 1;
                        if (!Straight(p, a))
                        {
                            double ux = 3 * c[2] - 2 * c[0] - c[6], uy = 3 * c[3] - 2 * c[1] - c[7];
                            double vx = 3 * c[4] - c[0] - 2 * c[6], vy = 3 * c[5] - c[1] - 2 * c[7];
                            double bend = Math.Sqrt(Math.Max(ux * ux, vx * vx) + Math.Max(uy * uy, vy * vy));
                            m = (int)Math.Min(256.0, Math.Max(2.0, Math.Ceiling(Math.Sqrt(bend / (4 * Near)))));
                        }
                        for (int j = 0; j < m; j++)
                        {
                            double t = (double)j / m;
                            cx.Add(On(c[0], c[2], c[4], c[6], t));
                            cy.Add(On(c[1], c[3], c[5], c[7], t));
                            ct.Add(t);
                            ck.Add(a);
                        }
                    }
                    fx.Clear();
                    fy.Clear();
                    for (int i = s; i < cx.Count; i++)
                    {
                        fx.Add((float)cx[i]);
                        fy.Add((float)cy[i]);
                    }
                    if (Field.Flat(fx, fy, 0, fx.Count))
                    {
                        int drop = cx.Count - s;
                        cx.RemoveRange(s, drop);
                        cy.RemoveRange(s, drop);
                        ct.RemoveRange(s, drop);
                        ck.RemoveRange(s, drop);
                        continue;
                    }
                    double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                    for (int i = s; i < cx.Count; i++)
                    {
                        x0 = Math.Min(x0, cx[i]);
                        x1 = Math.Max(x1, cx[i]);
                        y0 = Math.Min(y0, cy[i]);
                        y1 = Math.Max(y1, cy[i]);
                    }
                    cs.Add(s);
                    cop.Add(OpOf(p, first));
                    ox0.Add(x0);
                    oy0.Add(y0);
                    ox1.Add(x1);
                    oy1.Add(y1);
                }
                if (cs.Count > 0) cs.Add(cx.Count);
            }

            void Edges(int E)
            {
                eb = new int[E];
                et = new double[E];
                cv = new int[E];
                for (int o = 0; o + 1 < cs.Count; o++)
                    for (int i = cs[o]; i < cs[o + 1]; i++)
                    {
                        int j = i + 1 < cs[o + 1] ? i + 1 : cs[o];
                        eb[i] = j;
                        et[i] = ck[j] == ck[i] && ct[j] > ct[i] ? ct[j] : 1.0;
                    }
                for (int i = 0; i < E; i++) cv[i] = Welded(cx[i], cy[i]);
                cutAt = new List<double>[E];
                cutTo = new List<int>[E];
            }

            /// <summary>A corner where (`x`, `y`) is: one already made within WeldNear of it, else a new one.</summary>
            int Welded(double x, double y)
            {
                long gx = (long)Math.Floor(x / WeldNear), gy = (long)Math.Floor(y / WeldNear);
                for (long ax = gx - 1; ax <= gx + 1; ax++)
                    for (long ay = gy - 1; ay <= gy + 1; ay++)
                        if (cells.TryGetValue(ax * 1000003L + ay, out List<int> had))
                            foreach (int v in had)
                                if (Math.Abs(wx[v] - x) <= WeldNear && Math.Abs(wy[v] - y) <= WeldNear) return v;
                int id = wx.Count;
                wx.Add(x);
                wy.Add(y);
                long key = gx * 1000003L + gy;
                if (!cells.TryGetValue(key, out List<int> list)) cells[key] = list = new List<int>();
                list.Add(id);
                return id;
            }

            /// <summary>Where the edges cross or meet each other, each cut there: those that could, by how far across and down they
            /// reach, sorted by their left ends.</summary>
            void Crossings(int E)
            {
                var order = new int[E];
                var lefts = new double[E];
                for (int i = 0; i < E; i++)
                {
                    order[i] = i;
                    lefts[i] = Math.Min(cx[i], cx[eb[i]]);
                }
                Array.Sort(lefts, order);
                for (int ii = 0; ii < E; ii++)
                {
                    int i = order[ii];
                    double right = Math.Max(cx[i], cx[eb[i]]) + WeldNear;
                    double top = Math.Min(cy[i], cy[eb[i]]) - WeldNear, foot = Math.Max(cy[i], cy[eb[i]]) + WeldNear;
                    for (int jj = ii + 1; jj < E && lefts[jj] <= right; jj++)
                    {
                        int j = order[jj];
                        if (eb[i] == j || eb[j] == i) continue;   // (one after the other round an outline: they meet at their corner)
                        if (Math.Max(cy[j], cy[eb[j]]) < top || Math.Min(cy[j], cy[eb[j]]) > foot) continue;
                        Meet(i, j);
                    }
                }
            }

            void Meet(int i, int j)
            {
                double ax = cx[i], ay = cy[i], dx = cx[eb[i]] - ax, dy = cy[eb[i]] - ay;
                double bx = cx[j], by = cy[j], ex = cx[eb[j]] - bx, ey = cy[eb[j]] - by;
                double dl = Math.Sqrt(dx * dx + dy * dy), el = Math.Sqrt(ex * ex + ey * ey);
                if (dl < 1e-12 || el < 1e-12) return;
                double wx0 = bx - ax, wy0 = by - ay, den = dx * ey - dy * ex;
                if (Math.Abs(den) > 1e-9 * dl * el)
                {
                    double s = (wx0 * ey - wy0 * ex) / den, r = (wx0 * dy - wy0 * dx) / den;
                    if (s < -T || s > 1 + T || r < -T || r > 1 + T) return;
                    // (at a corner of either, that corner itself)
                    double px, py;
                    if (r <= T) { px = bx; py = by; }
                    else if (r >= 1 - T) { px = bx + ex; py = by + ey; }
                    else if (s <= T) { px = ax; py = ay; }
                    else if (s >= 1 - T) { px = ax + dx; py = ay + dy; }
                    else { px = ax + s * dx; py = ay + s * dy; }
                    CutAt(i, s, px, py);
                    CutAt(j, r, px, py);
                    return;
                }
                // (side by side: along each other only if on one line, each then cut where the other ends)
                if (Math.Abs(wx0 * dy - wy0 * dx) / dl > WeldNear) return;
                double l2 = dl * dl, m2 = el * el;
                CutAt(i, (wx0 * dx + wy0 * dy) / l2, bx, by);
                CutAt(i, ((wx0 + ex) * dx + (wy0 + ey) * dy) / l2, bx + ex, by + ey);
                CutAt(j, (-wx0 * ex - wy0 * ey) / m2, ax, ay);
                CutAt(j, ((dx - wx0) * ex + (dy - wy0) * ey) / m2, ax + dx, ay + dy);
            }

            void CutAt(int e, double s, double x, double y)
            {
                if (s <= T || s >= 1 - T) return;
                if (cutAt[e] == null)
                {
                    cutAt[e] = new List<double>();
                    cutTo[e] = new List<int>();
                }
                cutAt[e].Add(s);
                cutTo[e].Add(Welded(x, y));
            }

            /// <summary>Each edge cut into pieces from corner to corner, and those kept that have what the outlines cover on one
            /// side and not on the other, turned so that it is on their left (one of two lying along each other).</summary>
            void Kept(int E)
            {
                var seen = new HashSet<long>();
                for (int i = 0; i < E; i++)
                {
                    int m = cutAt[i] == null ? 0 : cutAt[i].Count;
                    var at = new double[m + 2];
                    var to = new int[m + 2];
                    at[0] = 0.0;
                    to[0] = cv[i];
                    for (int c = 0; c < m; c++)
                    {
                        at[c + 1] = cutAt[i][c];
                        to[c + 1] = cutTo[i][c];
                    }
                    at[m + 1] = 1.0;
                    to[m + 1] = cv[eb[i]];
                    Array.Sort(at, to);
                    // (cuts made one corner with those beside them: one run, from how far along it the first of them is; the
                    // last, from the edge's end, so that the next edge goes on from it)
                    var runTo = new List<int>();
                    var runAt = new List<double>();
                    for (int c = 0; c < at.Length; c++)
                    {
                        if (runTo.Count > 0 && runTo[runTo.Count - 1] == to[c])
                        {
                            if (c == at.Length - 1) runAt[runAt.Count - 1] = at[c];
                            continue;
                        }
                        runTo.Add(to[c]);
                        runAt.Add(at[c]);
                    }
                    double t0 = ct[i], dt = et[i] - ct[i];
                    for (int r = 0; r + 1 < runTo.Count; r++) Keep(runTo[r], runTo[r + 1], ck[i], t0 + runAt[r] * dt, t0 + runAt[r + 1] * dt, seen);
                }
            }

            /// <summary>A piece kept if what the outlines cover is on one side of it and not the other, turned so that it is on
            /// its left.</summary>
            void Keep(int a, int b, int k, double t0, double t1, HashSet<long> seen)
            {
                double x0 = wx[a], y0 = wy[a], x1 = wx[b], y1 = wy[b];
                double dx = x1 - x0, dy = y1 - y0, len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-12) return;
                double side = Math.Min(Side, len * 0.25), nx = -dy / len * side, ny = dx / len * side;
                double mx = (x0 + x1) * 0.5, my = (y0 + y1) * 0.5;
                bool l = Covers(mx + nx, my + ny), r = Covers(mx - nx, my - ny);
                if (l == r) return;
                if (!l)
                {
                    int sw = a;
                    a = b;
                    b = sw;
                    double st = t0;
                    t0 = t1;
                    t1 = st;
                }
                if (!seen.Add((long)a * 1000003L + b)) return;
                ba.Add(a);
                bb.Add(b);
                bk.Add(k);
                b0.Add(t0);
                b1.Add(t1);
            }

            /// <summary>Whether the outlines cover (`x`, `y`) together, as their ways put them (see Op): within each alone if a line
            /// from it crosses it an odd number of times; the first so, then each in turn added, taken away, kept only where
            /// they overlap, or a hole where they overlap.</summary>
            bool Covers(double x, double y)
            {
                bool acc = false;
                for (int o = 0; o + 1 < cs.Count; o++)
                {
                    bool inside = false;
                    if (x >= ox0[o] && x <= ox1[o] && y >= oy0[o] && y <= oy1[o])
                        for (int i = cs[o], j = cs[o + 1] - 1; i < cs[o + 1]; j = i++)
                        {
                            double yi = cy[i], yj = cy[j];
                            if ((yi <= y && yj > y) || (yj <= y && yi > y))
                            {
                                double xc = cx[i] + (y - yi) / (yj - yi) * (cx[j] - cx[i]);
                                if (x < xc) inside = !inside;
                            }
                        }
                    if (o == 0) acc = inside;
                    else
                        switch (cop[o])
                        {
                            case Op.Combine: acc |= inside; break;
                            case Op.Subtract: acc &= !inside; break;
                            case Op.Intersect: acc &= inside; break;
                            default: acc ^= inside; break;
                        }
                }
                return acc;
            }

            /// <summary>Whether kept piece `b` goes on from kept piece `a` along the same curve the same way.</summary>
            bool Goes(int a, int b) => bk[a] == bk[b] && Math.Abs(b1[a] - b0[b]) < 1e-9 && (b1[a] - b0[a]) * (b1[b] - b0[b]) > 0;

            /// <summary>The pieces kept joined end to end into outlines: from where each ends, the one going on from there turning
            /// furthest toward what they cover (so that an outline meeting itself at a point is two); those that go on along
            /// one curve made one piece, and straight ones going straight on made one.</summary>
            List<List<Piece>> Joined()
            {
                int B = ba.Count;
                var from = new Dictionary<int, List<int>>();
                for (int e = 0; e < B; e++)
                {
                    if (!from.TryGetValue(ba[e], out List<int> list)) from[ba[e]] = list = new List<int>();
                    list.Add(e);
                }
                var used = new bool[B];
                var made = new List<List<Piece>>();
                for (int e0 = 0; e0 < B; e0++)
                {
                    if (used[e0]) continue;
                    used[e0] = true;
                    var loop = new List<int> { e0 };
                    int cur = e0;
                    bool closed = false;
                    for (int guard = 0; guard <= B; guard++)
                    {
                        int v = bb[cur];
                        double back = Math.Atan2(wy[ba[cur]] - wy[v], wx[ba[cur]] - wx[v]);
                        int best = -1;
                        double bestTurn = double.MaxValue;
                        if (from.TryGetValue(v, out List<int> goes))
                            foreach (int c in goes)
                            {
                                if (used[c] && c != e0) continue;
                                double turn = back - Math.Atan2(wy[bb[c]] - wy[v], wx[bb[c]] - wx[v]);
                                while (turn <= 1e-12) turn += 2 * Math.PI;
                                while (turn > 2 * Math.PI) turn -= 2 * Math.PI;
                                if (turn < bestTurn)
                                {
                                    bestTurn = turn;
                                    best = c;
                                }
                            }
                        if (best < 0) break;
                        if (best == e0)
                        {
                            closed = true;
                            break;
                        }
                        used[best] = true;
                        loop.Add(best);
                        cur = best;
                    }
                    if (!closed) continue;
                    int L = loop.Count, start = 0;
                    for (int i = 0; i < L; i++)
                        if (!Goes(loop[(i + L - 1) % L], loop[i]))
                        {
                            start = i;
                            break;
                        }
                    var pieces = new List<Piece>();
                    for (int s = 0; s < L; s++)
                    {
                        int e = loop[(start + s) % L];
                        if (s > 0 && Goes(loop[(start + s - 1) % L], e))
                        {
                            Piece was = pieces[pieces.Count - 1];
                            was.t1 = b1[e];
                            was.v1 = bb[e];
                        }
                        else pieces.Add(new Piece { v0 = ba[e], v1 = bb[e], k = bk[e], t0 = b0[e], t1 = b1[e], straight = Straight(p, bk[e]) });
                    }
                    for (bool again = true; again && pieces.Count > 2;)
                    {
                        again = false;
                        for (int i = 0; i < pieces.Count; i++)
                        {
                            Piece a = pieces[i], b = pieces[(i + 1) % pieces.Count];
                            if (!a.straight || !b.straight) continue;
                            double ax = wx[a.v1] - wx[a.v0], ay = wy[a.v1] - wy[a.v0], bx = wx[b.v1] - wx[b.v0], by = wy[b.v1] - wy[b.v0];
                            double la = Math.Sqrt(ax * ax + ay * ay), lb = Math.Sqrt(bx * bx + by * by);
                            if (ax * bx + ay * by <= 0 || Math.Abs(ax * by - ay * bx) > 1e-6 * la * lb) continue;
                            a.v1 = b.v1;
                            pieces.Remove(b);
                            again = true;
                            break;
                        }
                    }
                    bool curved = false;
                    foreach (Piece pc in pieces) curved |= !pc.straight;
                    if (pieces.Count >= 3 || (pieces.Count == 2 && curved)) made.Add(pieces);
                }
                return made;
            }

            /// <summary>A piece's handles, out of its start and back into its end: none if straight, else those of the part of its
            /// curve it is.</summary>
            void Hands(Piece pc)
            {
                if (pc.straight)
                {
                    pc.outX = pc.outY = pc.inX = pc.inY = 0;
                    return;
                }
                double[] q = Part(CurveAt(pc.k), Math.Min(pc.t0, pc.t1), Math.Max(pc.t0, pc.t1));
                if (pc.t0 > pc.t1)
                {
                    pc.outX = q[4] - q[6];
                    pc.outY = q[5] - q[7];
                    pc.inX = q[2] - q[0];
                    pc.inY = q[3] - q[1];
                }
                else
                {
                    pc.outX = q[2] - q[0];
                    pc.outY = q[3] - q[1];
                    pc.inX = q[4] - q[6];
                    pc.inY = q[5] - q[7];
                }
            }
        }

        /// <summary>A copy of the path with point `k`'s handles taken in: a corner.</summary>
        public static float[] Cornered(float[] p, int k)
        {
            var q = (float[])p.Clone();
            int b = k * Stride;
            q[b + 2] = q[b + 3] = q[b + 4] = q[b + 5] = 0f;
            q[b + 6] = (int)q[b + 6] & ~Smooth;
            return q;
        }

        /// <summary>Whether point `k` has a handle out at all.</summary>
        public static bool Handled(float[] p, int k)
        {
            int b = k * Stride;
            return Math.Abs(p[b + 2]) + Math.Abs(p[b + 3]) + Math.Abs(p[b + 4]) + Math.Abs(p[b + 5]) > 1e-6f;
        }

        // ---- kept as words

        /// <summary>A path as a saved design has it: its numbers, seven to a point, between commas.</summary>
        /// <summary>Words `text` with a new line at each of `at` (letters in it, in order), the spaces either side of it left out:
        /// words set inside a path made words in lines of their own, as they were set (see Along.Broke), as a paint program makes
        /// paragraph type point type (it leaves out what did not fit its box; here that is kept, in lines below).</summary>
        public static string Lined(string text, int[] at)
        {
            if (string.IsNullOrEmpty(text) || at == null || at.Length == 0) return text;
            var s = new System.Text.StringBuilder(text);
            for (int k = at.Length - 1; k >= 0; k--)
            {
                int b = Mathf.Clamp(at[k], 0, s.Length), e = b;
                while (b > 0 && s[b - 1] == ' ') b--;
                while (e < s.Length && s[e] == ' ') e++;
                s.Remove(b, e - b).Insert(b, "\n");
            }
            return s.ToString();
        }

        /// <summary>Point words `g` (a point of theirs `s` points of the flag, aligned `align`) set inside a box round their lines,
        /// as a paint program makes point type paragraph type, so that set in it they are where they were: the box from where the
        /// widest line begins to where it ends (and a little more) and from the first line's capitals' tops to the last line's
        /// foot. Gives its middle from the words' middle, and its width and height (`bw`, `bh`), in the flag's points, unturned.</summary>
        public static Vector2 BoxOf(Glyphs g, float s, int align, out float bw, out float bh)
        {
            bw = (g.end - g.start + 2f) * s;
            bh = (g.h - 2f * Painter.Pad + 2f) * s;
            float x = align < 0 ? (g.start - g.w * 0.5f) * s + bw * 0.5f : align > 0 ? (g.end - g.w * 0.5f) * s - bw * 0.5f
                : (g.start + g.end - g.w) * 0.5f * s;
            return new Vector2(x, (Painter.Pad - g.h * 0.5f) * s + bh * 0.5f);
        }

        /// <summary>Words inside a box `bw` by `bh` (in the flag's points) made point words `g` (a point of theirs `s` points of
        /// the flag, aligned `align`) where they were set in it, its first line's capitals' tops at its top: their middle from
        /// the box's middle, in the flag's points, unturned (BoxOf the other way round).</summary>
        public static Vector2 PointOf(Glyphs g, float s, int align, float bw, float bh)
        {
            float x = align < 0 ? -bw * 0.5f - (g.start - g.w * 0.5f) * s : align > 0 ? bw * 0.5f - (g.end - g.w * 0.5f) * s
                : -(g.start + g.end - g.w) * 0.5f * s;
            return new Vector2(x, -bh * 0.5f - (Painter.Pad - g.h * 0.5f) * s);
        }

        public static string Said(float[] p)
        {
            var s = new System.Text.StringBuilder(p.Length * 7);
            for (int i = 0; i < p.Length; i++)
            {
                if (i > 0) s.Append(',');
                s.Append(i % Stride == 6 ? ((int)p[i]).ToString(CultureInfo.InvariantCulture) : p[i].ToString("0.#####", CultureInfo.InvariantCulture));
            }
            return s.ToString();
        }

        /// <summary>A path as a saved design has it (see Said), or none if it is not whole: each point no further than four times
        /// its box from its middle, its first beginning an outline.</summary>
        public static float[] From(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string[] parts = s.Split(',');
            if (parts.Length < Stride || parts.Length % Stride != 0 || parts.Length > MostEdges * Stride) return null;
            var p = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || float.IsNaN(v) || float.IsInfinity(v)) return null;
                p[i] = i % Stride == 6 ? (int)Mathf.Clamp(v, 0f, 15f) : Mathf.Clamp(v, -4f, 4f);
            }
            p[6] = (int)p[6] | Begins;
            return p;
        }

        // ---- another shape made a path

        /// <summary>A shape's outline as a path's points, as a paint program makes a shape a path: its corners, and its round
        /// parts as arcs (a right angle at most to each curve, as near a circle's as a cubic comes). A box, an oval, a star, a
        /// polygon, a triangle, a diamond, a ring (an outline within an outline: a hole), a cross, a saltire, a crescent, a
        /// chevron, a heart, an arrow and a sun, each as the painter draws it (a ring's outlines where its measure of the oval
        /// between them puts them, through sixteen points each); a path, its own points.</summary>
        public static float[] Of(Layer l)
        {
            if (l.form == Form.Path && Count(l.path) > 0) return l.path;
            float a = Mathf.Clamp(Math.Max(1e-3f, l.w) / Math.Max(1e-3f, l.h), 0.02f, 50f), small = Math.Min(a, 1f);
            var m = new Maker(a);
            switch (l.form)
            {
                case Form.Rectangle:
                {
                    float r = Mathf.Clamp01(l.detail) * small;
                    if (r < 1e-3f)
                    {
                        m.Begin(-a, -1f); m.To(a, -1f); m.To(a, 1f); m.To(-a, 1f);
                        break;
                    }
                    m.Begin(-a + r, -1f);
                    m.To(a - r, -1f);
                    m.Arc(a - r, -1f + r, r, r, -HalfPi, 0f);
                    m.To(a, 1f - r);
                    m.Arc(a - r, 1f - r, r, r, 0f, HalfPi);
                    m.To(-a + r, 1f);
                    m.Arc(-a + r, 1f - r, r, r, HalfPi, Pi);
                    m.To(-a, -1f + r);
                    m.Arc(-a + r, -1f + r, r, r, Pi, Pi + HalfPi);
                    break;
                }
                case Form.Ellipse:
                    m.Oval(0f, 0f, a, 1f);
                    break;
                case Form.Ring:
                {
                    // (as the painter draws it: where its middle oval's measure is half the band's width, outside it and within)
                    float hole = Mathf.Clamp(l.detail, 0.05f, 0.97f), mid = (1f + hole) * 0.5f, band = (1f - hole) * 0.5f * small;
                    m.Around(a * mid, mid, band);
                    m.Around(a * mid, mid, -band);
                    break;
                }
                case Form.Cross:
                {
                    float half = Mathf.Clamp(l.detail, 0.02f, 1f) * small, h1 = Math.Min(half, a), h2 = Math.Min(half, 1f);
                    m.Begin(-h1, -1f); m.To(h1, -1f); m.To(h1, -h2); m.To(a, -h2); m.To(a, h2); m.To(h1, h2);
                    m.To(h1, 1f); m.To(-h1, 1f); m.To(-h1, h2); m.To(-a, h2); m.To(-a, -h2); m.To(-h1, -h2);
                    break;
                }
                case Form.Saltire:
                {
                    // (two bands along the box's diagonals, as wide as the setting, cut off by its sides: where each band's edges
                    // meet the sides, `q` along the top and bottom from the corners and `s` down the sides; and where the bands'
                    // edges cross, `s` over and under the middle and `q` either side of it)
                    float half = Mathf.Clamp(l.detail, 0.02f, 1f) * small, len = (float)Math.Sqrt(a * a + 1f);
                    float q = half * len, s = half * len / a;
                    if (q >= a || s >= 1f) { m.Begin(-a, -1f); m.To(a, -1f); m.To(a, 1f); m.To(-a, 1f); break; }
                    m.Begin(-a, -1f); m.To(-a + q, -1f); m.To(0f, -s); m.To(a - q, -1f);
                    m.To(a, -1f); m.To(a, -1f + s); m.To(q, 0f); m.To(a, 1f - s);
                    m.To(a, 1f); m.To(a - q, 1f); m.To(0f, s); m.To(-a + q, 1f);
                    m.To(-a, 1f); m.To(-a, 1f - s); m.To(-q, 0f); m.To(-a, -1f + s);
                    break;
                }
                case Form.Chevron:
                {
                    // (a band as wide as the setting from the top left corner to the right side's middle and back to the bottom
                    // left corner, cut off by the box: its outer edges meet the top and bottom `q` from the left and the right
                    // side `s` over and under its middle; its inner edges meet the left side `s` from its corners, and each other
                    // `q` from the right)
                    float half = Mathf.Clamp(l.detail, 0.02f, 1f) * small, len = (float)Math.Sqrt(4f * a * a + 1f);
                    float q = half * len, s = half * len / (2f * a);
                    if (q >= 2f * a || s >= 1f) { m.Begin(-a, -1f); m.To(a, -1f); m.To(a, 1f); m.To(-a, 1f); break; }
                    m.Begin(-a, -1f); m.To(-a + q, -1f); m.To(a, -s); m.To(a, s); m.To(-a + q, 1f);
                    m.To(-a, 1f); m.To(-a, 1f - s); m.To(a - q, 0f); m.To(-a, -1f + s);
                    break;
                }
                case Form.Crescent:
                {
                    // (the oval, less an oval within it moved to the right, which pokes out past it: where the two meet, `u`
                    // across and `v` over and under the middle, in parts of the outer's half width; round the outer's left
                    // from the top one to the bottom one, then back round the inner's left)
                    float inner = Mathf.Clamp(l.detail, 0.3f, 0.97f), shift = 1.05f - inner;
                    float u = (1f - inner * inner + shift * shift) / (2f * shift);
                    if (Math.Abs(u) >= 1f) { m.Oval(0f, 0f, a, 1f); break; }
                    float v = (float)Math.Sqrt(1f - u * u);
                    float top = (float)Math.Atan2(-v, u), bottom = (float)Math.Atan2(v, u);
                    float innerBottom = (float)Math.Atan2(v, u - shift), innerTop = (float)Math.Atan2(-v, u - shift);
                    m.Begin(u * a, -v);
                    m.Arc(0f, 0f, a, 1f, top, bottom - TwoPi);
                    m.Arc(shift * a, 0f, inner * a, inner, innerBottom, innerTop + TwoPi);
                    break;
                }
                case Form.Heart:
                {
                    // (as the painter draws it, from its point upwards: straight up each side to the lobes, round each lobe, a
                    // half circle on the square's upper side, to the dip between them; its whole HeartX either way and HeartY
                    // high made the box)
                    float sx = a / HeartX, sy = 2f / HeartY, cy = 1f - 0.75f * sy;
                    m.Begin(0f, 1f);
                    m.To(0.5f * sx, 1f - 0.5f * sy);
                    m.Arc(0.25f * sx, cy, Lobe * sx, Lobe * sy, Pi / 4f, -3f * Pi / 4f);
                    m.Arc(-0.25f * sx, cy, Lobe * sx, Lobe * sy, -Pi / 4f, -5f * Pi / 4f);
                    break;
                }
                case Form.Sun:
                {
                    // (each ray to its tip and back to the disc, then round the disc to the next ray's foot)
                    int n = Math.Max(3, Math.Min(48, l.count));
                    float disc = Mathf.Clamp(l.detail, 0.15f, 0.9f), half = 0.7f * Pi / n;
                    // (where each side of a ray first meets the disc, as an angle from the ray's way: its foot, unless the disc is
                    // so big and the rays so few that the side runs into the disc before it gets there. Seen as a circle, the disc
                    // `disc` round and the ray's tip one out along the way 0: the side from the tip (1, 0) towards the foot, s of
                    // the way, is `disc` from the middle where (tx² + ty²) s² + 2 tx s + 1 - disc² is nothing)
                    float tx = disc * (float)Math.Cos(half) - 1f, ty = disc * (float)Math.Sin(half), dd = tx * tx + ty * ty;
                    float root = tx * tx - dd * (1f - disc * disc);
                    float s0 = root > 0f ? Math.Min(1f, (-tx - (float)Math.Sqrt(root)) / dd) : 1f;
                    half = (float)Math.Atan2(s0 * ty, 1f + s0 * tx);
                    float first = -HalfPi - half;
                    m.Begin(a * disc * (float)Math.Cos(first), disc * (float)Math.Sin(first));
                    for (int i = 0; i < n; i++)
                    {
                        float ray = -HalfPi + i * TwoPi / n;
                        m.To(a * (float)Math.Cos(ray), (float)Math.Sin(ray));
                        m.To(a * disc * (float)Math.Cos(ray + half), disc * (float)Math.Sin(ray + half));
                        m.Arc(0f, 0f, a * disc, disc, ray + half, ray + TwoPi / n - half);
                    }
                    break;
                }
                default:
                {
                    // (a star, a polygon, a triangle, a diamond or an arrow: its corners)
                    if (Painter.Corners(l, a, 1f, out float[] vx, out float[] vy) && vx.Length >= 3)
                    {
                        m.Begin(vx[0], vy[0]);
                        for (int i = 1; i < vx.Length; i++) m.To(vx[i], vy[i]);
                    }
                    else { m.Begin(-a, -1f); m.To(a, -1f); m.To(a, 1f); m.To(-a, 1f); }
                    break;
                }
            }
            return m.Done();
        }

        // (the heart's, as Painter.Shape draws it from its point upwards: how far it reaches each way across, how high, and its
        // lobes' radius)
        const float HeartX = 0.60355339f, HeartY = 1.10355339f, Lobe = 0.35355339f;

        /// <summary>A path being made, in a box `a` either way across (half its width over half its height) and one either way
        /// down from its middle: made the path's own parts when it is done.</summary>
        sealed class Maker
        {
            readonly List<float> p = new List<float>();
            readonly float a;
            int begun = -1;

            public Maker(float a) { this.a = a; }

            int Count => p.Count / Stride;

            /// <summary>An outline begun at (x, y), the last one closed first.</summary>
            public void Begin(float x, float y)
            {
                Close();
                begun = Count;
                Add(x, y, Begins);
            }

            /// <summary>The outline on, straight, to (x, y): nothing if it is there already.</summary>
            public void To(float x, float y)
            {
                int b = (Count - 1) * Stride;
                if (Math.Abs(p[b] - x) < 1e-5f && Math.Abs(p[b + 1] - y) < 1e-5f) return;
                Add(x, y, 0);
            }

            void Add(float x, float y, int kind)
            {
                p.Add(x); p.Add(y); p.Add(0f); p.Add(0f); p.Add(0f); p.Add(0f); p.Add(kind);
            }

            /// <summary>The outline on round an oval about (cx, cy), `rx` by `ry`, from its point at the angle `from` (where the
            /// outline is) to the angle `to` (either way round, down the flag for more), a right angle at most to each curve:
            /// each curve's handles along the oval's way at its ends, 4/3 of the tangent of a quarter of its angle long.</summary>
            public void Arc(float cx, float cy, float rx, float ry, float from, float to)
            {
                int pieces = Math.Max(1, (int)Math.Ceiling(Math.Abs(to - from) / HalfPi - 1e-3f));
                float step = (to - from) / pieces, k = 4f / 3f * (float)Math.Tan(step / 4f);
                for (int i = 0; i < pieces; i++)
                {
                    float t0 = from + i * step, t1 = t0 + step;
                    int b = (Count - 1) * Stride;
                    p[b + 4] = -rx * (float)Math.Sin(t0) * k;
                    p[b + 5] = ry * (float)Math.Cos(t0) * k;
                    Add(cx + rx * (float)Math.Cos(t1), cy + ry * (float)Math.Sin(t1), 0);
                    int e = (Count - 1) * Stride;
                    p[e + 2] = rx * (float)Math.Sin(t1) * k;
                    p[e + 3] = -ry * (float)Math.Cos(t1) * k;
                }
            }

            /// <summary>An outline of its own round the middle where the measure the painter takes of an oval `ra` by `rb` about it
            /// (Painter.Oval: k0 (k0 - 1) / k1, near its edge the distance from it) is `off` (more than nothing: outside it). Along
            /// each way out from the middle that is where r = (1 + off h / g) / g, g and h what k0 and k1 are a step out that way.
            /// Through sixteen of its points, as far apart round it as the oval's own are by their angle θ round (its point there
            /// (ra cos θ, rb sin θ)), from its top round to the right, each curve's handles along it.</summary>
            public void Around(float ra, float rb, float off)
            {
                const int N = 16;
                float step = TwoPi / N, e = 1e-3f;
                for (int i = 0; i <= N; i++)
                {
                    float th = -HalfPi + i * step;
                    Vector2 at = Ringed(ra, rb, off, th);
                    Vector2 d = (Ringed(ra, rb, off, th + e) - Ringed(ra, rb, off, th - e)) * (step / (6f * e));
                    if (i == 0) Begin(at.x, at.y);
                    else
                    {
                        Add(at.x, at.y, 0);
                        int b = (Count - 1) * Stride;
                        p[b + 2] = -d.x;
                        p[b + 3] = -d.y;
                    }
                    if (i < N)
                    {
                        int b = (Count - 1) * Stride;
                        p[b + 4] = d.x;
                        p[b + 5] = d.y;
                    }
                }
            }

            /// <summary>Where an outline Around makes is, on the way out from the middle through the oval's point at the angle
            /// `th` round.</summary>
            static Vector2 Ringed(float ra, float rb, float off, float th)
            {
                double c = Math.Cos(th) * ra, s = Math.Sin(th) * rb, len = Math.Sqrt(c * c + s * s);
                c /= len;
                s /= len;
                double a2 = (double)ra * ra, b2 = (double)rb * rb;
                double g = Math.Sqrt(c * c / a2 + s * s / b2), h = Math.Sqrt(c * c / (a2 * a2) + s * s / (b2 * b2));
                double r = (1.0 + off * h / g) / g;
                return new Vector2((float)(r * c), (float)(r * s));
            }

            /// <summary>A whole oval about (cx, cy), `rx` by `ry`, an outline of its own: from its top, round to the right.</summary>
            public void Oval(float cx, float cy, float rx, float ry)
            {
                Begin(cx, cy - ry);
                Arc(cx, cy, rx, ry, -HalfPi, Pi + HalfPi);
            }

            /// <summary>The outline closed: a last point where it began is that point again, its handle back taken by it.</summary>
            void Close()
            {
                if (begun < 0 || Count - begun < 2) return;
                int f = begun * Stride, l = (Count - 1) * Stride;
                if (Math.Abs(p[f] - p[l]) >= 1e-5f || Math.Abs(p[f + 1] - p[l + 1]) >= 1e-5f) return;
                p[f + 2] = p[l + 2];
                p[f + 3] = p[l + 3];
                p.RemoveRange(l, Stride);
            }

            /// <summary>The path in its own parts (across in parts of half its width), each point smooth whose handles both lie
            /// out, in a line, either way.</summary>
            public float[] Done()
            {
                Close();
                float[] q = p.ToArray();
                for (int k = 0; k < q.Length / Stride; k++)
                {
                    int b = k * Stride;
                    q[b] /= a; q[b + 2] /= a; q[b + 4] /= a;
                    float ix = q[b + 2], iy = q[b + 3], ox = q[b + 4], oy = q[b + 5];
                    float li = (float)Math.Sqrt(ix * ix + iy * iy), lo = (float)Math.Sqrt(ox * ox + oy * oy);
                    if (li > 1e-5f && lo > 1e-5f && (ix * ox + iy * oy) / (li * lo) < -0.9998f) q[b + 6] = (int)q[b + 6] | Smooth;
                }
                if (q.Length > 0) q[6] = (int)q[6] | Begins;
                return q;
            }
        }

        // ---- the painter's

        // (the outlines made ready on each thread, the last few: the painter paints a layer several times a stroke, its shadow
        // and the rest each again)
        [ThreadStatic] static List<Field> kept;

        /// <summary>A path layer's outlines made ready to measure from, `hw` by `hh` (half its width and height), each point's
        /// distance from them true out to `reach`: the one kept on this thread if it is the same, else made and kept. None if it
        /// has no path.</summary>
        public static Field FieldOf(Layer l, float hw, float hh, float reach)
        {
            float[] p = l.path;
            if (Count(p) == 0) return null;
            if (kept == null) kept = new List<Field>(4);
            for (int i = 0; i < kept.Count; i++)
                if (kept[i].Same(p, hw, hh, reach)) return kept[i];
            var f = new Field(p, hw, hh, reach);
            if (kept.Count >= 4) kept.RemoveAt(0);
            kept.Add(f);
            return f;
        }

        /// <summary>
        /// A path's outlines made ready to measure each point's distance from, as the painter measures a shape's (less than
        /// nothing within it): its curves as short straight edges, in the layer's own points; and over them a grid of squares,
        /// each with the edges that come within `reach` of it (a point's distance found among those alone: further, it is only
        /// further than that) and each of its rows with the edges that cross it (whether a point is within found from those
        /// alone: a line from it across its row crosses no other).
        /// </summary>
        public sealed class Field
        {
            readonly float[] ax, ay, bx, by;      // (each edge, from one end to the other)
            readonly int[] near, nearAt;          // (each square's edges: near[nearAt[s]] to near[nearAt[s + 1] - 1])
            readonly int[] cross, crossAt;        // (each row's, so)
            readonly float gx, gy, side, reach;
            readonly int cols, rows;
            // (what it was made from, to know it again)
            readonly float[] path;
            readonly float hw, hh;
            // (with outlines that meet those before them other than as holes: how each meets them, see Meets; each edge's outline;
            // those that keep only where they overlap; and room to measure a point from each, on the one thread that made it)
            readonly int[] ops, of, intersects, seen, touched;
            readonly float[] best2;
            readonly bool[] within;
            int stamp;

            public Field(float[] path, float hw, float hh, float reach)
            {
                this.path = (float[])path.Clone();
                this.hw = hw; this.hh = hh; this.reach = reach;
                var xs = new List<float>();
                var ys = new List<float>();
                var starts = new List<int>();
                Flatten(path, hw, hh, 0.15f, xs, ys, starts);
                var e = new List<int>();
                var whose = new List<int>();
                for (int c = 0; c + 1 < starts.Count; c++)
                {
                    int s = starts[c], m = starts[c + 1] - s;
                    if (m < 2 || Flat(xs, ys, s, m)) continue;
                    for (int i = 0; i < m; i++) { e.Add(s + i); e.Add(s + (i + 1) % m); whose.Add(c); }
                }
                ops = Meets(path, xs, ys, starts);
                if (ops != null)
                {
                    of = whose.ToArray();
                    var keeping = new List<int>();
                    for (int c = 0; c < ops.Length; c++) if (ops[c] == (int)Op.Intersect) keeping.Add(c);
                    intersects = keeping.ToArray();
                    seen = new int[ops.Length];
                    touched = new int[ops.Length];
                    best2 = new float[ops.Length];
                    within = new bool[ops.Length];
                }
                int n = e.Count / 2;
                ax = new float[n]; ay = new float[n]; bx = new float[n]; by = new float[n];
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                for (int i = 0; i < n; i++)
                {
                    ax[i] = xs[e[2 * i]]; ay[i] = ys[e[2 * i]]; bx[i] = xs[e[2 * i + 1]]; by[i] = ys[e[2 * i + 1]];
                    minX = Math.Min(minX, Math.Min(ax[i], bx[i])); maxX = Math.Max(maxX, Math.Max(ax[i], bx[i]));
                    minY = Math.Min(minY, Math.Min(ay[i], by[i])); maxY = Math.Max(maxY, Math.Max(ay[i], by[i]));
                }
                if (n == 0)
                {
                    near = nearAt = cross = crossAt = new int[1];
                    return;
                }
                // (squares no smaller than four points, and no more than 64 to the grid's longer way)
                gx = minX - reach - 1f;
                gy = minY - reach - 1f;
                float wide = maxX - minX + 2f * reach + 2f, high = maxY - minY + 2f * reach + 2f;
                side = Math.Max(4f, Math.Max(wide, high) / 64f);
                cols = Math.Max(1, (int)Math.Ceiling(wide / side));
                rows = Math.Max(1, (int)Math.Ceiling(high / side));
                var lists = new List<int>[cols * rows];
                var last = new int[cols * rows];
                for (int s = 0; s < last.Length; s++) last[s] = -1;
                // (each edge's squares: those round each of points along it half a square apart, as far as `reach` and half a
                // square more, so that any square with a point within `reach` of the edge is among them)
                float out1 = reach + side * 0.5f;
                for (int i = 0; i < n; i++)
                {
                    float len = (float)Math.Sqrt((bx[i] - ax[i]) * (bx[i] - ax[i]) + (by[i] - ay[i]) * (by[i] - ay[i]));
                    int steps = Math.Max(1, (int)Math.Ceiling(len / (side * 0.5f)));
                    for (int t = 0; t <= steps; t++)
                    {
                        float px = ax[i] + (bx[i] - ax[i]) * t / steps, py = ay[i] + (by[i] - ay[i]) * t / steps;
                        int c0 = Math.Max(0, (int)((px - out1 - gx) / side)), c1 = Math.Min(cols - 1, (int)((px + out1 - gx) / side));
                        int r0 = Math.Max(0, (int)((py - out1 - gy) / side)), r1 = Math.Min(rows - 1, (int)((py + out1 - gy) / side));
                        for (int r = r0; r <= r1; r++)
                            for (int c = c0; c <= c1; c++)
                            {
                                int sq = r * cols + c;
                                if (last[sq] == i) continue;
                                last[sq] = i;
                                if (lists[sq] == null) lists[sq] = new List<int>(4);
                                lists[sq].Add(i);
                            }
                    }
                }
                nearAt = new int[cols * rows + 1];
                int total = 0;
                for (int s = 0; s < lists.Length; s++) { nearAt[s] = total; if (lists[s] != null) total += lists[s].Count; }
                nearAt[lists.Length] = total;
                near = new int[total];
                for (int s = 0; s < lists.Length; s++) if (lists[s] != null) lists[s].CopyTo(near, nearAt[s]);
                // (each row's edges: those whose ends lie either side of some of it)
                var rowLists = new List<int>[rows];
                for (int i = 0; i < n; i++)
                {
                    int r0 = Math.Max(0, (int)((Math.Min(ay[i], by[i]) - gy) / side)), r1 = Math.Min(rows - 1, (int)((Math.Max(ay[i], by[i]) - gy) / side));
                    for (int r = r0; r <= r1; r++)
                    {
                        if (rowLists[r] == null) rowLists[r] = new List<int>(4);
                        rowLists[r].Add(i);
                    }
                }
                crossAt = new int[rows + 1];
                total = 0;
                for (int r = 0; r < rows; r++) { crossAt[r] = total; if (rowLists[r] != null) total += rowLists[r].Count; }
                crossAt[rows] = total;
                cross = new int[total];
                for (int r = 0; r < rows; r++) if (rowLists[r] != null) rowLists[r].CopyTo(cross, crossAt[r]);
            }

            /// <summary>Whether an outline's corners (`m` of them from `s`) all lie within about a third of a point of a line
            /// through two of them, or within half a point of its first: no more than a line, it covers nothing, as a paint program
            /// fills one, and is left out (its edges, there and back along it, would draw a hairline either side of them; whether a
            /// point is within the rest it never changes, a line from the point crossing it as often one way as the other).</summary>
            internal static bool Flat(List<float> xs, List<float> ys, int s, int m)
            {
                float x0 = xs[s], y0 = ys[s], far = 0f;
                int at = s;
                for (int i = s + 1; i < s + m; i++)
                {
                    float d = (xs[i] - x0) * (xs[i] - x0) + (ys[i] - y0) * (ys[i] - y0);
                    if (d > far) { far = d; at = i; }
                }
                if (far < 0.25f) return true;
                float len = (float)Math.Sqrt(far), ux = (xs[at] - x0) / len, uy = (ys[at] - y0) / len;
                for (int i = s + 1; i < s + m; i++)
                    if (Math.Abs((xs[i] - x0) * uy - (ys[i] - y0) * ux) > 0.35f) return false;
                return true;
            }

            /// <summary>Whether this is the path made ready at this size and reach.</summary>
            public bool Same(float[] path, float hw, float hh, float reach)
            {
                if (hw != this.hw || hh != this.hh || reach != this.reach || path.Length != this.path.Length) return false;
                for (int i = 0; i < path.Length; i++) if (path[i] != this.path[i]) return false;
                return true;
            }

            /// <summary>How far a point (in the layer's own points, from its middle) is from the outlines, less than nothing within
            /// them; no more than a point past `reach` either way, past that.</summary>
            public float Distance(float x, float y)
            {
                float far = reach + 1f;
                if (cols == 0) return far;
                int c = (int)Math.Floor((x - gx) / side), r = (int)Math.Floor((y - gy) / side);
                if (c < 0 || r < 0 || c >= cols || r >= rows) return far;
                if (ops != null) return Met(x, y, r * cols + c, r, far);
                float best = far * far;
                int s = r * cols + c;
                for (int k = nearAt[s], end = nearAt[s + 1]; k < end; k++)
                {
                    int i = near[k];
                    float ex = bx[i] - ax[i], ey = by[i] - ay[i], wx = x - ax[i], wy = y - ay[i];
                    float ee = ex * ex + ey * ey;
                    float t = ee > 1e-12f ? Math.Max(0f, Math.Min(1f, (wx * ex + wy * ey) / ee)) : 0f;
                    float dx = wx - ex * t, dy = wy - ey * t, d = dx * dx + dy * dy;
                    if (d < best) best = d;
                }
                bool inside = false;
                for (int k = crossAt[r], end = crossAt[r + 1]; k < end; k++)
                {
                    int i = cross[k];
                    float y0 = ay[i], y1 = by[i];
                    if ((y0 <= y) == (y1 <= y)) continue;
                    if (x < ax[i] + (y - y0) * (bx[i] - ax[i]) / (y1 - y0)) inside = !inside;
                }
                float dist = (float)Math.Sqrt(best);
                return inside ? -dist : dist;
            }

            /// <summary>Distance with outlines that meet those before them other than as holes (see Meets), square `s` and row `r`
            /// of the grid: the point's distance from each outline alone (less than nothing within it, by its own crossings), put
            /// together in turn with what those before it make, as it meets them: added, the nearer of the two; taken away, the
            /// further of what is before and the outline's inside out; kept only where they overlap, the further; a hole where
            /// they overlap, the nearer edge, within one but not both. An outline with no edge near the point nor across its row to
            /// its right is far outside it, and changes nothing unless it keeps only where it overlaps: then nothing before it is
            /// left.</summary>
            float Met(float x, float y, int s, int r, float far)
            {
                if (++stamp == int.MaxValue)
                {
                    Array.Clear(seen, 0, seen.Length);
                    stamp = 1;
                }
                int count = 0;
                float far2 = far * far;
                for (int k = nearAt[s], end = nearAt[s + 1]; k < end; k++)
                {
                    int i = near[k], o = of[i];
                    if (seen[o] != stamp) { seen[o] = stamp; best2[o] = far2; within[o] = false; touched[count++] = o; }
                    float ex = bx[i] - ax[i], ey = by[i] - ay[i], wx = x - ax[i], wy = y - ay[i];
                    float ee = ex * ex + ey * ey;
                    float t = ee > 1e-12f ? Math.Max(0f, Math.Min(1f, (wx * ex + wy * ey) / ee)) : 0f;
                    float dx = wx - ex * t, dy = wy - ey * t, d = dx * dx + dy * dy;
                    if (d < best2[o]) best2[o] = d;
                }
                for (int k = crossAt[r], end = crossAt[r + 1]; k < end; k++)
                {
                    int i = cross[k];
                    float y0 = ay[i], y1 = by[i];
                    if ((y0 <= y) == (y1 <= y) || x >= ax[i] + (y - y0) * (bx[i] - ax[i]) / (y1 - y0)) continue;
                    int o = of[i];
                    if (seen[o] != stamp) { seen[o] = stamp; best2[o] = far2; within[o] = false; touched[count++] = o; }
                    within[o] = !within[o];
                }
                // (in the order they were drawn, from just after the last one far from it that keeps only where it overlaps)
                for (int a = 1; a < count; a++)
                {
                    int t = touched[a], b = a - 1;
                    while (b >= 0 && touched[b] > t) { touched[b + 1] = touched[b]; b--; }
                    touched[b + 1] = t;
                }
                int from = -1;
                for (int q = intersects.Length - 1; q >= 0; q--)
                    if (seen[intersects[q]] != stamp) { from = intersects[q]; break; }
                float acc = far;
                for (int a = 0; a < count; a++)
                {
                    int o = touched[a];
                    if (o <= from) continue;
                    float d = (float)Math.Sqrt(best2[o]);
                    if (within[o]) d = -d;
                    switch ((Op)ops[o])
                    {
                        case Op.Combine: acc = Math.Min(acc, d); break;
                        case Op.Subtract: acc = Math.Max(acc, -d); break;
                        case Op.Intersect: acc = Math.Max(acc, d); break;
                        default: acc = Math.Max(Math.Min(acc, d), -Math.Max(acc, d)); break;
                    }
                }
                return acc;
            }
        }
    }
}
