using System;
using System.Collections.Generic;

namespace FlagStudio
{
    /// <summary>An animated picture, read: each frame as the game's textures want it (rows from the bottom, each with its smaller copies after it), and how long each is shown.</summary>
    sealed class Gif
    {
        public int width, height;                        // as it will be shown
        public int fromWidth, fromHeight, fromFrames;    // as the file has it
        public readonly List<byte[]> frames = new List<byte[]>();
        public readonly List<int> delays = new List<int>();      // milliseconds
        public bool cut;                                 // the file ended early, or was damaged: the frames before that
        public long Bytes => frames.Count == 0 ? 0 : (long)frames.Count * frames[0].Length;
    }

    /// <summary>
    /// The mod's own reader of GIFs (GIF87a and GIF89a): both colour tables, each frame's place, how it is cleared before the next
    /// (left, cleared, or put back as it was), the colour that is seen through, interlaced frames, and how long each is shown. As a
    /// web browser shows it: a frame shown for 0 or 1 hundredths of a second is shown for a tenth, and it starts on a clear field.
    /// Made smaller as it is read where it is bigger than asked, or has more frames than the memory asked for allows; frames left
    /// out then are added to the time of the one before them. Played for ever, whatever the file says: a flag waves on.
    /// </summary>
    static class GifReader
    {
        const int MostFrames = 2000;

        public static Gif Read(byte[] b, int largest, long mostBytes)
        {
            if (b.Length < 13 || b[0] != 'G' || b[1] != 'I' || b[2] != 'F') throw new FormatException("is not a GIF");
            int sw = b[6] | b[7] << 8, sh = b[8] | b[9] << 8;
            int packed = b[10];
            int at = 13;
            byte[] global = null;
            int globalCount = 0;
            if ((packed & 0x80) != 0)
            {
                globalCount = 2 << (packed & 7);
                if (at + globalCount * 3 > b.Length) throw new FormatException("ends in its colours");
                global = new byte[globalCount * 3];
                Buffer.BlockCopy(b, at, global, 0, global.Length);
                at += global.Length;
            }
            int wide = 0, high = 0;
            int frames = Count(b, at, ref wide, ref high);
            if (frames == 0) throw new FormatException("has no pictures in it");
            // (a file that gives its size as nothing: as big as its frames reach)
            if (sw == 0 || sh == 0) { sw = Math.Max(1, wide); sh = Math.Max(1, high); }
            if ((long)sw * sh > 64L * 1024 * 1024) throw new FormatException("is too big (" + sw + " by " + sh + ")");

            // How big it is shown, and how many of its frames are kept.
            double scale = Math.Min(1.0, (double)Math.Max(16, largest) / Math.Max(sw, sh));
            int w = Math.Max(1, (int)Math.Round(sw * scale)), h = Math.Max(1, (int)Math.Round(sh * scale));
            long each = ChainBytes(w, h);
            int keep = Math.Min(frames, MostFrames);
            if (each * keep > mostBytes)
            {
                // (smaller first, to no less than 128 on its longest side; then frames left out)
                int longest = Math.Max(w, h);
                int want = Math.Max(Math.Min(128, longest), (int)(longest * Math.Sqrt((double)mostBytes / (each * (double)keep))));
                w = Math.Max(1, (int)Math.Round(w * (double)want / longest));
                h = Math.Max(1, (int)Math.Round(h * (double)want / longest));
                each = ChainBytes(w, h);
            }
            int stride = 1;
            while (stride < frames && (each * ((frames + stride - 1) / stride) > mostBytes || (frames + stride - 1) / stride > MostFrames)) stride++;

            var gif = new Gif { width = w, height = h, fromWidth = sw, fromHeight = sh, fromFrames = frames };
            var canvas = new byte[sw * sh * 4];          // RGBA, the top row first, as the file has it; clear to begin with
            byte[] before = null;                        // the field as it was before a frame that is to be taken away again after it
            var table = new byte[256 * 3];
            var lzw = new Lzw();
            int disposal = 0, delay = 0, clear = -1;     // from the frame's own block before it
            int lastDisposal = 0, lx = 0, ly = 0, lw = 0, lh = 0;
            int index = 0;
            try
            {
                while (at < b.Length)
                {
                    int kind = b[at++];
                    if (kind == 0x3B) break;
                    if (kind == 0x21)
                    {
                        if (at >= b.Length) { gif.cut = true; break; }
                        int label = b[at++];
                        if (label == 0xF9 && at + 5 <= b.Length && b[at] >= 4)
                        {
                            int pk = b[at + 1];
                            disposal = (pk >> 2) & 7;
                            // (4 is taken for 3 by some programs, and read so by web browsers)
                            if (disposal == 4) disposal = 3;
                            delay = b[at + 2] | b[at + 3] << 8;
                            clear = (pk & 1) != 0 ? b[at + 4] : -1;
                        }
                        at = Skip(b, at);
                        continue;
                    }
                    if (kind != 0x2C) { gif.cut = true; break; }

                    if (at + 9 > b.Length) { gif.cut = true; break; }
                    int fx = b[at] | b[at + 1] << 8, fy = b[at + 2] | b[at + 3] << 8, fw = b[at + 4] | b[at + 5] << 8, fh = b[at + 6] | b[at + 7] << 8;
                    int fp = b[at + 8];
                    at += 9;
                    int count = globalCount;
                    byte[] colours = global;
                    if ((fp & 0x80) != 0)
                    {
                        count = 2 << (fp & 7);
                        if (at + count * 3 > b.Length) { gif.cut = true; break; }
                        Buffer.BlockCopy(b, at, table, 0, count * 3);
                        colours = table;
                        at += count * 3;
                    }
                    if (colours == null) throw new FormatException("has a frame without colours");
                    if (at >= b.Length) { gif.cut = true; break; }
                    int least = b[at++];
                    int length = Join(b, ref at, lzw);
                    int pixels = fw * fh;
                    int got = pixels > 0 ? lzw.Decode(least, length, pixels) : 0;
                    if (got < pixels) gif.cut = true;

                    // The frame before is taken away as it asked; then this one is drawn over what is left.
                    Dispose(canvas, sw, sh, lastDisposal, lx, ly, lw, lh, before);
                    if (disposal == 3)
                    {
                        if (before == null) before = new byte[canvas.Length];
                        Buffer.BlockCopy(canvas, 0, before, 0, canvas.Length);
                    }
                    Draw(canvas, sw, sh, lzw.output, got, fx, fy, fw, fh, (fp & 0x40) != 0, colours, count, clear);

                    int ms = delay <= 1 ? 100 : delay * 10;
                    if (index % stride == 0 && gif.frames.Count < MostFrames)
                    {
                        gif.frames.Add(Chain(canvas, sw, sh, w, h));
                        gif.delays.Add(ms);
                    }
                    else if (gif.delays.Count > 0) gif.delays[gif.delays.Count - 1] += ms;
                    index++;
                    lastDisposal = disposal; lx = fx; ly = fy; lw = fw; lh = fh;
                    disposal = 0; delay = 0; clear = -1;
                    if (got < pixels) break;
                }
            }
            catch (IndexOutOfRangeException) { gif.cut = true; }
            if (gif.frames.Count == 0) throw new FormatException("has no picture that could be read");
            return gif;
        }

