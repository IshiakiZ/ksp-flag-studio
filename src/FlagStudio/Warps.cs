using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// A layer warped, as a paint program's warp: by a style (an arch, a bulge, an arc or a shell below or above, a
    /// rise, a squeeze, a flag in the wind, a wave, a fish, blown up, a fisheye or a twist) as far as its slider says,
    /// either way; or by its own grid of sixteen points over its box (its corners, two along each side and four within,
    /// each where it was taken). Either is a cubic patch, as a paint program's warp is: the layer drawn as smoothly
    /// through the sixteen points as Bernstein's polynomials draw it, a style its own sixteen points moved so far as it
    /// is warped (so that a style made a grid is the same warp). A style's moves are measured by the layer's width, as
    /// a paint program's bend is (an arch as high for long words as for a star of their width; by its height, long
    /// words were all but straight), but for its thickening and thinning and a shell's ends, by its height; and never
    /// so far that it folds over itself. A shape, words or a picture may be warped; the warp lies under its bend,
    /// slants, distortion and turn (the layer as it lies in its own box is warped first, then the rest done to that).
    ///
    /// It is drawn by a fine mesh of the warp: each small triangle of it, drawn where the warp puts its corners, is taken back
    /// to the layer's own places straight between its corners; a raster over the box round the mesh says which triangle is at
    /// each point, so that each point of the flag finds its own at once. Just past the mesh's edge the nearest triangle is
    /// taken on beyond it, and the mesh itself reaches past the layer's box as far as its outline does, so that its edges are
    /// smoothed there as everywhere else.
    /// </summary>
    static class Warps
    {
        // (in rows of three, as the panel lays them out: alike styles together; saved by their names, not their order)
        public enum Style { None, Arch, Bulge, ArcAbove, ArcBelow, Rise, ShellAbove, ShellBelow, Squeeze, Flag, Wave, Fish, Inflate, Fisheye, Twist, Grid }
        public static readonly string[] Names = { "Not warped", "Arch", "Bulge", "Arc above", "Arc below", "Rise", "Shell above",
            "Shell below", "Squeeze", "Flag", "Wave", "Fish", "Inflate", "Fisheye", "Twist", "Its grid" };

        /// <summary>Whether a grid's 32 numbers (its 16 points' moves across and down, in parts of the layer's width and height,
        /// its rows from the top, each from the left) move any of them.</summary>
        public static bool Moves(float[] grid)
        {
            if (grid == null || grid.Length != 32) return false;
            for (int k = 0; k < 32; k++) if (Math.Abs(grid[k]) > 1e-5f) return true;
            return false;
        }

        /// <summary>Whether a layer is warped: a shape, words or a picture, by a style bent at all or by its grid moved.</summary>
        public static bool Warped(Layer l) => l.kind != Kind.Paint && l.kind != Kind.Adjust && l.kind != Kind.Group
            && (l.warp == Style.Grid ? Moves(l.grid) : l.warp != Style.None && Math.Abs(l.warpBy) >= 0.005f);

        /// <summary>The grid a layer `hw` by `hh` (half its width and height) is warped by (its own, or its style's), or none
        /// if it is not warped.</summary>
        public static float[] Of(Layer l, float hw, float hh) => !Warped(l) ? null
            : l.warp == Style.Grid ? l.grid : GridOf(l.warp, l.warpBy, hw / Math.Max(0.5f, hh));

        /// <summary>The warp chosen for a layer, as its row of styles chooses it: its grid made from the style it had, if it
        /// had one (the same warp), else the grid it had, or one not moved; a style as far as it was, or half way if it was
        /// not (`aspect` its width over its height, as it is drawn).</summary>
        public static void Choose(Layer l, Style to, float aspect)
        {
            if (to == Style.Grid)
            {
                if (l.warp != Style.None && l.warp != Style.Grid && Math.Abs(l.warpBy) >= 0.005f) l.grid = GridOf(l.warp, l.warpBy, aspect);
                else if (l.grid == null || l.grid.Length != 32) l.grid = new float[32];
            }
            else if (to != Style.None && Math.Abs(l.warpBy) < 0.005f) l.warpBy = 0.5f;
            l.warp = to;
        }

        /// <summary>How a layer is warped, in words.</summary>
        public static string Said(Layer l)
        {
            if (!Warped(l)) return l.warp == Style.Grid ? "not warped (its grid's points where they began)" : "not warped";
            if (l.warp == Style.Grid)
            {
                var s = new System.Text.StringBuilder("warped by its grid, its points moved");
                for (int k = 0; k < 32; k++) s.Append(' ').Append(l.grid[k].ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                return s.ToString();
            }
            return "warped: " + Names[(int)l.warp] + " " + Mathf.RoundToInt(l.warpBy * 100f) + "%";
        }

        /// <summary>A style's sixteen points' moves, as far as `by` warps it (-1 to 1; less than nothing, the other way), in
        /// parts of the layer's width and height (see Moves), for a layer `aspect` times as wide as it is high: its corners
        /// staying, but for a rise's, an arc's and a shell's. A move that carries it, up and down as well as across, is so much
        /// of its width; one that only thickens or thins it (a wave's and a fish's), or draws a shell's ends in, so much of its
        /// height (a long word's wave all but closing, by its width); a twist turns it as it is drawn; and none goes so far
        /// that its rows of points cross, folding it over itself (past that, a long word bulged the other way goes no
        /// further).</summary>
        public static float[] GridOf(Style style, float by, float aspect)
        {
            var g = new float[32];
            float a = Mathf.Clamp(by, -1f, 1f);
            if (style == Style.None || style == Style.Grid || a == 0f) return g;
            // (each point's move across, and down so much of the width and so much of the height)
            var moveX = new float[16];
            var downByWidth = new float[16];
            var downByHeight = new float[16];
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++)
                {
                    // (whether the point is within along each way, where it is across and down (-1 to 1), how far down and up
                    // it is (0 to 1), and which way an S's two points within go (the first up, the second down))
                    float inI = i == 1 || i == 2 ? 1f : 0f, inJ = j == 1 || j == 2 ? 1f : 0f;
                    float across = 2f * i / 3f - 1f, down = 2f * j / 3f - 1f, below = j / 3f, above = (3 - j) / 3f;
                    float side = i == 1 ? -1f : i == 2 ? 1f : 0f, gx = 0f, gw = 0f, gh = 0f;
                    switch (style)
                    {
                        // (all of it bowed up, its ends staying: the middle up nine tenths of its half width)
                        case Style.Arch: gw = -0.6f * a * inI; break;
                        // (its top up and its bottom down in the middle, as far as six tenths of its half width, its middle line
                        // straight)
                        case Style.Bulge: gw = 0.4f * a * inI * down; break;
                        // (an arc below: its top straight, its bottom bowed out in the middle as a bulge's is and spread at its
                        // ends a tenth of its width each way, as round an arc; the rows between so much of that as they are
                        // far down; an arc above the same, upside down)
                        case Style.ArcBelow: gw = 0.4f * a * inI * below; gx = 0.1f * a * across * below; break;
                        case Style.ArcAbove: gw = -0.4f * a * inI * above; gx = 0.1f * a * across * above; break;
                        // (rising: its left end down and its right end up, eight tenths of its half width, smoothly)
                        case Style.Rise: gw = 0.4f * a * (i == 0 ? 1f : i == 1 ? 0.5f : i == 2 ? -0.5f : -1f); break;
                        // (a shell below: its bottom bowed out as an arc below's is, its ends not spread but drawn up half its
                        // height, round as a shell's edge; a shell above the same, upside down)
                        case Style.ShellBelow: gw = 0.4f * a * inI * below; gh = -0.5f * a * (1f - inI) * below; break;
                        case Style.ShellAbove: gw = -0.4f * a * inI * above; gh = 0.5f * a * (1f - inI) * above; break;
                        // (squeezed in across at the middle, its sides in as far as nine twentieths of its half width)
                        case Style.Squeeze: gx = -0.3f * a * inJ * across; break;
                        // (a flag in the wind: up and then down along it, top and bottom alike, half its half width)
                        case Style.Flag: gw = 0.866f * a * side; break;
                        // (a wave: a quarter of the flag's, and thicker and then thinner, so much of its height: as wide as it
                        // is high, its top as the flag's and its bottom half as far the other way)
                        case Style.Wave: gw = 0.2165f * a * side; gh = -0.6495f * a * side * down; break;
                        // (a fish: thicker and then thinner as a wave is, more than twice as far and not carried with it, its
                        // body and its tail, pinched all the way to a tenth of its height)
                        case Style.Fish: gh = -1.56f * a * side * down; break;
                        // (blown up in the middle both ways, its sides, top and bottom out seven twentieths of its half width)
                        case Style.Inflate:
                            gx = 0.2333f * a * inJ * across;
                            gw = 0.2333f * a * inI * down;
                            break;
                        // (a fisheye: bulged as a bulge is, its points within out further, and wider at its middle as well)
                        case Style.Fisheye:
                            gw = 0.4f * a * inI * down * (inJ > 0f ? 1.8f : 1f);
                            gx = 0.45f * a * across * inI * inJ;
                            break;
                        // (a twist: each point turned clockwise round the middle, the more the nearer the middle it is of
                        // the way out to a corner: a third of a turn at the middle itself, its corners not at all; turned as
                        // it is drawn, in its points, so that long words twist as an S, their letters turned and not
                        // sheared (turned in the box's own proportions, they were drawn out into streaks); `wide` and `px`,
                        // `py` in half its height)
                        case Style.Twist:
                        {
                            float wide = Mathf.Clamp(aspect, 0.02f, 50f), px = across * wide, py = down;
                            float far = (float)Math.Sqrt((px * px + py * py) / (wide * wide + 1f));
                            float turn = 2.0944f * a * (1f - far), c = (float)Math.Cos(turn), s = (float)Math.Sin(turn);
                            gx = (px * c - py * s - px) / (2f * wide);
                            gh = (px * s + py * c - py) / 2f;
                            break;
                        }
                    }
                    int k = 4 * j + i;
                    moveX[k] = gx;
                    downByWidth[k] = gw;
                    downByHeight[k] = gh;
                }
            // (a move down so much of its width is that much times this of its height: as wide as it is, if that folds it
            // nowhere)
            float tall = Reach(downByWidth, downByHeight, Mathf.Clamp(aspect, 0.02f, 50f));
            for (int k = 0; k < 16; k++)
            {
                g[2 * k] = moveX[k];
                g[2 * k + 1] = downByWidth[k] * tall + downByHeight[k];
            }
            return g;
        }

        /// <summary>How many of its height a style's moves down so much of its width may be (up to `tall`, its width over its
        /// height): no more than leaves each row of its points, as every line down the layer weighs them, a tenth of their
        /// own space below the row above, so that it folds over itself nowhere.</summary>
        static float Reach(float[] byWidth, float[] byHeight, float tall)
        {
            float most = tall;
            for (int n = 0; n <= 32; n++)
            {
                Bern(n / 32f, out float b0, out float b1, out float b2, out float b3);
                float wasW = 0f, wasH = 0f;
                for (int j = 0; j < 4; j++)
                {
                    int r = 4 * j;
                    float w = b0 * byWidth[r] + b1 * byWidth[r + 1] + b2 * byWidth[r + 2] + b3 * byWidth[r + 3];
                    float h = b0 * byHeight[r] + b1 * byHeight[r + 1] + b2 * byHeight[r + 2] + b3 * byHeight[r + 3];
                    if (j > 0)
                    {
                        float closes = wasW - w, room = 1f / 3f + h - wasH - 1f / 30f;
                        if (closes > 0f) most = Math.Min(most, Math.Max(0f, room / closes));
                    }
                    wasW = w;
                    wasH = h;
                }
            }
            return most;
        }

        /// <summary>Where the point of a layer's own box `s` across and `t` down (0 to 1 each; beyond, as far past it) is drawn
        /// warped by a grid (none: not warped), from its middle, in its own points (`hw` and `hh` half its width and height):
        /// a cubic patch, each of its sixteen points the box's own a third of the way along each way, moved; weighed by
        /// Bernstein's polynomials, the box's own points giving the box itself.</summary>
        public static Vector2 At(float[] grid, float hw, float hh, float s, float t)
        {
            float x = (2f * s - 1f) * hw, y = (2f * t - 1f) * hh;
            if (grid == null || grid.Length != 32) return new Vector2(x, y);
            Bern(s, out float a0, out float a1, out float a2, out float a3);
            Bern(t, out float b0, out float b1, out float b2, out float b3);
            float gx = 0f, gy = 0f;
            for (int j = 0; j < 4; j++)
            {
                float bj = j == 0 ? b0 : j == 1 ? b1 : j == 2 ? b2 : b3;
                for (int i = 0; i < 4; i++)
                {
                    float w = (i == 0 ? a0 : i == 1 ? a1 : i == 2 ? a2 : a3) * bj;
                    int k = 2 * (4 * j + i);
                    gx += w * grid[k];
                    gy += w * grid[k + 1];
                }
            }
            // (the box's own points weighed so give the box's own point: only their moves are added)
            return new Vector2(x + gx * 2f * hw, y + gy * 2f * hh);
        }

        static void Bern(float s, out float b0, out float b1, out float b2, out float b3)
        {
            float r = 1f - s;
            b0 = r * r * r;
            b1 = 3f * s * r * r;
            b2 = 3f * s * s * r;
            b3 = s * s * s;
        }

        /// <summary>The point `k` (0 to 15: its rows from the top, each from the left) of a grid, in the layer's own points from
        /// its middle, warped, not bent (`hw` and `hh` half its width and height; no grid, the box's own point there).</summary>
        public static Vector2 Point(float[] grid, int k, float hw, float hh)
        {
            int i = k & 3, j = k >> 2;
            float x = (2f * i / 3f - 1f) * hw, y = (2f * j / 3f - 1f) * hh;
            if (grid != null && grid.Length == 32) { x += grid[2 * k] * 2f * hw; y += grid[2 * k + 1] * 2f * hh; }
            return new Vector2(x, y);
        }

        // (the warps made on each thread, the last few: the painter paints a layer several times a stroke, its shadow and the
        // rest each again, and the same warp stroke after stroke)
        [ThreadStatic] static List<Field> kept;

        /// <summary>The warp of a layer `hw` by `hh` (half its width and height), made `pad` points past its box all round: the
        /// one kept on this thread if it is the same, else made and kept. None if it is not warped.</summary>
        public static Field FieldOf(Layer l, float hw, float hh, float pad)
        {
            float[] grid = Of(l, hw, hh);
            if (grid == null) return null;
            if (kept == null) kept = new List<Field>(4);
            for (int i = 0; i < kept.Count; i++)
                if (kept[i].Same(grid, hw, hh, pad)) return kept[i];
            var f = new Field(grid, hw, hh, pad);
            if (kept.Count >= 4) kept.RemoveAt(0);
            kept.Add(f);
            return f;
        }

        /// <summary>A warp ready to take the flag's points back to the layer's own: its mesh, and which triangle of it is at each
        /// point of a raster over the box round it (from the layer's middle, not turned, in its own points).</summary>
        public sealed class Field
        {
            const int N = 48;
            static readonly int[] Ox = { -1, 0, 1, -1, 1, -1, 0, 1 }, Oy = { -1, -1, -1, 0, 0, 1, 1, 1 };
            readonly float[] dx, dy, ux, uy;     // (the mesh's points, (N + 1) by (N + 1): where drawn, and their own places)
            readonly int[] tri;                  // (at each of the raster's points, its triangle + 1: 0, none)
            readonly float ox, oy, k;            // (the raster's top left, and how many points to one of its)
            readonly int rw, rh;
            // (what it was made from, to know it again)
            readonly float[] grid;
            readonly float hw, hh, pad;
            /// <summary>How far from the layer's middle any of it is drawn, and how far across and down (the raster's spare points
            /// past the mesh among them).</summary>
            public readonly float reach, across, down;

            /// <summary>The warp by `grid` of a layer `hw` by `hh` (half its width and height), made `pad` points past its box all
            /// round (its outline, and a little more).</summary>
            public Field(float[] grid, float hw, float hh, float pad)
            {
                this.grid = (float[])grid.Clone();
                this.hw = hw; this.hh = hh; this.pad = pad;
                int n1 = N + 1;
                dx = new float[n1 * n1];
                dy = new float[n1 * n1];
                ux = new float[n1 * n1];
                uy = new float[n1 * n1];
                float s0 = -pad / (2f * Math.Max(0.5f, hw)), t0 = -pad / (2f * Math.Max(0.5f, hh));
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, far = 0f;
                for (int j = 0; j <= N; j++)
                    for (int i = 0; i <= N; i++)
                    {
                        float s = s0 + (1f - 2f * s0) * i / N, t = t0 + (1f - 2f * t0) * j / N;
                        Vector2 p = At(grid, hw, hh, s, t);
                        int m = j * n1 + i;
                        dx[m] = p.x;
                        dy[m] = p.y;
                        ux[m] = (2f * s - 1f) * hw;
                        uy[m] = (2f * t - 1f) * hh;
                        minX = Math.Min(minX, p.x); maxX = Math.Max(maxX, p.x);
                        minY = Math.Min(minY, p.y); maxY = Math.Max(maxY, p.y);
                        far = Math.Max(far, p.magnitude);
                    }
                // (a raster a point of the layer's to each of its, or coarser for a very large one; two of its points spare round
                // it, which the triangles nearest are taken on into)
                float wide = maxX - minX + 4f, high = maxY - minY + 4f;
                k = Math.Max(1f, (float)Math.Sqrt(wide * high / 1500000f));
                ox = minX - 2f * k;
                oy = minY - 2f * k;
                rw = Math.Max(1, (int)Math.Ceiling(wide / k) + 4);
                rh = Math.Max(1, (int)Math.Ceiling(high / k) + 4);
                reach = far + 3f * k;
                across = Math.Max(Math.Abs(minX), Math.Abs(maxX)) + 3f * k;
                down = Math.Max(Math.Abs(minY), Math.Abs(maxY)) + 3f * k;
                tri = new int[rw * rh];
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                    {
                        int a = j * n1 + i, b = a + 1, c = a + n1 + 1, d = a + n1;
                        Lay(2 * (j * N + i) + 1, a, b, c);
                        Lay(2 * (j * N + i) + 2, a, c, d);
                    }
                // (just past the mesh's edge, the nearest triangle on, twice over: the layer's edge there smoothed by going on
                // past it)
                for (int pass = 0; pass < 2; pass++)
                {
                    var was = (int[])tri.Clone();
                    for (int y = 0; y < rh; y++)
                        for (int x = 0; x < rw; x++)
                        {
                            if (was[y * rw + x] != 0) continue;
                            for (int q = 0; q < 8; q++)
                            {
                                int nx = x + Ox[q], ny = y + Oy[q];
                                if (nx < 0 || ny < 0 || nx >= rw || ny >= rh) continue;
                                int v = was[ny * rw + nx];
                                if (v != 0) { tri[y * rw + x] = v; break; }
                            }
                        }
                }
            }

            /// <summary>Whether this is the warp by this grid of a layer of this size.</summary>
            public bool Same(float[] grid, float hw, float hh, float pad)
            {
                if (hw != this.hw || hh != this.hh || pad != this.pad || grid.Length != this.grid.Length) return false;
                for (int i = 0; i < grid.Length; i++) if (grid[i] != this.grid[i]) return false;
                return true;
            }

            /// <summary>A triangle of the mesh (its points a, b, c) marked on the raster where it covers its points' middles.</summary>
            void Lay(int id, int a, int b, int c)
            {
                float ax = (dx[a] - ox) / k, ay = (dy[a] - oy) / k, bx = (dx[b] - ox) / k, by = (dy[b] - oy) / k;
                float cx = (dx[c] - ox) / k, cy = (dy[c] - oy) / k;
                float det = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
                if (Math.Abs(det) < 1e-9f) return;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx))));
                int x1 = Math.Min(rw - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy))));
                int y1 = Math.Min(rh - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
                const float E = -1e-4f;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float l1 = ((px - ax) * (cy - ay) - (py - ay) * (cx - ax)) / det;
                        float l2 = ((bx - ax) * (py - ay) - (by - ay) * (px - ax)) / det;
                        if (l1 >= E && l2 >= E && l1 + l2 <= 1f - E) tri[y * rw + x] = id;
                    }
            }

            /// <summary>The layer's own point drawn at (x, y) (from its middle, not turned, not bent), or false where none of it
            /// is.</summary>
            public bool Unmap(ref float x, ref float y)
            {
                float fx = (x - ox) / k, fy = (y - oy) / k;
                if (!(fx >= 0f && fy >= 0f && fx < rw && fy < rh)) return false;
                int id = tri[(int)fy * rw + (int)fx] - 1;
                if (id < 0) return false;
                int cellAt = id >> 1, j = cellAt / N, i = cellAt - j * N, n1 = N + 1;
                int a = j * n1 + i, b, c;
                if ((id & 1) == 0) { b = a + 1; c = a + n1 + 1; }
                else { b = a + n1 + 1; c = a + n1; }
                float ex = dx[b] - dx[a], ey = dy[b] - dy[a], gx = dx[c] - dx[a], gy = dy[c] - dy[a];
                float det = ex * gy - ey * gx;
                if (Math.Abs(det) < 1e-12f) return false;
                float px = x - dx[a], py = y - dy[a];
                float l1 = (px * gy - py * gx) / det, l2 = (ex * py - ey * px) / det;
                x = ux[a] + l1 * (ux[b] - ux[a]) + l2 * (ux[c] - ux[a]);
                y = uy[a] + l1 * (uy[b] - uy[a]) + l2 * (uy[c] - uy[a]);
                return true;
            }
        }
    }
}
