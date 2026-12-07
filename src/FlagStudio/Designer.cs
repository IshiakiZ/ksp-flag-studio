using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Keystone;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// The flag designer: a window with the flag as it will be (drag on it to move a layer), its layers, and the chosen layer's
    /// settings. Saving paints the flag at its full size into GameData/FlagStudio/Flags, where the game finds it as it starts and
    /// where this mod puts it into the game at once; the design beside it, in PluginData/Designs, to be opened and changed again.
    /// The preview is painted on another thread whenever anything changes, so that the game does not wait for it.
    /// </summary>
    static class Designer
    {
        const int WindowId = 0x46535444;
        const float Wide = 960f, High = 656f, PreviewW = 512f, PreviewH = 320f, RightW = 410f;
        const string HoverLock = "FlagStudio_pointer", TypingLock = "FlagStudio_typing";
        const string Typed = "flagstudio:";

        static bool open;
        internal static bool Open => open;
        static Rect window = new Rect(-1f, -1f, Wide, High);
        static Design design;
        static int selected = -1;
        static int colourOf;                    // which of the layer's colours the mixer changes: 0 its own, 1 the second, 2 the third, 3 its outline's
        static Vector2 layersAt, settingsAt, designsAt, fontsAt, picturesAt, shownFontsAt;   // (each list scrolled on its own)
        const float FontRow = 22f;              // a font's button, high
        static List<string> fontsShown;         // the fonts that the words to find fit
        static string fontsFor;
        enum View { Layer, Open, Fonts, Pictures }
        static View view;
        static bool startFromFlag;              // the pictures are shown to start a new flag from, not for a layer
        static string fontFilter = "";
        static readonly List<Design> undo = new List<Design>();
        static string said = "";
        static float sayUntil;
        static Texture2D preview, checker, white;
        static Painting painting;
        static string painted;
        static bool typing;
        static Vector2 dragLast;
        static string deleteAsked;
        static List<string> designs;
        static List<GameDatabase.TextureInfo> pictures;
        static float listedAt = -10f;
        static Action later;

        // (what the settings show, as it was when the window was last laid out: a change made by a click shows from the next frame,
        // so that the window has the same things in it in every event of a frame, as the game's way of drawing windows needs)
        static Kind shownKind;
        static Form shownForm;
        static Colouring shownPaint;
        static bool shownLine, shownThree;
        static string shownFilter = "";
        static View shownView;

        sealed class Painting
        {
            public Design design;
            public string key;
            public int w, h;
            public byte[] bytes;
            public string failed;
            public volatile bool done;
        }

        static float Scale => Mathf.Max(0.5f, Mathf.Min(Mathf.Clamp(GameSettings.UI_SCALE, 0.5f, 2.5f), Mathf.Min(Screen.width / (Wide + 8f), Screen.height / (High + 8f))));

        static string Designs => Path.Combine(Path.Combine(Path.Combine(Live.GameData, "FlagStudio"), "PluginData"), "Designs");
        static string Flags => Path.Combine(Path.Combine(Live.GameData, "FlagStudio"), "Flags");

        internal static void Toggle()
        {
            if (open) Close();
            else Show();
        }

        static void Show()
        {
            open = true;
            if (design == null) design = Last() ?? Design.Start(3);
            if (selected < 0 || selected >= design.layers.Count) selected = design.layers.Count - 1;
            view = View.Layer;
            painted = null;
            try
            {
                string kept = Studio.mod != null ? Studio.mod.Kept("window") : null;
                if (kept != null && window.x < 0f)
                {
                    string[] parts = kept.Split(',');
                    window.x = float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                    window.y = float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            catch (Exception) { }
        }

        static void Close()
        {
            open = false;
            Unlock();
            Blocker.Clear();
            KeepWorking();
            Sources.Forget();
            if (preview != null) { UnityEngine.Object.Destroy(preview); preview = null; }
            painting = null;
            painted = null;
            if (Studio.mod != null && window.x >= 0f)
                Studio.mod.Keep("window", window.x.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + "," + window.y.ToString("F0", System.Globalization.CultureInfo.InvariantCulture));
        }

        internal static void SceneEnds()
        {
            Unlock();
            Blocker.Clear();
            if (open) KeepWorking();
            painting = null;
            painted = null;
        }

        static void Unlock()
        {
            InputLockManager.RemoveControlLock(HoverLock);
            InputLockManager.RemoveControlLock(TypingLock);
            typing = false;
        }

        /// <summary>A flag has changed (a file saved into a flag folder): a picture of it in the design is read again.</summary>
        internal static void FlagsChanged()
        {
            if (!open) return;
            Sources.ForgetPictures();
            painted = null;
            listedAt = -10f;
        }

        static void Say(string text)
        {
            said = text;
            sayUntil = Time.unscaledTime + 8f;
        }

        // ---- once a frame

        static int drawnFrame = -10, besideFrame = -10;
        static Rect besideShown;
        static bool letKeysGo;

        /// <summary>The window, and the button beside the game's list of flags, kept from the game's own buttons under them while
        /// they are drawn (see Blocker): a click on them is theirs alone.</summary>
        static void Shield()
        {
            Blocker.Begin();
            if (open && design != null && Time.frameCount - drawnFrame <= 2)
            {
                float s = Scale;
                Blocker.Cover(new Rect(window.x * s, window.y * s, window.width * s, window.height * s));
            }
            if (Time.frameCount - besideFrame <= 2) Blocker.Cover(besideShown);
            Blocker.End();
        }

        internal static void Step()
        {
            Shield();
            if (!open || design == null) return;
            // (the pointer over the window: a click or the wheel is for the window, not for the buildings, the craft or the camera under it)
            float scale = Scale;
            Vector2 pointer = new Vector2(Input.mousePosition.x / scale, (Screen.height - Input.mousePosition.y) / scale);
            bool over = window.Contains(pointer);
            bool held = InputLockManager.lockStack.ContainsKey(HoverLock);
            if (over && !held) InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS | ControlTypes.KSC_ALL | ControlTypes.EDITOR_SOFT_LOCK, HoverLock);
            else if (!over && held) InputLockManager.RemoveControlLock(HoverLock);
            // (and while words are being typed into it, the keys are for it: an M must not open the map)
            bool keys = InputLockManager.lockStack.ContainsKey(TypingLock);
            if (typing && !keys) InputLockManager.SetControlLock(ControlTypes.KEYBOARDINPUT, TypingLock);
            else if (!typing && keys) InputLockManager.RemoveControlLock(TypingLock);
            // (a click on the game, out of the window, takes the keys from the field typed into: they are the game's again)
            if (typing && !over && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))) letKeysGo = true;

            if (painting != null && painting.done)
            {
                long upload = System.Diagnostics.Stopwatch.GetTimestamp();
                if (painting.bytes != null) Upload(painting);
                else if (painting.failed != null) Kit.Log(Studio.Name, "could not paint the flag: " + painting.failed);
                uploads++;
                uploadWorst = Math.Max(uploadWorst, System.Diagnostics.Stopwatch.GetTimestamp() - upload);
                painted = painting.key;
                painting = null;
            }
            // (the design is looked at again only after the pointer or the keys did something in the window, or a test changed it:
            // its key, every number of every layer written out, is not made in frames where nothing can have changed)
            if (painting == null && (touched || painted == null))
            {
                touched = false;
                string key = design.Key();
                if (key != painted)
                {
                    long paint = System.Diagnostics.Stopwatch.GetTimestamp();
                    Paint(key);
                    paints++;
                    paintWorst = Math.Max(paintWorst, System.Diagnostics.Stopwatch.GetTimestamp() - paint);
                }
            }
        }

        // (for the tests: how often the preview was painted and put on the card, and the most each took on this thread)
        static int paints, uploads;
        static long paintWorst, uploadWorst;
        static bool touched = true;
        static string focusNext;
        internal static string Counts() => paints + " paints (worst " + (paintWorst * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("F2")
            + " ms to begin), " + uploads + " uploads (worst " + (uploadWorst * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("F2") + " ms)";

        static void Paint(string key)
        {
            var job = new Painting { design = Snapshot(design), key = key, w = design.width, h = design.Height };
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { job.bytes = Painter.Paint(job.design, job.w, job.h); }
                catch (Exception ex) { job.failed = ex.ToString(); }
                job.done = true;
            });
            painting = job;
        }

        /// <summary>A copy of the design for the painter, with the letters of its words and the points of its pictures.</summary>
        static Design Snapshot(Design d)
        {
            Design copy = d.Copy();
            foreach (Layer l in copy.layers)
            {
                if (l.hidden) continue;
                if (l.kind == Kind.Text) l.glyphs = Sources.Text(l.text, l.font, l.bold);
                else if (l.kind == Kind.Picture) l.image = Sources.Image(l.picture);
            }
            // (and the design's own layers know their words' size, for the box round the chosen one)
            for (int i = 0; i < d.layers.Count; i++) d.layers[i].glyphs = copy.layers[i].glyphs ?? d.layers[i].glyphs;
            return copy;
        }

        static void Upload(Painting job)
        {
            if (preview == null || preview.width != job.w || preview.height != job.h)
            {
                if (preview != null) UnityEngine.Object.Destroy(preview);
                preview = new Texture2D(job.w, job.h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Flag Studio preview" };
            }
            preview.LoadRawTextureData(job.bytes);
            preview.Apply(false);
        }

        // ---- the window

        internal static void Draw()
        {
            if (!open || design == null) return;
            if (HighLogic.Skin != null) GUI.skin = HighLogic.Skin;
            float scale = Scale;
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float wide = Screen.width / scale, high = Screen.height / scale;
            if (window.x < 0f)
            {
                window.x = Mathf.Max(0f, (wide - Wide) * 0.5f);
                window.y = Mathf.Max(0f, (high - High) * 0.5f);
            }
            window.width = Wide;
            window.height = High;
            window.x = Mathf.Clamp(window.x, 0f, Mathf.Max(0f, wide - Wide));
            window.y = Mathf.Clamp(window.y, 0f, Mathf.Max(0f, high - High));
            if (letKeysGo) { GUIUtility.keyboardControl = 0; letKeysGo = false; }
            window = GUILayout.Window(WindowId, window, Window, "Flag Studio", GUILayout.Width(Wide), GUILayout.Height(High));
            drawnFrame = Time.frameCount;
            typing = (GUI.GetNameOfFocusedControl() ?? "").StartsWith(Typed, StringComparison.Ordinal);
            GUI.matrix = before;
        }

        static void Window(int id)
        {
            long began = System.Diagnostics.Stopwatch.GetTimestamp();   // (what the window costs: Unity runs it after Draw has returned)
            Event e = Event.current;
            // (a click anywhere in the window but on a field takes the keys from the field typed into, so that after Save, or any
            // button, the game's keys are the game's again; a click on a field gives them to that field as before)
            if (e.type == EventType.MouseDown) GUIUtility.keyboardControl = 0;
            if (e.type != EventType.Layout && e.type != EventType.Repaint) touched = true;
            if (e.type == EventType.Layout && focusNext != null) { GUI.FocusControl(focusNext); focusNext = null; }
            if (e.type == EventType.Layout)
            {
                // (a list opened is made afresh: a design or a picture may have come since it was last shown)
                if (view != shownView && (view == View.Open || view == View.Pictures)) listedAt = -10f;
                shownView = view;
                shownFontsAt = fontsAt;
                shownFilter = fontFilter;
                if (selected >= 0 && selected < design.layers.Count)
                {
                    Layer l = design.layers[selected];
                    shownKind = l.kind; shownForm = l.form; shownPaint = l.paint; shownLine = l.outline > 0.0005f; shownThree = l.three;
                }
            }
            if (e.type == EventType.MouseDown || (e.type == EventType.KeyDown && typing)) Remember();

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(PreviewW));
            Preview();
            Layers();
            GUILayout.EndVertical();
            GUILayout.Space(10f);
            GUILayout.BeginVertical(GUILayout.Width(RightW));
            switch (shownView)
            {
                case View.Open: Opening(); break;
                case View.Fonts: Fonts(); break;
                case View.Pictures: Pictures(); break;
                default: Settings(); break;
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            // (the row of buttons at the window's foot in every view, wherever the view above it ends: it moved by a few pixels as
            // the views were changed)
            GUILayout.FlexibleSpace();
            Bottom();
            GUI.DragWindow(new Rect(0f, 0f, Wide, 24f));

            if (later != null)
            {
                Action now = later;
                later = null;
                try { now(); }
                catch (Exception ex) { Kit.Log(Studio.Name, "the designer: " + ex); }
            }
            Studio.Spent(true, began);
        }

        /// <summary>A change to what the window has in it (a layer added, another view), made once this event is drawn.</summary>
        static void Later(Action what) => later += what;

        static void Preview()
        {
            Rect area = GUILayoutUtility.GetRect(PreviewW, PreviewH, GUILayout.Width(PreviewW), GUILayout.Height(PreviewH));
            Event e = Event.current;
            if (e.type == EventType.Repaint)
            {
                if (checker == null)
                {
                    checker = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                    var light = new Color32(150, 150, 150, 255);
                    var dark = new Color32(105, 105, 105, 255);
                    checker.SetPixels32(new[] { light, dark, dark, light });
                    checker.Apply(false);
                }
                GUI.DrawTextureWithTexCoords(area, checker, new Rect(0f, 0f, area.width / 16f, area.height / 16f));
                if (preview != null) GUI.DrawTexture(area, preview, ScaleMode.StretchToFill, true);
                if (selected >= 0 && selected < design.layers.Count && shownView == View.Layer) Outline(area, design.layers[selected]);
            }
            int control = GUIUtility.GetControlID(0x46535450, FocusType.Passive, area);
            switch (e.GetTypeForControl(control))
            {
                case EventType.MouseDown:
                    if (e.button != 0 || !area.Contains(e.mousePosition)) break;
                    int hit = Pick(area, e.mousePosition);
                    if (hit >= 0 && (hit != selected || shownView != View.Layer)) Later(() => { selected = hit; view = View.Layer; });
                    GUIUtility.hotControl = control;
                    GUIUtility.keyboardControl = 0;
                    dragLast = e.mousePosition;
                    e.Use();
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != control) break;
                    if (selected >= 0 && selected < design.layers.Count)
                    {
                        Layer l = design.layers[selected];
                        Vector2 by = e.mousePosition - dragLast;
                        l.x = Mathf.Clamp(l.x + by.x / area.width, -0.5f, 1.5f);
                        l.y = Mathf.Clamp(l.y + by.y / area.height, -0.5f, 1.5f);
                    }
                    dragLast = e.mousePosition;
                    e.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == control) { GUIUtility.hotControl = 0; e.Use(); }
                    break;
            }
        }

        /// <summary>Which layer is under a point of the preview: the chosen one if it is there, else the topmost (none: -1).</summary>
        static int Pick(Rect area, Vector2 at)
        {
            if (selected >= 0 && selected < design.layers.Count && Inside(design.layers[selected], area, at)) return selected;
            for (int i = design.layers.Count - 1; i >= 0; i--)
                if (!design.layers[i].hidden && Inside(design.layers[i], area, at)) return i;
            return -1;
        }

        static bool Inside(Layer l, Rect area, Vector2 at)
        {
            Painter.Size(l, area.height, out float hw, out float hh);
            float dx = at.x - (area.x + l.x * area.width), dy = at.y - (area.y + l.y * area.height);
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            float lx = dx * cos + dy * sin, ly = -dx * sin + dy * cos;
            return Mathf.Abs(lx) <= hw && Mathf.Abs(ly) <= hh;
        }

        /// <summary>A dotted box round the chosen layer, turned as it is.</summary>
        static void Outline(Rect area, Layer l)
        {
            if (white == null)
            {
                white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                white.SetPixel(0, 0, Color.white);
                white.Apply(false);
            }
            Painter.Size(l, area.height, out float hw, out float hh);
            Vector2 c = new Vector2(area.x + l.x * area.width, area.y + l.y * area.height);
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            Vector2 At(float x, float y) => c + new Vector2(x * cos - y * sin, x * sin + y * cos);
            Vector2[] corners = { At(-hw, -hh), At(hw, -hh), At(hw, hh), At(-hw, hh) };
            Color was = GUI.color;
            for (int k = 0; k < 4; k++)
            {
                Vector2 a = corners[k], b = corners[(k + 1) % 4];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 4f));
                for (int i = 0; i <= steps; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                    if (!area.Contains(p)) continue;
                    GUI.color = (i & 1) == 0 ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0f, 0f, 0f, 0.9f);
                    GUI.DrawTexture(new Rect(p.x - 1f, p.y - 1f, 2f, 2f), white);
                }
            }
            GUI.color = was;
        }

        static void Layers()
        {
            GUILayout.Space(6f);
            layersAt = GUILayout.BeginScrollView(layersAt, GUILayout.Height(150f));
            int count = design.layers.Count;
            for (int i = count - 1; i >= 0; i--)
            {
                Layer l = design.layers[i];
                int at = i;
                GUILayout.BeginHorizontal();
                bool seen = GUILayout.Toggle(!l.hidden, "", GUILayout.Width(22f));
                if (seen == l.hidden) l.hidden = !seen;
                if (GUILayout.Toggle(i == selected, l.Title, GUI.skin.button) && i != selected) Later(() => { selected = at; view = View.Layer; });
                GUI.enabled = i < count - 1;
                if (GUILayout.Button("Up", GUILayout.Width(40f))) Later(() => Swap(at, at + 1));
                GUI.enabled = i > 0;
                if (GUILayout.Button("Down", GUILayout.Width(52f))) Later(() => Swap(at, at - 1));
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Shape")) Later(() => Add(new Layer { x = 0.5f, y = 0.5f, w = 0.45f, h = 0.45f, a = Color.white }, Form.Star));
            if (GUILayout.Button("+ Stripes")) Later(() =>
            {
                var l = new Layer { x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f, paint = Colouring.Stripes, stripes = 5, a = new Color(0.784f, 0.063f, 0.180f), b = Color.white };
                Add(l, Form.Rectangle);
            });
            if (GUILayout.Button("+ Words")) Later(() => Add(new Layer { kind = Kind.Text, text = "KERBAL", x = 0.5f, y = 0.8f, h = 0.16f, a = Color.white, bold = true }, Form.Rectangle));
            if (GUILayout.Button("+ Picture")) Later(() =>
            {
                Add(new Layer { kind = Kind.Picture, x = 0.5f, y = 0.5f, w = 0.6f, h = 0.6f }, Form.Rectangle);
                startFromFlag = false;
                view = View.Pictures;
            });
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = selected >= 0 && selected < count;
            if (GUILayout.Button("A copy of it")) Later(() =>
            {
                if (selected < 0 || selected >= design.layers.Count) return;
                Layer copy = design.layers[selected].Copy();
                copy.x = Mathf.Min(1.5f, copy.x + 0.03f);
                copy.y = Mathf.Min(1.5f, copy.y + 0.03f);
                design.layers.Insert(selected + 1, copy);
                selected++;
            });
            if (GUILayout.Button("Take it away")) Later(() =>
            {
                if (selected < 0 || selected >= design.layers.Count) return;
                design.layers.RemoveAt(selected);
                selected = Mathf.Min(selected, design.layers.Count - 1);
            });
            GUI.enabled = undo.Count > 0;
            if (GUILayout.Button("Undo")) Later(Undo);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        static void Add(Layer l, Form form)
        {
            if (l.kind == Kind.Shape) l.Begin(form);
            int at = selected >= 0 && selected < design.layers.Count ? selected + 1 : design.layers.Count;
            design.layers.Insert(at, l);
            selected = at;
            view = View.Layer;
            colourOf = 0;
        }

        static void Swap(int a, int b)
        {
            if (a < 0 || b < 0 || a >= design.layers.Count || b >= design.layers.Count) return;
            Layer keep = design.layers[a];
            design.layers[a] = design.layers[b];
            design.layers[b] = keep;
            if (selected == a) selected = b;
            else if (selected == b) selected = a;
        }

        // ---- undoing

        static void Remember()
        {
            if (design == null) return;
            if (undo.Count > 0 && undo[undo.Count - 1].Key() == design.Key()) return;
            undo.Add(design.Copy());
            if (undo.Count > 80) undo.RemoveAt(0);
        }

        static void Undo()
        {
            string now = design.Key();
            while (undo.Count > 0)
            {
                Design back = undo[undo.Count - 1];
                undo.RemoveAt(undo.Count - 1);
                if (back.Key() == now) continue;
                back.name = design.name;
                design = back;
                selected = Mathf.Clamp(selected, -1, design.layers.Count - 1);
                return;
            }
        }

        // ---- the chosen layer's settings

        static readonly string[] Kinds = { "Shape", "Words", "Picture" };
        static readonly string[] Paints = { "One colour", "Fading", "Stripes" };
        static readonly string[] Runs = { "Across", "Down", "Rising", "Falling" };

        static void Settings()
        {
            settingsAt = GUILayout.BeginScrollView(settingsAt, GUILayout.Height(High - 92f));
            if (selected < 0 || selected >= design.layers.Count)
            {
                GUILayout.Label("Choose a layer on the left, or add one.", Host.Rich);
                GUILayout.EndScrollView();
                return;
            }
            Layer l = design.layers[selected];
            int kind = GUILayout.Toolbar((int)l.kind, Kinds);
            if (kind != (int)l.kind)
            {
                l.kind = (Kind)kind;
                if (l.kind == Kind.Text) l.h = Mathf.Min(l.h, 0.25f);
                if (l.kind == Kind.Picture && string.IsNullOrEmpty(l.picture)) Later(() => { startFromFlag = false; view = View.Pictures; });
            }
            GUILayout.Space(4f);
            switch (shownKind)
            {
                case Kind.Shape:
                {
                    int form = GUILayout.SelectionGrid((int)l.form, Layer.FormNames, 4);
                    if (form != (int)l.form) l.Begin((Form)form);
                    break;
                }
                case Kind.Text:
                {
                    GUI.SetNextControlName(Typed + "text");
                    l.text = GUILayout.TextField(l.text ?? "", 60);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Font", GUILayout.Width(44f));
                    GUILayout.Label(string.IsNullOrEmpty(l.font) ? "the game's own (Arial)" : l.font, GUILayout.ExpandWidth(true));
                    if (GUILayout.Button("Choose…", GUILayout.Width(80f))) Later(() => view = View.Fonts);
                    GUILayout.EndHorizontal();
                    l.bold = GUILayout.Toggle(l.bold, "Bold");
                    break;
                }
                case Kind.Picture:
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(string.IsNullOrEmpty(l.picture) ? "No picture chosen" : l.picture, GUILayout.ExpandWidth(true));
                    if (GUILayout.Button("Choose…", GUILayout.Width(80f))) Later(() => { startFromFlag = false; view = View.Pictures; });
                    GUILayout.EndHorizontal();
                    if (GUILayout.Button("Its own shape (width from height)"))
                    {
                        Texture2D texture = string.IsNullOrEmpty(l.picture) ? null : GameDatabase.Instance.GetTexture(l.picture, false);
                        if (texture != null && texture.height > 0) l.w = l.h * texture.width / texture.height;
                    }
                    break;
                }
            }

            GUILayout.Space(6f);
            GUILayout.Label("<b>Where</b>", Host.Rich);
            l.x = Row("Across", l.x, 0f, 1f, Percent(l.x));
            l.y = Row("Down", l.y, 0f, 1f, Percent(l.y));
            if (shownKind != Kind.Text) l.w = Row("Width", l.w, 0.02f, 2f, Percent(l.w));
            l.h = Row(shownKind == Kind.Text ? "Size" : "Height", l.h, 0.02f, shownKind == Kind.Text ? 0.8f : 1.2f, Percent(l.h));
            l.turn = Row("Turned", l.turn, -180f, 180f, l.turn.ToString("F0") + "°");
            l.opacity = Row("Seen", l.opacity, 0f, 1f, Percent(l.opacity));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("The whole flag")) { l.x = 0.5f; l.y = 0.5f; l.turn = 0f; if (shownKind == Kind.Text) l.h = 0.5f; else { l.w = Design.Aspect; l.h = 1f; } }
            if (GUILayout.Button("In the middle")) { l.x = 0.5f; l.y = 0.5f; }
            if (GUILayout.Button("Level")) l.turn = 0f;
            GUILayout.EndHorizontal();
            GUILayout.Label("Sizes are of the flag's height, both ways (so a shape as wide as it is high is round), places of its width and height.", Host.Small);

            if (shownKind == Kind.Shape)
            {
                switch (shownForm)
                {
                    case Form.Star:
                        l.count = Mathf.RoundToInt(Row("Points", l.count, 3f, 12f, l.count.ToString()));
                        l.detail = Row("Inner points", l.detail, 0.1f, 0.9f, Percent(l.detail));
                        break;
                    case Form.Polygon:
                        l.count = Mathf.RoundToInt(Row("Sides", l.count, 3f, 12f, l.count.ToString()));
                        break;
                    case Form.Rectangle:
                        l.detail = Row("Round corners", l.detail, 0f, 1f, Percent(l.detail));
                        break;
                    case Form.Ring:
                        l.detail = Row("Hole", l.detail, 0.1f, 0.95f, Percent(l.detail));
                        break;
                    case Form.Cross:
                    case Form.Saltire:
                    case Form.Chevron:
                        l.detail = Row("Thickness", l.detail, 0.04f, 0.9f, Percent(l.detail));
                        break;
                    case Form.Crescent:
                        l.detail = Row("Thinness", l.detail, 0.5f, 0.95f, Percent(l.detail));
                        break;
                }
            }

            if (shownKind != Kind.Picture)
            {
                GUILayout.Space(6f);
                GUILayout.Label("<b>Colour</b>", Host.Rich);
                int paint = GUILayout.Toolbar((int)l.paint, Paints);
                if (paint != (int)l.paint) l.paint = (Colouring)paint;
                if (shownPaint == Colouring.Stripes)
                {
                    l.stripes = Mathf.RoundToInt(Row("Stripes", l.stripes, 2f, 15f, l.stripes.ToString()));
                    l.three = GUILayout.Toggle(l.three, "Three colours");
                }
                if (shownPaint != Colouring.Plain) l.run = GUILayout.Toolbar(Mathf.Clamp(l.run, 0, 3), Runs);
                l.outline = Row("Outline", l.outline, 0f, 0.08f, l.outline <= 0.0005f ? "none" : Percent(l.outline));
                Colours(l);
            }
            GUILayout.EndScrollView();
        }

        static readonly Color[] Palette =
        {
            Hex("C8102E"), Hex("8D1B3D"), Hex("FF8200"), Hex("FFCD00"), Hex("E8C547"), Hex("009A44"), Hex("00573F"), Hex("7BC043"),
            Hex("75AADB"), Hex("0072CE"), Hex("0033A0"), Hex("012169"), Hex("5B2C83"), Hex("7B3F00"), Hex("FFFFFF"), Hex("000000"),
        };

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.magenta;

        static void Colours(Layer l)
        {
            bool second = shownPaint != Colouring.Plain, third = shownPaint == Colouring.Stripes && shownThree;
            if ((colourOf == 1 && !second) || (colourOf == 2 && !third) || (colourOf == 3 && !shownLine)) colourOf = 0;
            GUILayout.BeginHorizontal();
            Tab(0, shownPaint == Colouring.Fade ? "From" : shownPaint == Colouring.Stripes ? "First" : "Colour", l.a);
            if (second) Tab(1, shownPaint == Colouring.Fade ? "To" : "Second", l.b);
            if (third) Tab(2, "Third", l.c);
            if (shownLine) Tab(3, "Outline", l.line);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            Color now = Get(l, colourOf);
            Color mixed = Host.Mixer(now, Typed + "colour");
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(18f);
                for (int i = 0; i < 8; i++)
                {
                    if (Host.Pick(Palette[row * 8 + i], 34f, 20f)) mixed = Palette[row * 8 + i];
                    GUILayout.Space(3f);
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            if (mixed != now) Set(l, colourOf, mixed);
        }

        static void Tab(int which, string name, Color colour)
        {
            GUILayout.BeginVertical(GUILayout.Width(70f));
            if (Host.Pick(colour, 60f, 22f)) colourOf = which;
            GUILayout.Label(which == colourOf ? "<b><color=#ffd040>" + name + "</color></b>" : name, Host.Small);
            GUILayout.EndVertical();
        }

        static Color Get(Layer l, int which) => which == 1 ? l.b : which == 2 ? l.c : which == 3 ? l.line : l.a;

        static void Set(Layer l, int which, Color colour)
        {
            colour.a = 1f;
            if (which == 1) l.b = colour;
            else if (which == 2) l.c = colour;
            else if (which == 3) l.line = colour;
            else l.a = colour;
        }

        static string Percent(float v) => (v * 100f).ToString("F0") + "%";

        static float Row(string label, float value, float least, float most, string shown)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(96f));
            float now = GUILayout.HorizontalSlider(value, least, most, GUILayout.ExpandWidth(true));
            GUILayout.Label(shown, Host.Number, GUILayout.Width(54f));
            GUILayout.EndHorizontal();
            return now;
        }

        // ---- new, open

        static void Opening()
        {
            GUILayout.Label("<b>Start a new flag</b>", Host.Rich);
            int start = GUILayout.SelectionGrid(-1, Design.Starts, 2);
            if (start >= 0) Later(() => New(Design.Start(start)));
            if (GUILayout.Button("From a flag or picture already in the game…")) Later(() => { startFromFlag = true; view = View.Pictures; });
            GUILayout.Space(8f);
            GUILayout.Label("<b>Your flags</b>, to change again", Host.Rich);
            if (designs == null || (Event.current.type == EventType.Layout && listedAt < 0f)) List();
            // (no taller than the window has room for: by hand, 2026-12-07, this view ran 43 pixels past the window's foot, its row of
            // buttons there cut off)
            designsAt = GUILayout.BeginScrollView(designsAt, GUILayout.Height(High - 380f));
            if (designs.Count == 0) GUILayout.Label("None saved yet.", Host.Small);
            foreach (string name in designs)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(name)) Later(() => OpenDesign(name));
                if (GUILayout.Button(deleteAsked == name ? "Sure?" : "Forget", GUILayout.Width(64f)))
                {
                    if (deleteAsked == name) Later(() => Forget(name));
                    else deleteAsked = name;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.Label("Forgetting a design keeps its flag, in GameData/FlagStudio/Flags, for the craft that fly it.", Host.Small);
            if (GUILayout.Button("Back")) Later(() => view = View.Layer);
        }

        static void List()
        {
            listedAt = Time.unscaledTime;
            designs = new List<string>();
            try
            {
                if (Directory.Exists(Designs))
                    foreach (string path in Directory.GetFiles(Designs, "*.cfg"))
                    {
                        string name = Path.GetFileNameWithoutExtension(path);
                        if (!name.StartsWith("_", StringComparison.Ordinal)) designs.Add(name);
                    }
            }
            catch (Exception) { }
            designs.Sort(StringComparer.OrdinalIgnoreCase);
            pictures = new List<GameDatabase.TextureInfo>();
            foreach (GameDatabase.TextureInfo info in GameDatabase.Instance.databaseTexture)
            {
                if (info == null || info.texture == null || info.name == null) continue;
                int slash = info.name.LastIndexOf('/');
                if (slash <= 0) continue;
                string folder = info.name.Substring(0, slash);
                string last = folder.Substring(folder.LastIndexOf('/') + 1);
                if (Live.IsFlagFolder(last) || folder.Equals("FlagStudio/Pictures", StringComparison.OrdinalIgnoreCase)) pictures.Add(info);
            }
        }

        static void New(Design d)
        {
            d.name = "";
            design = d;
            selected = design.layers.Count - 1;
            view = View.Layer;
            colourOf = 0;
        }

        static void OpenDesign(string name)
        {
            try
            {
                Design d = Design.Load(ConfigNode.Load(Path.Combine(Designs, name + ".cfg"))?.GetNode("FLAGDESIGN"));
                if (d == null) { Say("Could not read the design " + name + "."); return; }
                if (string.IsNullOrEmpty(d.name)) d.name = name;
                design = d;
                selected = design.layers.Count - 1;
                view = View.Layer;
                colourOf = 0;
            }
            catch (Exception ex) { Say("Could not read the design " + name + ": " + ex.Message); }
        }

        static void Forget(string name)
        {
            try { File.Delete(Path.Combine(Designs, name + ".cfg")); Say("Forgot the design " + name + " (its flag stays)."); }
            catch (Exception ex) { Say("Could not forget " + name + ": " + ex.Message); }
            deleteAsked = null;
            listedAt = -10f;
        }

        static void KeepWorking()
        {
            if (design == null) return;
            try
            {
                Directory.CreateDirectory(Designs);
                var root = new ConfigNode();
                root.AddNode(design.Save());
                root.Save(Path.Combine(Designs, "_working.cfg"));
            }
            catch (Exception ex) { Kit.Log(Studio.Name, "could not keep the design being made: " + ex.Message); }
        }

        static Design Last()
        {
            try
            {
                string path = Path.Combine(Designs, "_working.cfg");
                if (File.Exists(path)) return Design.Load(ConfigNode.Load(path)?.GetNode("FLAGDESIGN"));
            }
            catch (Exception) { }
            return null;
        }

        // ---- fonts and pictures

        static void Fonts()
        {
            GUILayout.Label("<b>Font</b> (every font on this computer)", Host.Rich);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Find", GUILayout.Width(40f));
            GUI.SetNextControlName(Typed + "find");
            fontFilter = GUILayout.TextField(fontFilter ?? "", 40);
            GUILayout.EndHorizontal();
            if (selected < 0 || selected >= design.layers.Count) { if (GUILayout.Button("Back")) Later(() => view = View.Layer); return; }
            Layer l = design.layers[selected];
            if (GUILayout.Button("The game's own (Arial)")) { l.font = ""; Later(() => view = View.Layer); }
            if (fontsFor != shownFilter || fontsShown == null)
            {
                fontsFor = shownFilter;
                fontsShown = new List<string>();
                foreach (string name in Sources.Installed)
                    if (shownFilter.Length == 0 || name.IndexOf(shownFilter, StringComparison.OrdinalIgnoreCase) >= 0) fontsShown.Add(name);
            }
            // (only the rows in sight are drawn, the rest stood in for by empty space: by where the list was scrolled to when this
            // event was laid out, so that the same rows are drawn in every event of it)
            float row = FontRow + Mathf.Max(GUI.skin.button.margin.top, GUI.skin.button.margin.bottom);
            // (no taller than the window has room for: by hand, 2026-12-07, the list made the window 20 pixels taller than its other views)
            float tall = High - 226f;
            int first = Mathf.Clamp((int)(shownFontsAt.y / row) - 1, 0, fontsShown.Count);
            int last = Mathf.Clamp(first + (int)(tall / row) + 3, first, fontsShown.Count);
            fontsAt = GUILayout.BeginScrollView(fontsAt, GUILayout.Height(tall));
            if (first > 0) GUILayout.Space(first * row);
            for (int i = first; i < last; i++)
            {
                string name = fontsShown[i];
                if (GUILayout.Button(name, GUILayout.Height(FontRow))) { l.font = name; Later(() => view = View.Layer); }
            }
            if (last < fontsShown.Count) GUILayout.Space((fontsShown.Count - last) * row);
            GUILayout.EndScrollView();
            if (GUILayout.Button("Back")) Later(() => view = View.Layer);
        }

        static void Pictures()
        {
            GUILayout.Label(startFromFlag ? "<b>Start from</b> a flag (it becomes the flag's first layer)" : "<b>Picture</b>: every flag in the game, and the pictures in GameData/FlagStudio/Pictures", Host.Rich);
            if (pictures == null || (Event.current.type == EventType.Layout && listedAt < 0f)) List();
            // (no taller than the window has room for, and with no bar to move it sideways: by hand, 2026-12-07, the list made the
            // window 28 pixels taller than its other views, with a bar under it that moved it a few pixels)
            picturesAt = GUILayout.BeginScrollView(picturesAt, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(High - 184f));
            for (int i = 0; i < pictures.Count; i += 4)
            {
                GUILayout.BeginHorizontal();
                for (int k = i; k < i + 4 && k < pictures.Count; k++)
                {
                    GameDatabase.TextureInfo info = pictures[k];
                    GUILayout.BeginVertical(GUILayout.Width(90f));
                    if (GUILayout.Button(info.texture, GUILayout.Width(86f), GUILayout.Height(56f)))
                    {
                        string url = info.name;
                        Later(() => Chose(url));
                    }
                    string name = info.name.Substring(info.name.LastIndexOf('/') + 1);
                    GUILayout.Label(name.Length > 14 ? name.Substring(0, 13) + "…" : name, Host.Small, GUILayout.Width(86f));
                    GUILayout.EndVertical();
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Back")) Later(() => view = startFromFlag ? View.Open : View.Layer);
        }

        static void Chose(string url)
        {
            Texture2D texture = GameDatabase.Instance.GetTexture(url, false);
            float aspect = texture != null && texture.height > 0 ? texture.width / (float)texture.height : Design.Aspect;
            if (startFromFlag)
            {
                var d = new Design();
                d.layers.Add(new Layer { kind = Kind.Picture, picture = url, x = 0.5f, y = 0.5f, h = 1f, w = Mathf.Min(2f, aspect) });
                New(d);
                startFromFlag = false;
                return;
            }
            if (selected < 0 || selected >= design.layers.Count) return;
            Layer l = design.layers[selected];
            l.kind = Kind.Picture;
            l.picture = url;
            l.w = Mathf.Min(2f, l.h * aspect);
            view = View.Layer;
        }

        // ---- the bottom of the window

        static bool Craft => HighLogic.LoadedSceneIsEditor || (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null);

        static void Bottom()
        {
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", GUILayout.Width(42f));
            GUI.SetNextControlName(Typed + "name");
            design.name = GUILayout.TextField(design.name ?? "", 40, GUILayout.Width(170f));
            if (GUILayout.Button("Save", GUILayout.Width(64f))) Later(() => Save(null));
            GUI.enabled = HighLogic.CurrentGame != null;
            if (GUILayout.Button("Use as agency flag", GUILayout.Width(150f))) Later(() => Save("agency"));
            GUI.enabled = Craft;
            if (GUILayout.Button(HighLogic.LoadedSceneIsFlight ? "Use on this vessel" : "Use on this craft", GUILayout.Width(140f))) Later(() => Save("craft"));
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(design.width >= 512 ? "512 x 320" : "256 x 160", GUILayout.Width(86f))) design.width = design.width >= 512 ? 256 : 512;
            if (GUILayout.Button("New, open…", GUILayout.Width(100f))) Later(() => view = View.Open);
            if (GUILayout.Button("Close", GUILayout.Width(64f))) Later(Close);
            GUILayout.EndHorizontal();
            GUILayout.Label(Time.unscaledTime < sayUntil ? said : "Drag on the flag to move the chosen layer. Saved flags go into GameData/FlagStudio/Flags, a flag folder like any other.", Host.Small);
        }

        static string Clean(string name)
        {
            var s = new StringBuilder();
            foreach (char ch in name ?? "")
                if (char.IsLetterOrDigit(ch) || ch == ' ' || ch == '-' || ch == '_') s.Append(ch);
            string clean = s.ToString().Trim();
            if (clean.Length > 40) clean = clean.Substring(0, 40).Trim();
            return clean;
        }

        /// <summary>
        /// The flag painted at its full size and saved (PNG), put into the game at once (into the same texture where the flag is already
        /// shown, so that it changes wherever it is), and the design kept beside it; then used, where asked.
        /// </summary>
        static void Save(string then)
        {
            string name = Clean(design.name);
            if (name.Length == 0) name = "My flag";
            design.name = name;
            try
            {
                int W = design.width, H = design.Height;
                byte[] raw = Painter.Paint(Snapshot(design), W, H);
                var texture = new Texture2D(W, H, TextureFormat.RGBA32, false);
                texture.LoadRawTextureData(raw);
                texture.Apply(false);
                byte[] png = texture.EncodeToPNG();
                UnityEngine.Object.Destroy(texture);

                Directory.CreateDirectory(Flags);
                string path = Path.Combine(Flags, name + ".png");
                File.WriteAllBytes(path, png);
                string url = "FlagStudio/Flags/" + name;
                Live.Wrote(path, url);
                Moving.Stop(url);
                GameDatabase.TextureInfo info = GameDatabase.Instance.GetTextureInfo(url);
                if (info != null && info.texture != null) Live.Load(info.texture, png);
                else
                {
                    var made = new Texture2D(2, 2, TextureFormat.ARGB32, true);
                    Live.Load(made, png);
                    Live.Add(url, path, made);
                }

                Directory.CreateDirectory(Designs);
                var root = new ConfigNode();
                root.AddNode(design.Save());
                root.Save(Path.Combine(Designs, name + ".cfg"));
                listedAt = -10f;
                Kit.Log(Studio.Name, "saved the flag " + url + " (" + W + " by " + H + ")");
                Say("Saved as " + url + ".");
                if (then != null) Use(url, then);
            }
            catch (Exception ex)
            {
                Kit.Log(Studio.Name, "could not save the flag " + name + ": " + ex);
                Say("Could not save it: " + ex.Message);
            }
        }

        /// <summary>A flag made the agency's (the flag pole, and new craft), or the craft's own.</summary>
        static void Use(string url, string how)
        {
            if (how == "agency" && HighLogic.CurrentGame != null)
            {
                HighLogic.CurrentGame.flagURL = url;
                GameEvents.onFlagSelect.Fire(url);
                Say("Saved as " + url + ", and it is the agency's flag now.");
            }
            else if (how == "craft")
            {
                if (HighLogic.LoadedSceneIsEditor)
                {
                    EditorLogic.FlagURL = url;
                    GameEvents.onMissionFlagSelect.Fire(url);
                    try
                    {
                        if (EditorLogic.fetch != null && EditorLogic.fetch.flagBrowserButton != null)
                            EditorLogic.fetch.flagBrowserButton.SetFlag(GameDatabase.Instance.GetTexture(url, false));
                    }
                    catch (Exception) { }
                    Say("Saved as " + url + ", and it is this craft's flag now.");
                }
                else if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null)
                {
                    foreach (Part part in FlightGlobals.ActiveVessel.parts)
                    {
                        part.flagURL = url;
                        foreach (FlagDecal decal in part.FindModulesImplementing<FlagDecal>()) decal.UpdateFlagTexture();
                    }
                    Say("Saved as " + url + ", and it is this vessel's flag now.");
                }
            }
        }

        /// <summary>
        /// For the tests (Studio.Probe "design ..."): "start N" (one of the starting designs), "name TEXT", "words TEXT" (a layer of
        /// words), "font NAME" (the chosen words'), "picture URL" (a layer of it), "view fonts|pictures|open|layer", "fonts" (how many),
        /// "move X Y" (the chosen layer, as fractions of the flag), "save", "agency", "craft" (as the buttons), "said", "layers".
        /// </summary>
        internal static string Test(string arg)
        {
            string[] w = (arg ?? "").Trim().Split(new[] { ' ' }, 2);
            string what = w[0].ToLowerInvariant(), rest = w.Length > 1 ? w[1].Trim() : "";
            if (!open) Show();
            touched = true;
            switch (what)
            {
                case "start":
                    int.TryParse(rest, out int n);
                    New(Design.Start(Mathf.Clamp(n, 0, Design.Starts.Length - 1)));
                    return "started from " + Design.Starts[Mathf.Clamp(n, 0, Design.Starts.Length - 1)];
                case "name": design.name = rest; return "named " + rest;
                case "words":
                    Remember();
                    Add(new Layer { kind = Kind.Text, text = rest.Length > 0 ? rest : "KERBAL", x = 0.5f, y = 0.8f, h = 0.16f, a = Color.white, bold = true }, Form.Rectangle);
                    return "words added";
                case "move":
                    if (selected < 0 || selected >= design.layers.Count) return "no layer chosen";
                    string[] xy = rest.Split(' ');
                    if (xy.Length < 2 || !float.TryParse(xy[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
                        || !float.TryParse(xy[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)) return "move X Y";
                    Remember();
                    design.layers[selected].x = x;
                    design.layers[selected].y = y;
                    return "moved to " + x + ", " + y;
                case "focus":
                    // (focus NAME: the keys to the designer's field of that name, as a click in it gives them; "focus none": to nothing)
                    focusNext = rest == "none" ? "" : Typed + (rest.Length > 0 ? rest : "name");
                    return "the keys go to " + (focusNext.Length > 0 ? focusNext : "nothing") + " from the next frame";
                case "typing": return "typing " + typing + "; the keys locked from the game: " + InputLockManager.IsLocked(ControlTypes.KEYBOARDINPUT);
                case "text":
                    if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Text) return "no words chosen";
                    Remember();
                    design.layers[selected].text = rest;
                    return "the words are " + rest;
                case "font":
                    if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Text) return "no words chosen";
                    Remember();
                    design.layers[selected].font = rest;
                    return "the font is " + (rest.Length > 0 ? rest : "the game's own");
                case "picture":
                    Remember();
                    Add(new Layer { kind = Kind.Picture, x = 0.5f, y = 0.5f, w = 0.6f, h = 0.6f }, Form.Rectangle);
                    startFromFlag = false;
                    Chose(rest);
                    return "a picture of " + rest;
                case "view":
                    view = rest == "fonts" ? View.Fonts : rest == "pictures" ? View.Pictures : rest == "open" ? View.Open : View.Layer;
                    return "the view is " + view;
                case "counts": return Counts() + "; " + Sources.Said();
                case "fonts": return Sources.Installed.Length + " fonts: " + string.Join(", ", Sources.Installed, 0, Math.Min(12, Sources.Installed.Length));
                case "blocker": return Blocker.Said();
                case "save": Save(null); return said;
                case "agency": Save("agency"); return said;
                case "craft": Save("craft"); return said;
                case "layers":
                    var s = new StringBuilder();
                    for (int i = 0; i < design.layers.Count; i++) s.Append(i == selected ? "*" : "").Append(design.layers[i].Title).Append("; ");
                    return s.ToString();
                default: return said + " | painted " + (painted ?? "nothing") .Length + " | " + (design != null ? design.name + ", " + design.layers.Count + " layers" : "no design");
            }
        }

        // ---- beside the game's own list of flags

        /// <summary>While the game's list of flags is open (at the flag pole, or the craft's flag in the editor), a button for the designer.</summary>
        internal static void Beside()
        {
            if (open) return;
            if (!InputLockManager.lockStack.ContainsKey("flagPoleFacility") && !InputLockManager.lockStack.ContainsKey("FlagBrowser")) return;
            if (HighLogic.Skin != null) GUI.skin = HighLogic.Skin;
            float scale = Mathf.Clamp(GameSettings.UI_SCALE, 0.5f, 2.5f);
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float wide = Screen.width / scale, high = Screen.height / scale;
            // (just under the game's list of flags, or over it where there is no room under it: not at the top of the screen, where
            // the craft's name is in the buildings)
            var area = new Rect(wide * 0.5f - 160f, 10f, 320f, 64f);
            if (ListOnScreen(out Rect list))
            {
                float x = Mathf.Clamp(list.center.x / scale - 160f, 0f, Mathf.Max(0f, wide - 320f));
                float under = list.yMax / scale + 6f, over = list.yMin / scale - 70f;
                if (under + 64f <= high) area = new Rect(x, under, 320f, 64f);
                else if (over >= 0f) area = new Rect(x, over, 320f, 64f);
            }
            besideShown = new Rect(area.x * scale, area.y * scale, area.width * scale, area.height * scale);
            besideFrame = Time.frameCount;
            GUILayout.BeginArea(area);
            if (GUILayout.Button("Design a flag (Flag Studio)", GUILayout.Height(30f))) Toggle();
            GUILayout.Label("Saved flags join this list when it is next opened.", Host.Small);
            GUILayout.EndArea();
            GUI.matrix = before;
        }

        static FlagBrowser list;
        static float listSought = -10f;
        static System.Reflection.FieldInfo listWindow;
        static readonly Vector3[] corners = new Vector3[4];

        /// <summary>Where the game's list of flags is on the screen, in the screen's points from its top left.</summary>
        static bool ListOnScreen(out Rect where)
        {
            where = default(Rect);
            if (list == null && Time.unscaledTime - listSought > 0.5f)
            {
                listSought = Time.unscaledTime;
                list = UnityEngine.Object.FindObjectOfType<FlagBrowser>();
            }
            if (list == null) return false;
            if (listWindow == null)
                listWindow = typeof(FlagBrowser).GetField("dialog", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var window = listWindow != null ? listWindow.GetValue(list) as PopupDialog : null;
            var rect = window != null ? window.transform as RectTransform : null;
            Camera eye = KSP.UI.UIMasterController.Instance != null ? KSP.UI.UIMasterController.Instance.uiCamera : null;
            if (rect == null || eye == null) return false;
            rect.GetWorldCorners(corners);
            Vector2 low = RectTransformUtility.WorldToScreenPoint(eye, corners[0]), up = RectTransformUtility.WorldToScreenPoint(eye, corners[2]);
            where = Rect.MinMaxRect(low.x, Screen.height - up.y, up.x, Screen.height - low.y);
            return where.width > 50f && where.height > 50f;
        }
    }
}