        /// <summary>How many frames the file has (without reading them), and how far they reach.</summary>
        static int Count(byte[] b, int at, ref int wide, ref int high)
        {
            int frames = 0;
            while (at < b.Length)
            {
                int kind = b[at++];
                if (kind == 0x3B) break;
                if (kind == 0x21)
                {
                    if (at >= b.Length) break;
                    at = Skip(b, at + 1);
                    continue;
                }
                if (kind != 0x2C || at + 9 > b.Length) break;
                int x = b[at] | b[at + 1] << 8, y = b[at + 2] | b[at + 3] << 8, w = b[at + 4] | b[at + 5] << 8, h = b[at + 6] | b[at + 7] << 8;
                int pk = b[at + 8];
                at += 9;
                wide = Math.Max(wide, x + w);
                high = Math.Max(high, y + h);
                if ((pk & 0x80) != 0) at += 3 * (2 << (pk & 7));
                at++;
                if (at > b.Length) break;
                at = Skip(b, at);
                frames++;
            }
            return frames;
        }

        /// <summary>Past a run of blocks (each its length, then that many bytes; a nought at the end).</summary>
        static int Skip(byte[] b, int at)
        {
            while (at < b.Length)
            {
                int n = b[at++];
                if (n == 0) break;
                at += n;
            }
            return at;
        }

