using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace FlagStudio
{
    enum Kind { Shape, Text, Picture }
    enum Form { Rectangle, Ellipse, Star, Triangle, Diamond, Ring, Cross, Saltire, Crescent, Polygon, Chevron }
    enum Colouring { Plain, Fade, Stripes }

    /// <summary>
    /// One layer of a flag: a shape, a line of words or a picture, where it is on the flag and how it is coloured. Places are
    /// fractions of the flag's width (x, from the left) and height (y, from the top); sizes are fractions of its height, both ways,
    /// so that a shape as wide as it is high is round.
    /// </summary>
    sealed class Layer
    {
        public Kind kind;
        public Form form;
        public float x = 0.5f, y = 0.5f, w = 0.5f, h = 0.5f, turn, opacity = 1f;
        public Color a = Color.white, b = new Color(0.784f, 0.063f, 0.180f), c = new Color(0.004f, 0.129f, 0.412f), line = Color.black;
        public float outline;                 // the line round it, as a fraction of the flag's height
        public float detail = 0.38f;          // the shape's own: a star's inner points, a ring's hole, a cross's arms, a box's round corners
        public int count = 5;                 // a star's points, a polygon's sides
        public Colouring paint;
        public int stripes = 3, run;          // run: 0 across (bands one above another), 1 down (side by side), 2 rising, 3 falling
        public bool three, bold, hidden;
        public string text = "KERBAL", font = "", picture = "";

        // (for the painter: the words' letters and the picture's points, found on the game's thread before it starts)
        [NonSerialized] public Glyphs glyphs;
        [NonSerialized] public Picture image;

        public Layer Copy() => (Layer)MemberwiseClone();

        public static readonly string[] FormNames = { "Box", "Oval", "Star", "Triangle", "Diamond", "Ring", "Cross", "Saltire", "Crescent", "Polygon", "Chevron" };

        public string Title
        {
            get
            {
                string what;
                switch (kind)
                {
                    case Kind.Text: what = "Words: " + (text.Length > 16 ? text.Substring(0, 15) + "…" : text); break;
                    case Kind.Picture:
                        string p = picture ?? "";
                        what = "Picture: " + (p.Length == 0 ? "none" : p.Substring(p.LastIndexOf('/') + 1));
                        break;
                    default:
                        what = FormNames[(int)form];
                        if (paint == Colouring.Stripes) what += ", " + stripes + " stripes";
                        else if (paint == Colouring.Fade) what += ", fading";
                        break;
                }
                return what;
            }
        }

        /// <summary>The shape's own setting as it starts, for each shape (a star's points are not a ring's hole).</summary>
        public void Begin(Form now)
        {
            form = now;
            switch (now)
            {
                case Form.Rectangle: detail = 0f; break;
                case Form.Star: detail = 0.38f; count = 5; break;
                case Form.Ring: detail = 0.75f; break;
                case Form.Cross: case Form.Saltire: detail = 0.25f; break;
                case Form.Crescent: detail = 0.8f; break;
                case Form.Polygon: count = 6; break;
                case Form.Chevron: detail = 0.35f; break;
            }
        }

        static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        static string C(Color c) => F(c.r) + "," + F(c.g) + "," + F(c.b);

        public ConfigNode Save()
        {
            var node = new ConfigNode("LAYER");
            node.AddValue("kind", kind.ToString());
            node.AddValue("form", form.ToString());
            node.AddValue("x", F(x)); node.AddValue("y", F(y)); node.AddValue("w", F(w)); node.AddValue("h", F(h));
            node.AddValue("turn", F(turn)); node.AddValue("opacity", F(opacity));
            node.AddValue("a", C(a)); node.AddValue("b", C(b)); node.AddValue("c", C(c)); node.AddValue("line", C(line));
            node.AddValue("outline", F(outline)); node.AddValue("detail", F(detail)); node.AddValue("count", count);
            node.AddValue("paint", paint.ToString()); node.AddValue("stripes", stripes); node.AddValue("run", run);
            node.AddValue("three", three); node.AddValue("bold", bold); node.AddValue("hidden", hidden);
            // (words and names as a web address has them: a config file has no room for braces, an equals sign or two slashes)
            node.AddValue("text", Uri.EscapeDataString(text ?? ""));
            node.AddValue("font", Uri.EscapeDataString(font ?? ""));
            node.AddValue("picture", Uri.EscapeDataString(picture ?? ""));
            return node;
        }

        public static Layer Load(ConfigNode node)
        {
            var l = new Layer();
            l.kind = E(node, "kind", Kind.Shape);
            l.form = E(node, "form", Form.Rectangle);
            l.x = Fl(node, "x", l.x); l.y = Fl(node, "y", l.y); l.w = Fl(node, "w", l.w); l.h = Fl(node, "h", l.h);
            l.turn = Fl(node, "turn", 0f); l.opacity = Fl(node, "opacity", 1f);
            l.a = Col(node, "a", l.a); l.b = Col(node, "b", l.b); l.c = Col(node, "c", l.c); l.line = Col(node, "line", l.line);
            l.outline = Fl(node, "outline", 0f); l.detail = Fl(node, "detail", l.detail);
            l.count = (int)Fl(node, "count", l.count);
            l.paint = E(node, "paint", Colouring.Plain);
            l.stripes = (int)Fl(node, "stripes", l.stripes); l.run = (int)Fl(node, "run", 0);
            l.three = node.GetValue("three") == "True"; l.bold = node.GetValue("bold") == "True"; l.hidden = node.GetValue("hidden") == "True";
            l.text = Un(node.GetValue("text"));
            l.font = Un(node.GetValue("font"));
            l.picture = Un(node.GetValue("picture"));
            return l;
        }

        static string Un(string v)
        {
            if (v == null) return "";
            try { return Uri.UnescapeDataString(v); }
            catch (Exception) { return v; }
        }

        static T E<T>(ConfigNode node, string key, T otherwise) where T : struct
        {
            string v = node.GetValue(key);
            return v != null && Enum.TryParse(v, out T got) ? got : otherwise;
        }

        static float Fl(ConfigNode node, string key, float otherwise)
        {
            string v = node.GetValue(key);
            return v != null && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float got) && !float.IsNaN(got) && !float.IsInfinity(got) ? got : otherwise;
        }

        static Color Col(ConfigNode node, string key, Color otherwise)
        {
            string v = node.GetValue(key);
            if (v == null) return otherwise;
            string[] parts = v.Split(',');
            if (parts.Length < 3) return otherwise;
            var got = new float[3];
            for (int i = 0; i < 3; i++)
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out got[i])) return otherwise;
            return new Color(Mathf.Clamp01(got[0]), Mathf.Clamp01(got[1]), Mathf.Clamp01(got[2]), 1f);
        }

        /// <summary>All of it as a line of text: two that are the same are painted the same.</summary>
        public void Key(StringBuilder s)
        {
            s.Append((int)kind).Append(',').Append((int)form).Append(',').Append(F(x)).Append(',').Append(F(y)).Append(',').Append(F(w)).Append(',').Append(F(h)).Append(',')
             .Append(F(turn)).Append(',').Append(F(opacity)).Append(',').Append(C(a)).Append(',').Append(C(b)).Append(',').Append(C(c)).Append(',').Append(C(line)).Append(',')
             .Append(F(outline)).Append(',').Append(F(detail)).Append(',').Append(count).Append(',').Append((int)paint).Append(',').Append(stripes).Append(',').Append(run).Append(',')
             .Append(three).Append(bold).Append(hidden).Append('|').Append(text).Append('|').Append(font).Append('|').Append(picture).Append(';');
        }
    }

    /// <summary>A flag being designed: its layers, the first at the bottom.</summary>
    sealed class Design
    {
        public const float Aspect = 1.6f;                      // the game's flags are 256 by 160
        public string name = "";
        public int width = 512;
        public List<Layer> layers = new List<Layer>();

        public int Height => Mathf.RoundToInt(width / Aspect);

        public Design Copy()
        {
            var d = new Design { name = name, width = width };
            foreach (Layer l in layers) d.layers.Add(l.Copy());
            return d;
        }

        public ConfigNode Save()
        {
            var node = new ConfigNode("FLAGDESIGN");
            node.AddValue("name", Uri.EscapeDataString(name ?? ""));
            node.AddValue("width", width);
            foreach (Layer l in layers) node.AddNode(l.Save());
            return node;
        }

        public static Design Load(ConfigNode node)
        {
            if (node == null) return null;
            var d = new Design();
            try { d.name = Uri.UnescapeDataString(node.GetValue("name") ?? ""); } catch (Exception) { d.name = node.GetValue("name") ?? ""; }
            if (int.TryParse(node.GetValue("width"), out int width)) d.width = width >= 400 ? 512 : 256;
            foreach (ConfigNode one in node.GetNodes("LAYER")) d.layers.Add(Layer.Load(one));
            return d;
        }

        public string Key()
        {
            var s = new StringBuilder(256);
            s.Append(width).Append(':');
            foreach (Layer l in layers) l.Key(s);
            return s.ToString();
        }

        // ---- flags to start from

        public static readonly string[] Starts = { "Plain field", "Three bands", "Nordic cross", "Star", "Emblem", "Saltire", "Crescent and star", "Rising stripes" };

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.magenta;

        static Layer Field(Color colour) => new Layer { kind = Kind.Shape, form = Form.Rectangle, detail = 0f, x = 0.5f, y = 0.5f, w = Aspect, h = 1f, a = colour };

        // (The starting designs' colours are none of them a country's flag: the plain forms, bands, crosses and the rest, are
        // everyone's, but red and white for a Nordic cross is Denmark's and blue, white and red in three bands is France's.)
        public static Design Start(int which)
        {
            var d = new Design { name = "" };
            switch (which)
            {
                case 1:
                {
                    Layer bands = Field(Hex("1B2A49"));
                    bands.paint = Colouring.Stripes; bands.stripes = 3; bands.three = true; bands.run = 1;
                    bands.b = Hex("D9DEE4"); bands.c = Hex("F28C28");
                    d.layers.Add(bands);
                    break;
                }
                case 2:
                    d.layers.Add(Field(Hex("4B2C6F")));
                    d.layers.Add(new Layer { form = Form.Rectangle, detail = 0f, x = 0.375f, y = 0.5f, w = 0.22f, h = 1f, a = Hex("F2C230") });
                    d.layers.Add(new Layer { form = Form.Rectangle, detail = 0f, x = 0.5f, y = 0.5f, w = Aspect, h = 0.22f, a = Hex("F2C230") });
                    break;
                case 3:
                {
                    d.layers.Add(Field(Hex("0B2E59")));
                    var star = new Layer { x = 0.5f, y = 0.5f, w = 0.62f, h = 0.62f, a = Hex("F2C230") };
                    star.Begin(Form.Star);
                    d.layers.Add(star);
                    break;
                }
                case 4:
                {
                    d.layers.Add(Field(Hex("102040")));
                    var ring = new Layer { x = 0.5f, y = 0.5f, w = 0.8f, h = 0.8f, a = Hex("E8C547") };
                    ring.Begin(Form.Ring);
                    ring.detail = 0.86f;
                    d.layers.Add(ring);
                    var star = new Layer { x = 0.5f, y = 0.33f, w = 0.2f, h = 0.2f, a = Hex("E8C547") };
                    star.Begin(Form.Star);
                    d.layers.Add(star);
                    d.layers.Add(new Layer { kind = Kind.Text, text = "KERBAL", x = 0.5f, y = 0.58f, h = 0.15f, a = Color.white, bold = true });
                    break;
                }
                case 5:
                {
                    d.layers.Add(Field(Hex("2B2D42")));
                    var cross = new Layer { x = 0.5f, y = 0.5f, w = Aspect, h = 1f, a = Hex("EF8354") };
                    cross.Begin(Form.Saltire);
                    cross.detail = 0.2f;
                    d.layers.Add(cross);
                    break;
                }
                case 6:
                {
                    d.layers.Add(Field(Hex("14213D")));
                    var moon = new Layer { x = 0.42f, y = 0.5f, w = 0.56f, h = 0.56f, a = Hex("E5E5E5"), turn = 0f };
                    moon.Begin(Form.Crescent);
                    d.layers.Add(moon);
                    var star = new Layer { x = 0.63f, y = 0.5f, w = 0.22f, h = 0.22f, a = Hex("FCA311"), turn = -18f };
                    star.Begin(Form.Star);
                    d.layers.Add(star);
                    break;
                }
                case 7:
                {
                    Layer stripes = Field(Hex("F2A900"));
                    stripes.paint = Colouring.Stripes; stripes.stripes = 9; stripes.run = 2; stripes.b = Hex("1C1C1C");
                    d.layers.Add(stripes);
                    break;
                }
                default:
                    d.layers.Add(Field(Hex("1B2A49")));
                    break;
            }
            return d;
        }
    }
}
