using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// A gradient of any number of colours, as a paint program's gradient editor makes them: its stops along it, each a place
    /// (0 to 1), a colour and how much of it is seen; between two stops the one fades into the other, the colours weighed by
    /// how much is seen of them (so a clear stop brings none of its own colour into its neighbour's), and two stops at one
    /// place make a hard edge. Kept in a design as words, "0:RRGGBBAA 0.5:RRGGBBAA 1:RRGGBBAA". The gradient tool's, the
    /// gradient map's (and its adjustment layer's) and a gradient overlay's.
    /// </summary>
    sealed class Ramp
    {
        readonly List<float> at = new List<float>();
        readonly List<Color> colour = new List<Color>();
        public int version;                 // one more at every change
        public string source;               // the words it was read from, if it was (and is not changed after)
        Color[] table;
        int tableVersion = -1;

        public int Count => at.Count;
        public float Place(int k) => at[k];
        public Color Colour(int k) => colour[k];

        /// <summary>The gradients to begin from: the two colours, the colour fading to clear, the colour through white to the second,
        /// the colour in stripes with clear between, a spectrum and some of metal and sky; then your own, as last changed.</summary>
        public static readonly string[] Names =
            { "The two colours", "To clear", "Through white", "Stripes", "Spectrum", "Copper", "Chrome", "Gold", "Sunset", "Sea", "Your own" };
        public static readonly string[] Words = { "two", "clear", "white", "stripes", "spectrum", "copper", "chrome", "gold", "sunset", "sea", "own" };
        public const int Own = 10;

        /// <summary>One of the gradients to begin from (not your own), in these two colours where it takes them.</summary>
        public static Ramp Preset(int k, Color ink, Color ink2)
        {
            var r = new Ramp();
            var clear = new Color(ink.r, ink.g, ink.b, 0f);
            switch (k)
            {
                case 1: r.Put(0f, ink); r.Put(1f, clear); break;
                case 2: r.Put(0f, ink); r.Put(0.5f, Color.white); r.Put(1f, ink2); break;
                case 3:
                    // (five bands, the colour and clear by turns, their edges hard)
                    for (int i = 0; i < 5; i++)
                    {
                        Color c = (i & 1) == 0 ? ink : clear;
                        r.Put(i * 0.2f, c);
                        r.Put((i + 1) * 0.2f, c);
                    }
                    break;
                case 4: r.Read("0:FF0000 0.17:FFFF00 0.33:00FF00 0.5:00FFFF 0.67:0000FF 0.83:FF00FF 1:FF0000"); break;
                case 5: r.Read("0:4A200C 0.3:A85A30 0.55:F0BE96 0.75:B0683C 1:5A2A12"); break;
                case 6: r.Read("0:F4F7FA 0.45:9AA8B8 0.5:2E3946 0.62:5E6E80 1:EEF2F6"); break;
                case 7: r.Read("0:6B4A0E 0.35:C8961E 0.55:FFF1A8 0.75:C8961E 1:6B4A0E"); break;
                case 8: r.Read("0:241052 0.4:B8243C 0.7:F2622E 1:FFD166"); break;
                case 9: r.Read("0:03182C 0.45:0A4A6E 0.8:2AA6A6 1:E6F6F2"); break;
                default: r.Put(0f, ink); r.Put(1f, ink2); break;
            }
            return r;
        }

        /// <summary>A stop put in, after any already at its place; where it went.</summary>
        public int Put(float t, Color c)
        {
            t = Mathf.Clamp01(t);
            int k = 0;
            while (k < at.Count && at[k] <= t) k++;
            at.Insert(k, t);
            colour.Insert(k, c);
            version++;
            return k;
        }

        /// <summary>A stop moved along to another place; where it went.</summary>
        public int Move(int k, float t)
        {
            Color c = colour[k];
            at.RemoveAt(k);
            colour.RemoveAt(k);
            return Put(t, c);
        }

        public void Set(int k, Color c)
        {
            colour[k] = c;
            version++;
        }

        /// <summary>A stop taken away, if two or more are left.</summary>
        public bool Drop(int k)
        {
            if (at.Count <= 2 || k < 0 || k >= at.Count) return false;
            at.RemoveAt(k);
            colour.RemoveAt(k);
            version++;
            return true;
        }

        public Ramp Copy()
        {
            var r = new Ramp();
            r.at.AddRange(at);
            r.colour.AddRange(colour);
            return r;
        }

        /// <summary>The colour at a place along it (0 to 1), and how much of it is seen.</summary>
        public Color At(float t)
        {
            int n = at.Count;
            if (n == 0) return Color.clear;
            if (t <= at[0]) return colour[0];
            if (t >= at[n - 1]) return colour[n - 1];
            int k = 1;
            while (k < n - 1 && at[k] < t) k++;
            float a0 = at[k - 1], a1 = at[k];
            float f = a1 - a0 > 1e-6f ? (t - a0) / (a1 - a0) : 1f;
            Color c0 = colour[k - 1], c1 = colour[k];
            float al = c0.a + (c1.a - c0.a) * f;
            if (al <= 1e-6f) return new Color(c1.r, c1.g, c1.b, 0f);
            // (the colours weighed by how much is seen of them)
            float w0 = c0.a * (1f - f), w1 = c1.a * f;
            return new Color((c0.r * w0 + c1.r * w1) / al, (c0.g * w0 + c1.g * w1) / al, (c0.b * w0 + c1.b * w1) / al, al);
        }

        /// <summary>The colours at `n` places from end to end.</summary>
        public Color[] Table(int n)
        {
            var t = new Color[n];
            for (int i = 0; i < n; i++) t[i] = At(n > 1 ? i / (n - 1f) : 0f);
            return t;
        }

        /// <summary>The colours at 256 places, kept until it changes.</summary>
        public Color[] Table()
        {
            Color[] t = table;
            if (t != null && tableVersion == version) return t;
            t = Table(256);
            table = t;
            tableVersion = version;
            return t;
        }

        public override string ToString()
        {
            var s = new StringBuilder();
            for (int k = 0; k < at.Count; k++)
            {
                if (k > 0) s.Append(' ');
                s.Append(at[k].ToString("0.###", CultureInfo.InvariantCulture)).Append(':').Append(Hex(colour[k]));
            }
            return s.ToString();
        }

        /// <summary>A gradient from its words, or null if they are not one (fewer than two stops, or any not a place and a colour).</summary>
        public static Ramp Parse(string words)
        {
            if (string.IsNullOrEmpty(words)) return null;
            var r = new Ramp();
            if (!r.Read(words) || r.Count < 2) return null;
            r.source = words;
            return r;
        }

        bool Read(string words)
        {
            foreach (string part in words.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = part.IndexOf(':');
                if (colon <= 0 || !float.TryParse(part.Substring(0, colon), NumberStyles.Float, CultureInfo.InvariantCulture, out float t)) return false;
                if (!FromHex(part.Substring(colon + 1), out Color c)) return false;
                Put(t, c);
            }
            return true;
        }

        static string Hex(Color c)
        {
            Color32 b = c;
            return b.r.ToString("X2") + b.g.ToString("X2") + b.b.ToString("X2") + b.a.ToString("X2");
        }

        static bool FromHex(string h, out Color c)
        {
            c = Color.clear;
            if (h.Length != 6 && h.Length != 8) return false;
            var v = new byte[4];
            v[3] = 255;
            for (int i = 0; i < h.Length / 2; i++)
                if (!byte.TryParse(h.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v[i])) return false;
            c = new Color32(v[0], v[1], v[2], v[3]);
            return true;
        }
    }
}