        /// <summary>A frame's blocks of codes, joined into one run (in the reader's own buffer); how long it is.</summary>
        static int Join(byte[] b, ref int at, Lzw into)
        {
            int length = 0;
            while (at < b.Length)
            {
                int n = b[at++];
                if (n == 0) break;
                n = Math.Min(n, b.Length - at);
                if (length + n > into.data.Length) Array.Resize(ref into.data, Math.Max(into.data.Length * 2, length + n));
                Buffer.BlockCopy(b, at, into.data, length, n);
                length += n;
                at += n;
            }
            return length;
        }

        /// <summary>The frame before taken away as it asked: its place cleared (2), or put back as it was before it (3).</summary>
        static void Dispose(byte[] canvas, int sw, int sh, int how, int x, int y, int w, int h, byte[] before)
        {
            if (how != 2 && !(how == 3 && before != null)) return;
            int x0 = Math.Max(0, x), x1 = Math.Min(sw, x + w), y0 = Math.Max(0, y), y1 = Math.Min(sh, y + h);
            if (x1 <= x0 || y1 <= y0) return;
            for (int row = y0; row < y1; row++)
            {
                int i = (row * sw + x0) * 4, n = (x1 - x0) * 4;
                if (how == 2) Array.Clear(canvas, i, n);
                else Buffer.BlockCopy(before, i, canvas, i, n);
            }
        }

        /// <summary>A frame's colours onto the field (where it is inside it), but for the colour seen through.</summary>
        static void Draw(byte[] canvas, int sw, int sh, byte[] index, int got, int fx, int fy, int fw, int fh, bool interlaced, byte[] colours, int count, int clear)
        {
            if (fw <= 0 || fh <= 0) return;
            var rows = new int[fh];
            if (interlaced)
            {
                int k = 0;
                for (int y = 0; y < fh; y += 8) rows[k++] = y;
                for (int y = 4; y < fh; y += 8) rows[k++] = y;
                for (int y = 2; y < fh; y += 4) rows[k++] = y;
                for (int y = 1; y < fh; y += 2) rows[k++] = y;
            }
            else for (int y = 0; y < fh; y++) rows[y] = y;
            for (int r = 0; r < fh; r++)
            {
                int first = r * fw;
                if (first >= got) break;
                int y = fy + rows[r];
                if (y < 0 || y >= sh) continue;
                int n = Math.Min(fw, got - first);
                for (int c = 0; c < n; c++)
                {
                    int x = fx + c;
                    if (x >= sw) break;
                    int v = index[first + c];
                    if (v == clear || v >= count) continue;
                    int o = (y * sw + x) * 4;
                    canvas[o] = colours[v * 3];
                    canvas[o + 1] = colours[v * 3 + 1];
                    canvas[o + 2] = colours[v * 3 + 2];
                    canvas[o + 3] = 255;
                }
            }
        }

        /// <summary>How many bytes a picture of this size takes with all its smaller copies (each half the one before, to one point).</summary>
        internal static long ChainBytes(int w, int h)
        {
            long n = 0;
            for (;;)
            {
                n += (long)w * h * 4;
                if (w == 1 && h == 1) return n;
                w = Math.Max(1, w >> 1);
                h = Math.Max(1, h >> 1);
            }
        }

        /// <summary>The field as one frame for the game: made smaller (each point the mean of those it covers, by how much each is seen), its rows from the bottom, its smaller copies after it.</summary>
        internal static byte[] Chain(byte[] canvas, int sw, int sh, int w, int h)
        {
            var chain = new byte[ChainBytes(w, h)];
            if (w == sw && h == sh)
            {
                for (int y = 0; y < h; y++) Buffer.BlockCopy(canvas, (sh - 1 - y) * sw * 4, chain, y * w * 4, w * 4);
            }
            else
            {
                for (int y = 0; y < h; y++)
                {
                    int sy0 = (int)((long)y * sh / h), sy1 = Math.Max(sy0 + 1, (int)((long)(y + 1) * sh / h));
                    for (int x = 0; x < w; x++)
                    {
                        int sx0 = (int)((long)x * sw / w), sx1 = Math.Max(sx0 + 1, (int)((long)(x + 1) * sw / w));
                        long r = 0, g = 0, bl = 0, a = 0;
                        int n = 0;
                        for (int sy = sy0; sy < sy1; sy++)
                        {
                            int i = (sy * sw + sx0) * 4;
                            for (int sx = sx0; sx < sx1; sx++, i += 4)
                            {
                                int al = canvas[i + 3];
                                r += canvas[i] * al; g += canvas[i + 1] * al; bl += canvas[i + 2] * al; a += al;
                                n++;
                            }
                        }
                        int o = ((h - 1 - y) * w + x) * 4;
                        if (a > 0)
                        {
                            chain[o] = (byte)(r / a); chain[o + 1] = (byte)(g / a); chain[o + 2] = (byte)(bl / a);
                            chain[o + 3] = (byte)((a + n / 2) / n);
                        }
                    }
                }
            }
            int at = 0, lw = w, lh = h;
            while (lw > 1 || lh > 1)
            {
                int nw = Math.Max(1, lw >> 1), nh = Math.Max(1, lh >> 1);
                Half(chain, at, lw, lh, at + lw * lh * 4, nw, nh);
                at += lw * lh * 4;
                lw = nw; lh = nh;
            }
            return chain;
        }

