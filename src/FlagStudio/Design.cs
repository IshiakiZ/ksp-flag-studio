using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace FlagStudio
{
    enum Kind { Shape, Text, Picture, Paint, Adjust, Group }
    enum Form { Rectangle, Ellipse, Star, Triangle, Diamond, Ring, Cross, Saltire, Crescent, Polygon, Chevron, Heart, Arrow, Sun, Path }
    enum Colouring { Plain, Fade, Stripes }

    /// <summary>How a layer's colours meet those under it (the ways of the W3C's Compositing and Blending, which paint programs share).</summary>
    enum Blend { Normal, Multiply, Screen, Overlay, Darken, Lighten, ColourDodge, ColourBurn, HardLight, SoftLight, Difference, Exclusion, Hue, Saturation, Colour, Luminosity }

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
        public float bend;                    // bent into an arc: the middle up for more than nothing, down for less (1: a half circle)
        public float slant, slantDown;        // slanted, in degrees: across, its top to the right for more; down, its right side down
        // (distorted, as a paint program's distort: each corner's move from where the slants put it, top left, top right, bottom
        // right, bottom left, across and down, in parts of the layer's width and height; none, not distorted. A shape, words or
        // a picture: see Painter.Warp. Never changed where it lies: a new one each time)
        public float[] pin;
        // (warped, as a paint program's warp (see Warps): by a style, as far as `warpBy` says either way (-1 to 1); or, its style
        // Grid, by its own grid's sixteen points each moved across and down, in parts of its width and height (its rows from the
        // top, each from the left). A shape, words or a picture. The grid never changed where it lies: a new one each time)
        public Warps.Style warp;
        public float warpBy;
        public float[] grid;
        // (a shape of any outline, its form Path: its points, each with its two handles, seven numbers to a point (see Paths);
        // drawn and edited by the pen. Never changed where it lies: a new one each time)
        public float[] path;
        // (words set along a path, as a paint program sets type on one (see Paths.Along): with `along`, its outline in `path` as
        // a shape's is, the layer's box its box (moved, sized, turned and slanted as a shape's, never bent, warped nor
        // distorted), its letters `wordSize` of the flag's height; their middle (or their start or end, as they are aligned)
        // `alongAt` of the way round its first outline clockwise from its top (a half: its foot), on its outer side, or with
        // `alongUnder` on its inner side, reading the other way round; or, with `inside`, set inside it, in lines as wide as it
        // is where each lies, and with `justify` those its edge broke spread to it)
        public bool along, alongUnder, inside, justify;
        public float wordSize = 0.1f, alongAt;
        public Color a = Color.white, b = new Color(0.784f, 0.063f, 0.180f), c = new Color(0.004f, 0.129f, 0.412f), line = Color.black;
        public float outline;                 // the line round it, as a fraction of the flag's height
        public float detail = 0.38f;          // the shape's own: a star's inner points, a ring's hole, a cross's arms, a box's round corners
        public int count = 5;                 // a star's points, a polygon's sides
        public Colouring paint;
        public int stripes = 3, run;          // run: 0 across (bands one above another), 1 down (side by side), 2 rising, 3 falling
        public bool three, bold, hidden;
        public Blend blend;
        public bool clipped;                  // seen only where the layer under it is (and that layer's own clipped ones over it)
        // (a group's (see Groups): how many of the layers under it in the list are in it, those of groups in it among them, and
        // whether its layers' rows are shown in the list. Its name is its `text`; its place and size only its box's, made round
        // its layers for the move tool)
        public int members;
        public bool open = true;
        public Layer mask;                    // paint over the whole flag hiding the layer where it is dark: black hides, white shows (none: all seen)
        // (a shadow or glow under it: its colour; how far across and down it falls and how soft it is, as fractions of the flag's
        // height; how much of its edge is solid; and how strongly it is seen. Spread all the way, not moved: an outline)
        public bool shadow;
        public Color shadowColour = Color.black;
        public float shadowX = 0.02f, shadowY = 0.025f, shadowSoft = 0.03f, shadowSpread, shadowStrength = 0.6f;
        // (a shadow or glow inside it, along its edges, over it: as the shadow's; spread all the way, not moved, an outline inside
        // its edge)
        public bool inner;
        public Color innerColour = Color.black;
        public float innerX = 0.01f, innerY = 0.015f, innerSoft = 0.02f, innerSpread, innerStrength = 0.6f;
        // (a satin, as a paint program's: two copies of the layer's shape moved apart along an angle, each softened; its colour
        // laid over the layer where the two differ, or (turned about, as it begins) where they agree: the shading of satin cloth)
        public bool satin, satinInvert = true;
        public Color satinColour = Color.black;
        public float satinAngle = 19f, satinDistance = 0.035f, satinSize = 0.045f, satinStrength = 0.5f;
        // (a colour laid over it, a colour overlay: over its own colours, as strongly as it is set, and under its outline, so an
        // emblem need not be painted again to be made gold)
        public bool colourOver;
        public Color overColour = new Color(0.91f, 0.77f, 0.28f);
        public float overStrength = 1f;
        // (a gradient laid over it, a gradient overlay, under its colour overlay: from one colour to the other at an angle on the
        // flag, in degrees round from the right, up (90: from its bottom to its top, so it is lit as the bevel is however it is
        // turned), or round from its middle, both ways from it, a diamond, or around it, as the gradient tool's shapes)
        public bool gradientOver;
        public Color gradientFrom = new Color(0.6f, 0.4f, 0.08f), gradientTo = new Color(1f, 0.9f, 0.52f);
        public float gradientAngle = 90f, gradientStrength = 1f;
        public int gradientStyle;
        // (a pattern laid over it, a pattern overlay, under its gradient and colour overlays: stripes, checks, dots, a grid,
        // chevrons, waves, stars or diamonds in a colour of their own, each repeat a share of the flag's height, at an angle on
        // the flag, one of its marks on the layer's middle)
        public bool patternOver;
        public Color patternColour = Color.white;
        public float patternSize = 0.1f, patternAngle, patternStrength = 1f;
        public int patternStyle;
        // (raised from the flag, its edges lit and shaded, a bevel: how wide its edge is, as a fraction of the flag's height; how
        // strongly it is lit; and where the light is, in degrees round from the right, up)
        public bool bevel;
        public float bevelSize = 0.02f, bevelStrength = 0.7f, bevelLight = 120f;
        // (an adjustment layer's: the way it changes all that is under it, one of those that change each point by its own colour
        // alone; its settings, and its toggle. The gradient map's two colours are `a` and `b`)
        public Adjust.Way way = Adjust.Way.Hue;
        public float[] wayValues;
        public bool wayToggled;
        public string text = "KERBAL", font = "", picture = "";
        // (a gradient of any number of colours, as words (see Ramp): its gradient overlay's, or an adjustment layer's gradient
        // map's; empty for the two colours)
        public string ramp = "";
        [NonSerialized] Ramp parsedRamp;

        /// <summary>The layer's own gradient of any number of colours, or null for its two colours.</summary>
        public Ramp Stops()
        {
            string s = ramp;
            if (string.IsNullOrEmpty(s)) return null;
            Ramp p = parsedRamp;
            if (p != null && p.source == s) return p;
            p = FlagStudio.Ramp.Parse(s);
            parsedRamp = p;
            return p;
        }
        // (words' letters further apart or closer, as a fraction of their size (a paint program's tracking); their lines (a line
        // of the words to each) as far apart as a fraction of the font's own; and each line to the left (-1), the middle or the
        // right (1) of the widest)
        public float spacing, leading = 1f;
        public int align;

        // (a paint layer's points, the top row first, and how many each way: none, an empty layer. Each change to them is a new
        // array, so that a copy of the layer, for Undo, keeps them as they were: see Strokes. `version` is known only by them; the
        // file is where they are kept beside the design)
        [NonSerialized] public Color32[] pixels;
        public int pw = Strokes.W, ph = Strokes.H;
        [NonSerialized] public int version;
        public string file = "";
        // (which layer it is, the same in each copy of it kept for Undo, for the history brush: a layer made anew, or a copy of one
        // made in the design, is another)
        [NonSerialized] public int uid = System.Threading.Interlocked.Increment(ref uids);
        static int uids;
        /// <summary>A number for a layer that is no other's (a copy of one made in the design is another layer).</summary>
        public static int NewUid() => System.Threading.Interlocked.Increment(ref uids);

        // (for the painter: the words' letters and the picture's points, found on the game's thread before it starts)
        [NonSerialized] public Glyphs glyphs;
        [NonSerialized] public Picture image;
        // (words along or inside a path: how many of their letters, spaces not counted, did not fit as the painter last set
        // them, for the mark on their box; it sets them on its own copy of the layer, and the designer takes the count back)
        [NonSerialized] public int leftOut;

        // (words typed with the Type tool's mask, as a paint program's type mask: painted on no flag, shown clear in a red tint
        // over it while they are typed, and made a selection when done (see Designer.TypeMasked); not kept in the design's file)
        [NonSerialized] public bool typeMask;

        // (a selection's outline while it is sized and turned, as a paint program's Transform Selection: a paint layer of the
        // flag's size, white as much as each point was selected, painted on no flag; what it takes in is selected as it is moved,
        // sized, turned or distorted (see Designer.SelOutlineBegin); not kept in the design's file)
        [NonSerialized] public bool selOutline;

        public Layer Copy()
        {
            var c = (Layer)MemberwiseClone();
            if (mask != null) c.mask = mask.Copy();
            if (wayValues != null) c.wayValues = (float[])wayValues.Clone();
            if (pin != null) c.pin = (float[])pin.Clone();
            if (grid != null) c.grid = (float[])grid.Clone();
            if (path != null) c.path = (float[])path.Clone();
            return c;
        }

        /// <summary>Whether the layer is words set along a path (see `along`).</summary>
        public bool Along => along && kind == Kind.Text && Paths.Count(path) > 0;

        /// <summary>Point words whose letters were set again, from `was` to `now` (other words, the letters further apart or
        /// closer, bold or not, the lines further apart), kept at the side they are aligned to on a flag `W` by `H` points, as a
        /// paint program's point type grows from where it was set: to the left, where their lines begin stays where it was; to
        /// the right, where they end. Turned words so along their own line. False, and left where they are, for words aligned
        /// in the middle (their middle stays), along or inside a path, bent, slanted, warped or distorted.</summary>
        public bool KeepSide(Glyphs was, Glyphs now, float W, float H)
        {
            if (kind != Kind.Text || Along || align == 0 || was == null || now == null || was == now) return false;
            if (bend != 0f || slant != 0f || slantDown != 0f || pin != null || warp != Warps.Style.None) return false;
            float sWas = h * H / Math.Max(1f, was.tall), sNow = h * H / Math.Max(1f, now.tall);
            // (how far the side they are aligned to is from their middle, in the flag's points, as they were and now)
            float from = ((align < 0 ? was.start : was.end) - was.w * 0.5f) * sWas;
            float to = ((align < 0 ? now.start : now.end) - now.w * 0.5f) * sNow;
            float d = from - to, t = turn * Mathf.Deg2Rad;
            x += d * Mathf.Cos(t) / W;
            y += d * Mathf.Sin(t) / H;
            return true;
        }

        /// <summary>An adjustment layer's settings, one for each of its way's knobs (any it lacks as they start).</summary>
        public float[] Values
        {
            get
            {
                Adjust.Knob[] knobs = Adjust.Knobs[(int)way];
                if (wayValues == null || wayValues.Length != knobs.Length)
                {
                    var v = new float[knobs.Length];
                    for (int i = 0; i < v.Length; i++) v[i] = wayValues != null && i < wayValues.Length ? wayValues[i] : knobs[i].start;
                    wayValues = v;
                }
                return wayValues;
            }
        }

        public static readonly string[] BlendNames = { "Normal", "Multiply", "Screen", "Overlay", "Darken", "Lighten", "Dodge", "Burn", "Hard light", "Soft light", "Difference", "Exclusion", "Hue", "Saturation", "Colour", "Luminosity" };

        /// <summary>A mask: an empty paint layer over the whole flag (all of the layer seen).</summary>
        public static Layer NewMask() => new Layer { kind = Kind.Paint, x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f };

        public static readonly string[] FormNames = { "Box", "Oval", "Star", "Triangle", "Diamond", "Ring", "Cross", "Saltire", "Crescent", "Polygon", "Chevron", "Heart", "Arrow", "Sun", "Path" };

        public string Title
        {
            get
            {
                string what;
                switch (kind)
                {
                    case Kind.Text:
                    {
                        // (its lines on one, so that its button in the list is one line high: words of two lines made it two, 20:01)
                        string one = (text ?? "").Replace("\n", " / ");
                        what = (typeMask ? "Type mask: " : "Words: ") + (one.Length > 16 ? one.Substring(0, 15) + "…" : one);
                        break;
                    }
                    case Kind.Picture:
                        string p = picture ?? "";
                        what = "Picture: " + (p.Length == 0 ? "none" : p.Substring(p.LastIndexOf('/') + 1));
                        break;
                    case Kind.Paint: what = selOutline ? "The selection's outline" : pixels == null ? "Paint (empty)" : "Paint"; break;
                    case Kind.Adjust: what = "Adjusting: " + Adjust.Names[(int)way]; break;
                    case Kind.Group:
                    {
                        string g = (text ?? "").Replace("\n", " ");
                        what = g.Length == 0 ? "Group" : "Group: " + (g.Length > 16 ? g.Substring(0, 15) + "…" : g);
                        break;
                    }
                    default:
                        what = FormNames[(int)form];
                        if (paint == Colouring.Stripes) what += ", " + stripes + " stripes";
                        else if (paint == Colouring.Fade) what += ", fading";
                        break;
                }
                if (blend != Blend.Normal) what += ", " + BlendNames[(int)blend].ToLowerInvariant();
                if (clipped) what += " (clipped)";
                if (mask != null) what += " (masked)";
                return what;
            }
        }

        /// <summary>The shape's own setting as it starts, for each shape (a star's points are not a ring's hole).</summary>
        public void Begin(Form now)
        {
            if (now == Form.Path)
            {
                // (made a path, as a paint program makes a shape one: its outline as points to move and bend with the pen, its
                // box fitted round them; a path already, as it is)
                if (form != Form.Path || Paths.Count(path) == 0) path = Paths.Of(this);
                form = now;
                Paths.Refit(this);
                return;
            }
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
                case Form.Arrow: detail = 0.4f; break;
                case Form.Sun: detail = 0.5f; count = 12; break;
            }
        }

        static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        static string C(Color c) => F(c.r) + "," + F(c.g) + "," + F(c.b);

        /// <summary>A layer's pins as a saved design has them ("x0,y0,...,y3"), or none.</summary>
        static float[] Pins(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string[] parts = s.Split(',');
            if (parts.Length != 8) return null;
            var pin = new float[8];
            for (int k = 0; k < 8; k++)
            {
                if (!float.TryParse(parts[k], NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return null;
                pin[k] = Mathf.Clamp(v, -4f, 4f);
            }
            return pin;
        }

        /// <summary>A layer's warp's grid as a saved design has it (its 32 numbers), or none.</summary>
        static float[] GridFrom(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string[] parts = s.Split(',');
            if (parts.Length != 32) return null;
            var g = new float[32];
            for (int k = 0; k < 32; k++)
            {
                if (!float.TryParse(parts[k], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || float.IsNaN(v)) return null;
                g[k] = Mathf.Clamp(v, -4f, 4f);
            }
            return g;
        }

        /// <summary>Words on a path as a saved design has them ("size,at", then ",under" on its path's inner side, ",inside" inside
        /// it, ",justify" its lines justified): none, the words in a line.</summary>
        static void AlongFrom(Layer l, string s)
        {
            if (string.IsNullOrEmpty(s) || l.kind != Kind.Text || Paths.Count(l.path) == 0) return;
            string[] parts = s.Split(',');
            if (parts.Length < 2 || !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float size)
                || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float at) || float.IsNaN(size) || float.IsNaN(at)) return;
            l.along = true;
            // (as the panel's rows have them: a size it can show, and the same place round the path no further from its top than half
            // way round either way)
            l.wordSize = Mathf.Clamp(size, 0.02f, 0.4f);
            at = Mathf.Clamp(at, -4f, 4f);
            l.alongAt = at - Mathf.Round(at);
            l.alongUnder = l.inside = l.justify = false;
            for (int k = 2; k < parts.Length; k++)
            {
                if (parts[k] == "under") l.alongUnder = true;
                else if (parts[k] == "inside") l.inside = true;
                else if (parts[k] == "justify") l.justify = true;
            }
        }

        public ConfigNode Save()
        {
            if (kind == Kind.Group)
            {
                // (a node of its own, over its layers' as the list has them: Flag Studio 0.1.0 passes it over, and opens a design
                // with groups with its layers as they lie, the groups gone)
                var g = new ConfigNode("GROUP");
                g.AddValue("name", Uri.EscapeDataString(text ?? ""));
                g.AddValue("members", members);
                g.AddValue("opacity", F(opacity));
                g.AddValue("hidden", hidden);
                if (!open) g.AddValue("open", false);
                return g;
            }
            var node = new ConfigNode("LAYER");
            node.AddValue("kind", kind.ToString());
            node.AddValue("form", form.ToString());
            node.AddValue("x", F(x)); node.AddValue("y", F(y)); node.AddValue("w", F(w)); node.AddValue("h", F(h));
            node.AddValue("turn", F(turn)); node.AddValue("opacity", F(opacity));
            if (bend != 0f) node.AddValue("bend", F(bend));
            if (slant != 0f) node.AddValue("slant", F(slant));
            if (slantDown != 0f) node.AddValue("slantDown", F(slantDown));
            if (Painter.Warp.Pins(kind, pin)) node.AddValue("pin", string.Join(",", Array.ConvertAll(pin, v => F(v))));
            if (Warps.Warped(this))
            {
                // (Flag Studio 0.1.0 passes these over: the layer opens there not warped)
                node.AddValue("warp", warp.ToString());
                if (warp == Warps.Style.Grid) node.AddValue("grid", string.Join(",", Array.ConvertAll(grid, v => F(v))));
                else node.AddValue("warpBy", F(warpBy));
            }
            // (Flag Studio 0.1.0 knows no path: the layer opens there as a box)
            if ((form == Form.Path || Along) && Paths.Count(path) > 0) node.AddValue("path", Paths.Said(path));
            // (Flag Studio 0.1.0 passes this over: the words open there in a line, as big as the path's box was high)
            if (Along) node.AddValue("along", F(wordSize) + "," + F(alongAt) + (alongUnder ? ",under" : "") + (inside ? ",inside" : "") + (justify ? ",justify" : ""));
            node.AddValue("a", C(a)); node.AddValue("b", C(b)); node.AddValue("c", C(c)); node.AddValue("line", C(line));
            node.AddValue("outline", F(outline)); node.AddValue("detail", F(detail)); node.AddValue("count", count);
            node.AddValue("paint", paint.ToString()); node.AddValue("stripes", stripes); node.AddValue("run", run);
            node.AddValue("three", three); node.AddValue("bold", bold); node.AddValue("hidden", hidden);
            // (words and names as a web address has them: a config file has no room for braces, an equals sign or two slashes)
            node.AddValue("text", Uri.EscapeDataString(text ?? ""));
            node.AddValue("font", Uri.EscapeDataString(font ?? ""));
            if (kind == Kind.Text && (spacing != 0f || leading != 1f || align != 0))
            {
                node.AddValue("spacing", F(spacing)); node.AddValue("leading", F(leading)); node.AddValue("align", align);
            }
            node.AddValue("picture", Uri.EscapeDataString(picture ?? ""));
            if (kind == Kind.Paint) { node.AddValue("pixels", Uri.EscapeDataString(file ?? "")); node.AddValue("pw", pw); node.AddValue("ph", ph); }
            if (blend != Blend.Normal) node.AddValue("blend", blend.ToString());
            if (clipped) node.AddValue("clipped", true);
            if (shadow)
            {
                node.AddValue("shadow", true);
                node.AddValue("shadowColour", C(shadowColour));
                node.AddValue("shadowX", F(shadowX)); node.AddValue("shadowY", F(shadowY)); node.AddValue("shadowSoft", F(shadowSoft));
                node.AddValue("shadowSpread", F(shadowSpread)); node.AddValue("shadowStrength", F(shadowStrength));
            }
            if (inner)
            {
                node.AddValue("inner", true);
                node.AddValue("innerColour", C(innerColour));
                node.AddValue("innerX", F(innerX)); node.AddValue("innerY", F(innerY)); node.AddValue("innerSoft", F(innerSoft));
                node.AddValue("innerSpread", F(innerSpread)); node.AddValue("innerStrength", F(innerStrength));
            }
            if (satin)
            {
                node.AddValue("satin", true);
                node.AddValue("satinColour", C(satinColour)); node.AddValue("satinAngle", F(satinAngle));
                node.AddValue("satinDistance", F(satinDistance)); node.AddValue("satinSize", F(satinSize));
                node.AddValue("satinStrength", F(satinStrength)); node.AddValue("satinInvert", satinInvert);
            }
            if (colourOver)
            {
                node.AddValue("colourOver", true);
                node.AddValue("overColour", C(overColour)); node.AddValue("overStrength", F(overStrength));
            }
            if (!string.IsNullOrEmpty(ramp)) node.AddValue("ramp", ramp);
            if (gradientOver)
            {
                node.AddValue("gradientOver", true);
                node.AddValue("gradientFrom", C(gradientFrom)); node.AddValue("gradientTo", C(gradientTo));
                node.AddValue("gradientAngle", F(gradientAngle)); node.AddValue("gradientStrength", F(gradientStrength));
                node.AddValue("gradientStyle", gradientStyle);
            }
            if (patternOver)
            {
                node.AddValue("patternOver", true);
                node.AddValue("patternColour", C(patternColour)); node.AddValue("patternSize", F(patternSize));
                node.AddValue("patternAngle", F(patternAngle)); node.AddValue("patternStrength", F(patternStrength));
                node.AddValue("patternStyle", patternStyle);
            }
            if (kind == Kind.Adjust)
            {
                node.AddValue("way", way.ToString());
                node.AddValue("wayValues", string.Join(",", Array.ConvertAll(Values, F)));
                if (wayToggled) node.AddValue("wayToggled", true);
            }
            if (bevel)
            {
                node.AddValue("bevel", true);
                node.AddValue("bevelSize", F(bevelSize)); node.AddValue("bevelStrength", F(bevelStrength)); node.AddValue("bevelLight", F(bevelLight));
            }
            if (mask != null)
            {
                ConfigNode m = mask.Save();
                m.name = "MASK";
                node.AddNode(m);
            }
            return node;
        }

        public static Layer Load(ConfigNode node)
        {
            var l = new Layer();
            l.kind = E(node, "kind", Kind.Shape);
            l.form = E(node, "form", Form.Rectangle);
            if (!Enum.IsDefined(typeof(Form), l.form)) l.form = Form.Rectangle;
            l.x = Fl(node, "x", l.x); l.y = Fl(node, "y", l.y); l.w = Fl(node, "w", l.w); l.h = Fl(node, "h", l.h);
            l.turn = Fl(node, "turn", 0f); l.opacity = Fl(node, "opacity", 1f);
            l.bend = Mathf.Clamp(Fl(node, "bend", 0f), -1f, 1f);
            l.slant = Mathf.Clamp(Fl(node, "slant", 0f), -70f, 70f);
            l.slantDown = Mathf.Clamp(Fl(node, "slantDown", 0f), -70f, 70f);
            l.pin = Pins(node.GetValue("pin"));
            l.warp = E(node, "warp", Warps.Style.None);
            if (!Enum.IsDefined(typeof(Warps.Style), l.warp)) l.warp = Warps.Style.None;
            l.warpBy = Mathf.Clamp(Fl(node, "warpBy", 0f), -1f, 1f);
            l.grid = GridFrom(node.GetValue("grid"));
            if (l.warp == Warps.Style.Grid && l.grid == null) l.warp = Warps.Style.None;
            l.path = Paths.From(node.GetValue("path"));
            if (l.form == Form.Path && l.path == null) l.form = Form.Rectangle;
            AlongFrom(l, node.GetValue("along"));
            l.a = Col(node, "a", l.a); l.b = Col(node, "b", l.b); l.c = Col(node, "c", l.c); l.line = Col(node, "line", l.line);
            l.outline = Fl(node, "outline", 0f); l.detail = Fl(node, "detail", l.detail);
            l.count = (int)Fl(node, "count", l.count);
            l.paint = E(node, "paint", Colouring.Plain);
            l.stripes = (int)Fl(node, "stripes", l.stripes); l.run = (int)Fl(node, "run", 0);
            l.three = node.GetValue("three") == "True"; l.bold = node.GetValue("bold") == "True"; l.hidden = node.GetValue("hidden") == "True";
            l.text = Un(node.GetValue("text"));
            l.font = Un(node.GetValue("font"));
            l.spacing = Fl(node, "spacing", 0f); l.leading = Fl(node, "leading", 1f);
            l.align = Math.Max(-1, Math.Min(1, (int)Fl(node, "align", 0)));
            l.picture = Un(node.GetValue("picture"));
            l.file = Un(node.GetValue("pixels"));
            l.pw = Mathf.Clamp((int)Fl(node, "pw", Strokes.W), 1, 2048);
            l.ph = Mathf.Clamp((int)Fl(node, "ph", Strokes.H), 1, 2048);
            l.blend = E(node, "blend", Blend.Normal);
            l.clipped = node.GetValue("clipped") == "True";
            l.shadow = node.GetValue("shadow") == "True";
            l.shadowColour = Col(node, "shadowColour", l.shadowColour);
            l.shadowX = Fl(node, "shadowX", l.shadowX); l.shadowY = Fl(node, "shadowY", l.shadowY); l.shadowSoft = Fl(node, "shadowSoft", l.shadowSoft);
            l.shadowSpread = Fl(node, "shadowSpread", 0f); l.shadowStrength = Fl(node, "shadowStrength", l.shadowStrength);
            l.inner = node.GetValue("inner") == "True";
            l.innerColour = Col(node, "innerColour", l.innerColour);
            l.innerX = Fl(node, "innerX", l.innerX); l.innerY = Fl(node, "innerY", l.innerY); l.innerSoft = Fl(node, "innerSoft", l.innerSoft);
            l.innerSpread = Fl(node, "innerSpread", 0f); l.innerStrength = Fl(node, "innerStrength", l.innerStrength);
            l.satin = node.GetValue("satin") == "True";
            l.satinColour = Col(node, "satinColour", l.satinColour); l.satinAngle = Fl(node, "satinAngle", l.satinAngle);
            l.satinDistance = Fl(node, "satinDistance", l.satinDistance); l.satinSize = Fl(node, "satinSize", l.satinSize);
            l.satinStrength = Fl(node, "satinStrength", l.satinStrength); l.satinInvert = node.GetValue("satinInvert") != "False";
            l.colourOver = node.GetValue("colourOver") == "True";
            l.overColour = Col(node, "overColour", l.overColour); l.overStrength = Fl(node, "overStrength", l.overStrength);
            l.gradientOver = node.GetValue("gradientOver") == "True";
            l.ramp = node.GetValue("ramp") ?? "";
            l.gradientFrom = Col(node, "gradientFrom", l.gradientFrom); l.gradientTo = Col(node, "gradientTo", l.gradientTo);
            l.gradientAngle = Fl(node, "gradientAngle", l.gradientAngle); l.gradientStrength = Fl(node, "gradientStrength", l.gradientStrength);
            l.gradientStyle = Math.Max(0, Math.Min(4, (int)Fl(node, "gradientStyle", 0)));
            l.patternOver = node.GetValue("patternOver") == "True";
            l.patternColour = Col(node, "patternColour", l.patternColour); l.patternSize = Math.Max(0.01f, Math.Min(1f, Fl(node, "patternSize", l.patternSize)));
            l.patternAngle = Fl(node, "patternAngle", 0f); l.patternStrength = Fl(node, "patternStrength", 1f);
            l.patternStyle = Math.Max(0, Math.Min(Painter.Patterns - 1, (int)Fl(node, "patternStyle", 0)));
            l.bevel = node.GetValue("bevel") == "True";
            l.bevelSize = Fl(node, "bevelSize", l.bevelSize); l.bevelStrength = Fl(node, "bevelStrength", l.bevelStrength); l.bevelLight = Fl(node, "bevelLight", l.bevelLight);
            l.way = E(node, "way", Adjust.Way.Hue);
            if (!Adjust.PerPoint(l.way)) l.way = Adjust.Way.Hue;
            string wv = node.GetValue("wayValues");
            if (wv != null)
            {
                string[] parts = wv.Split(',');
                var got = new float[parts.Length];
                bool fine = true;
                for (int i = 0; i < parts.Length && fine; i++)
                    fine = float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out got[i]) && !float.IsNaN(got[i]) && !float.IsInfinity(got[i]);
                if (fine) l.wayValues = got;
            }
            l.wayToggled = node.GetValue("wayToggled") == "True";
            ConfigNode m = node.GetNode("MASK");
            if (m != null)
            {
                l.mask = Load(m);
                l.mask.kind = Kind.Paint;
                l.mask.mask = null;
            }
            return l;
        }

        /// <summary>A group as a saved design has it (see Save).</summary>
        public static Layer LoadGroup(ConfigNode node)
        {
            var l = new Layer { kind = Kind.Group, text = Un(node.GetValue("name")) };
            l.members = Math.Max(0, (int)Math.Min(100000f, Fl(node, "members", 0f)));
            l.opacity = Mathf.Clamp01(Fl(node, "opacity", 1f));
            l.hidden = node.GetValue("hidden") == "True";
            l.open = node.GetValue("open") != "False";
            return l;
        }

        internal static string Un(string v)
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

        /// <summary>All of it as a line of text: two that are the same are painted the same. (Without the points of a paint layer:
        /// the same but perhaps for those.)</summary>
        public void Key(StringBuilder s, bool points)
        {
            if (kind == Kind.Group)
            {
                // (a group's place and size are only its box's, made round its layers: not it)
                s.Append("G[").Append(members).Append(',').Append(F(opacity)).Append(',').Append(hidden ? 1 : 0).Append('|').Append(text).Append("];");
                return;
            }
            if (kind == Kind.Paint) s.Append('#').Append(points ? version : 0).Append(',').Append(pw).Append(',').Append(ph).Append(',');
            s.Append((int)blend).Append(clipped ? "c" : "").Append(',');
            if (shadow)
                s.Append("s[").Append(C(shadowColour)).Append(',').Append(F(shadowX)).Append(',').Append(F(shadowY)).Append(',').Append(F(shadowSoft)).Append(',')
                 .Append(F(shadowSpread)).Append(',').Append(F(shadowStrength)).Append(']');
            if (inner)
                s.Append("i[").Append(C(innerColour)).Append(',').Append(F(innerX)).Append(',').Append(F(innerY)).Append(',').Append(F(innerSoft)).Append(',')
                 .Append(F(innerSpread)).Append(',').Append(F(innerStrength)).Append(']');
            if (satin)
                s.Append("n[").Append(C(satinColour)).Append(',').Append(F(satinAngle)).Append(',').Append(F(satinDistance)).Append(',')
                 .Append(F(satinSize)).Append(',').Append(F(satinStrength)).Append(',').Append(satinInvert ? 1 : 0).Append(']');
            if (colourOver) s.Append("o[").Append(C(overColour)).Append(',').Append(F(overStrength)).Append(']');
            if (gradientOver)
                s.Append("g[").Append(C(gradientFrom)).Append(',').Append(C(gradientTo)).Append(',').Append(F(gradientAngle)).Append(',')
                 .Append(F(gradientStrength)).Append(',').Append(gradientStyle).Append(']');
            if (!string.IsNullOrEmpty(ramp)) s.Append("r[").Append(ramp).Append(']');
            if (patternOver)
                s.Append("p[").Append(C(patternColour)).Append(',').Append(F(patternSize)).Append(',').Append(F(patternAngle)).Append(',')
                 .Append(F(patternStrength)).Append(',').Append(patternStyle).Append(']');
            if (bend != 0f) s.Append("w[").Append(F(bend)).Append(']');
            if (slant != 0f || slantDown != 0f) s.Append("k[").Append(F(slant)).Append(',').Append(F(slantDown)).Append(']');
            if (Painter.Warp.Pins(kind, pin))
            {
                s.Append("q[");
                for (int k = 0; k < 8; k++) s.Append(F(pin[k])).Append(k < 7 ? ',' : ']');
            }
            if (Warps.Warped(this))
            {
                s.Append("v[").Append((int)warp);
                if (warp == Warps.Style.Grid) for (int k = 0; k < 32; k++) s.Append(',').Append(F(grid[k]));
                else s.Append(',').Append(F(warpBy));
                s.Append(']');
            }
            if (form == Form.Path && kind == Kind.Shape && path != null) s.Append("P[").Append(Paths.Said(path)).Append(']');
            if (Along) s.Append("A[").Append(Paths.Said(path)).Append(',').Append(F(wordSize)).Append(',').Append(F(alongAt)).Append(alongUnder ? ",u" : "").Append(inside ? ",i" : "").Append(justify ? ",j]" : "]");
            if (spacing != 0f || leading != 1f || align != 0) s.Append("t[").Append(F(spacing)).Append(',').Append(F(leading)).Append(',').Append(align).Append(']');
            if (kind == Kind.Adjust)
            {
                s.Append("a[").Append((int)way);
                foreach (float v in Values) s.Append(',').Append(F(v));
                s.Append(wayToggled ? ",on]" : "]");
            }
            if (bevel) s.Append("b[").Append(F(bevelSize)).Append(',').Append(F(bevelStrength)).Append(',').Append(F(bevelLight)).Append(']');
            if (mask != null) { s.Append("m["); mask.Key(s, points); s.Append(']'); }
            s.Append((int)kind).Append(',').Append((int)form).Append(',').Append(F(x)).Append(',').Append(F(y)).Append(',').Append(F(w)).Append(',').Append(F(h)).Append(',')
             .Append(F(turn)).Append(',').Append(F(opacity)).Append(',').Append(C(a)).Append(',').Append(C(b)).Append(',').Append(C(c)).Append(',').Append(C(line)).Append(',')
             .Append(F(outline)).Append(',').Append(F(detail)).Append(',').Append(count).Append(',').Append((int)paint).Append(',').Append(stripes).Append(',').Append(run).Append(',')
             .Append(three).Append(bold).Append(hidden).Append('|').Append(text).Append('|').Append(font).Append('|').Append(picture).Append(';');
        }
    }

    /// <summary>A selection kept with the flag, as a paint program's alpha channel saved from what is selected: its name, and how
    /// much each of the flag's points is selected (Selection.W by Selection.H, the top row first, 0 to 255). Never changed in
    /// place: kept into or named again, another is made in its place, so the copies kept for Undo may share its points.</summary>
    sealed class KeptSelection
    {
        public string name = "";
        public byte[] mask;
        public string file = "";                 // (the picture it is kept in beside the design's file, as last saved or read)
        public int version = ++made;             // (another for each one made: known to the design's key)
        static int made;

        public KeptSelection Copy() => new KeptSelection { name = name, mask = mask, file = file, version = version };
    }

    /// <summary>A flag being designed: its layers, the first at the bottom.</summary>
    sealed class Design
    {
        public const float Aspect = 1.6f;                      // the game's flags are 256 by 160
        public string name = "";
        public int width = 512;
        public List<Layer> layers = new List<Layer>();
        // (which flag it is, the same in each copy of it kept for Undo: a flag started or opened is another, for the history)
        [NonSerialized] public int made = ++madeSoFar;
        static int madeSoFar;
        // (the layer that was chosen when this copy of it was kept for Undo, or when Undo or Redo left it: brought back with
        // it, as a paint program's history brings back the layer chosen at each step; int.MinValue, none kept)
        [NonSerialized] public int chosen = int.MinValue;
        // (the quick mask, while what is selected is painted as a picture over the flag: a paint layer of the flag's size, white
        // where it selects, black where not, clear as white. Kept with each step for Undo, as a paint program's history keeps
        // what is painted on its quick mask; not painted on the flag, nor kept in the design's file)
        [NonSerialized] public Layer quick;
        // (selections kept with the flag, as a paint program's alpha channels saved from what is selected: kept for Undo with each
        // step, and in the design's file, each a picture beside it; not painted on the flag)
        public List<KeptSelection> kept = new List<KeptSelection>();

        public int Height => Mathf.RoundToInt(width / Aspect);

        public Design Copy()
        {
            var d = new Design { name = name, width = width, made = made };
            foreach (Layer l in layers) d.layers.Add(l.Copy());
            if (quick != null) d.quick = quick.Copy();
            foreach (KeptSelection k in kept) d.kept.Add(k.Copy());
            return d;
        }

        public ConfigNode Save()
        {
            var node = new ConfigNode("FLAGDESIGN");
            node.AddValue("name", Uri.EscapeDataString(name ?? ""));
            node.AddValue("width", width);
            foreach (Layer l in layers) node.AddNode(l.Save());
            foreach (KeptSelection k in kept)
            {
                var kn = new ConfigNode("SELECTION");
                kn.AddValue("name", Uri.EscapeDataString(k.name ?? ""));
                kn.AddValue("pixels", Uri.EscapeDataString(k.file ?? ""));
                node.AddNode(kn);
            }
            return node;
        }

        public static Design Load(ConfigNode node)
        {
            if (node == null) return null;
            var d = new Design();
            try { d.name = Uri.UnescapeDataString(node.GetValue("name") ?? ""); } catch (Exception) { d.name = node.GetValue("name") ?? ""; }
            if (int.TryParse(node.GetValue("width"), out int width)) d.width = width >= 400 ? 512 : 256;
            // (the layers and the groups as they were saved, a group's node over its layers')
            for (int k = 0; k < node.nodes.Count; k++)
            {
                ConfigNode one = node.nodes[k];
                if (one.name == "LAYER") d.layers.Add(Layer.Load(one));
                else if (one.name == "GROUP") d.layers.Add(Layer.LoadGroup(one));
                else if (one.name == "SELECTION") d.kept.Add(new KeptSelection { name = Layer.Un(one.GetValue("name")), file = Layer.Un(one.GetValue("pixels")) });
            }
            Groups.Tidy(d.layers);
            return d;
        }

        public string Key(bool points = true)
        {
            var s = new StringBuilder(256);
            // (the quick mask's points first, for Undo and the history: the flag looks past them, see Look)
            if (quick != null && points) s.Append('Q').Append(quick.version).Append(';');
            // (then the kept selections, for Undo and the history: not painted on the flag either)
            if (kept.Count > 0 && points)
            {
                s.Append('K');
                foreach (KeptSelection k in kept) s.Append(k.version).Append(',');
                s.Append(';');
            }
            s.Append(width).Append(':');
            foreach (Layer l in layers) l.Key(s, points);
            return s.ToString();
        }

        /// <summary>A key less the quick mask's part and the kept selections': what the flag looks like (neither is painted on it).</summary>
        public static string Look(string key)
        {
            int from = 0;
            while (from < key.Length && (key[from] == 'Q' || key[from] == 'K'))
            {
                int end = key.IndexOf(';', from);
                if (end < 0) break;
                from = end + 1;
            }
            return from > 0 ? key.Substring(from) : key;
        }

        // ---- what was done, for the history

        /// <summary>A selection kept, kept into, named again or let go between two designs kept for Undo, in a few words; or none.</summary>
        static string KeptChange(Design a, Design b)
        {
            if (b.kept.Count > a.kept.Count) return "Selection kept: " + b.kept[b.kept.Count - 1].name;
            if (b.kept.Count < a.kept.Count)
            {
                for (int i = 0; i < a.kept.Count; i++)
                    if (i >= b.kept.Count || a.kept[i].version != b.kept[i].version) return "Kept selection let go: " + a.kept[i].name;
            }
            for (int i = 0; i < b.kept.Count; i++)
                if (a.kept[i].version != b.kept[i].version)
                    return a.kept[i].name != b.kept[i].name ? "Kept selection named " + b.kept[i].name : "Kept into " + b.kept[i].name;
            return null;
        }

        /// <summary>What was done between two designs kept for Undo, in a few words, for the history: a layer added, taken
        /// away or merged down, grouped or ungrouped, moved into a group or out of one, the order changed, or the first layer
        /// changed and how (with how many more changed with it; a group's layers all moved, sized or turned by its box, named
        /// for the group).</summary>
        public static string Change(Design a, Design b)
        {
            if (a == null) return "As it began";
            if (a.made != b.made) return string.IsNullOrEmpty(b.name) ? "Another flag" : "Opened: " + b.name;
            if ((a.quick != null) != (b.quick != null)) return b.quick != null ? "Quick mask" : "Selected from the quick mask";
            string keptSaid = KeptChange(a, b);
            if (keptSaid != null) return keptSaid;
            string moved = Moved(a, b);
            if (moved != null) return moved;
            var ka = new List<string>(a.layers.Count);
            var kb = new List<string>(b.layers.Count);
            foreach (Layer l in a.layers) ka.Add(KeyOf(l));
            foreach (Layer l in b.layers) kb.Add(KeyOf(l));
            int first = 0;
            while (first < ka.Count && first < kb.Count && ka[first] == kb[first]) first++;
            if (kb.Count > ka.Count)
            {
                // (a layer put in a group of its own: the group's row over it)
                if (kb.Count == ka.Count + 1 && first < kb.Count && b.layers[first].kind == Kind.Group && b.layers[first].members > 0)
                    return "Grouped: " + (b.layers[first].members == 1 && first > 0 ? b.layers[first - 1].Title : b.layers[first].Title);
                return (kb.Count - ka.Count > 1 ? "Added, with " + (kb.Count - ka.Count - 1) + " more: " : "Added: ") + b.layers[Math.Min(first, kb.Count - 1)].Title;
            }
            if (kb.Count < ka.Count)
            {
                // (a group let go of, its layers kept where they were; or taken away with them all)
                int gone = ka.Count - kb.Count;
                if (gone == 1 && first < ka.Count && a.layers[first].kind == Kind.Group && a.layers[first].members > 0) return "Ungrouped: " + a.layers[first].Title;
                int top = first + gone - 1;
                if (top < ka.Count && a.layers[top].kind == Kind.Group && Groups.Start(a.layers, top) == first) return "Taken away: " + a.layers[top].Title;
                // (merged down: the one under it changed and it gone; taken away: the rest as they were)
                bool rest = true;
                for (int i = first; i < kb.Count; i++) if (kb[i] != ka[i + 1]) { rest = false; break; }
                if (rest || ka.Count - kb.Count > 1) return "Taken away: " + a.layers[Math.Min(first, ka.Count - 1)].Title;
                return "Merged down: " + a.layers[Math.Min(first + 1, ka.Count - 1)].Title;
            }
            if (first == ka.Count)
                return a.width != b.width ? "The flag's size: " + b.width + " by " + b.Height : a.name != b.name ? "Named: " + b.name
                    : a.quick != null && b.quick != null && a.quick.version != b.quick.version ? "Painted on the quick mask" : "Nothing changed";
            int changed = 0, last = first;
            for (int i = first; i < ka.Count; i++) if (ka[i] != kb[i]) { changed++; last = i; }
            if (changed == 2 && ka[first] == kb[last] && ka[last] == kb[first])
                return "The order: " + b.layers[last].Title + " over " + b.layers[first].Title;
            string what = How(a.layers[first], b.layers[first]);
            // (a group's layers moved, sized or turned by its box: named for the group, as it was the group that was chosen)
            int g = Groups.Around(b.layers, first, last);
            if (g >= 0 && (changed > 1 || a.chosen == g) && (what.StartsWith("Moved: ", StringComparison.Ordinal)
                || what.StartsWith("Sized: ", StringComparison.Ordinal) || what.StartsWith("Turned: ", StringComparison.Ordinal)))
                return what.Substring(0, what.IndexOf(": ", StringComparison.Ordinal) + 2) + b.layers[g].Title;
            return changed > 1 ? what + " (and " + (changed - 1) + " more)" : what;
        }

        /// <summary>A layer (a group with its layers) moved into a group or out of one, or past another in the list, the rest as
        /// they were: in a few words; null if not so. Each layer is known by its uid, which each copy of it kept for Undo has.</summary>
        static string Moved(Design a, Design b)
        {
            int n = a.layers.Count;
            if (b.layers.Count != n) return null;
            var at = new Dictionary<int, int>(n);
            for (int i = 0; i < n; i++)
            {
                if (at.ContainsKey(a.layers[i].uid)) return null;
                at[a.layers[i].uid] = i;
            }
            bool reordered = false;
            for (int i = 0; i < n; i++)
            {
                if (!at.TryGetValue(b.layers[i].uid, out int j)) return null;
                if (j != i) reordered = true;
            }
            // (into a group or out of one: the layer whose group is another, the group's layers going with it, theirs the same)
            for (int i = 0; i < n; i++)
            {
                int j = at[b.layers[i].uid];
                int ga = Groups.Of(a.layers, j), gb = Groups.Of(b.layers, i);
                if ((ga >= 0 ? a.layers[ga].uid : 0) == (gb >= 0 ? b.layers[gb].uid : 0)) continue;
                bool into = gb >= 0 && (ga < 0 || Groups.Depth(b.layers, i) > Groups.Depth(a.layers, j));
                return into ? "Into " + b.layers[gb].Title + ": " + b.layers[i].Title : "Out of " + a.layers[ga].Title + ": " + b.layers[i].Title;
            }
            if (!reordered) return null;
            // (past another: what went up, and what went down, each the highest of its own)
            int up = -1, down = -1;
            for (int i = 0; i < n; i++)
            {
                int d = i - at[b.layers[i].uid];
                if (d > 0) up = i;
                else if (d < 0) down = i;
            }
            return up >= 0 && down >= 0 ? "The order: " + b.layers[up].Title + " over " + b.layers[down].Title : null;
        }

        static string KeyOf(Layer l)
        {
            // (a group's row without how many layers it holds: a layer taken out of it, or put in, is named for that layer)
            if (l.kind == Kind.Group) return "G[" + (l.hidden ? 1 : 0) + "," + l.opacity.ToString("R", CultureInfo.InvariantCulture) + "|" + l.text + "]";
            var s = new StringBuilder(160);
            l.Key(s, true);
            return s.ToString();
        }

        /// <summary>Whether two layers' corners are pinned the same (neither distorted, or both alike).</summary>
        static bool SamePins(Layer a, Layer b)
        {
            bool pa = Painter.Warp.Pins(a.kind, a.pin), pb = Painter.Warp.Pins(b.kind, b.pin);
            if (pa != pb) return false;
            if (!pa) return true;
            for (int k = 0; k < 8; k++) if (a.pin[k] != b.pin[k]) return false;
            return true;
        }

        /// <summary>Whether two layers are warped the same (neither warped, or both alike).</summary>
        static bool SameWarp(Layer a, Layer b)
        {
            bool wa = Warps.Warped(a), wb = Warps.Warped(b);
            if (wa != wb) return false;
            if (!wa) return true;
            if (a.warp != b.warp) return false;
            if (a.warp != Warps.Style.Grid) return a.warpBy == b.warpBy;
            for (int k = 0; k < 32; k++) if (a.grid[k] != b.grid[k]) return false;
            return true;
        }

        /// <summary>Whether two layers have the same path (neither one, or both alike).</summary>
        static bool SamePath(Layer a, Layer b)
        {
            float[] pa = a.path, pb = b.path;
            if (pa == pb) return true;
            if (pa == null || pb == null || pa.Length != pb.Length) return false;
            for (int k = 0; k < pa.Length; k++) if (pa[k] != pb[k]) return false;
            return true;
        }

        static string How(Layer a, Layer b)
        {
            string t = b.Title;
            if (a.kind != b.kind) return (b.kind == Kind.Paint ? "Made a paint layer: " : "Changed: ") + t;
            if (b.kind == Kind.Group)
            {
                // (its place and size are only its box's: not changes of its own)
                if (a.hidden != b.hidden) return (b.hidden ? "Hidden: " : "Shown: ") + t;
                if (a.text != b.text) return "Named: " + t;
                if (a.opacity != b.opacity) return "How much it is seen: " + t;
                return "Changed: " + t;
            }
            if (a.kind == Kind.Paint && (a.version != b.version || a.pw != b.pw || a.ph != b.ph)) return "Painted: " + t;
            if ((a.mask == null) != (b.mask == null)) return (b.mask != null ? "A mask added: " : "Its mask taken away: ") + t;
            if (a.mask != null && KeyOf(a.mask) != KeyOf(b.mask)) return "Its mask painted: " + t;
            if (a.hidden != b.hidden) return (b.hidden ? "Hidden: " : "Shown: ") + t;
            // (the most telling first: slanted by a side's middle, turned about a point not its middle or sized by a corner, it is
            // moved as well, and named for what was meant)
            if (!SamePins(a, b)) return "Distorted: " + t;
            if (!SameWarp(a, b)) return "Warped: " + t;
            // (made a path, or a path made another shape; its points moved, put down or taken away by the pen, its box fitted
            // round them again, so moved and sized as well)
            if (a.kind == Kind.Shape && a.form != b.form && (a.form == Form.Path || b.form == Form.Path)) return "Its shape: " + t;
            if (b.kind == Kind.Shape && b.form == Form.Path && !SamePath(a, b)) return "Its outline: " + t;
            // (words set along a path, or in a line again; the path's points moved by the pen, its box fitted round them; the
            // words moved round it, to its other side, or sized)
            if (a.Along != b.Along)
                return (b.Along ? (b.inside ? "Its words inside a path: " : "Its words along a path: ") : a.inside ? "Its words at a point: " : "Its words in a line: ") + t;
            if (b.Along && !SamePath(a, b)) return "Its path: " + t;
            if (b.Along && a.inside != b.inside) return (b.inside ? "Its words inside its path: " : "Its words along its path: ") + t;
            if (b.Along && a.justify != b.justify) return (b.justify ? "Its words justified: " : "Its words no longer justified: ") + t;
            if (b.Along && (a.alongAt != b.alongAt || a.alongUnder != b.alongUnder)) return "Its words round its path: " + t;
            if (b.Along && a.wordSize != b.wordSize) return "Its letters' size: " + t;
            // (point words typed, or their letters set again: their place moved with them to keep the side they are aligned to,
            // see Layer.KeepSide; named for the words, not the move)
            if (b.kind == Kind.Text && !b.Along && (a.text != b.text || a.font != b.font || a.bold != b.bold)) return "Its words: " + t;
            if (b.kind == Kind.Text && !b.Along && (a.spacing != b.spacing || a.leading != b.leading || a.align != b.align))
                return "Its words spaced: " + t;
            if (a.slant != b.slant || a.slantDown != b.slantDown) return "Slanted: " + t;
            if (a.turn != b.turn) return "Turned: " + t;
            if (a.w != b.w || a.h != b.h) return "Sized: " + t;
            if (a.x != b.x || a.y != b.y) return "Moved: " + t;
            if (a.bend != b.bend) return "Bent: " + t;
            if (a.opacity != b.opacity) return "How much it is seen: " + t;
            if (a.blend != b.blend || a.clipped != b.clipped) return "Blended: " + t;
            if (a.shadow != b.shadow || a.shadowColour != b.shadowColour || a.shadowX != b.shadowX || a.shadowY != b.shadowY || a.shadowSoft != b.shadowSoft
                || a.shadowSpread != b.shadowSpread || a.shadowStrength != b.shadowStrength) return "Its shadow: " + t;
            if (a.inner != b.inner || a.innerColour != b.innerColour || a.innerX != b.innerX || a.innerY != b.innerY || a.innerSoft != b.innerSoft
                || a.innerSpread != b.innerSpread || a.innerStrength != b.innerStrength) return "Its inner shadow: " + t;
            if (a.satin != b.satin || a.satinColour != b.satinColour || a.satinAngle != b.satinAngle || a.satinDistance != b.satinDistance
                || a.satinSize != b.satinSize || a.satinStrength != b.satinStrength || a.satinInvert != b.satinInvert) return "Its satin: " + t;
            if (a.colourOver != b.colourOver || a.overColour != b.overColour || a.overStrength != b.overStrength) return "Its colour overlay: " + t;
            if (a.gradientOver != b.gradientOver || a.gradientFrom != b.gradientFrom || a.gradientTo != b.gradientTo || a.gradientAngle != b.gradientAngle
                || a.gradientStrength != b.gradientStrength || a.gradientStyle != b.gradientStyle || (a.kind != Kind.Adjust && a.ramp != b.ramp)) return "Its gradient overlay: " + t;
            if (a.patternOver != b.patternOver || a.patternColour != b.patternColour || a.patternSize != b.patternSize || a.patternAngle != b.patternAngle
                || a.patternStrength != b.patternStrength || a.patternStyle != b.patternStyle) return "Its pattern overlay: " + t;
            if (a.bevel != b.bevel || a.bevelSize != b.bevelSize || a.bevelStrength != b.bevelStrength || a.bevelLight != b.bevelLight) return "Its bevel: " + t;
            if (a.text != b.text || a.font != b.font || a.bold != b.bold) return "Its words: " + t;
            if (a.spacing != b.spacing || a.leading != b.leading || a.align != b.align) return "Its words spaced: " + t;
            if (a.picture != b.picture) return "Its picture: " + t;
            if (a.kind == Kind.Adjust) return "Adjusted: " + t;
            if (a.a != b.a || a.b != b.b || a.c != b.c || a.line != b.line) return "Coloured: " + t;
            if (a.form != b.form) return "Its shape: " + t;
            if (a.count != b.count || a.detail != b.detail) return "Its shape's settings: " + t;
            return "Changed: " + t;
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
