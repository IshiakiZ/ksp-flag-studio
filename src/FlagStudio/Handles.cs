using System;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// A paint program's free transform, on the move tool: a box round the chosen layer (round what is painted, for a paint
    /// layer), eight handles on it to size the layer by (its corners and its sides' middles), and the room just outside its
    /// corners to turn it by. A corner keeps the layer's shape unless Shift is held, a side's middle sizes it one way, and the
    /// far corner or side stays where it is (or, with Alt, the box's middle). It turns about the box's middle, by fifteen
    /// degrees at a time with Shift. With Ctrl, a side's middle slants it instead, as a paint program's skew: that side slides
    /// along itself, the side across from it (or, with Alt, the box's middle) staying, and the box drawn slanted as the layer
    /// is. A round knob over the top's middle bends a shape, words or a picture into an arc, as a paint program's arc warp:
    /// dragged up, its middle stands that much further over its ends (down, under them), as far as a half circle. With Ctrl,
    /// a corner of a shape, words or a picture distorts it, as a paint program's distort: that corner alone goes where it is
    /// taken (with Alt as well, its perspective: the corner at the other end of the side it went along goes as far the other
    /// way). A shape, words or a picture warped by its own grid (see Warps) has the grid's sixteen points in place of the
    /// box's eight handles, as a paint program's warp has: each goes where it is taken, the layer drawn smoothly through them.
    /// Nothing is painted again: the layer's place, size, turn, slants, bend, corners and grid change, as its sliders change
    /// them. All in the flag's points as it is drawn (`flag`: its top left and its size), down the screen for more.
    /// </summary>
    static class Handles
    {
        /// <summary>No handle. The corners (top left, top right, bottom right, bottom left) are 0 to 3, the sides' middles (top,
        /// right, bottom, left) 4 to 7, turning is 8, the knob that bends it 9, and a warp's grid's points 10 to 25 (Grid0 and
        /// on: its rows from the top, each from the left).</summary>
        public const int None = -1, Turn = 8, Bend = 9, Grid0 = 10;

        /// <summary>A layer's place, size, turn, slants, bend, pins and warp's grid, as a drag began (its pins and grid as they
        /// were: a layer's are never changed where they lie).</summary>
        public struct Was { public float x, y, w, h, turn, slant, slantDown, bend, wordSize; public float[] pin, grid; }

        public static Was Keep(Layer l) => new Was { x = l.x, y = l.y, w = l.w, h = l.h, turn = l.turn, slant = l.slant, slantDown = l.slantDown,
            bend = l.bend, wordSize = l.wordSize, pin = l.pin, grid = l.grid };

        /// <summary>Whether the layer has handles: all but an adjustment layer, which has no box.</summary>
        public static bool Has(Layer l) => l != null && l.kind != Kind.Adjust;

        /// <summary>Whether the layer has the knob that bends it: a shape, words or a picture (as its row "Bent"; not a group,
        /// whose layers are carried by its box, sized and turned, never bent, slanted nor distorted).</summary>
        public static bool Bends(Layer l) => Has(l) && l.kind != Kind.Paint && l.kind != Kind.Group && !l.Along;   // (nor words along a path: set on it as it runs)

        /// <summary>Whether the layer has a warp's grid to drag: a shape, words or a picture warped by its own grid (its points
        /// where they began, to begin), as a paint program's custom warp.</summary>
        public static bool Grids(Layer l) => Bends(l) && l.warp == Warps.Style.Grid;

        /// <summary>The layer's warp's grid's sixteen points (its rows from the top, each from the left), on the flag as drawn.</summary>
        public static Vector2[] GridPoints(Layer l, Rect flag)
        {
            Was now = Keep(l);
            Frame(l, flag, now, out Vector2 c, out float cos, out float sin, out _);
            Half(l, now.w, now.h, flag.height, out float hw, out float hh);
            Painter.Warp wp = WarpOf(l, flag, now);
            float bend = Painter.Bent(l) ? now.bend : 0f;
            var q = new Vector2[16];
            for (int k = 0; k < 16; k++) q[k] = Drawn(c, cos, sin, wp, bend, hw, Warps.Point(now.grid, k, hw, hh));
            return q;
        }

        /// <summary>A layer's width over its height, as its box is drawn (words: as their letters are set).</summary>
        public static float Aspect(Layer l)
        {
            Half(l, l.w, l.h, 320f, out float hw, out float hh);
            return hw / hh;
        }

        /// <summary>Where the point of a layer's own box `s` across and `t` down (0 to 1 each) is drawn, warped, bent, slanted
        /// or distorted and turned, on the flag as drawn.</summary>
        public static Func<float, float, Vector2> Drawing(Layer l, Rect flag)
        {
            Was now = Keep(l);
            Frame(l, flag, now, out Vector2 c, out float cos, out float sin, out _);
            Half(l, now.w, now.h, flag.height, out float hw, out float hh);
            Painter.Warp wp = WarpOf(l, flag, now);
            float bend = Painter.Bent(l) ? now.bend : 0f;
            float[] grid = Warps.Of(l, hw, hh);
            return (s, t) => Drawn(c, cos, sin, wp, bend, hw, Warps.At(grid, hw, hh, s, t));
        }

        /// <summary>A layer's own point, warped already (from its middle), where it is drawn: bent, slanted or distorted, and
        /// turned about its middle `c` on the flag as drawn.</summary>
        static Vector2 Drawn(Vector2 c, float cos, float sin, Painter.Warp wp, float bend, float hw, Vector2 p)
        {
            Painter.Bend(bend, hw, ref p.x, ref p.y);
            return c + Turned(wp.Map(p), cos, sin);
        }

        /// <summary>How far over its box's top the knob stands, the layer straight (in the flag's points as drawn).</summary>
        const float KnobOver = 18f;

        /// <summary>Where the knob that bends the layer is, on the flag as drawn: over its box's top middle, and further over by
        /// as far as its bend stands its middle over its ends (nearer, or under, bent the other way).</summary>
        public static Vector2 Knob(Layer l, Rect flag)
        {
            Was now = Keep(l);
            Frame(l, flag, now, out Vector2 c, out float cos, out float sin, out Rect p);
            Painter.Warp wp = WarpOf(l, flag, now);
            Half(l, now.w, now.h, flag.height, out float hw, out _);
            float over = KnobOver + Rise(now.bend, hw);
            var k = new Vector2(p.x + p.width * 0.5f, p.yMin - over);
            if (!wp.pinned || wp.Ahead(k) > 0.25) return c + Turned(wp.Map(k), cos, sin);
            // (distorted so that over its top is all but out of sight: as far over its top's middle as drawn, away from its middle)
            Vector2 top = wp.Map(new Vector2(k.x, p.yMin)), way = top - wp.Map(p.center);
            return c + Turned(top + (way.sqrMagnitude > 1e-6f ? way.normalized : new Vector2(0f, -1f)) * over, cos, sin);
        }

        /// <summary>How far a layer bent so stands its middle over its ends (`hw` its half width; less than nothing, under them):
        /// its middle line an arc of a circle as long as the layer is wide.</summary>
        public static float Rise(float bend, float hw)
        {
            float b = Mathf.Clamp(bend, -1f, 1f);
            if (Math.Abs(b) < 0.005f) return 0f;
            double t = Math.Abs(b) * Math.PI * 0.5;          // (half the angle the arc goes round: a half circle's, a right angle)
            return (float)(Math.Sign(b) * hw * (1.0 - Math.Cos(t)) / t);
        }

        /// <summary>The bend that stands a layer's middle `rise` over its ends (Rise undone), as far as a half circle.</summary>
        public static float BendFor(float rise, float hw)
        {
            if (hw <= 0f || rise == 0f) return 0f;
            double want = Math.Min(Math.Abs(rise) / hw, 2.0 / Math.PI), lo = 0.0, hi = Math.PI * 0.5;
            for (int i = 0; i < 40; i++)
            {
                double t = (lo + hi) * 0.5;
                if ((1.0 - Math.Cos(t)) / t < want) lo = t; else hi = t;
            }
            return (float)(Math.Sign(rise) * (lo + hi) / Math.PI);
        }

        static Layer partOf;
        static int partVersion = -1;
        static Color32[] partPixels;
        static Rect part;

        /// <summary>The part of a layer's own box the handles go round, from -0.5 to 0.5 across and down: what is painted of a paint
        /// layer (all of it, if nothing is), all of any other.</summary>
        public static Rect Part(Layer l)
        {
            var all = new Rect(-0.5f, -0.5f, 1f, 1f);
            Color32[] px = l.pixels;
            if (l.kind != Kind.Paint || px == null || l.pw <= 0 || l.ph <= 0 || px.Length != l.pw * l.ph) return all;
            if (l == partOf && l.version == partVersion && px == partPixels) return part;
            int x0 = l.pw, y0 = l.ph, x1 = -1, y1 = -1;
            for (int y = 0; y < l.ph; y++)
            {
                int row = y * l.pw, first = -1, last = -1;
                for (int x = 0; x < l.pw; x++)
                    if (px[row + x].a != 0) { first = x; break; }
                if (first < 0) continue;
                for (int x = l.pw - 1; x >= first; x--)
                    if (px[row + x].a != 0) { last = x; break; }
                if (first < x0) x0 = first;
                if (last > x1) x1 = last;
                if (y < y0) y0 = y;
                y1 = y;
            }
            part = x1 < 0 ? all : new Rect((float)x0 / l.pw - 0.5f, (float)y0 / l.ph - 0.5f, (float)(x1 + 1 - x0) / l.pw, (float)(y1 + 1 - y0) / l.ph);
            partOf = l;
            partVersion = l.version;
            partPixels = px;
            return part;
        }

        /// <summary>The handles' places (the corners, then the sides' middles) on the flag as drawn.</summary>
        public static Vector2[] Points(Layer l, Rect flag)
        {
            Was now = Keep(l);
            Frame(l, flag, now, out Vector2 c, out float cos, out float sin, out Rect p);
            Painter.Warp wp = WarpOf(l, flag, now);
            Vector2[] q = Spots(p);
            for (int k = 0; k < q.Length; k++) q[k] = c + Turned(wp.Map(q[k]), cos, sin);
            return q;
        }

        /// <summary>The handle at `at` (within `near` points of it, along the layer's own sides), or Turn just outside a corner
        /// (within three times that of it), or None.</summary>
        public static int Hit(Layer l, Rect flag, Vector2 at, float near)
        {
            if (!Has(l)) return None;
            Was now = Keep(l);
            Frame(l, flag, now, out Vector2 c, out float cos, out float sin, out Rect p);
            Painter.Warp wp = WarpOf(l, flag, now);
            // (the handles where they are drawn, slanted and distorted, the pointer among them; inside the box, as the layer's own)
            Vector2[] q = Spots(p);
            for (int k = 0; k < q.Length; k++) q[k] = wp.Map(q[k]);
            Vector2 a = Turned(at - c, cos, -sin);
            // (warped by its grid: the grid's points, the nearest, in place of the box's handles)
            bool grids = Grids(l);
            if (grids)
            {
                Vector2[] g = GridPoints(l, flag);
                int nearest = None;
                float nearestD = near;
                for (int k = 0; k < 16; k++)
                {
                    float d = Math.Max(Math.Abs(at.x - g[k].x), Math.Abs(at.y - g[k].y));
                    if (d <= nearestD) { nearest = Grid0 + k; nearestD = d; }
                }
                if (nearest != None) return nearest;
            }
            // (the corners first, then the sides' middles: on a small box they lie close)
            for (int pass = 0; pass < (grids ? 0 : 2); pass++)
            {
                int best = None;
                float bestD = near;
                for (int k = pass * 4; k < pass * 4 + 4; k++)
                {
                    float d = Math.Max(Math.Abs(a.x - q[k].x), Math.Abs(a.y - q[k].y));
                    if (d <= bestD) { best = k; bestD = d; }
                }
                if (best != None) return best;
            }
            // (the knob that bends it, over its top's middle)
            if (Bends(l) && Vector2.Distance(at, Knob(l, flag)) <= near * 1.5f) return Bend;
            if (wp.Unmap(a, out Vector2 back) && p.Contains(back)) return None;
            for (int k = 0; k < 4; k++)
                if (Vector2.Distance(a, q[k]) <= near * 3f) return Turn;
            return None;
        }

        /// <summary>The layer sized or turned by a handle dragged from `from` to `to` (on the flag as drawn), from how it was as the
        /// drag began: with `free` (Shift) a corner sizes it either way alone, or it turns by fifteen degrees at a time; with
        /// `middle` (Alt) it is sized about its box's middle; with `slant` (Ctrl) a side's middle slants it instead (see Slant), and
        /// a corner of a shape, words or a picture distorts it (see Distort).</summary>
        public static void Drag(Layer l, Rect flag, int handle, Was was, Vector2 from, Vector2 to, bool free, bool middle, bool slant = false)
        {
            if (!Has(l) || handle == None || (handle == Bend && !Bends(l))) return;
            if (handle >= Grid0)
            {
                if (handle < Grid0 + 16 && Grids(l)) GridDrag(l, flag, handle - Grid0, was, from, to);
                return;
            }
            if (l.kind == Kind.Group) slant = false;
            Frame(l, flag, was, out Vector2 c, out float cos, out float sin, out Rect p);
            if (handle == Bend)
            {
                // (the knob dragged along the layer's own way up, as its slants take that way: its middle so much further over its
                // ends, or under them; distorted, along the way the knob goes as it is bent, as far as the pointer went that way;
                // with Shift, by tenths)
                Half(l, was.w, was.h, flag.height, out float bhw, out _);
                Painter.Warp bw = WarpOf(l, flag, was);
                float lift;
                if (bw.pinned)
                {
                    var bk = new Vector2(p.x + p.width * 0.5f, p.yMin - KnobOver - Rise(was.bend, bhw));
                    Vector2 way;
                    if (bw.Ahead(bk) > 0.25) way = bw.Map(bk + new Vector2(0f, -1f)) - bw.Map(bk);
                    else
                    {
                        // (the knob drawn over its top's middle, away from its middle, as Knob puts it: a point that way a point)
                        Vector2 up = bw.Map(new Vector2(bk.x, p.yMin)) - bw.Map(p.center);
                        way = up.sqrMagnitude > 1e-6f ? up.normalized : new Vector2(0f, -1f);
                    }
                    lift = way.sqrMagnitude > 1e-6f ? Vector2.Dot(Turned(to - from, cos, -sin), way) / way.sqrMagnitude : 0f;
                }
                else
                {
                    Shears(was, out float bx, out float by);
                    float f = 1f - bx * by;
                    if (Math.Abs(f) < 0.2f) f = f < 0f ? -0.2f : 0.2f;
                    lift = -Turned(to - from, cos, -sin).y / f;
                }
                float bend = BendFor(Rise(was.bend, bhw) + lift, bhw);
                if (free) bend = Mathf.Round(bend * 10f) / 10f;
                l.bend = Mathf.Clamp(bend, -1f, 1f);
                return;
            }
            if (handle == Turn)
            {
                Vector2 pivot = Pivot(l, flag, was);
                float by = (Mathf.Atan2(to.y - pivot.y, to.x - pivot.x) - Mathf.Atan2(from.y - pivot.y, from.x - pivot.x)) * Mathf.Rad2Deg;
                float turn = Around(was.turn + by);
                if (free) turn = Around(Mathf.Round(turn / 15f) * 15f);
                float d = (turn - was.turn) * Mathf.Deg2Rad;
                l.turn = turn;
                Place(l, flag, pivot + Turned(c - pivot, Mathf.Cos(d), Mathf.Sin(d)));
                return;
            }
            Vector2[] q = Spots(p);
            Vector2 grip = q[handle];
            Vector2 anchor = middle ? p.center : q[handle < 4 ? (handle + 2) % 4 : 4 + (handle - 2) % 4];
            Shears(was, out float kx, out float ky);
            Vector2 drag = Turned(to - from, cos, -sin);
            Painter.Warp wp = WarpOf(l, flag, was);
            if (slant && handle < 4 && Bends(l))
            {
                Distort(l, flag, handle, was, drag, middle);
                return;
            }
            if (slant && handle >= 4)
            {
                Slant(l, flag, handle, was, c, cos, sin, grip, anchor, drag, kx, ky);
                if (wp.pinned) Stay(l, flag, wp.Map(anchor), anchor, c, cos, sin);
                return;
            }
            // (sized: its slants as they were, the pointer's way taken back into the layer's own, through its distortion if it has
            // one)
            l.slant = was.slant;
            l.slantDown = was.slantDown;
            Vector2 moved = grip + Unslanted(drag, kx, ky);
            if (wp.pinned && !wp.Unmap(wp.Map(grip) + drag, out moved)) return;
            bool across = handle != 4 && handle != 6, down = handle != 5 && handle != 7;
            float sx = across ? Ratio(moved.x - anchor.x, grip.x - anchor.x) : 1f;
            float sy = down ? Ratio(moved.y - anchor.y, grip.y - anchor.y) : 1f;
            bool words = l.kind == Kind.Text && !l.Along, even = words || l.kind == Kind.Group;
            // (never turned inside out, nor smaller than two points)
            float leastX = 2f / Math.Max(2f, p.width), leastY = 2f / Math.Max(2f, p.height);
            if ((handle < 4 && !free) || even)
            {
                // (a corner keeps the shape: as far out along the line from the anchor through the corner as the pointer is; words
                // always keep theirs, a side's middle sizing them both ways, and a group its, its layers sized as much both ways)
                float s;
                if (handle < 4)
                {
                    Vector2 line = grip - anchor;
                    s = line.sqrMagnitude > 1e-6f ? Vector2.Dot(moved - anchor, line) / line.sqrMagnitude : 1f;
                }
                else s = across ? sx : sy;
                s = Math.Max(s, Math.Max(leastX, leastY));
                sx = sy = s;
            }
            else
            {
                sx = Math.Max(sx, leastX);
                sy = Math.Max(sy, leastY);
            }
            // (the anchor stays: the layer's middle goes to where the anchor's scaling takes it)
            Vector2 nc = c + Turned(Slanted(new Vector2(anchor.x * (1f - sx), anchor.y * (1f - sy)), kx, ky), cos, sin);
            if (words) l.h = Mathf.Clamp(was.h * sy, 0.004f, 4f);
            else
            {
                l.w = Mathf.Clamp(was.w * sx, 0.002f, 8f);
                l.h = Mathf.Clamp(was.h * sy, 0.002f, 8f);
            }
            Place(l, flag, nc);
            // (distorted, the anchor kept where it was drawn: the pins grew with the box)
            if (wp.pinned) Stay(l, flag, wp.Map(anchor), new Vector2(anchor.x * sx, anchor.y * sy), c, cos, sin);
        }

        /// <summary>Ctrl on a side's middle, as a paint program's skew: that side slid along itself (the top or the bottom across,
        /// the left or the right side down) as far as the pointer has gone that way, the side across from it (or, with Alt, the
        /// box's middle) staying where it was; never more than 70 degrees either way. The other slant, the size and the turn as
        /// they were. (`grip` and `anchor` in the layer's own points, `drag` the pointer's way in its points as it is turned.)</summary>
        static void Slant(Layer l, Rect flag, int handle, Was was, Vector2 c, float cos, float sin, Vector2 grip, Vector2 anchor, Vector2 drag,
            float kx, float ky)
        {
            const float Most = 2.7474774f;   // (the tangent of 70 degrees)
            l.w = was.w; l.h = was.h; l.turn = was.turn;
            l.slant = was.slant; l.slantDown = was.slantDown;
            Vector2 shift;
            if (handle == 4 || handle == 6)
            {
                // (across, as the slant across alone takes them: the slant down comes after, the same for both)
                float span = anchor.y - grip.y;
                if (Math.Abs(span) < 1f) { Place(l, flag, c); return; }
                float nx = Mathf.Clamp(kx + drag.x / span, -Most, Most);
                l.slant = Mathf.Atan(nx) * Mathf.Rad2Deg;
                shift = Slanted(new Vector2((nx - kx) * anchor.y, 0f), 0f, ky);
            }
            else
            {
                // (down: the grip's and the anchor's places across, as the slant across takes them)
                float gx = grip.x - kx * grip.y, ax = anchor.x - kx * anchor.y;
                float span = gx - ax;
                if (Math.Abs(span) < 1f) { Place(l, flag, c); return; }
                float ny = Mathf.Clamp(ky + drag.y / span, -Most, Most);
                l.slantDown = Mathf.Atan(ny) * Mathf.Rad2Deg;
                shift = new Vector2(0f, -(ny - ky) * ax);
            }
            Place(l, flag, c + Turned(shift, cos, sin));
        }

        /// <summary>Ctrl on a corner of a shape, words or a picture, as a paint program's distort: that corner moved as far as the
        /// pointer went, the others staying; with `perspective` (Alt) as well, along the side it went more along, the corner at
        /// that side's other end moved as far the other way. Never folded over itself: a corner taken so far stays where it last
        /// was not. Its place, size, turn and slants as they were. (`drag` the pointer's way as the layer is turned.)</summary>
        static void Distort(Layer l, Rect flag, int handle, Was was, Vector2 drag, bool perspective)
        {
            l.x = was.x; l.y = was.y; l.w = was.w; l.h = was.h; l.turn = was.turn; l.slant = was.slant; l.slantDown = was.slantDown;
            Half(l, was.w, was.h, flag.height, out float hw, out float hh);
            Shears(was, out float kx, out float ky);
            var pin = was.pin != null && was.pin.Length == 8 ? (float[])was.pin.Clone() : new float[8];
            Vector2 move = drag;
            int other = -1;
            if (perspective)
            {
                bool across = Math.Abs(drag.x) >= Math.Abs(drag.y);
                move = across ? new Vector2(drag.x, 0f) : new Vector2(0f, drag.y);
                other = across ? handle ^ 1 : 3 - handle;
            }
            pin[2 * handle] += move.x / (2f * hw);
            pin[2 * handle + 1] += move.y / (2f * hh);
            if (other >= 0)
            {
                pin[2 * other] -= move.x / (2f * hw);
                pin[2 * other + 1] -= move.y / (2f * hh);
            }
            bool any = false;
            for (int k = 0; k < 8; k++)
            {
                pin[k] = Mathf.Clamp(pin[k], -4f, 4f);
                if (Math.Abs(pin[k]) > 1e-5f) any = true;
            }
            if (!Painter.Warp.Convex(Painter.Warp.Corners(kx, ky, hw, hh, pin))) return;
            l.pin = any ? pin : null;
        }

        /// <summary>A point of the layer's warp's grid (0 to 15) dragged, as a paint program's warp's: where it was drawn as the
        /// drag began, moved as far as the pointer went, taken back through the layer's turn, distortion or slants and bend to
        /// its own place (warped, not bent), no further than four times the layer's size from where it began. All else as it
        /// was.</summary>
        static void GridDrag(Layer l, Rect flag, int k, Was was, Vector2 from, Vector2 to)
        {
            Frame(l, flag, was, out Vector2 c, out float cos, out float sin, out _);
            Half(l, was.w, was.h, flag.height, out float hw, out float hh);
            Painter.Warp wp = WarpOf(l, flag, was);
            float bend = Painter.Bent(l) ? was.bend : 0f;
            Vector2 drawn = Drawn(c, cos, sin, wp, bend, hw, Warps.Point(was.grid, k, hw, hh)) + (to - from);
            if (!wp.Unmap(Turned(drawn - c, cos, -sin), out Vector2 back)) return;
            Painter.Unbend(bend, hw, ref back.x, ref back.y);
            var grid = was.grid != null && was.grid.Length == 32 ? (float[])was.grid.Clone() : new float[32];
            int i = k & 3, j = k >> 2;
            grid[2 * k] = Mathf.Clamp((back.x - (2f * i / 3f - 1f) * hw) / (2f * hw), -4f, 4f);
            grid[2 * k + 1] = Mathf.Clamp((back.y - (2f * j / 3f - 1f) * hh) / (2f * hh), -4f, 4f);
            l.grid = grid;
        }

        /// <summary>A layer's point `own` (in its own points, as it now is) put back where a point of it was drawn (`was`, from its
        /// middle as it was, not turned): the layer moved so, as it is turned (`c` its middle as it was on the flag as drawn).</summary>
        static void Stay(Layer l, Rect flag, Vector2 was, Vector2 own, Vector2 c, float cos, float sin)
        {
            Was now = Keep(l);
            Frame(l, flag, now, out Vector2 nc, out _, out _, out _);
            Vector2 at = nc + Turned(WarpOf(l, flag, now).Map(own), cos, sin);
            Place(l, flag, nc + (c + Turned(was, cos, sin) - at));
        }

        /// <summary>A layer's slants and distortion as it was (see Painter.Warp), at its size on the flag as drawn.</summary>
        static Painter.Warp WarpOf(Layer l, Rect flag, Was was)
        {
            Half(l, was.w, was.h, flag.height, out float hw, out float hh);
            return Painter.Warp.Of(l.kind, hw, hh, was.slant, was.slantDown, was.pin);
        }

        /// <summary>Where the layer turns about: its box's middle, on the flag as drawn.</summary>
        public static Vector2 Pivot(Layer l, Rect flag) => Pivot(l, flag, Keep(l));

        static Vector2 Pivot(Layer l, Rect flag, Was was)
        {
            Frame(l, flag, was, out Vector2 c, out float cos, out float sin, out Rect p);
            return c + Turned(WarpOf(l, flag, was).Map(p.center), cos, sin);
        }

        /// <summary>What was selected when a paint layer was lifted onto a layer of its own (`was`, in the selection's points, as the
        /// lifted layer's own points then lay), carried along as that layer has since been moved, sized and turned.</summary>
        public static byte[] Carried(Layer l, byte[] was)
        {
            int W = Selection.W, H = Selection.H;
            var now = new byte[W * H];
            Painter.Size(l, H, out float hw, out float hh);
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            float cx = l.x * W, cy = l.y * H, ux = W / (2f * hw), uy = H / (2f * hh);
            Painter.Shears(l, out float kx, out float ky);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    // (the point in the layer's own points, then in its points as they were: the selection's)
                    float lx = dx * cos + dy * sin, ly = -dx * sin + dy * cos;
                    Painter.Unslant(kx, ky, ref lx, ref ly);
                    float sx = (lx + hw) * ux - 0.5f, sy = (ly + hh) * uy - 0.5f;
                    int x0 = (int)Math.Floor(sx), y0 = (int)Math.Floor(sy);
                    float fx = sx - x0, fy = sy - y0;
                    float v = Tap(was, W, H, x0, y0) * (1f - fx) * (1f - fy) + Tap(was, W, H, x0 + 1, y0) * fx * (1f - fy)
                        + Tap(was, W, H, x0, y0 + 1) * (1f - fx) * fy + Tap(was, W, H, x0 + 1, y0 + 1) * fx * fy;
                    now[y * W + x] = (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
                }
            return now;
        }

        static float Tap(byte[] m, int W, int H, int x, int y) => x < 0 || y < 0 || x >= W || y >= H ? 0f : m[y * W + x];

        /// <summary>The layer's middle on the flag as drawn, its turn's cosine and sine, and the part the handles go round, in the
        /// layer's own points (from its middle, not turned), as it was.</summary>
        static void Frame(Layer l, Rect flag, Was was, out Vector2 c, out float cos, out float sin, out Rect p)
        {
            c = new Vector2(flag.x + was.x * flag.width, flag.y + was.y * flag.height);
            Half(l, was.w, was.h, flag.height, out float hw, out float hh);
            float t = was.turn * Mathf.Deg2Rad;
            cos = Mathf.Cos(t);
            sin = Mathf.Sin(t);
            Rect f = Part(l);
            p = new Rect(f.x * 2f * hw, f.y * 2f * hh, f.width * 2f * hw, f.height * 2f * hh);
        }

        /// <summary>Half a layer's width and height at this size (as Painter.Size, which reads the layer's own).</summary>
        static void Half(Layer l, float w, float h, float H, out float hw, out float hh)
        {
            if (l.kind == Kind.Text && !l.Along && l.glyphs != null && l.glyphs.w > 0)
            {
                float s = h * H / Math.Max(1f, l.glyphs.tall);
                hw = l.glyphs.w * s * 0.5f;
                hh = l.glyphs.h * s * 0.5f;
                return;
            }
            hw = Math.Max(0.5f, w * H * 0.5f);
            hh = Math.Max(0.5f, h * H * 0.5f);
        }

        /// <summary>The corners of `p`, then its sides' middles.</summary>
        static Vector2[] Spots(Rect p)
        {
            float mx = p.x + p.width * 0.5f, my = p.y + p.height * 0.5f;
            return new[]
            {
                new Vector2(p.xMin, p.yMin), new Vector2(p.xMax, p.yMin), new Vector2(p.xMax, p.yMax), new Vector2(p.xMin, p.yMax),
                new Vector2(mx, p.yMin), new Vector2(p.xMax, my), new Vector2(mx, p.yMax), new Vector2(p.xMin, my),
            };
        }

        /// <summary>A layer's slants as it was, as the shears they are (see Painter.Shears).</summary>
        static void Shears(Was was, out float kx, out float ky)
        {
            kx = (float)Math.Tan(Mathf.Clamp(was.slant, -70f, 70f) * Mathf.Deg2Rad);
            ky = (float)Math.Tan(Mathf.Clamp(was.slantDown, -70f, 70f) * Mathf.Deg2Rad);
        }

        static Vector2 Slanted(Vector2 v, float kx, float ky) { Painter.Slant(kx, ky, ref v.x, ref v.y); return v; }

        static Vector2 Unslanted(Vector2 v, float kx, float ky) { Painter.Unslant(kx, ky, ref v.x, ref v.y); return v; }

        static Vector2 Turned(Vector2 v, float cos, float sin) => new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);

        static void Place(Layer l, Rect flag, Vector2 c)
        {
            l.x = Mathf.Clamp((c.x - flag.x) / flag.width, -0.5f, 1.5f);
            l.y = Mathf.Clamp((c.y - flag.y) / flag.height, -0.5f, 1.5f);
        }

        static float Around(float a) => Mathf.Repeat(a + 180f, 360f) - 180f;

        static float Ratio(float now, float was) => Math.Abs(was) > 1e-4f ? now / was : 1f;
    }
}