        /// <summary>One smaller copy from the one before it: each point the mean of four, by how much each is seen.</summary>
        static void Half(byte[] p, int from, int sw, int sh, int to, int dw, int dh)
        {
            for (int y = 0; y < dh; y++)
            {
                int y0 = Math.Min(sh - 1, y * 2), y1 = Math.Min(sh - 1, y * 2 + 1);
                for (int x = 0; x < dw; x++)
                {
                    int x0 = Math.Min(sw - 1, x * 2), x1 = Math.Min(sw - 1, x * 2 + 1);
                    int a = from + (y0 * sw + x0) * 4, b = from + (y0 * sw + x1) * 4, c = from + (y1 * sw + x0) * 4, d = from + (y1 * sw + x1) * 4;
                    int wa = p[a + 3], wb = p[b + 3], wc = p[c + 3], wd = p[d + 3];
                    int sum = wa + wb + wc + wd;
                    int o = to + (y * dw + x) * 4;
                    if (sum == 0)
                    {
                        p[o] = p[o + 1] = p[o + 2] = p[o + 3] = 0;
                        continue;
                    }
                    for (int k = 0; k < 3; k++) p[o + k] = (byte)((p[a + k] * wa + p[b + k] * wb + p[c + k] * wc + p[d + k] * wd + sum / 2) / sum);
                    p[o + 3] = (byte)((sum + 2) >> 2);
                }
            }
        }

        /// <summary>The codes of one frame, unpacked into the colour of each point (LZW, as GIFs have it: up to 12 bits a code).</summary>
        sealed class Lzw
        {
            public byte[] data = new byte[1 << 16];
            public byte[] output = new byte[0];
            readonly short[] prefix = new short[4096];
            readonly byte[] suffix = new byte[4096];
            readonly byte[] stack = new byte[4097];

            /// <summary>How many points were unpacked (fewer than asked where the codes end early).</summary>
            public int Decode(int least, int length, int count)
            {
                if (least < 2 || least > 11) throw new FormatException("has a frame whose codes cannot be read (" + least + ")");
                if (output.Length < count) output = new byte[count];
                int clearCode = 1 << least, end = clearCode + 1;
                int size = least + 1, mask = (1 << size) - 1, next = clearCode + 2;
                for (int i = 0; i < clearCode && i < 4096; i++) { prefix[i] = -1; suffix[i] = (byte)i; }
                int old = -1;
                byte first = 0;
                int bits = 0, have = 0, pos = 0, written = 0;
                while (written < count)
                {
                    while (have < size)
                    {
                        if (pos >= length) return written;
                        bits |= data[pos++] << have;
                        have += 8;
                    }
                    int code = bits & mask;
                    bits >>= size;
                    have -= size;
                    if (code == clearCode)
                    {
                        size = least + 1; mask = (1 << size) - 1; next = clearCode + 2; old = -1;
                        continue;
                    }
                    if (code == end) break;
                    if (old == -1)
                    {
                        if (code >= clearCode) return written;
                        output[written++] = (byte)code;
                        old = code;
                        first = (byte)code;
                        continue;
                    }
                    int top = 0, c = code;
                    if (c >= next)
                    {
                        if (c > next) return written;
                        stack[top++] = first;
                        c = old;
                    }
                    while (c >= clearCode)
                    {
                        if (top >= 4096) return written;
                        stack[top++] = suffix[c];
                        c = prefix[c];
                    }
                    first = (byte)c;
                    stack[top++] = first;
                    if (next < 4096)
                    {
                        prefix[next] = (short)old;
                        suffix[next] = first;
                        next++;
                        if (next > mask && size < 12) { size++; mask = (1 << size) - 1; }
                    }
                    while (top > 0 && written < count) output[written++] = stack[--top];
                    old = code;
                }
                return written;
            }
        }
    }
}
