using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// The healing brushes' arithmetic, as a paint program's: a copy laid over a mark and made to meet what is round it. The
    /// difference between what is round the mark and what is round the copy is spread over the mark as smoothly as it can be (a
    /// membrane stretched over it: each point the mean of its four neighbours, Laplace's equation) and added to the copy, so
    /// that the copy keeps its grain and takes the colour and light of where it lands, with no seam. The spot healing brush
    /// finds its copy for itself, near the mark, where what is round the copy is most like what is round the mark. Made from
    /// the public descriptions of seamless cloning (Pérez, Gangnet and Blake's Poisson image editing, 2003, and Georgiev's
    /// healing brush, 2004) and of filling by pull-push (Gortler and others, 1996), not from Adobe's code.
    /// </summary>
    static class Heal
    {
        /// <summary>How many cycles the last membrane took (for the tests).</summary>
        public static int cycles;

        /// <summary>The points of a box w by h that are not known (kind 2) filled, four numbers to a point in v, with a membrane
        /// over those that are (kind 1): each the mean of its neighbours that are known or filled (the points of kind 0, and
        /// those beyond the box, no part of it). A first guess from the known points, pulled down to coarser sizes and pushed
        /// back up; then made right by multigrid: each time a few sweeps over the points, what is left over solved again on
        /// points each standing for four, and so on down (as algebraic multigrid has it, a coarse point pulling on its
        /// neighbours as strongly as its four pull across its sides; its answer smoothed once coming back up, as smoothed
        /// aggregation's is), until a cycle changes no number more than a five-thousandth. With nothing known, they are filled
        /// with nothing (0).</summary>
        public static void Membrane(float[] v, byte[] kind, int w, int h)
        {
            int n = w * h, unknown = 0, known = 0;
            for (int i = 0; i < n; i++)
            {
                if (kind[i] == 2) unknown++;
                else if (kind[i] == 1) known++;
            }
            if (unknown == 0) return;
            if (known == 0)
            {
                for (int i = 0; i < n; i++) if (kind[i] == 2) v[i * 4] = v[i * 4 + 1] = v[i * 4 + 2] = v[i * 4 + 3] = 0f;
                return;
            }
            Guess(v, kind, w, h);
            var levels = new List<Level> { Finest(v, kind, w, h, out int[] cells) };
            while (levels[levels.Count - 1].n > 32 && levels.Count < 20) levels.Add(Coarser(levels[levels.Count - 1]));
            // (cycles till one moves no number more than a five-thousandth, a twentieth of a step of 255: each cycle takes away
            // most of what is left, so that is about as near as it is)
            Level top = levels[0];
            var was = new float[top.x.Length];
            for (int cycle = 0; cycle < 40; cycle++)
            {
                Array.Copy(top.x, was, was.Length);
                Cycle(levels, 0);
                float moved = 0f;
                for (int i = 0; i < was.Length; i++) moved = Math.Max(moved, Math.Abs(top.x[i] - was[i]));
                cycles = cycle + 1;
                if (moved < 2e-4f) break;
            }
            for (int k = 0; k < top.n; k++)
                for (int c = 0; c < 4; c++) v[cells[k] * 4 + c] = top.x[k * 4 + c];
        }

        /// <summary>The first guess (pull-push): the known points pulled down to boxes half as wide and high, again and again,
        /// each point the mean of the known ones under it (and how much of it is known, never more than whole); then pushed
        /// back up, each point as much its own as it is known and the rest from the coarser box, smoothly between its points.</summary>
        static void Guess(float[] v, byte[] kind, int w, int h)
        {
            var values = new List<float[]>();
            var weights = new List<float[]>();
            var wide = new List<int>();
            var high = new List<int>();
            var v0 = new float[w * h * 4];
            var k0 = new float[w * h];
            for (int i = 0; i < w * h; i++)
                if (kind[i] == 1)
                {
                    k0[i] = 1f;
                    for (int c = 0; c < 4; c++) v0[i * 4 + c] = v[i * 4 + c];
                }
            values.Add(v0); weights.Add(k0); wide.Add(w); high.Add(h);
            int cw = w, ch = h;
            while (cw > 1 || ch > 1)
            {
                int nw = (cw + 1) / 2, nh = (ch + 1) / 2;
                float[] fv = values[values.Count - 1], fk = weights[weights.Count - 1];
                var nv = new float[nw * nh * 4];
                var nk = new float[nw * nh];
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        float sk = 0f, r = 0f, g = 0f, b = 0f, a = 0f;
                        for (int dy = 0; dy < 2; dy++)
                        {
                            int fy = 2 * y + dy;
                            if (fy >= ch) continue;
                            for (int dx = 0; dx < 2; dx++)
                            {
                                int fx = 2 * x + dx;
                                if (fx >= cw) continue;
                                int f = fy * cw + fx;
                                float k = fk[f];
                                if (k <= 0f) continue;
                                sk += k; r += k * fv[f * 4]; g += k * fv[f * 4 + 1]; b += k * fv[f * 4 + 2]; a += k * fv[f * 4 + 3];
                            }
                        }
                        int j = y * nw + x;
                        if (sk > 0f)
                        {
                            nv[j * 4] = r / sk; nv[j * 4 + 1] = g / sk; nv[j * 4 + 2] = b / sk; nv[j * 4 + 3] = a / sk;
                            nk[j] = Math.Min(1f, sk);
                        }
                    }
                values.Add(nv); weights.Add(nk); wide.Add(nw); high.Add(nh);
                cw = nw; ch = nh;
            }
            for (int l = values.Count - 2; l >= 0; l--)
            {
                float[] fv = values[l], fk = weights[l], up = values[l + 1];
                int fw = wide[l], fh = high[l], uw = wide[l + 1], uh = high[l + 1];
                for (int y = 0; y < fh; y++)
                {
                    float uy = (y + 0.5f) * 0.5f - 0.5f;
                    int ya = (int)Math.Floor(uy);
                    float ty = uy - ya;
                    int y0 = Math.Max(0, Math.Min(uh - 1, ya)), y1 = Math.Max(0, Math.Min(uh - 1, ya + 1));
                    for (int x = 0; x < fw; x++)
                    {
                        int i = y * fw + x;
                        float k = fk[i];
                        if (k >= 1f) continue;
                        float ux = (x + 0.5f) * 0.5f - 0.5f;
                        int xa = (int)Math.Floor(ux);
                        float tx = ux - xa;
                        int x0 = Math.Max(0, Math.Min(uw - 1, xa)), x1 = Math.Max(0, Math.Min(uw - 1, xa + 1));
                        for (int c = 0; c < 4; c++)
                        {
                            float top = up[(y0 * uw + x0) * 4 + c] + (up[(y0 * uw + x1) * 4 + c] - up[(y0 * uw + x0) * 4 + c]) * tx;
                            float bottom = up[(y1 * uw + x0) * 4 + c] + (up[(y1 * uw + x1) * 4 + c] - up[(y1 * uw + x0) * 4 + c]) * tx;
                            float u = top + (bottom - top) * ty;
                            fv[i * 4 + c] = k * fv[i * 4 + c] + (1f - k) * u;
                        }
                    }
                }
            }
            for (int i = 0; i < w * h; i++)
                if (kind[i] == 2)
                    for (int c = 0; c < 4; c++) v[i * 4 + c] = v0[i * 4 + c];
        }

        /// <summary>One size of the membrane's sums, kept for the points to be found only: for each, its neighbours to be found
        /// (to its right, left, below and above; none, -1) and how strongly it pulls on each, how strongly it is held all told
        /// (those pulls and its hold to known points, whose numbers are moved into f), its place at this size, the point standing
        /// for it at the next size, and four numbers each: what is found (x), what it must come to (f), what is left over (r),
        /// and a step (p, and what it comes to, kp).</summary>
        sealed class Level
        {
            public readonly int n;
            public readonly int[] near, at, up;
            public readonly float[] pull, held, x, f, r, p, kp;

            public Level(int n)
            {
                this.n = n;
                near = new int[n * 4]; at = new int[n * 2]; up = new int[n];
                pull = new float[n * 4]; held = new float[n];
                x = new float[n * 4]; f = new float[n * 4]; r = new float[n * 4]; p = new float[n * 4]; kp = new float[n * 4];
                for (int i = 0; i < near.Length; i++) near[i] = -1;
            }
        }

        /// <summary>The finest size, from the box's points to be found (in order, their places in the box into `cells`): each
        /// pulls on each neighbour to be found as strongly as on any other, and is held by each known neighbour, whose number it
        /// must come to.</summary>
        static Level Finest(float[] v, byte[] kind, int w, int h, out int[] cells)
        {
            var index = new int[w * h];
            int n = 0;
            for (int i = 0; i < w * h; i++) index[i] = kind[i] == 2 ? n++ : -1;
            var l = new Level(n);
            cells = new int[n];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, k = index[i];
                    if (k < 0) continue;
                    cells[k] = i;
                    l.at[k * 2] = x; l.at[k * 2 + 1] = y;
                    for (int c = 0; c < 4; c++) l.x[k * 4 + c] = v[i * 4 + c];
                    float held = 0f;
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int nx = x + (dir == 0 ? 1 : dir == 1 ? -1 : 0), ny = y + (dir == 2 ? 1 : dir == 3 ? -1 : 0);
                        if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                        int j = ny * w + nx;
                        if (kind[j] == 2)
                        {
                            l.near[k * 4 + dir] = index[j];
                            l.pull[k * 4 + dir] = 1f;
                            held += 1f;
                        }
                        else if (kind[j] == 1)
                        {
                            held += 1f;
                            for (int c = 0; c < 4; c++) l.f[k * 4 + c] += v[j * 4 + c];
                        }
                    }
                    l.held[k] = held;
                }
            return l;
        }

        /// <summary>The next size: each point standing for the (up to four) under it, pulling on its neighbours as strongly as
        /// they pull across its sides, and held as strongly as they are to known points, all told.</summary>
        static Level Coarser(Level fine)
        {
            int cw = 1, ch = 1;
            for (int k = 0; k < fine.n; k++)
            {
                cw = Math.Max(cw, fine.at[k * 2] / 2 + 1);
                ch = Math.Max(ch, fine.at[k * 2 + 1] / 2 + 1);
            }
            var index = new int[cw * ch];
            for (int i = 0; i < index.Length; i++) index[i] = -1;
            int m = 0;
            for (int k = 0; k < fine.n; k++)
            {
                int c = fine.at[k * 2 + 1] / 2 * cw + fine.at[k * 2] / 2;
                if (index[c] < 0) index[c] = m++;
                fine.up[k] = index[c];
            }
            var l = new Level(m);
            var hold = new float[m];
            for (int k = 0; k < fine.n; k++)
            {
                int a = fine.up[k];
                l.at[a * 2] = fine.at[k * 2] / 2; l.at[a * 2 + 1] = fine.at[k * 2 + 1] / 2;
                float pulls = 0f;
                for (int dir = 0; dir < 4; dir++) pulls += fine.pull[k * 4 + dir];
                hold[a] += fine.held[k] - pulls;
                // (a pull across the side of the coarse point, to the right or below, made the coarse points' both ways)
                for (int dir = 0; dir < 4; dir += 2)
                {
                    int j = fine.near[k * 4 + dir];
                    if (j < 0) continue;
                    int b = fine.up[j];
                    if (b == a) continue;
                    float pull = fine.pull[k * 4 + dir];
                    l.near[a * 4 + dir] = b; l.pull[a * 4 + dir] += pull;
                    l.near[b * 4 + dir + 1] = a; l.pull[b * 4 + dir + 1] += pull;
                }
            }
            for (int a = 0; a < m; a++)
                l.held[a] = hold[a] + l.pull[a * 4] + l.pull[a * 4 + 1] + l.pull[a * 4 + 2] + l.pull[a * 4 + 3];
            return l;
        }

        /// <summary>Gauss-Seidel's sweeps: each point made what its neighbours and what it must come to make it, in order (or
        /// backward, after the coarser size's step, so that a cycle is the same both ways).</summary>
        static void Smooth(Level l, int sweeps, bool backward)
        {
            int n = l.n;
            int[] near = l.near;
            float[] x = l.x, f = l.f, pull = l.pull, held = l.held;
            for (int s = 0; s < sweeps; s++)
                for (int q = 0; q < n; q++)
                {
                    int k = backward ? n - 1 - q : q;
                    float d = held[k];
                    if (d <= 0f) continue;
                    int o = k * 4;
                    float a = f[o], b = f[o + 1], c = f[o + 2], e = f[o + 3];
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int j = near[o + dir];
                        if (j < 0) continue;
                        float wgt = pull[o + dir];
                        j *= 4;
                        a += wgt * x[j]; b += wgt * x[j + 1]; c += wgt * x[j + 2]; e += wgt * x[j + 3];
                    }
                    float inv = 1f / d;
                    x[o] = a * inv; x[o + 1] = b * inv; x[o + 2] = c * inv; x[o + 3] = e * inv;
                }
        }

        /// <summary>What the sums make of `of` at each point (into `to`): how strongly it is held, all told, less the pull of its
        /// neighbours.</summary>
        static void Apply(Level l, float[] of, float[] to)
        {
            int[] near = l.near;
            float[] pull = l.pull, held = l.held;
            for (int k = 0; k < l.n; k++)
            {
                float d = held[k];
                int o = k * 4;
                float a = d * of[o], b = d * of[o + 1], c = d * of[o + 2], e = d * of[o + 3];
                for (int dir = 0; dir < 4; dir++)
                {
                    int j = near[o + dir];
                    if (j < 0) continue;
                    float wgt = pull[o + dir];
                    j *= 4;
                    a -= wgt * of[j]; b -= wgt * of[j + 1]; c -= wgt * of[j + 2]; e -= wgt * of[j + 3];
                }
                to[o] = a; to[o + 1] = b; to[o + 2] = c; to[o + 3] = e;
            }
        }

        /// <summary>Each point of `of` made the mean of its neighbours', weighed by how strongly it pulls on each and held to
        /// nothing as strongly as it is (into `to`): one of Jacobi's steps toward none.</summary>
        static void Mean(Level l, float[] of, float[] to)
        {
            int[] near = l.near;
            float[] pull = l.pull, held = l.held;
            for (int k = 0; k < l.n; k++)
            {
                int o = k * 4;
                float a = 0f, b = 0f, c = 0f, e = 0f;
                for (int dir = 0; dir < 4; dir++)
                {
                    int j = near[o + dir];
                    if (j < 0) continue;
                    float wgt = pull[o + dir];
                    j *= 4;
                    a += wgt * of[j]; b += wgt * of[j + 1]; c += wgt * of[j + 2]; e += wgt * of[j + 3];
                }
                float inv = held[k] > 0f ? 1f / held[k] : 0f;
                to[o] = a * inv; to[o + 1] = b * inv; to[o + 2] = c * inv; to[o + 3] = e * inv;
            }
        }

        /// <summary>One cycle at a size: a few sweeps, what is left over solved at the next size (a cycle there), its answer
        /// brought back, made smoother, as a step taken as far as does the most good, then a few sweeps back. At the coarsest size, sweeps
        /// till it is right.</summary>
        static void Cycle(List<Level> levels, int at)
        {
            Level l = levels[at];
            if (at == levels.Count - 1) { Smooth(l, 60, false); return; }
            Smooth(l, 2, false);
            Apply(l, l.x, l.r);
            for (int i = 0; i < l.n * 4; i++) l.r[i] = l.f[i] - l.r[i];
            Level coarse = levels[at + 1];
            Array.Clear(coarse.x, 0, coarse.x.Length);
            Array.Clear(coarse.f, 0, coarse.f.Length);
            for (int k = 0; k < l.n; k++)
            {
                int j = l.up[k] * 4, o = k * 4;
                coarse.f[j] += l.r[o]; coarse.f[j + 1] += l.r[o + 1]; coarse.f[j + 2] += l.r[o + 2]; coarse.f[j + 3] += l.r[o + 3];
            }
            Cycle(levels, at + 1);
            for (int k = 0; k < l.n; k++)
            {
                int j = l.up[k] * 4, o = k * 4;
                l.p[o] = coarse.x[j]; l.p[o + 1] = coarse.x[j + 1]; l.p[o + 2] = coarse.x[j + 2]; l.p[o + 3] = coarse.x[j + 3];
            }
            // (the coarser answer, standing for four points with one number, made smoother first: each point the mean of its
            // neighbours' (as smoothed aggregation has it); then the step taken as far as does the most good, each of the four
            // numbers on its own)
            Mean(l, l.p, l.kp);
            Array.Copy(l.kp, l.p, l.n * 4);
            Apply(l, l.p, l.kp);
            for (int c = 0; c < 4; c++)
            {
                double up = 0.0, down = 0.0;
                for (int i = c; i < l.n * 4; i += 4)
                {
                    up += (double)l.p[i] * l.r[i];
                    down += (double)l.p[i] * l.kp[i];
                }
                float by = down > 1e-30 ? (float)Math.Max(0.0, Math.Min(4.0, up / down)) : 0f;
                for (int i = c; i < l.n * 4; i += 4) l.x[i] += by * l.p[i];
            }
            Smooth(l, 2, true);
        }

        /// <summary>A point's colour as four numbers, its colour weighed by how much of it is seen (how they are mixed and spread).</summary>
        public static void Weighed(Color32 c, float[] to, int at)
        {
            float a = c.a / 255f;
            to[at] = c.r / 255f * a; to[at + 1] = c.g / 255f * a; to[at + 2] = c.b / 255f * a; to[at + 3] = a;
        }

        /// <summary>Four numbers, a colour weighed by how much of it is seen, as a point: kept within what can be seen.</summary>
        public static Color32 Point(float r, float g, float b, float a)
        {
            a = Mathf.Clamp01(a);
            if (a < 0.5f / 255f) return new Color32(0, 0, 0, 0);
            float inv = 1f / a;
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp(r, 0f, a) * inv * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp(g, 0f, a) * inv * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp(b, 0f, a) * inv * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
        }

        /// <summary>How many of the points round a mark a place on the grid is weighed on, at most (enough to put the places in
        /// order; a long scratch has thousands, and thousands of places).</summary>
        const int Sampled = 256;

        /// <summary>Where the spot healing brush copies from, how far across and down from the mark: of the places round it (from
        /// half the brush's size away to past the mark's own size), those wholly on the layer and not over the mark, the one where
        /// what is round it (three points deep) differs least from what is round the mark once their mean difference is taken
        /// away (the membrane mends the colour, not the grain), nearer ones liked a little better. Looked for on a grid a fifth
        /// of the brush's size apart, each place weighed on no more than Sampled of the points round the mark, evenly spread;
        /// then about the two best on all of them, point by point (for a wide grid, every few points first). False if there is
        /// none. The mark's points are those of kind 2 in a box of the layer's points (w wide) from (bx, by), bw by bh.</summary>
        public static bool Spot(Color32[] pts, int w, int h, byte[] kind, int bx, int by, int bw, int bh, float size, out int ox, out int oy)
        {
            ox = oy = 0;
            // (the mark's points and the box round them; what is round them, the points within three of them, and its box)
            int mx0 = int.MaxValue, my0 = int.MaxValue, mx1 = int.MinValue, my1 = int.MinValue;
            var inMark = new List<int>();
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                    if (kind[y * bw + x] == 2)
                    {
                        inMark.Add(y * bw + x);
                        mx0 = Math.Min(mx0, x); mx1 = Math.Max(mx1, x); my0 = Math.Min(my0, y); my1 = Math.Max(my1, y);
                    }
            if (inMark.Count == 0) return false;
            var across = new byte[bw * bh];
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    bool any = false;
                    for (int d = -3; d <= 3 && !any; d++)
                    {
                        int xx = x + d;
                        if (xx >= 0 && xx < bw && kind[y * bw + xx] == 2) any = true;
                    }
                    across[y * bw + x] = any ? (byte)1 : (byte)0;
                }
            var round = new List<int>();
            int rx0 = int.MaxValue, ry0 = int.MaxValue, rx1 = int.MinValue, ry1 = int.MinValue;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    if (kind[y * bw + x] == 2) continue;
                    bool any = false;
                    for (int d = -3; d <= 3 && !any; d++)
                    {
                        int yy = y + d;
                        if (yy >= 0 && yy < bh && across[yy * bw + x] != 0) any = true;
                    }
                    if (!any) continue;
                    round.Add(y * bw + x);
                    rx0 = Math.Min(rx0, x); rx1 = Math.Max(rx1, x); ry0 = Math.Min(ry0, y); ry1 = Math.Max(ry1, y);
                }
            if (round.Count == 0) return false;
            rx0 = Math.Min(rx0, mx0); rx1 = Math.Max(rx1, mx1); ry0 = Math.Min(ry0, my0); ry1 = Math.Max(ry1, my1);
            // (what is round the mark: where each point is on the layer, and its colour weighed by how much of it is seen, in
            // whole numbers, each 255 times 255 to one)
            int n = round.Count;
            var at = new int[n];
            var near = new int[n * 4];
            for (int k = 0; k < n; k++)
            {
                int p = round[k];
                int i = (by + p / bw) * w + bx + p % bw;
                at[k] = i;
                Color32 c = pts[i];
                near[k * 4] = c.r * c.a; near[k * 4 + 1] = c.g * c.a; near[k * 4 + 2] = c.b * c.a; near[k * 4 + 3] = 255 * c.a;
            }
            float first = Math.Max(2f, 0.5f * size);
            float reach = Math.Max(3f * first, 1.3f * Math.Max(mx1 - mx0 + 1, my1 - my0 + 1) + 6f);
            int every = Math.Max(1, (n + Sampled - 1) / Sampled);

            // (a place far enough from the mark, and what is round it and the copy wholly on the layer)
            bool Fits(int dx, int dy) => dx * dx + dy * dy >= first * first
                && bx + rx0 + dx >= 0 && bx + rx1 + dx < w && by + ry0 + dy >= 0 && by + ry1 + dy < h;

            // (a place over the mark: a point of the mark, moved there, on another)
            bool Over(int dx, int dy)
            {
                if (mx0 + dx > mx1 || mx1 + dx < mx0 || my0 + dy > my1 || my1 + dy < my0) return false;
                for (int k = 0; k < inMark.Count; k++)
                {
                    int p = inMark[k];
                    int x = p % bw + dx, y = p / bw + dy;
                    if (x >= 0 && x < bw && y >= 0 && y < bh && kind[y * bw + x] == 2) return true;
                }
                return false;
            }

            // (how unlike a place is, on every `step`th point round the mark: what is round it to what is round the mark, their
            // mean difference taken away)
            double Unlike(int dx, int dy, int step)
            {
                int shift = dy * w + dx, m = 0;
                long s1r = 0, s1g = 0, s1b = 0, s1a = 0, s2 = 0;
                for (int k = 0; k < n; k += step)
                {
                    Color32 c = pts[at[k] + shift];
                    int o = k * 4;
                    int er = near[o] - c.r * c.a, eg = near[o + 1] - c.g * c.a, eb = near[o + 2] - c.b * c.a, ea = near[o + 3] - 255 * c.a;
                    s1r += er; s1g += eg; s1b += eb; s1a += ea;
                    s2 += (long)er * er + (long)eg * eg + (long)eb * eb + (long)ea * ea;
                    m++;
                }
                const double unit = 1.0 / (65025.0 * 65025.0);
                double mean2 = ((double)s1r * s1r + (double)s1g * s1g + (double)s1b * s1b + (double)s1a * s1a) / ((double)m * m) * unit;
                double unlike = Math.Max(0.0, s2 * unit / m - mean2);
                double d = Math.Sqrt(dx * dx + dy * dy);
                return (unlike + 0.1 * mean2) * (1.0 + 0.15 * d / first) + 1e-7 * d;
            }

            int g = Math.Max(2, Mathf.RoundToInt(size / 5f));
            int steps = (int)Math.Ceiling(reach / g);
            double best = double.MaxValue, second = double.MaxValue;
            int bestX = 0, bestY = 0, secondX = 0, secondY = 0;
            for (int j = -steps; j <= steps; j++)
                for (int i = -steps; i <= steps; i++)
                {
                    int dx = i * g, dy = j * g;
                    if (dx * dx + dy * dy > reach * reach || !Fits(dx, dy)) continue;
                    double c = Unlike(dx, dy, every);
                    // (whether it is over the mark asked only of a place that would be one of the two best)
                    if (c >= second || Over(dx, dy)) continue;
                    if (c < best)
                    {
                        second = best; secondX = bestX; secondY = bestY;
                        best = c; bestX = dx; bestY = dy;
                    }
                    else
                    {
                        second = c; secondX = dx; secondY = dy;
                    }
                }
            if (best == double.MaxValue) return false;
            // (about the two best, a grid's step each way, on all the points round the mark: point by point, or for a wide grid
            // (a wide mark's) every few points first, then point by point about the best of those)
            double found = double.MaxValue;
            int fx = bestX, fy = bestY;
            void Try(int dx, int dy)
            {
                if (!Fits(dx, dy)) return;
                double c = Unlike(dx, dy, 1);
                if (c >= found || Over(dx, dy)) return;
                found = c;
                fx = dx; fy = dy;
            }
            int fine = g <= 4 ? 1 : (g + 3) / 4, m = (g - 1) / fine;
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1 && second == double.MaxValue) break;
                int cx = pass == 0 ? bestX : secondX, cy = pass == 0 ? bestY : secondY;
                for (int sy = -m; sy <= m; sy++)
                    for (int sx = -m; sx <= m; sx++)
                        Try(cx + sx * fine, cy + sy * fine);
            }
            if (fine > 1)
            {
                int cx = fx, cy = fy;
                for (int dy = cy - fine + 1; dy <= cy + fine - 1; dy++)
                    for (int dx = cx - fine + 1; dx <= cx + fine - 1; dx++)
                        Try(dx, dy);
            }
            ox = fx; oy = fy;
            return true;
        }
    }
}
