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
    static partial class Designer
    {
        const int WindowId = 0x46535444;
        const float Wide = 960f, High = 656f, PreviewW = 512f, PreviewH = 320f, RightW = 410f;
        const string HoverLock = "FlagStudio_pointer", TypingLock = "FlagStudio_typing", KeysLock = "FlagStudio_keys";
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
        enum View { Layer, Open, Fonts, Pictures, Adjust, History }
        static View view;
        static bool startFromFlag;              // the pictures are shown to start a new flag from, not for a layer
        static string fontFilter = "";
        static readonly List<Design> undo = new List<Design>(), redo = new List<Design>();
        static bool dropped;                    // (a step let go from Undo's oldest end: the first kept is not as the flag began)
        static string afterUndo;                // the design as Undo or Redo left it: changed since, and what Redo would bring back is gone
        static Tool tool, shownTool;            // what the pointer does on the flag
        static Tool dragging;                   // what it is doing, with a button held
        static float zoom = 1f;                 // the flag as big as the preview, or twice, four times...
        static Vector2 look = new Vector2(0.5f, 0.5f);   // the middle of what is seen of it, as fractions of its width and height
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
        static bool shownLine, shownThree, shownMask;
        static bool shownSelOutline;            // (the chosen layer is the selection's outline, being sized and turned)
        static bool onMask;                     // strokes go on the chosen layer's mask
        static string shownFilter = "";
        static View shownView;

        sealed class Painting
        {
            public Design design;
            public string key, plain;           // the design's key, and its key but for the paint layers' points
            public int[] versions;              // the paint layers' points (Strokes.Versions)
            public int w, h;
            public int x0, y0, x1, y1;          // the part painted: all of it, or where strokes have been since it was last painted
            public byte[] bytes, from;          // painted into; the flag as last painted, for its other points
            public string failed;
            public long ticks;                  // how long it took, on its own thread
            public volatile bool done;
        }

        // (the flag as last painted, what the preview shows, rows from the bottom, for the colour picker and the fill, and to be
        // painted again only where a stroke has been; and a spare, for the next painting)
        static byte[] front, spare;
        static string frontPlain;
        static int[] frontVersions;
        static int frontW, frontH;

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
            // (the designer's Arial made two frames after the window is up, not at the first words drawn)
            if (!Sources.Warmed) warmAt = Time.frameCount + 2;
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

        /// <summary>
        /// Livery Studio's studio open under the designer (Studio.OnGUI's depth gives this mod each event before it), at the end of
        /// the window's function, where its controls have had the event: what is left of a click, a drag or the wheel over the
        /// window, or of one of the designer's strokes, and of the keys while they are the designer's, used up here, so that the
        /// studio does not paint the craft under the window, turn its camera or take a shortcut. (A button let go is left to it: a
        /// stroke of its own begun out of the window ends.) Not at the end of Studio.OnGUI: a behaviour's windows are given each
        /// event after the rest of its OnGUI, and an event used up there never reached the window's buttons (tried 2026-12-14).
        /// </summary>
        static void KeepFromLivery()
        {
            if (!Livery.Shown) return;
            Event e = Event.current;
            if (e == null || e.type == EventType.Used) return;
            if (e.isKey)
            {
                if (typing || InputLockManager.lockStack.ContainsKey(KeysLock)) e.Use();
                return;
            }
            if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag && e.type != EventType.ScrollWheel) return;
            // (the window's own points here, its corner at 0, 0)
            if (Strokes.Painting || new Rect(0f, 0f, window.width, window.height).Contains(e.mousePosition)) e.Use();
        }

        /// <summary>Opened by Flag Studio's button in Livery Studio (Livery.Pressed): its hint says how the flag goes over.</summary>
        internal static void FromLivery()
        {
            Say("Make the flag, then press Place with Livery Studio: it waits there for a click on the craft.");
        }

        static void Close()
        {
            open = false;
            Unlock();
            Blocker.Clear();
            Strokes.End();
            KeepWorking();
            Sources.Forget();
            Selection.Forget();
            QuickForget();
            TypeMaskForget();
            SelOutlineForget();
            if (preview != null) { UnityEngine.Object.Destroy(preview); preview = null; }
            painting = null;
            painted = null;
            front = spare = null;
            if (Studio.mod != null && window.x >= 0f)
                Studio.mod.Keep("window", window.x.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + "," + window.y.ToString("F0", System.Globalization.CultureInfo.InvariantCulture));
        }

        internal static void SceneEnds()
        {
            Unlock();
            Blocker.Clear();
            Strokes.End();
            if (open) KeepWorking();
            painting = null;
            painted = null;
            front = spare = null;
        }

        static void Unlock()
        {
            InputLockManager.RemoveControlLock(HoverLock);
            InputLockManager.RemoveControlLock(TypingLock);
            InputLockManager.RemoveControlLock(KeysLock);
            typing = false;
            spaceHand = false;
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

        static int warmAt = -1;

        internal static void Step()
        {
            Shield();
            if (!open || design == null) return;
            if (warmAt >= 0 && Time.frameCount >= warmAt) { warmAt = -1; Sources.Warm(); }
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
            // (and while the pointer is over it, the keys are its shortcuts: they must not stage a craft, or undo one in the editor)
            bool shortcuts = InputLockManager.lockStack.ContainsKey(KeysLock);
            if (over && !shortcuts) InputLockManager.SetControlLock(ControlTypes.KEYBOARDINPUT, KeysLock);
            else if (!over && shortcuts) InputLockManager.RemoveControlLock(KeysLock);
            spaceHand = over && !typing && Input.GetKey(KeyCode.Space);
            if (over && !typing && !testing) Keys();
            // (a click on the game, out of the window, takes the keys from the field typed into: they are the game's again)
            if (typing && !over && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))) letKeysGo = true;
            // (a stroke whose button was let go where the window did not hear it, out of the game's window or over another: ended)
            if (Strokes.Painting && !testing && !Input.GetMouseButton(0)) Strokes.End();
            // (and one held: the warps that work where the brush is, given their dabs for the time)
            else if (Strokes.Painting && !testing) Strokes.Hold(Time.unscaledDeltaTime);

            // (for the tests: the game's collections of its memory while the designer is open, and the longest frame beside each, to
            // tell a long frame of the game's own from one of ours)
            int collected = GC.CollectionCount(0);
            if (collected != collectionsSeen)
            {
                if (collectionsSeen >= 0) { collections++; collectedFrame = Time.frameCount; }
                collectionsSeen = collected;
            }
            if (collections > 0 && Time.frameCount - collectedFrame <= 1) collectionWorst = Math.Max(collectionWorst, Time.unscaledDeltaTime);

            if (painting != null && painting.done)
            {
                long upload = System.Diagnostics.Stopwatch.GetTimestamp();
                if (painting.bytes != null)
                {
                    spare = front;
                    front = painting.bytes;
                    frontW = painting.w; frontH = painting.h; frontPlain = painting.plain; frontVersions = painting.versions;
                    Upload(painting);
                }
                else if (painting.failed != null) Kit.Log(Studio.Name, "could not paint the flag: " + painting.failed);
                uploads++;
                uploadWorst = Math.Max(uploadWorst, System.Diagnostics.Stopwatch.GetTimestamp() - upload);
                bool whole = painting.x0 == 0 && painting.y0 == 0 && painting.x1 == painting.w && painting.y1 == painting.h;
                if (whole) jobWorst = Math.Max(jobWorst, painting.ticks);
                else { clippedPaints++; clippedWorst = Math.Max(clippedWorst, painting.ticks); }
                // (how many letters each layer's words left out as the painter set them, for the mark on the chosen one's box)
                if (painting.design != null && design != null)
                    for (int i = 0; i < painting.design.layers.Count; i++)
                    {
                        Layer was = painting.design.layers[i];
                        Layer now = i < design.layers.Count && design.layers[i].uid == was.uid ? design.layers[i] : design.layers.Find(x => x.uid == was.uid);
                        if (now != null) now.leftOut = was.leftOut;
                    }
                painted = painting.key;
                painting = null;
            }
            // (the design is looked at again only after the pointer or the keys did something in the window, or a test changed it:
            // its key, every number of every layer written out, is not made in frames where nothing can have changed)
            if (painting == null && (touched || painted == null))
            {
                touched = false;
                string now = design.Key();
                // (changed since Undo or Redo: what Redo would have brought back is gone, and its button greyed, as soon as it is seen)
                if (redo.Count > 0 && now != afterUndo) redo.Clear();
                string key = Design.Look(now) + AdjustKey;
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
        static int paints, uploads, clippedPaints;
        static int collectionsSeen = -1, collections, collectedFrame = -10;
        static float collectionWorst;
        static long paintWorst, uploadWorst, jobWorst, clippedWorst;
        static bool touched = true, testing;
        static string focusNext;
        static string Ms(long ticks) => (ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("F2");
        internal static string Counts() => paints + " paints (worst " + Ms(paintWorst) + " ms to begin; the worst whole flag " + Ms(jobWorst)
            + " ms on its thread, " + clippedPaints + " in part, the worst " + Ms(clippedWorst) + " ms), " + uploads + " uploads (worst " + Ms(uploadWorst) + " ms); "
            + adjustJobs + " previews of an adjustment (worst " + Ms(adjustWorst) + " ms on their thread); the game collected its memory "
            + collections + " times (the longest frame beside them " + (collectionWorst * 1000f).ToString("F0") + " ms); " + Strokes.heals
            + " healing strokes mended (the longest " + Ms(Strokes.healWorst) + " ms, " + Ms(Strokes.healSearch) + " of it looking for where to copy from)";

        static void Paint(string key)
        {
            int W = design.width, H = design.Height;
            var job = new Painting { key = key, plain = design.Key(false) + AdjustKey, versions = Strokes.Versions(design), w = W, h = H, x1 = W, y1 = H };
            // (only where strokes have been since the flag was last painted, if nothing else has changed: a stroke is then seen as
            // it is painted, however many layers the flag has)
            if (front != null && frontW == W && frontH == H && job.plain == frontPlain
                && Strokes.Pending(design, frontVersions, job.versions, W, H, out int x0, out int y0, out int x1, out int y1))
            {
                // (as far again as any layer's shadow reaches: the shadow of what was painted changes with it)
                int e = 0;
                foreach (Layer sl in design.layers)
                    e = Math.Max(e, Math.Max(Math.Max(Painter.ShadowReach(sl, H), Painter.SatinReach(sl, H)), Math.Max(Painter.InnerReach(sl, H), Painter.BevelReach(sl, H))));
                job.x0 = Math.Max(0, x0 - e); job.y0 = Math.Max(0, y0 - e); job.x1 = Math.Min(W, x1 + e); job.y1 = Math.Min(H, y1 + e);
                job.from = front;
            }
            else Strokes.Painted();
            job.design = Snapshot(design, true);
            // (an adjustment being looked at: seen in place of the points it is made from, the design itself not changed till it is applied)
            if (adjustPreview != null)
                foreach (Layer l in job.design.layers)
                {
                    if (l.kind == Kind.Paint && l.image != null && l.image.px == adjustFrom) l.image = new Picture { w = l.pw, h = l.ph, px = adjustPreview };
                    if (l.mask != null && l.mask.image != null && l.mask.image.px == adjustFrom) l.mask.image = new Picture { w = l.mask.pw, h = l.mask.ph, px = adjustPreview };
                }
            job.bytes = spare != null && spare.Length == W * H * 4 ? spare : null;
            spare = null;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                long began = System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    byte[] into = job.bytes ?? new byte[job.w * job.h * 4];
                    if (job.from != null) Buffer.BlockCopy(job.from, 0, into, 0, into.Length);
                    job.bytes = Painter.Paint(job.design, job.w, job.h, job.x0, job.y0, job.x1, job.y1, into);
                }
                catch (Exception ex) { job.failed = ex.ToString(); job.bytes = null; }
                job.ticks = System.Diagnostics.Stopwatch.GetTimestamp() - began;
                job.done = true;
            });
            painting = job;
        }

        /// <summary>A copy of the design for the painter, with the letters of its words and the points of its pictures (for the
        /// preview, painted on its own thread: the points being painted on copied into the array kept for it).</summary>
        static Design Snapshot(Design d, bool preview = false)
        {
            Design copy = d.Copy();
            foreach (Layer l in copy.layers)
            {
                if (l.hidden) continue;
                if (l.kind == Kind.Text) l.glyphs = Sources.Text(l.text, l.font, l.bold, l.spacing, l.leading, l.align);
                else if (l.kind == Kind.Picture) l.image = Sources.Image(l.picture);
                // (a paint layer's own points: those being painted on copied, as they change while the painter works)
                else if (l.kind == Kind.Paint) l.image = Points(l, preview);
                if (l.mask != null) l.mask.image = Points(l.mask, preview);
            }
            // (and the design's own layers know their words' size, for the box round the chosen one)
            for (int i = 0; i < d.layers.Count; i++) d.layers[i].glyphs = copy.layers[i].glyphs ?? d.layers[i].glyphs;
            return copy;
        }

        static Picture Points(Layer l, bool preview)
        {
            if (l.pixels == null) return null;
            if (l.pixels != Strokes.Working) return new Picture { w = l.pw, h = l.ph, px = l.pixels };
            if (!preview) return new Picture { w = l.pw, h = l.ph, px = (Color32[])l.pixels.Clone() };
            // (for the preview, copied into the same array each time: the next preview is painted only once this one is done. A new
            // array each time, 640 KB a hundred times a second while a stroke went on, had the game stop to clear them away every
            // few seconds, for up to 0.8 s: films paint5 and paint6 on 2026-12-07)
            if (working == null || working.Length != l.pixels.Length) working = new Color32[l.pixels.Length];
            Array.Copy(l.pixels, working, working.Length);
            return new Picture { w = l.pw, h = l.ph, px = working };
        }

        static Color32[] working;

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
                // (the type mask's words made a selection once they are no longer chosen, or another tool is, as a paint program
                // commits its type then)
                TypeMaskKept();
                // (and the selection's outline kept so once it is no longer chosen with the Move tool; while it is, what it takes in
                // selected once it has been moved, sized or turned and let go)
                SelOutlineKept();
                // (a tool chosen, by its button or its key, while the history is shown: the tool's settings shown in its place)
                if (view == View.History && tool != shownTool) view = View.Layer;
                // (a list opened is made afresh: a design or a picture may have come since it was last shown)
                if (view != shownView && (view == View.Open || view == View.Pictures)) listedAt = -10f;
                shownView = view;
                // (another tool chosen: the path being drawn with the pen ended as it is)
                if (tool != Tool.Pen) { penDrawing = null; penDoing = PenDoing.Nothing; }
                shownTool = tool;
                shownDoes = Strokes.does;
                shownShape = selectShape;
                shownRange = Selection.range;
                shownKept = design != null ? design.kept.Count : 0;
                // (the kept selection chosen let go or undone: none chosen)
                if (keptAt >= shownKept) { keptAt = -1; keptName = ""; }
                shownWay = adjustWay;
                // (the history's steps as they are now: a click on one, or a stroke begun, may add a step before the window is drawn)
                if (shownView == View.History)
                {
                    Steps(out shownSteps, out shownStepKeys, out shownStepNow);
                    shownSourceAt = SourceRow();
                }
                // (an adjustment is seen on the flag only while its settings are shown)
                if (shownView == View.Adjust) AdjustPreview();
                else if (adjustPreview != null) DropAdjust();
                if (shownRecent.Length != Strokes.recent.Count || (Strokes.recent.Count > 0 && shownRecent[0] != Strokes.recent[0])) shownRecent = Strokes.recent.ToArray();
                shownFontsAt = fontsAt;
                shownFilter = fontFilter;
                shownSelOutline = selected >= 0 && selected < design.layers.Count && design.layers[selected].selOutline;
                if (selected >= 0 && selected < design.layers.Count)
                {
                    Layer l = design.layers[selected];
                    shownKind = l.kind; shownForm = l.form; shownPaint = l.paint; shownLine = l.outline > 0.0005f; shownThree = l.three;
                    shownMask = l.mask != null;
                    shownLines = l.kind == Kind.Text && (l.text ?? "").IndexOf('\n') >= 0;
                    shownAlong = l.Along;
                    shownInside = l.Along && l.inside;
                    shownLeft = l.Along ? l.leftOut : 0;
                    shownShadow = l.shadow;
                    shownInner = l.inner;
                    shownSatin = l.satin;
                    shownColourOver = l.colourOver;
                    shownGradientOver = l.gradientOver;
                    shownPatternOver = l.patternOver;
                    shownBevel = l.bevel;
                    shownLayerWay = l.way;
                    shownWarp = l.warp;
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
                case View.Adjust: Adjusting(); break;
                case View.History: History(); break;
                default:
                    if (ToolPaints(shownTool)) BrushPanel();
                    else Settings();
                    break;
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            // (the row of buttons at the window's foot in every view, wherever the view above it ends: it moved by a few pixels as
            // the views were changed)
            GUILayout.FlexibleSpace();
            Bottom();
            GUI.DragWindow(new Rect(0f, 0f, Wide, 24f));
            KeepFromLivery();

            // (not at the end of a layout: a change asked for between events, by a key or the test call, made there would leave the
            // event drawn next with rows other than those laid out, a layer added to the list, say; Unity gives up drawing that event)
            if (later != null && Event.current.type != EventType.Layout)
            {
                Action now = later;
                later = null;
                // (and the design looked at again: asked for by a key or the test call, no event of the window's has said so)
                touched = true;
                try { now(); }
                catch (Exception ex) { Kit.Log(Studio.Name, "the designer: " + ex); }
            }
            Studio.Spent(true, began);
        }

        /// <summary>A change to what the window has in it (a layer added, another view), made once this event is drawn.</summary>
        static void Later(Action what) => later += what;

        static readonly string[] ToolNames = { "Move", "Brush", "Eraser", "Line", "Fill", "Pick", "Hand", "Select", "Gradient", "Pen", "Type" };
        const float MostZoom = 16f;

        /// <summary>Whether a tool paints or takes a colour: the brush's settings shown for it, not the layer's.</summary>
        static bool ToolPaints(Tool t) => t == Tool.Brush || t == Tool.Eraser || t == Tool.Line || t == Tool.Fill || t == Tool.Pick || t == Tool.Select || t == Tool.Gradient;

        /// <summary>The tools, over the flag, and how near it is seen.</summary>
        static GUIStyle toolStyle;
        static int mixing;          // the mixer on the colour (0) or the second colour (1)
        static bool spaceHand;      // the space bar held over the window: the hand, whatever the tool
        static GUIStyle gridStyle;

        /// <summary>The skin's buttons with less room about their words: sixteen blends, or the brush's seventeen ways, in four
        /// columns within the column. (With three points each side, the brush's longest names made its grid wider than the
        /// column, a scroll bar under the panel; as wide as the row, they look the same either way.)</summary>
        static GUIStyle GridStyle()
        {
            if (gridStyle == null)
                gridStyle = new GUIStyle(GUI.skin.button) { padding = new RectOffset(2, 2, GUI.skin.button.padding.top, GUI.skin.button.padding.bottom) };
            return gridStyle;
        }
        static Brushes shownDoes;           // (what the brush does, and the selection's shape, as they were when the window was laid out)
        static bool tipShown;               // (the brush's tip's settings unfolded)
        static Selection.Shape shownShape;
        static Selection.Range shownRange;  // (and what the selection by colour takes)
        static int shownKept;               // (how many kept selections are listed, as the window is laid out)
        static int keptAt = -1;             // (the kept selection chosen: the one Into the chosen one and Name it are of)
        static bool keptTurned;             // (a kept selection made what is selected turned about: what it does not select)
        static string keptName = "";        // (what the chosen kept selection is to be named)

        static void ToolRow()
        {
            if (toolStyle == null)
                toolStyle = new GUIStyle(GUI.skin.button) { fontSize = Math.Max(10, GUI.skin.button.fontSize - 1), padding = new RectOffset(1, 1, 3, 3), margin = new RectOffset(0, 0, 2, 2) };
            GUILayout.BeginHorizontal();
            int t = GUILayout.Toolbar((int)tool, ToolNames, toolStyle, GUILayout.Width(446f));
            if (t != (int)tool) tool = (Tool)t;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("-", GUILayout.Width(18f))) ZoomBy(0.5f, new Vector2(0.5f, 0.5f));
            GUILayout.Label(Mathf.RoundToInt(zoom) + "x", Host.Number, GUILayout.Width(20f));
            if (GUILayout.Button("+", GUILayout.Width(18f))) ZoomBy(2f, new Vector2(0.5f, 0.5f));
            GUILayout.EndHorizontal();
        }

        /// <summary>The part of the flag seen in the preview, as fractions of it from its top left.</summary>
        static Rect SeenPart()
        {
            float f = 1f / zoom;
            return new Rect(Mathf.Clamp(look.x - f * 0.5f, 0f, 1f - f), Mathf.Clamp(look.y - f * 0.5f, 0f, 1f - f), f, f);
        }

        /// <summary>The whole flag, where it is drawn at this zoom (zoomed in, most of it out of the preview).</summary>
        static Rect FlagOn(Rect area)
        {
            Rect seen = SeenPart();
            return new Rect(area.x - seen.x * area.width * zoom, area.y - seen.y * area.height * zoom, area.width * zoom, area.height * zoom);
        }

        /// <summary>Zoomed in or out, the point of the flag at `anchor` (a fraction of the preview, from its top left) staying put.</summary>
        static void ZoomBy(float by, Vector2 anchor)
        {
            Rect seen = SeenPart();
            var at = new Vector2(seen.x + anchor.x * seen.width, seen.y + anchor.y * seen.height);
            zoom = Mathf.Clamp(zoom * by, 1f, MostZoom);
            float f = 1f / zoom;
            look = new Vector2(at.x - anchor.x * f + f * 0.5f, at.y - anchor.y * f + f * 0.5f);
            Hold();
        }

        /// <summary>What is seen kept on the flag.</summary>
        static void Hold()
        {
            float f = 1f / zoom;
            look.x = Mathf.Clamp(look.x, f * 0.5f, 1f - f * 0.5f);
            look.y = Mathf.Clamp(look.y, f * 0.5f, 1f - f * 0.5f);
        }

        static Texture2D White()
        {
            if (white == null)
            {
                white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                white.SetPixel(0, 0, Color.white);
                white.Apply(false);
            }
            return white;
        }

        static void Preview()
        {
            ToolRow();
            Rect area = GUILayoutUtility.GetRect(PreviewW, PreviewH, GUILayout.Width(PreviewW), GUILayout.Height(PreviewH));
            Rect flag = FlagOn(area);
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
                if (preview != null)
                {
                    // (zoomed in, each of the flag's points a square, as a paint program shows them)
                    preview.filterMode = zoom > 1.5f ? FilterMode.Point : FilterMode.Bilinear;
                    Rect seen = SeenPart();
                    GUI.DrawTextureWithTexCoords(area, preview, new Rect(seen.x, 1f - seen.y - seen.height, seen.width, seen.height), true);
                }
                // (the quick mask: where it does not select tinted red, half seen, as a paint program shows it)
                if (design.quick != null)
                {
                    Texture2D tint = QuickTint(design.quick);
                    tint.filterMode = zoom > 1.5f ? FilterMode.Point : FilterMode.Bilinear;
                    Rect seen = SeenPart();
                    GUI.DrawTextureWithTexCoords(area, tint, new Rect(seen.x, 1f - seen.y - seen.height, seen.width, seen.height), true);
                }
                // (words typed with the Type tool's mask: the flag tinted red but where their letters are, as a paint program shows
                // its type mask while it is typed)
                Layer maskTyped = TypeMaskOf();
                if (maskTyped != null)
                {
                    Texture2D tint = TypeMaskTint(maskTyped);
                    tint.filterMode = zoom > 1.5f ? FilterMode.Point : FilterMode.Bilinear;
                    Rect seen = SeenPart();
                    GUI.DrawTextureWithTexCoords(area, tint, new Rect(seen.x, 1f - seen.y - seen.height, seen.width, seen.height), true);
                }
                // (not while the move tool's handles size or turn a layer: what was selected follows it when let go, if it was lifted;
                // with the pen, over the path's outline, below)
                bool pathShown = shownTool == Tool.Pen && shownView == View.Layer;
                if (Selection.Any && sizing == Handles.None)
                {
                    Rect seen = SeenPart();
                    if (!pathShown) GUI.DrawTextureWithTexCoords(area, Selection.Ants(), new Rect(seen.x, 1f - seen.y - seen.height, seen.width, seen.height), true);
                    Vector2 pointer = pointerAt.HasValue ? new Vector2(flag.x + pointerAt.Value.x * flag.width, flag.y + pointerAt.Value.y * flag.height) : e.mousePosition;
                    if (mendPicking && shownTool == Tool.Select && area.Contains(pointer)) MendFromOutline(area, flag, pointer);
                }
                if (GUIUtility.hotControl != 0 && dragging == Tool.Select && !selMoving) Selecting(area, flag);
                if (GUIUtility.hotControl != 0 && dragging == Tool.Type) TypeBox(area);
                Guides(area);
                // (the line a moved layer rests on, as a paint program's smart guides)
                if ((GUIUtility.hotControl != 0 && dragging == Tool.Move) || moveTesting) SnapLines(area);
                shownFlag = flag;
                // (a chosen group's box made round its layers as they now are, unless it is being dragged)
                if (selected >= 0 && selected < design.layers.Count && design.layers[selected].kind == Kind.Group && !moveTesting
                    && !(GUIUtility.hotControl != 0 && dragging == Tool.Move)) Groups.Fit(design.layers, selected, flag);
                if (selected >= 0 && selected < design.layers.Count && shownView == View.Layer && shownTool == Tool.Move) Outline(area, flag, design.layers[selected]);
                // (the brush's ring at the pointer: the mouse's, or the test calls')
                Vector2 ringAt = pointerAt.HasValue ? new Vector2(flag.x + pointerAt.Value.x * flag.width, flag.y + pointerAt.Value.y * flag.height) : e.mousePosition;
                if ((shownTool == Tool.Brush || shownTool == Tool.Eraser || shownTool == Tool.Line) && area.Contains(ringAt)) Ring(area, flag, ringAt);
                // (the pen's path: its outlines, points and handles; what is selected over them, a path made a selection seen round
                // it, not lost under its line)
                if (pathShown)
                {
                    PenMarks(area, flag, ringAt);
                    if (Selection.Any && sizing == Handles.None)
                    {
                        Rect seen = SeenPart();
                        GUI.DrawTextureWithTexCoords(area, Selection.Ants(), new Rect(seen.x, 1f - seen.y - seen.height, seen.width, seen.height), true);
                    }
                }
                // (words along a path, chosen: the path they are set along, faint (with the pen, its own line), and where on it)
                Layer alongChosen = selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
                if (shownView == View.Layer && alongChosen != null && alongChosen.Along) AlongMarks(area, flag, alongChosen, !pathShown);
            }
            int control = GUIUtility.GetControlID(0x46535450, FocusType.Passive, area);
            switch (e.GetTypeForControl(control))
            {
                case EventType.ScrollWheel:
                    if (!area.Contains(e.mousePosition)) break;
                    ZoomBy(e.delta.y < 0f ? 2f : 0.5f, new Vector2((e.mousePosition.x - area.x) / area.width, (e.mousePosition.y - area.y) / area.height));
                    e.Use();
                    break;
                case EventType.MouseDown:
                {
                    if (!area.Contains(e.mousePosition)) break;
                    if (e.button == 0 && !spaceHand && shownView == View.Adjust && (shownWay == Adjust.Way.Flare || shownWay == Adjust.Way.Lighting) && AdjustTarget() != null)
                    {
                        // (the lens flare's light, or the lighting's, put where the flag is clicked, and dragged about)
                        GUIUtility.hotControl = control;
                        GUIUtility.keyboardControl = 0;
                        placingFlare = true;
                        PlaceFlare(flag, e.mousePosition);
                        e.Use();
                        break;
                    }
                    if (mendPicking && e.button == 0 && !spaceHand && shownTool == Tool.Select)
                    {
                        // (Mend it from...: what is selected mended from where the flag is clicked, its middle there)
                        mendPicking = false;
                        Layer ml = MendOn();
                        if (ml != null) Say(Strokes.Mend(ml, Strokes.ToLayer(ml, e.mousePosition.x - flag.x, e.mousePosition.y - flag.y, flag.width, flag.height)));
                        e.Use();
                        break;
                    }
                    // (the right or middle button moves the view, whatever the tool; Alt with a tool that paints takes a colour)
                    Tool t = e.button != 0 || spaceHand ? Tool.Hand : shownTool;
                    if (e.alt && t == Tool.Brush && (Strokes.does == Brushes.Clone || Strokes.does == Brushes.Heal))
                    {
                        // (Alt with the clone brush or the healing brush: where it copies from)
                        CloneFrom(flag, e.mousePosition);
                        e.Use();
                        break;
                    }
                    if (e.alt && (t == Tool.Brush || t == Tool.Line || t == Tool.Fill || t == Tool.Gradient)) t = Tool.Pick;
                    GUIUtility.hotControl = control;
                    GUIUtility.keyboardControl = 0;
                    dragging = t;
                    dragLast = e.mousePosition;
                    selHow = HowOf(e.shift, e.alt);
                    Down(t, flag, e.mousePosition, e.shift);
                    e.Use();
                    break;
                }
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != control) break;
                    if (placingFlare) { PlaceFlare(flag, e.mousePosition); e.Use(); break; }
                    Dragged(dragging, flag, e.mousePosition, e.shift);
                    dragLast = e.mousePosition;
                    e.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != control) break;
                    GUIUtility.hotControl = 0;
                    if (placingFlare) { placingFlare = false; e.Use(); break; }
                    Strokes.End();
                    if (dragging == Tool.Select) Selected(flag, e.mousePosition);
                    if (dragging == Tool.Pen) PenUp();
                    if (dragging == Tool.Type)
                    {
                        // (the words set once this event is drawn, as a button's)
                        Rect typedOn = flag;
                        Vector2 typedFrom = typeFrom, typedTo = e.mousePosition;
                        Later(() => Say(TypeAt(typedOn, typedFrom, typedTo)));
                    }
                    if (sizing != Handles.None) { sizing = Handles.None; Sized(); }
                    lifting = false;
                    movingOf = null;
                    Snap.lineX = Snap.lineY = float.NaN;
                    e.Use();
                    break;
            }
        }

        /// <summary>The button pressed on the flag (at a point of the window), with a tool.</summary>
        static void Down(Tool t, Rect flag, Vector2 at, bool shift)
        {
            switch (t)
            {
                case Tool.Move:
                {
                    // (a handle of the chosen layer's box: sized or turned by it, as a paint program's free transform; none held from a
                    // press the window never saw let go)
                    sizing = Handles.None;
                    movingOf = null;
                    if (selected >= 0 && selected < design.layers.Count && shownView == View.Layer)
                    {
                        Layer on = design.layers[selected];
                        int handle = Handles.Hit(on, flag, at, 6f);
                        if (handle != Handles.None)
                        {
                            sizing = handle;
                            sizingWas = Handles.Keep(on);
                            sizingFrom = at;
                            groupThem = Groups.Keep(design.layers, selected);
                            Snap.Begin(on, Groups.SnapTo(design.layers, selected), GridOf[Mathf.Clamp(grid, 0, GridOf.Length - 1)]);
                            break;
                        }
                    }
                    // (the selection's outline being sized and turned: dragged anywhere but by its handles, moved, as a paint program's
                    // Transform Selection moves it; nothing lifted, and no other layer chosen)
                    if (selected >= 0 && selected < design.layers.Count && design.layers[selected].selOutline) break;
                    // (in what is selected, on a paint layer: that paint lifted onto a layer of its own, and moved)
                    Vector2 s0 = ToSelection(flag, at);
                    if (Selection.Any && Selection.At(s0.x, s0.y) > 0.5f && selected >= 0 && selected < design.layers.Count && design.layers[selected].kind == Kind.Paint)
                    {
                        // (lifted already, and what is selected not changed since: moved again, not lifted again)
                        if (design.layers[selected] != lifted || liftedAt != Selection.version) Lift(true);
                        lifting = true;
                        liftMoved = Vector2.zero;
                        break;
                    }
                    int hit = Pick(flag, at);
                    if (hit >= 0 && (hit != selected || shownView != View.Layer)) Later(() => { selected = hit; view = View.Layer; });
                    break;
                }
                case Tool.Select:
                {
                    selFrom = selTo = ToSelection(flag, at);
                    selPath.Clear();
                    selPath.Add(selFrom);
                    // (a drag begun within what is selected, nothing held, moves its outline, as a paint program's marquee does)
                    selMoving = selHow == Selection.How.New && selectShape != Selection.Shape.Wand && selectShape != Selection.Shape.Colour && Selection.Any
                        && Selection.At(selFrom.x, selFrom.y) >= 0.5f;
                    selMoveFrom = selMoving ? (byte[])Selection.Mask.Clone() : null;
                    selMovedX = selMovedY = 0;
                    if (selectShape == Selection.Shape.Wand)
                    {
                        if (front == null) { Say("A moment: the flag is still being painted."); break; }
                        float[] cover = Strokes.RegionSeen(front, frontW, frontH, new Vector2((at.x - flag.x) / flag.width * frontW, (at.y - flag.y) / flag.height * frontH));
                        if (cover != null) Selection.Wand(cover, frontW, frontH, selHow);
                    }
                    else if (selectShape == Selection.Shape.Colour)
                        Say(SelectRange(new Vector2((at.x - flag.x) / flag.width * frontW, (at.y - flag.y) / flag.height * frontH), selHow));
                    break;
                }
                case Tool.Pick:
                    TakeColour(flag, at);
                    break;
                case Tool.Type:
                    typeFrom = typeTo = at;
                    break;
                case Tool.Pen:
                {
                    Event pe = Event.current;
                    PenDown(flag, at, shift, pe != null && pe.alt, pe != null && (pe.control || pe.command));
                    break;
                }
                case Tool.Fill:
                {
                    if (front == null || frontW != design.width || frontH != design.Height) { Say("A moment: the flag is still being painted."); break; }
                    Layer l = PaintLayer(false);
                    if (l == null) break;
                    if (!FillAt(l, (at.x - flag.x) / flag.width, (at.y - flag.y) / flag.height)) Say("Fill within the flag, or within the paint layer.");
                    break;
                }
                case Tool.Brush:
                case Tool.Eraser:
                case Tool.Line:
                case Tool.Gradient:
                {
                    if (t == Tool.Brush && (Strokes.does == Brushes.Clone || Strokes.does == Brushes.Heal || Strokes.does == Brushes.SpotHeal))
                    {
                        // (the clone and healing brushes paint only on the paint they copy from: no layer made for them)
                        Layer on = design.quick ?? (selected >= 0 && selected < design.layers.Count
                            ? (onMask && design.layers[selected].mask != null ? design.layers[selected].mask : design.layers[selected]) : null);
                        if (Strokes.does == Brushes.SpotHeal)
                        {
                            if (on == null || on.pixels == null || (on.kind != Kind.Paint && on != design.layers[selected].mask))
                            {
                                Say("The spot healing brush mends a paint layer's paint: choose one with paint on it.");
                                break;
                            }
                        }
                        else if (on == null || !Strokes.CloneReady(on))
                        {
                            Say("Alt-click where the " + (Strokes.does == Brushes.Heal ? "healing" : "clone") + " brush is to copy from, first.");
                            break;
                        }
                    }
                    if (t == Tool.Brush && Strokes.does == Brushes.History && !HistoryReady()) break;
                    Layer l = PaintLayer(t == Tool.Eraser);
                    if (l == null) break;
                    // (the string a steadied stroke is pulled on: up to 40 of the window's points, in the layer's own)
                    Vector2 la = Strokes.ToLayer(l, at.x - flag.x, at.y - flag.y, flag.width, flag.height);
                    Vector2 lb = Strokes.ToLayer(l, at.x - flag.x + 40f * Strokes.smoothing, at.y - flag.y, flag.width, flag.height);
                    Strokes.lag = Vector2.Distance(la, lb);
                    Strokes.Begin(l, la, t, shift);
                    break;
                }
            }
        }

        /// <summary>The pointer moved on the flag with the button held.</summary>
        static void Dragged(Tool t, Rect flag, Vector2 at, bool shift)
        {
            switch (t)
            {
                case Tool.Move:
                    if (selected >= 0 && selected < design.layers.Count)
                    {
                        Layer l = design.layers[selected];
                        if (sizing != Handles.None)
                        {
                            // (its side or corner resting on a line near it, as while it is moved, unless snapping is off or Ctrl held)
                            bool alt = Event.current != null && Event.current.alt;
                            bool loose = Event.current != null && (Event.current.control || Event.current.command);
                            Vector2 to = Snap.Sized(l, flag, sizing, sizingWas, sizingFrom, at, shift, alt, SnapNear / flag.width, SnapNear / flag.height,
                                snapOn && !loose);
                            // (Ctrl on a side's middle slants it; on a corner of a shape, words or a picture, distorts it, with Alt in
                            // perspective)
                            Handles.Drag(l, flag, sizing, sizingWas, sizingFrom, to, shift, alt, loose && sizing < 8);
                            // (a group's layers carried as its box has gone)
                            if (l.kind == Kind.Group) Groups.Follow(design.layers, selected, flag, sizingWas, groupThem);
                            break;
                        }
                        MoveLayer(l, flag, at - dragLast, Event.current != null && (Event.current.control || Event.current.command));
                    }
                    break;
                case Tool.Select:
                    selTo = ToSelection(flag, at);
                    if (selMoving)
                    {
                        int mx = Mathf.RoundToInt(selTo.x - selFrom.x), my = Mathf.RoundToInt(selTo.y - selFrom.y);
                        if (mx != selMovedX || my != selMovedY) Selection.Replace(Selection.Shifted(selMoveFrom, selMovedX = mx, selMovedY = my));
                        break;
                    }
                    if (selectShape == Selection.Shape.Lasso && (selPath.Count == 0 || Vector2.Distance(selPath[selPath.Count - 1], selTo) >= 1.5f)) selPath.Add(selTo);
                    break;
                case Tool.Hand:
                {
                    Vector2 by = at - dragLast;
                    look -= new Vector2(by.x / flag.width, by.y / flag.height);
                    Hold();
                    break;
                }
                case Tool.Pick:
                    TakeColour(flag, at);
                    break;
                case Tool.Pen:
                    PenDragged(flag, at, shift, Event.current != null && Event.current.alt);
                    break;
                case Tool.Type:
                    typeTo = at;
                    break;
                case Tool.Brush:
                case Tool.Eraser:
                case Tool.Line:
                case Tool.Gradient:
                    if (Strokes.Painting)
                    {
                        Layer l = Strokes.Target;
                        Strokes.Drag(Strokes.ToLayer(l, at.x - flag.x, at.y - flag.y, flag.width, flag.height), shift);
                    }
                    break;
            }
        }

        // ---- snapping while moving and sizing, as a paint program's smart guides, and aligning

        static bool snapOn = true;
        const float SnapNear = 6f;          // (the window's points: how near a line a layer's side or middle comes to rest on it)
        static Layer movingOf;              // (the layer being moved, and where the pointer alone would take its middle)
        static Vector2 moveFree;
        // (a group moved or sized by its box: its box and its layers as the drag began, to carry them from)
        static Handles.Was groupWas;
        static Handles.Was[] groupThem;
        static bool moveTesting;            // (moved by the test call: the line it rests on shown, as while the pointer moves it)
        static Rect shownFlag;              // (the flag as last drawn, for the test call)
        static readonly string[] AlignNames = { "Left", "Middle", "Right", "Top", "Middle", "Bottom" };

        /// <summary>The chosen layer moved by the pointer (`by`, the window's points, on the flag as drawn): from where the pointer
        /// alone would take it, onto a line near it (the flag's sides and middle, the grid's, the other layers' boxes'), as a
        /// paint program's smart guides do, unless snapping is off or `free` (Ctrl held); what was selected, if the paint was
        /// lifted from it, goes with it.</summary>
        static void MoveLayer(Layer l, Rect flag, Vector2 by, bool free)
        {
            int at = design.layers.IndexOf(l);
            if (movingOf != l)
            {
                movingOf = l;
                moveFree = new Vector2(l.x, l.y);
                groupWas = Handles.Keep(l);
                groupThem = Groups.Keep(design.layers, at);
                Snap.Begin(l, Groups.SnapTo(design.layers, at), GridOf[Mathf.Clamp(grid, 0, GridOf.Length - 1)]);
            }
            moveFree.x = Mathf.Clamp(moveFree.x + by.x / flag.width, -0.5f, 1.5f);
            moveFree.y = Mathf.Clamp(moveFree.y + by.y / flag.height, -0.5f, 1.5f);
            Vector2 to = Snap.To(moveFree, SnapNear / flag.width, SnapNear / flag.height, snapOn && !free);
            float wasX = l.x, wasY = l.y;
            l.x = Mathf.Clamp(to.x, -0.5f, 1.5f);
            l.y = Mathf.Clamp(to.y, -0.5f, 1.5f);
            // (a group's layers going with it)
            if (l.kind == Kind.Group) Groups.Follow(design.layers, at, flag, groupWas, groupThem);
            // (the selection's outline: moved by whole points, what is selected going with it as it is dragged, as with lifted paint;
            // once let go, what it takes in is selected, see SelOutlineKept)
            if (l.selOutline)
            {
                l.x = Mathf.Round(l.x * Selection.W) / Selection.W;
                l.y = Mathf.Round(l.y * Selection.H) / Selection.H;
                int odx = Mathf.RoundToInt((l.x - wasX) * Selection.W), ody = Mathf.RoundToInt((l.y - wasY) * Selection.H);
                if (odx != 0 || ody != 0) Selection.Offset(odx, ody);
            }
            if (lifting)
            {
                // (what is selected goes with the paint lifted, by whole points)
                liftMoved += new Vector2((l.x - wasX) * Selection.W, (l.y - wasY) * Selection.H);
                int dx = (int)liftMoved.x, dy = (int)liftMoved.y;
                if (dx != 0 || dy != 0) { Selection.Offset(dx, dy); liftMoved -= new Vector2(dx, dy); liftedAt = Selection.version; }
            }
        }

        /// <summary>The lines a moved layer rests on, across the whole of the flag's view, in a paint program's smart guides' magenta.</summary>
        static void SnapLines(Rect area)
        {
            if (float.IsNaN(Snap.lineX) && float.IsNaN(Snap.lineY)) return;
            Rect seen = SeenPart();
            Color was = GUI.color;
            GUI.color = new Color(1f, 0.15f, 0.85f, 0.95f);
            if (!float.IsNaN(Snap.lineX))
            {
                float x = area.x + (Snap.lineX - seen.x) / seen.width * area.width;
                if (x >= area.x - 1f && x <= area.xMax + 1f) GUI.DrawTexture(new Rect(Mathf.Round(x) - 0.5f, area.y, 1f, area.height), White());
            }
            if (!float.IsNaN(Snap.lineY))
            {
                float y = area.y + (Snap.lineY - seen.y) / seen.height * area.height;
                if (y >= area.y - 1f && y <= area.yMax + 1f) GUI.DrawTexture(new Rect(area.x, Mathf.Round(y) - 0.5f, area.width, 1f), White());
            }
            GUI.color = was;
        }

        /// <summary>A layer's box put against `to`'s left side (0), middle across (1), right side (2), top (3), middle down (4) or
        /// bottom (5), in parts of the flag.</summary>
        static void Align(Layer l, int how, Rect to)
        {
            // (a group: its box made round its layers, and all of them moved with it)
            int g = l.kind == Kind.Group ? design.layers.IndexOf(l) : -1;
            if (g >= 0 && !Groups.Fit(design.layers, g, new Rect(0f, 0f, Strokes.W, Strokes.H))) return;
            Vector2 at = Snap.Aligned(l, how, to);
            if (g >= 0) { Groups.Shift(design.layers, g, at.x - l.x, at.y - l.y); return; }
            l.x = Mathf.Clamp(at.x, -0.5f, 1.5f);
            l.y = Mathf.Clamp(at.y, -0.5f, 1.5f);
        }

        /// <summary>What a layer is aligned to: the box round what is selected, if anything is, else the flag.</summary>
        static Rect AlignTo()
        {
            if (Selection.Any && Selection.Bounds(out int x0, out int y0, out int x1, out int y1))
                return Rect.MinMaxRect((float)x0 / Selection.W, (float)y0 / Selection.H, (float)(x1 + 1) / Selection.W, (float)(y1 + 1) / Selection.H);
            return new Rect(0f, 0f, 1f, 1f);
        }

        /// <summary>Where a layer is and its box, and what it rests on, in words (for the test call).</summary>
        static string Placed(Layer l)
        {
            Snap.Box(l, out Rect b);
            return l.Title + " at " + l.x.ToString("F3") + ", " + l.y.ToString("F3") + ", its box " + b.xMin.ToString("F3") + " to " + b.xMax.ToString("F3")
                + " across, " + b.yMin.ToString("F3") + " to " + b.yMax.ToString("F3") + " down";
        }

        /// <summary>The choice of grid over the flag: its buttons the tools' own, smaller, so that the row fits the column.</summary>
        static void GridRow()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Grid", GUILayout.Width(62f));
            grid = GUILayout.Toolbar(grid, Grids, toolStyle ?? GUI.skin.button);
            GUILayout.EndHorizontal();
        }

        /// <summary>The grid over the flag, the middle lines a mirrored brush is mirrored about and the spokes a turned one is
        /// turned by, faint.</summary>
        static void Guides(Rect area)
        {
            int n = GridOf[Mathf.Clamp(grid, 0, GridOf.Length - 1)];
            bool paints = shownTool == Tool.Eraser || shownTool == Tool.Line || (shownTool == Tool.Brush && (Strokes.does == Brushes.Paint || Strokes.does == Brushes.Recolour));
            bool mirrored = Strokes.mirror != 0 && paints, turned = Strokes.round >= 2 && paints;
            if (n == 0 && !mirrored && !turned) return;
            Rect seen = SeenPart();
            Color was = GUI.color;
            void Across(float f, Color c)
            {
                float y = area.y + (f - seen.y) / seen.height * area.height;
                if (y < area.y || y > area.yMax) return;
                GUI.color = c;
                GUI.DrawTexture(new Rect(area.x, Mathf.Round(y), area.width, 1f), white);
            }
            void Down(float f, Color c)
            {
                float x = area.x + (f - seen.x) / seen.width * area.width;
                if (x < area.x || x > area.xMax) return;
                GUI.color = c;
                GUI.DrawTexture(new Rect(Mathf.Round(x), area.y, 1f, area.height), white);
            }
            White();
            var line = new Color(1f, 1f, 1f, 0.35f);
            for (int k = 1; k < n; k++) { Across(k / (float)n, line); Down(k / (float)n, line); }
            var middle = new Color(0.3f, 0.9f, 1f, 0.7f);
            if (mirrored && (Strokes.mirror & 1) != 0) Down(0.5f, middle);
            if (mirrored && (Strokes.mirror & 2) != 0) Across(0.5f, middle);
            if (turned)
            {
                // (a dotted spoke from the flag's middle to its edge for each turn, the first straight up)
                GUI.color = middle;
                float ppx = area.width / (seen.width * Strokes.W), ppy = area.height / (seen.height * Strokes.H);
                float mx = area.x + (0.5f - seen.x) / seen.width * area.width, my = area.y + (0.5f - seen.y) / seen.height * area.height;
                float step = 6f / Math.Max(0.01f, ppx);
                for (int k = 0; k < Strokes.round; k++)
                {
                    double angle = -Math.PI / 2.0 + 2.0 * Math.PI * k / Strokes.round;
                    float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                    float reach = Math.Min(Math.Abs(cos) > 1e-4f ? Strokes.W * 0.5f / Math.Abs(cos) : float.MaxValue,
                        Math.Abs(sin) > 1e-4f ? Strokes.H * 0.5f / Math.Abs(sin) : float.MaxValue);
                    int dots = 0;
                    for (float t = step; t < reach && dots < 240; t += step)
                    {
                        float x = mx + cos * t * ppx, y = my + sin * t * ppy;
                        if (x < area.x || y < area.y || x > area.xMax - 2f || y > area.yMax - 2f) continue;
                        GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(y), 2f, 2f), white);
                        dots++;
                    }
                }
            }
            GUI.color = was;
        }

        // ---- selecting

        static Selection.Shape selectShape;
        static Selection.How selHow;
        static Vector2 selFrom, selTo;          // in the selection's points
        static bool selMoving;                  // a drag begun within what is selected (the box, oval or lasso): its outline moved
        static byte[] selMoveFrom;              // (what was selected as it began, moved as a whole: what goes off the flag comes back)
        static int selMovedX, selMovedY;
        static readonly List<Vector2> selPath = new List<Vector2>();
        static bool lifting;                    // the move tool moving paint lifted from what is selected
        static Vector2 liftMoved;
        static Layer lifted;                    // the layer it was lifted onto, and what was selected then
        static int liftedAt = -1;
        static byte[] liftedMask;               // what was selected as it was lifted, carried along as that layer is sized and turned
        static int sizing = Handles.None;       // the move tool's handle being dragged (see Handles), the layer as it began, and from where
        static Handles.Was sizingWas;
        static Vector2 sizingFrom;

        static Vector2 ToSelection(Rect flag, Vector2 at) =>
            new Vector2((at.x - flag.x) / flag.width * Selection.W, (at.y - flag.y) / flag.height * Selection.H);

        static Vector2 FromSelection(Rect flag, Vector2 s) =>
            new Vector2(flag.x + s.x / Selection.W * flag.width, flag.y + s.y / Selection.H * flag.height);

        /// <summary>The button let go: the box, oval or lasso drawn made the selection (a click without a drag: nothing selected).</summary>
        static void Selected(Rect flag, Vector2 at)
        {
            if (selectShape == Selection.Shape.Wand || selectShape == Selection.Shape.Colour) return;
            Vector2 a = FromSelection(flag, selFrom), b = FromSelection(flag, selTo);
            if (selMoving)
            {
                // (its outline moved; a click within it without a drag: nothing selected, as a click anywhere)
                selMoving = false;
                selMoveFrom = null;
                if (Vector2.Distance(a, b) < 3f) Selection.None();
                return;
            }
            bool moved = Vector2.Distance(a, b) >= 3f || (selectShape == Selection.Shape.Lasso && selPath.Count >= 3);
            if (!moved) { if (selHow == Selection.How.New) Selection.None(); return; }
            switch (selectShape)
            {
                case Selection.Shape.Box: Selection.Box(selFrom, selTo, selHow); break;
                case Selection.Shape.Oval: Selection.Oval(selFrom, selTo, selHow); break;
                default: Selection.Lasso(selPath, selHow); break;
            }
        }

        static Vector2 typeFrom, typeTo;        // where the Type tool was pressed, and where it is now (the window's points)

        /// <summary>The box the Type tool is drawing, dotted, for words to be set inside it (none for a click).</summary>
        static void TypeBox(Rect area)
        {
            if (Vector2.Distance(typeFrom, typeTo) < 4f) return;
            White();
            Vector2 a = typeFrom, b = typeTo;
            var points = new[] { a, new Vector2(b.x, a.y), b, new Vector2(a.x, b.y), a };
            Color was = GUI.color;
            int n = 0;
            for (int k = 0; k + 1 < points.Length; k++)
            {
                Vector2 p = points[k], q = points[k + 1];
                int steps = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(p, q) / 4f), 1, 2000);
                for (int i = 0; i < steps; i++, n++)
                {
                    Vector2 d = Vector2.Lerp(p, q, i / (float)steps);
                    if (!area.Contains(d)) continue;
                    GUI.color = (n & 1) == 0 ? Color.white : Color.black;
                    GUI.DrawTexture(new Rect(d.x - 1f, d.y - 1f, 2f, 2f), white);
                }
            }
            GUI.color = was;
        }

        /// <summary>The Type tool let go, pressed at `a` and let go at `b` (the window's points, on `flag` as drawn): a click on
        /// words chooses them; elsewhere, new words begin there, their first line beginning at it and their middle at its height
        /// (a paint program's point type); a drag, new words inside the box it drew, in lines as wide as it is (its paragraph
        /// type: the box the path they are set inside, which the Move tool sizes, the lines set again and the letters keeping
        /// their size). Set to the left, as a paint program's are, in the brush's colour; what was done, in words.</summary>
        static string TypeAt(Rect flag, Vector2 a, Vector2 b)
        {
            // (the type mask's words being typed: a click or a drag on the flag makes them a selection, as a paint program's type
            // is committed by a click outside it; with the type mask on, new words are typed as one, and a click on words does
            // not choose them)
            Layer typed = TypeMaskOf();
            if (typed != null) return TypeMasked(typed, Selection.How.New);
            Layer over = selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            if (Vector2.Distance(a, b) < 4f)
            {
                int hit = typeMasking ? -1 : Pick(flag, a);
                if (hit >= 0 && design.layers[hit].kind == Kind.Text)
                {
                    selected = hit;
                    view = View.Layer;
                    return "Chose " + design.layers[hit].Title + ": type in the panel.";
                }
                Remember();
                var point = new Layer
                {
                    kind = Kind.Text, text = "KERBAL", x = (a.x - flag.x) / flag.width, y = (a.y - flag.y) / flag.height, h = 0.12f, a = Strokes.ink,
                    bold = true, align = -1,
                };
                // (where their first line begins at the click: their middle as far to the right of it as that is left of it)
                Glyphs g = Sources.Text(point.text, point.font, point.bold, point.spacing, point.leading, point.align);
                if (g != null && g.w > 0)
                    point.x += (g.w * 0.5f - g.start) * (point.h * design.Height / Math.Max(1f, g.tall)) / design.width;
                if (typeMasking) { point.typeMask = true; typeMaskOver = over; }
                Add(point, Form.Rectangle);
                if (typeMasking)
                    return "The type mask begun where you clicked: type the words in the panel, clear in the red; done, their letters are"
                        + " selected" + Sides(point) + ".";
                return "Words set where you clicked, as a paint program's point type: type them in the panel" + Sides(point) + ".";
            }
            Vector2 lo = Vector2.Min(a, b), hi = Vector2.Max(a, b);
            var box = new Layer
            {
                kind = Kind.Shape, x = ((lo.x + hi.x) * 0.5f - flag.x) / flag.width, y = ((lo.y + hi.y) * 0.5f - flag.y) / flag.height,
                w = (hi.x - lo.x) / flag.height, h = (hi.y - lo.y) / flag.height,
            };
            box.Begin(Form.Rectangle);
            box.Begin(Form.Path);
            Remember();
            var words = new Layer
            {
                kind = Kind.Text, text = "TO THE MUN AND BACK", bold = true, a = Strokes.ink, along = true, inside = true, align = -1,
                wordSize = Mathf.Clamp(Mathf.Round(Math.Min(box.w, box.h) * 12f) / 100f, 0.03f, 0.1f),
                path = box.path, x = box.x, y = box.y, w = box.w, h = box.h,
            };
            if (typeMasking) { words.typeMask = true; typeMaskOver = over; }
            Add(words, Form.Rectangle);
            if (typeMasking)
                return "The type mask begun inside the box you drew, in lines as wide as it is: type the words in the panel, clear in the"
                    + " red; done, their letters are selected.";
            return "Words set inside the box you drew, in lines as wide as it is, as a paint program's paragraph type: type them in the"
                + " panel. The Move tool sizes the box, the lines set again.";
        }

        // ---- the Type tool's mask: words typed made a selection, not set on the flag (a paint program's type mask)

        static bool typeMasking;            // (the Type tool's mask switched on: T again, or its switch over the chosen layer's settings)
        static Layer typeMaskWas;           // (the type mask's words, chosen with the Type tool when last looked at; none, if not)
        static Layer typeMaskOver;          // (the layer chosen before they were begun, chosen again once they are a selection)
        static Texture2D typeMaskTint;
        static Color32[] typeMaskTintPx;    // (kept: made anew at each word typed, it would be 640 KB of garbage)
        static string typeMaskTintOf;

        /// <summary>The words being typed with the Type tool's mask (the chosen layer, if it is they, else the first in the list),
        /// or none.</summary>
        static Layer TypeMaskOf()
        {
            if (design == null) return null;
            if (selected >= 0 && selected < design.layers.Count && design.layers[selected].typeMask) return design.layers[selected];
            foreach (Layer l in design.layers) if (l.typeMask) return l;
            return null;
        }

        /// <summary>The type mask's words made a selection, as a paint program's type mask is committed: what their letters cover
        /// (as a Ctrl+click on their row would select, see Covered), put with what is selected as `how` says; the words taken away
        /// (Undo brings them back, to be typed on), and the layer chosen before them chosen again. What was done, in words.</summary>
        static string TypeMasked(Layer m, Selection.How how)
        {
            int at = m != null && design != null ? design.layers.IndexOf(m) : -1;
            if (at < 0 || !m.typeMask) return "No words are being typed with the type mask.";
            float[] cover = Covered(m, true);
            Remember();
            Layer over = typeMaskOver;
            selected = Groups.Remove(design.layers, at);
            if (over != null && design.layers.Contains(over)) selected = design.layers.IndexOf(over);
            typeMaskWas = typeMaskOver = null;
            onMask = false;
            Selection.Wand(cover, Strokes.W, Strokes.H, how);
            string words = (m.text ?? "").Replace("\n", " / ");
            return !Selection.Any ? (how == Selection.How.Take ? "Nothing is left selected: the type mask's letters (" + words + ") cover"
                    + " all that was." : how == Selection.How.Within ? "Nothing is selected: the type mask's letters (" + words + ") and what"
                    + " was selected do not meet." : "Nothing is selected: the type mask's words (" + words + ") cover nothing of the flag.")
                : how == Selection.How.Add ? "The type mask's letters (" + words + "), added to what is selected."
                : how == Selection.How.Take ? "The type mask's letters (" + words + "), taken from what is selected."
                : how == Selection.How.Within ? "Selected only where the type mask's letters (" + words + ") were selected."
                : "Selected: the type mask's letters (" + words + ").";
        }

        /// <summary>At each layout: the type mask's words made a selection once they are no longer the chosen layer, or the Type
        /// tool is no longer chosen, as a paint program commits its type when another tool or layer is chosen. Words brought back
        /// by Undo or the history are made one only once they have been chosen with the Type tool, and then are not.</summary>
        static void TypeMaskKept()
        {
            if (design == null) { typeMaskWas = null; return; }
            Layer live = tool == Tool.Type && selected >= 0 && selected < design.layers.Count && design.layers[selected].typeMask
                ? design.layers[selected] : null;
            if (typeMaskWas != null && typeMaskWas != live && typeMaskWas.typeMask && design.layers.Contains(typeMaskWas))
            {
                Layer m = typeMaskWas;
                Later(() => Say(TypeMasked(m, Selection.How.New)));
            }
            typeMaskWas = live;
        }

        /// <summary>The flag tinted red, half seen, but where the type mask's letters are (as much as they cover it), as a paint
        /// program shows its type mask while it is typed; made again only when the words change.</summary>
        static Texture2D TypeMaskTint(Layer m)
        {
            int W = Strokes.W, H = Strokes.H;
            var keyOf = new StringBuilder(256);
            m.Key(keyOf, false);
            string key = keyOf.ToString();
            if (typeMaskTint != null && typeMaskTintOf == key) return typeMaskTint;
            if (typeMaskTint == null)
                typeMaskTint = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Flag Studio type mask" };
            if (typeMaskTintPx == null) typeMaskTintPx = new Color32[W * H];
            float[] cover = Covered(m, true);
            for (int y = 0; y < H; y++)
            {
                // (the texture's rows from the bottom)
                int o = (H - 1 - y) * W;
                for (int x = 0; x < W; x++)
                    typeMaskTintPx[o + x] = new Color32(255, 0, 0, (byte)Mathf.RoundToInt((1f - Mathf.Clamp01(cover[y * W + x])) * 127f));
            }
            typeMaskTint.SetPixels32(typeMaskTintPx);
            typeMaskTint.Apply(false);
            typeMaskTintOf = key;
            return typeMaskTint;
        }

        static void TypeMaskForget()
        {
            if (typeMaskTint != null) { UnityEngine.Object.Destroy(typeMaskTint); typeMaskTint = null; }
            typeMaskTintPx = null;
            typeMaskTintOf = null;
            typeMaskWas = typeMaskOver = null;
        }

        // ---- the selection's outline sized and turned, as a paint program's Transform Selection

        static Layer selOutlineSeen;        // (the selection's outline, chosen with the Move tool when last looked at; none, if not)
        static Layer selOutlineOver;        // (the layer chosen before it was begun, chosen again once it is done with)
        static string selOutlineFrom;       // (its key as begun: lying so, what it takes in is all that was selected, as it was)
        static string selOutlineShown;      // (its key when what it takes in was last selected)
        static int selOutlineMade;          // (the flag it was begun on, Design.made: another started or opened, nothing put back on it)

        const string SelOutlineHint = "The selection's outline: drag its box's handles to size it (Shift: either way alone; Alt: about its middle; Ctrl"
            + " on a side's middle: slant it; on a corner: distort it), just outside a corner to turn it, anywhere else to move it (the arrow keys: by a"
            + " point); once let go, what it takes in is selected, what is in it left where it is. Enter keeps it so.";

        /// <summary>The selection's outline (the chosen layer, if it is it, else the first in the list), or none.</summary>
        static Layer SelOutlineOf()
        {
            if (design == null) return null;
            if (selected >= 0 && selected < design.layers.Count && design.layers[selected].selOutline) return design.layers[selected];
            foreach (Layer l in design.layers) if (l.selOutline) return l;
            return null;
        }

        /// <summary>The selection's outline if it is chosen with the Move tool, being sized and turned; else none.</summary>
        static Layer SelOutlineLive() => design != null && tool == Tool.Move && selected >= 0 && selected < design.layers.Count
            && design.layers[selected].selOutline ? design.layers[selected] : null;

        static string SelOutlineKey(Layer l)
        {
            var key = new StringBuilder(256);
            l.Key(key, false);
            return key.ToString();
        }

        /// <summary>What was selected as the selection's outline was begun (its points white, as much seen as each was selected).</summary>
        static byte[] SelOutlineMask(Layer l)
        {
            var m = new byte[Selection.W * Selection.H];
            Color32[] px = l.pixels;
            if (px != null && px.Length == m.Length) for (int i = 0; i < m.Length; i++) m[i] = px[i].a;
            return m;
        }

        /// <summary>What is selected, its outline to be sized and turned, what is in it left where it is, as a paint program's
        /// Transform Selection: a layer of its own over the chosen one, of the flag's size, white as much as each point is selected
        /// and painted on no flag (Layer.selOutline), with the Move tool's handles round what is selected. What it takes in is
        /// selected as it is moved, sized, turned, slanted or distorted and let go; kept so by Enter, *Done*, another tool or
        /// layer chosen, or Save; *Cancel* puts back what was selected. A step for Undo. What was done, in words.</summary>
        static string SelOutlineBegin()
        {
            if (design == null || !Selection.Any) return "Select something first: its outline is what is sized and turned.";
            Layer already = SelOutlineOf();
            if (already != null)
            {
                selected = design.layers.IndexOf(already);
                tool = Tool.Move;
                view = View.Layer;
                return "The selection's outline is being sized and turned already: Enter keeps it so.";
            }
            byte[] m = Selection.Mask;
            var px = new Color32[Selection.W * Selection.H];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, m[i]);
            Remember();
            selOutlineOver = selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            var l = new Layer { kind = Kind.Paint, x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f, pixels = px, version = Strokes.Next(), selOutline = true };
            Add(l, Form.Rectangle);
            onMask = false;
            tool = Tool.Move;
            selOutlineFrom = selOutlineShown = SelOutlineKey(l);
            selOutlineSeen = l;
            selOutlineMade = design.made;
            return "The selection's outline, to size and turn: drag its box's handles, or anywhere else to move it; what is in it stays"
                + " where it is. Enter keeps it so, Cancel puts it back.";
        }

        /// <summary>What the selection's outline takes in as it now lies, selected: the layer painted alone, as Ctrl+click on its row
        /// would select it (all that was, as it was, while it lies as it was begun).</summary>
        static void SelOutlineFollow(Layer l)
        {
            if (l == null || !l.selOutline || design == null || !design.layers.Contains(l)) return;
            string key = SelOutlineKey(l);
            if (key == selOutlineFrom) Selection.Replace(SelOutlineMask(l));
            else Selection.Wand(Covered(l, false), Strokes.W, Strokes.H, Selection.How.New);
            selOutlineShown = key;
        }

        /// <summary>The selection's outline done with: what it takes in kept selected (`keep`), as a paint program commits its
        /// Transform Selection, or all that was selected put back as it was; the layer taken away (Undo brings it back, to be
        /// sized again) and the layer chosen before it chosen again. What was done, in words.</summary>
        static string SelOutlineDone(Layer m, bool keep)
        {
            int at = m != null && design != null ? design.layers.IndexOf(m) : -1;
            if (at < 0 || !m.selOutline) return "The selection's outline is not being sized and turned.";
            if (keep) SelOutlineFollow(m);
            else Selection.Replace(SelOutlineMask(m));
            Remember();
            Layer over = selOutlineOver;
            selected = Groups.Remove(design.layers, at);
            if (over != null && design.layers.Contains(over)) selected = design.layers.IndexOf(over);
            selOutlineSeen = selOutlineOver = null;
            selOutlineShown = null;
            onMask = false;
            return !keep ? "What was selected is again, as it was: the outline put back."
                : Selection.Any ? "What is selected is as its outline was sized and turned." : "Nothing is selected: its outline was taken off the flag.";
        }

        /// <summary>At each layout: the selection's outline kept so once it is no longer the chosen layer, or the Move tool no longer
        /// chosen, as a paint program commits its Transform Selection then; while it is chosen with it, what it takes in selected
        /// each time it has been moved, sized or turned and let go. Gone without being done with (Undo to before it was begun, or
        /// its row taken away): what was selected put back, on that flag only (not on one started or opened meanwhile). One brought
        /// back by Undo is followed once chosen with the Move tool.</summary>
        static void SelOutlineKept()
        {
            if (design == null) { selOutlineSeen = null; return; }
            Layer live = SelOutlineLive();
            if (selOutlineSeen != null && selOutlineSeen != live)
            {
                Layer m = selOutlineSeen;
                if (design.layers.Contains(m) && m.selOutline) Later(() => Say(SelOutlineDone(m, true)));
                else if (live == null && SelOutlineOf() == null && design.made == selOutlineMade)
                {
                    byte[] was = SelOutlineMask(m);
                    Later(() => { Selection.Replace(was); selOutlineShown = null; });
                }
            }
            selOutlineSeen = live;
            if (live == null || GUIUtility.hotControl != 0) return;
            string key = SelOutlineKey(live);
            if (key == selOutlineShown) return;
            selOutlineShown = key;
            Later(() => SelOutlineFollow(live));
        }

        /// <summary>The selection's outline, if it is being sized, kept so: before what is selected is changed another way.</summary>
        static void SelOutlineKeep()
        {
            Layer sized = SelOutlineOf();
            if (sized != null) SelOutlineDone(sized, true);
        }

        static void SelOutlineForget()
        {
            selOutlineSeen = selOutlineOver = null;
            selOutlineFrom = selOutlineShown = null;
        }

        /// <summary>The selection's outline's settings: where it is, and done with it, kept so or as it was.</summary>
        static void SelOutlinePanel(Layer l)
        {
            GUILayout.Label("<b>The selection's outline</b>, sized and turned as a paint program's Transform Selection: once it is let go,"
                + " what it takes in is selected; what is in it stays where it is.", Host.Rich);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Done: keep it so (Enter)")) Later(() => Say(SelOutlineDone(l, true)));
            if (GUILayout.Button("Cancel: as it was")) Later(() => Say(SelOutlineDone(l, false)));
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.Label("<b>Where</b>", Host.Rich);
            l.x = Row("Across", l.x, 0f, 1f, Percent(l.x));
            l.y = Row("Down", l.y, 0f, 1f, Percent(l.y));
            l.w = Row("Width", l.w, 0.02f, 2f, Percent(l.w));
            l.h = Row("Height", l.h, 0.02f, 1.2f, Percent(l.h));
            l.turn = Row("Turned", l.turn, -180f, 180f, l.turn.ToString("F0") + "°");
            if (GUILayout.Button("Level")) l.turn = 0f;
            snapOn = GUILayout.Toggle(snapOn, "Snap while moving or sizing it (Ctrl held: not)");
        }

        /// <summary>Point words whose letters were set again (other words, the letters further apart or closer, bold or not, the
        /// lines further apart) kept at the side they are aligned to, as a paint program's point type grows from where it was
        /// set (see Layer.KeepSide): `was` their letters as they were set, with the alignment `alignWas` (an alignment just
        /// changed leaves them where they are).</summary>
        static void Anchored(Layer l, Glyphs was, int alignWas)
        {
            if (l == null || l.kind != Kind.Text || l.Along || l.align == 0 || l.align != alignWas || was == null) return;
            l.KeepSide(was, Sources.Text(l.text, l.font, l.bold, l.spacing, l.leading, l.align), design.width, design.Height);
        }

        /// <summary>Where point words' lines begin and end across the flag (where the first letter's advance begins, and where
        /// the widest line's ends), as fractions of its width, unturned, for the probe; "" for others.</summary>
        static string Sides(Layer l)
        {
            if (l == null || l.kind != Kind.Text || l.Along) return "";
            Glyphs g = Sources.Text(l.text, l.font, l.bold, l.spacing, l.leading, l.align);
            if (g == null) return "";
            float s = l.h * design.Height / Math.Max(1f, g.tall), W = design.width;
            float left = l.x + (g.start - g.w * 0.5f) * s / W, right = l.x + (g.end - g.w * 0.5f) * s / W;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return "; their lines from " + left.ToString("F3", ci) + " to " + right.ToString("F3", ci) + " across";
        }

        /// <summary>The box, oval or lasso being drawn, dotted.</summary>
        static void Selecting(Rect area, Rect flag)
        {
            White();
            var points = new List<Vector2>();
            Vector2 a = FromSelection(flag, selFrom), b = FromSelection(flag, selTo);
            switch (selectShape)
            {
                case Selection.Shape.Box:
                    points.Add(a); points.Add(new Vector2(b.x, a.y)); points.Add(b); points.Add(new Vector2(a.x, b.y)); points.Add(a);
                    break;
                case Selection.Shape.Oval:
                {
                    Vector2 c = (a + b) * 0.5f, r = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y)) * 0.5f;
                    for (int i = 0; i <= 64; i++) points.Add(c + new Vector2(Mathf.Cos(i * Mathf.PI / 32f) * r.x, Mathf.Sin(i * Mathf.PI / 32f) * r.y));
                    break;
                }
                case Selection.Shape.Lasso:
                    foreach (Vector2 p in selPath) points.Add(FromSelection(flag, p));
                    break;
            }
            Color was = GUI.color;
            int n = 0;
            for (int k = 0; k + 1 < points.Count; k++)
            {
                Vector2 p = points[k], q = points[k + 1];
                int steps = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(p, q) / 4f), 1, 2000);
                for (int i = 0; i < steps; i++, n++)
                {
                    Vector2 d = Vector2.Lerp(p, q, i / (float)steps);
                    if (!area.Contains(d)) continue;
                    GUI.color = (n & 1) == 0 ? Color.white : Color.black;
                    GUI.DrawTexture(new Rect(d.x - 1f, d.y - 1f, 2f, 2f), white);
                }
            }
            GUI.color = was;
        }

        /// <summary>The chosen layer as it is seen alone, in the flag's points (512 by 320, the top row first).</summary>
        static Color32[] Alone(Layer l)
        {
            // (a paint layer where it was made, with nothing laid on it, is its own points: taken as they are, as a paint program
            // copies a layer's pixels, not painted as a flag of its own (a lift's click, with Mend where it is lifted from on,
            // was one frame of about 70 ms))
            if (Painter.AsItsPoints(l, Strokes.W, Strokes.H)) return Painter.ItsPoints(l);
            var one = new Design { width = Strokes.W };
            Layer copy = l.Copy();
            copy.hidden = false;
            copy.clipped = false;
            copy.blend = Blend.Normal;
            one.layers.Add(copy);
            return Strokes.FromRaw(Painter.Paint(Snapshot(one), Strokes.W, Strokes.H), Strokes.W, Strokes.H);
        }

        /// <summary>What is selected of the chosen layer copied (as much as it is selected), and, to cut it, taken off a paint layer.</summary>
        static bool CopySelected(bool cut)
        {
            if (selected < 0 || selected >= design.layers.Count) { Say("Choose a layer to copy from."); return false; }
            Layer l = design.layers[selected];
            if (l.kind == Kind.Group) { Say("A group has nothing of its own to copy: choose a layer in it, or copy the flag as it is seen (Ctrl+Shift+C)."); return false; }
            if (cut && l.kind != Kind.Paint) { Say("Only paint can be cut: make it a paint layer first, or copy it."); return false; }
            Selection.Copy(Alone(l));
            if (cut) Strokes.Clear(l);
            return true;
        }

        /// <summary>The flag as it is seen, what is selected of it copied.</summary>
        static void CopySeen()
        {
            if (front == null) { Say("A moment: the flag is still being painted."); return; }
            var px = new Color32[Strokes.W * Strokes.H];
            for (int y = 0; y < Strokes.H; y++)
                for (int x = 0; x < Strokes.W; x++)
                {
                    int sx = Math.Min(frontW - 1, x * frontW / Strokes.W), sy = Math.Min(frontH - 1, y * frontH / Strokes.H);
                    int o = ((frontH - 1 - sy) * frontW + sx) * 4;
                    px[y * Strokes.W + x] = new Color32(front[o], front[o + 1], front[o + 2], front[o + 3]);
                }
            Selection.Copy(px);
        }

        /// <summary>The brush's tip made from the chosen layer as it alone lies on the flag, what is selected of it (or all of it),
        /// as a paint program's brush made from a selection: its shape where any of it is clear, how dark it is where all of it
        /// is solid; the brush as wide as it is, its dabs a quarter of that apart.</summary>
        static void MakeTip()
        {
            if (selected < 0 || selected >= design.layers.Count) { Say("Choose the layer to make the brush's tip from: what is selected of it, or all of it."); return; }
            Layer l = design.layers[selected];
            if (l.kind == Kind.Group || l.kind == Kind.Adjust) { Say("A group or an adjustment layer has nothing painted of its own: choose a layer with something on it."); return; }
            int x0 = 0, y0 = 0, x1 = Strokes.W - 1, y1 = Strokes.H - 1;
            if (Selection.Any && !Selection.Bounds(out x0, out y0, out x1, out y1)) { Say("Nothing is selected."); return; }
            if (!Strokes.TipFrom(Alone(l), Strokes.W, Strokes.H, x0, y0, x1, y1, Selection.Any ? Selection.Mask : null, out bool byShape))
            {
                Say("Nothing painted there to make a tip from.");
                return;
            }
            Strokes.size = Mathf.Clamp(Mathf.Round(Math.Max(Strokes.madeW, Strokes.madeH)), 1f, 128f);
            Strokes.spacing = 0.25f;
            Strokes.roundness = 1f;
            Strokes.tipAngle = 0f;
            tipShown = true;
            Say("The brush's tip is made from it, " + Strokes.madeW + " by " + Strokes.madeH + " points: "
                + (byShape ? "its shape, as much as is painted at each point, painted in the colour" : "how dark it is (black paints, white not), all of it being solid")
                + ". The brush, the eraser and the line take it; \"Round again\" goes back to the round tip, the made one kept.");
        }

        /// <summary>What was copied, as a paint layer of its own over the chosen one, where it was.</summary>
        static void Paste()
        {
            Color32[] px = Selection.Copied;
            if (px == null) { Say("Nothing copied yet."); return; }
            var l = new Layer { kind = Kind.Paint, x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f, pixels = px, version = Strokes.Next() };
            Add(l, Form.Rectangle);
            onMask = false;
        }

        /// <summary>What is selected of a paint layer onto a layer of its own (cut from it, or copied); cut with Mend where it is
        /// lifted from on, where it was mended instead of left clear (a paint program's content-aware move).</summary>
        static void Lift(bool cut)
        {
            Remember();
            Layer from = selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            if (cut && from != null && from.kind != Kind.Paint) { Say("Only paint can be cut: make it a paint layer first, or copy it."); return; }
            if (!CopySelected(false)) return;
            Later(() =>
            {
                // (cut in the same step as the copy is put on a layer of its own, not before it: the flag, painted meanwhile,
                // was seen for a moment with what was lifted on neither; with Mend where it is lifted from on, where it was
                // mended as Mend it mends what is selected, not cleared first: a soft edge is then made of the two, as much of
                // the mending as it is selected, and stays as solid as it was; nothing round it to mend it from, cut as it is)
                string mended = null;
                bool done = false;
                if (cut && from != null && design.layers.Contains(from))
                {
                    if (mendLifted && Selection.Any && from.pixels != null) mended = Strokes.Mend(from, null, out done);
                    if (!done) Strokes.Clear(from);
                }
                Paste();
                lifted = design.layers[selected];
                liftedAt = Selection.version;
                liftedMask = Selection.Mask != null ? (byte[])Selection.Mask.Clone() : null;
                Say(!cut ? "A copy of what was selected, on a layer of its own." : "What was selected is on a layer of its own now, to move: Merge down puts it back."
                    + (mended == null ? "" : (done ? " Where it was: " : " Not mended where it was: ") + char.ToLowerInvariant(mended[0]) + mended.Substring(1)));
            });
        }

        /// <summary>A handle of the move tool let go: what was selected, if the layer was lifted from it, carried along as the layer
        /// was sized and turned (as a paint program's free transform carries it).</summary>
        static void Sized()
        {
            touched = true;
            if (selected < 0 || selected >= design.layers.Count) return;
            Layer l = design.layers[selected];
            // (the selection's outline: what it takes in selected as it now lies, see SelOutlineFollow)
            if (l.selOutline) { SelOutlineFollow(l); return; }
            if (l != lifted || liftedAt != Selection.version || liftedMask == null) return;
            Selection.Replace(Handles.Carried(l, liftedMask));
            liftedAt = Selection.version;
        }

        /// <summary>Ctrl+T, as a paint program's free transform: the move tool, with its handles round the chosen layer; what is
        /// selected of a paint layer lifted onto a layer of its own first, to be sized and turned alone.</summary>
        static void FreeTransform()
        {
            if (selected < 0 || selected >= design.layers.Count) { Say("Choose a layer to size and turn."); return; }
            Layer l = design.layers[selected];
            if (!Handles.Has(l)) { Say("An adjustment layer has nothing to size or turn."); return; }
            // (the selection's outline: its handles are round it already, and nothing of it is lifted)
            if (l.selOutline) { tool = Tool.Move; Later(() => view = View.Layer); return; }
            tool = Tool.Move;
            Later(() => view = View.Layer);
            if (Selection.Any && l.kind == Kind.Paint && !(l == lifted && liftedAt == Selection.version)) Lift(true);
            Later(() => Say("Drag the box's handles to size it (Shift: either way alone; Alt: about its middle; Ctrl on a side's middle: slant it; on a corner: distort it, with Alt in perspective), just outside a corner to turn it (Shift: by 15°), the round knob over it to bend it into an arc."));
        }

        // ---- the keys

        /// <summary>The shortcuts, as most paint programs have them, while the pointer is over the window and no words are being
        /// typed (the game's keys are locked meanwhile).</summary>
        static readonly KeyCode[] Watched =
        {
            KeyCode.Z, KeyCode.Y, KeyCode.A, KeyCode.D, KeyCode.I, KeyCode.C, KeyCode.X, KeyCode.V, KeyCode.J, KeyCode.E, KeyCode.U, KeyCode.L,
            KeyCode.Equals, KeyCode.Plus, KeyCode.KeypadPlus, KeyCode.Minus, KeyCode.KeypadMinus, KeyCode.Keypad0, KeyCode.B, KeyCode.G,
            KeyCode.H, KeyCode.M, KeyCode.W, KeyCode.R, KeyCode.P, KeyCode.O, KeyCode.S, KeyCode.LeftBracket, KeyCode.RightBracket, KeyCode.Delete, KeyCode.Backspace,
            KeyCode.Alpha0, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7,
            KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.T, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.Q,
            KeyCode.Return, KeyCode.KeypadEnter,
        };

        static void Keys()
        {
            if (!Input.anyKeyDown || Strokes.Painting) return;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            foreach (KeyCode k in Watched)
                if (Input.GetKeyDown(k))
                {
                    if (Shortcut(k, ctrl, shift, alt)) touched = true;
                    break;
                }
        }

        /// <summary>The arrow keys, as a paint program's nudge: with the Select tool what is selected moved by a point of the flag
        /// (Shift: ten), with the Move tool the chosen layer (what is selected of a paint layer lifted onto a layer of its own
        /// first, as a drag within it lifts it, and what is selected going with it); false if neither.</summary>
        static bool Nudge(int dx, int dy)
        {
            if (shownTool == Tool.Select)
            {
                if (!Selection.Any) return false;
                Selection.Offset(dx, dy);
                return true;
            }
            if (shownTool != Tool.Move || selected < 0 || selected >= design.layers.Count) return false;
            Layer l = design.layers[selected];
            if (Selection.Any && l.kind == Kind.Paint && !l.selOutline && !(l == lifted && liftedAt == Selection.version))
            {
                // (lifted, then moved once the layer it is lifted onto is there: one step for Undo, as a drag)
                Lift(true);
                Later(() => NudgeLayer(dx, dy));
                return true;
            }
            Remember();
            NudgeLayer(dx, dy);
            return true;
        }

        /// <summary>The chosen layer moved by points of the flag, what is selected going with it if it was lifted from it.</summary>
        static void NudgeLayer(int dx, int dy)
        {
            if (selected < 0 || selected >= design.layers.Count) return;
            Layer l = design.layers[selected];
            // (a group with all its layers)
            if (l.kind == Kind.Group) { Groups.Shift(design.layers, selected, dx / (float)Strokes.W, dy / (float)Strokes.H); return; }
            l.x = Mathf.Clamp(l.x + dx / (float)Strokes.W, -0.5f, 1.5f);
            l.y = Mathf.Clamp(l.y + dy / (float)Strokes.H, -0.5f, 1.5f);
            if (l == lifted && liftedAt == Selection.version)
            {
                Selection.Offset(dx, dy);
                liftedAt = Selection.version;
            }
            // (the selection's outline: what it takes in selected as it now lies)
            if (l.selOutline) SelOutlineFollow(l);
        }

        /// <summary>What a key does (with Ctrl, Shift or Alt held): false if nothing.</summary>
        static bool Shortcut(KeyCode k, bool ctrl, bool shift, bool alt)
        {
            bool did = true;
            if (ctrl)
            {
                if (k == KeyCode.Z) { if (shift) Redo(); else Undo(); }
                else if (k == KeyCode.Y) Redo();
                // (what is selected changed another way: the selection's outline being sized kept so first)
                else if (k == KeyCode.A) { SelOutlineKeep(); Selection.All(); }
                else if (k == KeyCode.D) { SelOutlineKeep(); Selection.None(); }
                else if (k == KeyCode.I) { if (shift) { SelOutlineKeep(); Selection.Invert(); } else QuickAdjust(Adjust.Way.Invert); }
                else if (k == KeyCode.C) { if (shift) { CopySeen(); Say("Copied, as the flag is seen."); } else if (CopySelected(false)) Say("Copied."); }
                else if (k == KeyCode.X) { Remember(); if (CopySelected(true)) Say("Cut."); }
                else if (k == KeyCode.V) { if (Selection.HasCopied) { Remember(); Paste(); } else Say("Nothing copied yet."); }
                else if (k == KeyCode.J) Lift(shift);
                else if (k == KeyCode.T) FreeTransform();
                else if (k == KeyCode.Return || k == KeyCode.KeypadEnter) did = PathSelected(HowOf(shift, alt));
                else if (k == KeyCode.E) { if (selected > 0) { Remember(); MergeDown(selected); } }
                else if (k == KeyCode.G) { Remember(); if (shift) UngroupChosen(); else GroupChosen(); }
                else if (k == KeyCode.U) { if (shift) QuickAdjust(Adjust.Way.Grey); else OpenAdjust(Adjust.Way.Hue); }
                else if (k == KeyCode.L) OpenAdjust(Adjust.Way.Levels);
                else if (k == KeyCode.Equals || k == KeyCode.Plus || k == KeyCode.KeypadPlus) ZoomBy(2f, new Vector2(0.5f, 0.5f));
                else if (k == KeyCode.Minus || k == KeyCode.KeypadMinus) ZoomBy(0.5f, new Vector2(0.5f, 0.5f));
                else if (k == KeyCode.Alpha0 || k == KeyCode.Keypad0) { zoom = 1f; look = new Vector2(0.5f, 0.5f); }
                else if (k == KeyCode.Delete || k == KeyCode.Backspace) { Remember(); Layer l = PaintLayer(false); if (l != null) Strokes.FillAll(l, true); }
                else did = false;
            }
            else if (k == KeyCode.UpArrow || k == KeyCode.DownArrow || k == KeyCode.LeftArrow || k == KeyCode.RightArrow)
            {
                int by = shift ? 10 : 1;
                did = Nudge(k == KeyCode.LeftArrow ? -by : k == KeyCode.RightArrow ? by : 0, k == KeyCode.UpArrow ? -by : k == KeyCode.DownArrow ? by : 0);
            }
            else if (k == KeyCode.Q) QuickMask(design.quick == null);
            else if (k == KeyCode.Return || k == KeyCode.KeypadEnter)
            {
                // (the selection's outline being sized and turned kept so, as a paint program commits its Transform Selection; else
                // the pen's path ended as it is)
                Layer so = SelOutlineLive();
                if (so != null) Say(SelOutlineDone(so, true));
                else did = PenDone();
            }
            else if (k == KeyCode.P && shift) tool = Tool.Pen;
            else if (k == KeyCode.V) tool = Tool.Move;
            else if (k == KeyCode.B) { tool = Tool.Brush; Strokes.does = shift ? Brushes.Recolour : Brushes.Paint; }
            else if (k == KeyCode.R)
            {
                // (smudge, blur, then sharpen, round again)
                Strokes.does = tool != Tool.Brush ? Brushes.Smudge : Strokes.does == Brushes.Smudge ? Brushes.Blur : Strokes.does == Brushes.Blur ? Brushes.Sharpen
                    : Brushes.Smudge;
                tool = Tool.Brush;
            }
            else if (k == KeyCode.P)
            {
                // (the warps: push, bloat, pucker, then twirl, round again)
                Strokes.does = tool != Tool.Brush ? Brushes.Push : Strokes.does == Brushes.Push ? Brushes.Bloat : Strokes.does == Brushes.Bloat ? Brushes.Pucker
                    : Strokes.does == Brushes.Pucker ? Brushes.Twirl : Brushes.Push;
                tool = Tool.Brush;
            }
            else if (k == KeyCode.S) { tool = Tool.Brush; Strokes.does = Brushes.Clone; }
            else if (k == KeyCode.Y) { tool = Tool.Brush; Strokes.does = Brushes.History; }
            else if (k == KeyCode.J)
            {
                // (the spot healing brush, then the healing brush, round again)
                Strokes.does = tool == Tool.Brush && Strokes.does == Brushes.SpotHeal ? Brushes.Heal : Brushes.SpotHeal;
                tool = Tool.Brush;
            }
            else if (k == KeyCode.O)
            {
                // (lighten, darken, then the sponge's more colour and less, round again)
                Strokes.does = tool != Tool.Brush ? Brushes.Lighten : Strokes.does == Brushes.Lighten ? Brushes.Darken
                    : Strokes.does == Brushes.Darken ? Brushes.Saturate : Strokes.does == Brushes.Saturate ? Brushes.Desaturate : Brushes.Lighten;
                tool = Tool.Brush;
            }
            else if (k == KeyCode.T)
            {
                // (again: the type mask, words typed made a selection, as a paint program's type mask tool; and again, words)
                if (tool == Tool.Type)
                {
                    typeMasking = !typeMasking;
                    Say(typeMasking ? "The type mask: words typed are made a selection, not set on the flag." : "The Type tool: words set on the flag.");
                }
                tool = Tool.Type;
            }
            else if (k == KeyCode.E) tool = Tool.Eraser;
            else if (k == KeyCode.U) tool = Tool.Line;
            else if (k == KeyCode.G) tool = tool == Tool.Fill ? Tool.Gradient : Tool.Fill;
            else if (k == KeyCode.I) tool = Tool.Pick;
            else if (k == KeyCode.H) tool = Tool.Hand;
            else if (k == KeyCode.M)
            {
                // (the box, and pressed again the oval)
                if (tool != Tool.Select) { if (selectShape > Selection.Shape.Oval) selectShape = Selection.Shape.Box; }
                else selectShape = selectShape == Selection.Shape.Box ? Selection.Shape.Oval : Selection.Shape.Box;
                tool = Tool.Select;
            }
            else if (k == KeyCode.L) { tool = Tool.Select; selectShape = Selection.Shape.Lasso; }
            else if (k == KeyCode.W) { tool = Tool.Select; selectShape = Selection.Shape.Wand; }
            else if (k == KeyCode.X) Strokes.Swap();
            else if (k == KeyCode.D) { Strokes.ink = Color.black; Strokes.ink2 = Color.white; }
            else if (k == KeyCode.LeftBracket)
            {
                if (shift) Strokes.hardness = Mathf.Clamp01(Strokes.hardness - 0.25f);
                else Strokes.size = Math.Max(1f, Strokes.size - (Strokes.size > 40f ? 8f : Strokes.size > 10f ? 2f : 1f));
            }
            else if (k == KeyCode.RightBracket)
            {
                if (shift) Strokes.hardness = Mathf.Clamp01(Strokes.hardness + 0.25f);
                else Strokes.size = Math.Min(128f, Strokes.size + (Strokes.size >= 40f ? 8f : Strokes.size >= 10f ? 2f : 1f));
            }
            else if ((k == KeyCode.Delete || k == KeyCode.Backspace) && shownTool == Tool.Pen && PenKeyDelete()) { }
            else if (k == KeyCode.Delete || k == KeyCode.Backspace)
            {
                Layer t = selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
                Layer on = design.quick ?? (t != null && onMask && t.mask != null ? t.mask : t);
                if (alt) { Remember(); Layer l = PaintLayer(false); if (l != null) Strokes.FillAll(l); }
                else if (on == null || on.kind != Kind.Paint || !Selection.Any) Say("Select what to clear on a paint layer first (Ctrl+A selects all of it).");
                else { Remember(); Strokes.Clear(on); }
            }
            else
            {
                did = false;
                for (int n = 0; n <= 9; n++)
                    if (k == KeyCode.Alpha0 + n) { Strokes.strength = n == 0 ? 1f : n / 10f; did = true; }
            }
            return did;
        }

        static void OpenAdjust(Adjust.Way way)
        {
            adjustWay = way;
            adjustDirty = true;
            view = View.Adjust;
        }

        /// <summary>An adjustment made at once, as its shortcut does (one step for Undo).</summary>
        static void QuickAdjust(Adjust.Way way)
        {
            Layer t = AdjustTarget();
            if (t == null || t.pixels == null) { Say("Choose a paint layer with paint on it."); return; }
            Remember();
            t.pixels = Adjust.Apply(way, new float[0], false, t.pixels, t.pw, t.ph, Strokes.Within(t), 1f, 1);
            t.version = Strokes.Next();
            Say(Adjust.Names[(int)way] + ": done. Undo takes it back.");
        }

        const string KeysHelp = "Keys, with the pointer over the window: V move, B brush (Shift+B: recolour), R smudge (again: blur, sharpen), P push (again: bloat, pucker, twirl; Shift+P the pen: Enter ends a path as it is, Ctrl+Enter selects what it takes in), O lighten (again: darken, more colour, less colour), S clone, J spot healing (again: healing), Y history brush, E eraser, U line, G fill (again: gradient), I pick, H hand, T words (again: the type mask), "
            + "M select (again: the oval), L lasso, W wand. Q the quick mask (again: what it has selected). [ and ] the brush's size (with Shift, its hardness); 1 to 0 its strength. X swaps the "
            + "colours, D makes them black and white. The space bar held: the hand. Ctrl+Z undo, Ctrl+Y redo. Ctrl+A selects all, Ctrl+D none, "
            + "Ctrl+Shift+I turns it about. Ctrl+C copies (with Shift, as seen), Ctrl+X cuts, Ctrl+V pastes, Ctrl+J copies to a layer of its own "
            + "(with Shift, cuts). Ctrl+T sizes and turns the chosen layer by the move tool's handles (what is selected of a paint layer lifted first), and slants it by a side's middle with Ctrl; Ctrl held while moving it, no snapping. Enter keeps the selection's outline as it was sized and turned (the Select tool's Size and turn its outline). Delete clears what is selected, Alt+Delete fills it with the colour, Ctrl+Delete with the second. Ctrl+E merges down. Ctrl+G puts the chosen layer in a group (Ctrl+Shift+G ungroups). Ctrl+I inverts, Ctrl+Shift+U makes it "
            + "black and white, Ctrl+U hue, Ctrl+L levels. Ctrl with + or - zooms, Ctrl+0 shows all of it.";

        /// <summary>The brush's colour taken from the flag as it is seen.</summary>
        static void TakeColour(Rect flag, Vector2 at)
        {
            if (front == null) return;
            Strokes.Pick(front, frontW, frontH, new Vector2((at.x - flag.x) / flag.width * frontW, (at.y - flag.y) / flag.height * frontH));
        }

        /// <summary>
        /// The layer to paint on: the chosen one, if it is a paint layer; if not, a new one, put over it (once this event is drawn).
        /// The eraser makes none: there would be nothing on it to rub out.
        /// </summary>
        static Layer PaintLayer(bool erasing)
        {
            // (the quick mask, while it is painted, whatever layer is chosen)
            if (design.quick != null) return design.quick;
            if (onMask && selected >= 0 && selected < design.layers.Count && design.layers[selected].mask != null)
            {
                Layer masked = design.layers[selected];
                if (masked.hidden) { Say("The chosen layer is hidden: show it (the box at its left in the list) to paint on its mask."); return null; }
                return masked.mask;
            }
            if (selected >= 0 && selected < design.layers.Count && design.layers[selected].kind == Kind.Paint)
            {
                Layer chosen = design.layers[selected];
                if (chosen.hidden) { Say("The chosen paint layer is hidden: show it (the box at its left in the list) to paint on it."); return null; }
                return chosen;
            }
            if (erasing) { Say("The eraser rubs out a paint layer's paint: choose a paint layer first."); return null; }
            var l = new Layer { kind = Kind.Paint, x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f };
            Later(() => Add(l, Form.Rectangle));
            Say("A new paint layer, over the chosen one, to paint on.");
            return l;
        }

        // ---- the quick mask: what is selected as a picture over the flag, painted with any of the tools (a paint program's quick
        // mask), white where it selects and black where not

        static Texture2D quickTint;
        static Color32[] quickTintPx;       // (kept: made anew at each change of a stroke, it would be 640 KB of garbage a frame)
        static int quickTintOf = -1, quickTintAdjusted = -1;
        static Color quickWasInk, quickWasInk2;
        static bool quickInksKept;

        /// <summary>The quick mask begun (Q, or its switch): what is selected made a picture over the flag, white where it is
        /// selected and black where not (nothing selected: all white), painted with the brush, the eraser, the line, the fill,
        /// the gradient or a filter, and shown red, half seen, where it does not select; the colours black and white meanwhile.
        /// Left, what it has painted is what is selected, and the colours are as they were. A step for Undo each.</summary>
        static void QuickMask(bool on)
        {
            if (design == null || on == (design.quick != null)) return;
            Strokes.End();
            // (the selection's outline being sized kept so first: the quick mask takes what is selected as it then is)
            if (on) SelOutlineKeep();
            Remember();
            if (on)
            {
                int n = Strokes.W * Strokes.H;
                var px = new Color32[n];
                byte[] m = Selection.Mask;
                for (int i = 0; i < n; i++)
                {
                    byte v = m != null ? m[i] : (byte)255;
                    px[i] = new Color32(v, v, v, 255);
                }
                design.quick = new Layer { kind = Kind.Paint, x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f, pixels = px, version = Strokes.Next() };
                Selection.None();
                QuickInks(true);
                mendPicking = false;
                if (tool == Tool.Move || tool == Tool.Hand || tool == Tool.Pick || tool == Tool.Select) tool = Tool.Brush;
                Say("The quick mask: paint black to take from what will be selected (shown red), white to give back; Q again, and what it has is selected.");
            }
            else
            {
                Layer q = design.quick;
                design.quick = null;
                QuickToSelection(q);
                QuickInks(false);
                Say(Selection.Any ? "What the quick mask had is selected." : "The quick mask had all of the flag, or none of it: nothing is selected, and all of it may be painted.");
            }
            touched = true;
        }

        /// <summary>The quick mask come or gone with a step of Undo, Redo or the history: gone, what it had is selected, as when it
        /// is left; come, nothing is selected, as when it is begun.</summary>
        static void QuickSwapped(Layer was)
        {
            if (was != null && design.quick == null) { QuickToSelection(was); QuickInks(false); }
            else if (was == null && design.quick != null) { Selection.None(); QuickInks(true); }
        }

        /// <summary>The colours black and white while the quick mask is painted, those before it kept; and those back after it.</summary>
        static void QuickInks(bool on)
        {
            if (on)
            {
                if (!quickInksKept) { quickWasInk = Strokes.ink; quickWasInk2 = Strokes.ink2; quickInksKept = true; }
                Strokes.ink = Color.black;
                Strokes.ink2 = Color.white;
            }
            else if (quickInksKept)
            {
                Strokes.ink = quickWasInk;
                Strokes.ink2 = quickWasInk2;
                quickInksKept = false;
            }
        }

        /// <summary>How much a point of the quick mask selects, 0 to 1, as a layer's mask shows it: white all, black none, a clear
        /// point (rubbed out) all, as white. No points: all.</summary>
        static float QuickAt(Color32[] px, int i)
        {
            if (px == null) return 1f;
            Color32 c = px[i];
            float a = c.a / 255f;
            return Mathf.Clamp01(1f - a + a * (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f);
        }

        /// <summary>What the quick mask selects made what is selected (all of the flag, or none of it: nothing selected, as a paint
        /// program has it when no points are left selected).</summary>
        static void QuickToSelection(Layer q)
        {
            int n = Strokes.W * Strokes.H;
            Color32[] px = q.pixels != null && q.pixels.Length == n ? q.pixels : null;
            var m = new byte[n];
            bool all = true, none = true;
            for (int i = 0; i < n; i++)
            {
                m[i] = (byte)Mathf.RoundToInt(QuickAt(px, i) * 255f);
                if (m[i] != 255) all = false;
                if (m[i] != 0) none = false;
            }
            if (all || none) Selection.None();
            else Selection.Replace(m);
        }

        /// <summary>The quick mask as it looks, for the fill: grey, from black (not selected) to white, its points W by H, rows from
        /// the bottom as the flag's are.</summary>
        static byte[] QuickSeen(Layer q)
        {
            int W = Strokes.W, H = Strokes.H;
            var b = new byte[W * H * 4];
            Color32[] px = q.pixels != null && q.pixels.Length == W * H ? q.pixels : null;
            for (int y = 0; y < H; y++)
            {
                int o = (H - 1 - y) * W * 4;
                for (int x = 0; x < W; x++, o += 4)
                {
                    byte v = (byte)Mathf.RoundToInt(QuickAt(px, y * W + x) * 255f);
                    b[o] = b[o + 1] = b[o + 2] = v;
                    b[o + 3] = 255;
                }
            }
            return b;
        }

        /// <summary>The fill on a layer from a point of the flag (fractions of it from its top left): from the flag as it is seen,
        /// or, on the quick mask, from the quick mask as it looks (not the flag's colours).</summary>
        static bool FillAt(Layer l, float fx, float fy)
        {
            if (l == design.quick) return Strokes.Fill(l, new Vector2(fx * Strokes.W, fy * Strokes.H), QuickSeen(l), Strokes.W, Strokes.H);
            return Strokes.Fill(l, new Vector2(fx * frontW, fy * frontH), front, frontW, frontH);
        }

        /// <summary>The quick mask as it is shown over the flag: red, half seen, where it does not select (as much as it does not),
        /// made again when it changes, or while an adjustment of it is looked at, as that would make it.</summary>
        static Texture2D QuickTint(Layer q)
        {
            int W = Strokes.W, H = Strokes.H;
            bool adjusting = adjustPreview != null && adjustOn == q && adjustFrom == q.pixels;
            int adjusted = adjusting ? adjustVersion : -1;
            if (quickTint != null && quickTintOf == q.version && quickTintAdjusted == adjusted) return quickTint;
            if (quickTint == null) quickTint = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Flag Studio quick mask" };
            if (quickTintPx == null) quickTintPx = new Color32[W * H];
            Color32[] px = adjusting ? adjustPreview : q.pixels;
            if (px != null && px.Length != W * H) px = null;
            for (int y = 0; y < H; y++)
            {
                // (the texture's rows from the bottom)
                int o = (H - 1 - y) * W;
                for (int x = 0; x < W; x++)
                {
                    int v = 255;
                    if (px != null)
                    {
                        Color32 c = px[y * W + x];
                        v = 255 - c.a + c.a * ((77 * c.r + 150 * c.g + 29 * c.b) >> 8) / 255;
                    }
                    quickTintPx[o + x] = new Color32(255, 0, 0, (byte)((255 - v) >> 1));
                }
            }
            quickTint.SetPixels32(quickTintPx);
            quickTint.Apply(false);
            quickTintOf = q.version;
            quickTintAdjusted = adjusted;
            return quickTint;
        }

        static void QuickForget()
        {
            if (quickTint != null) { UnityEngine.Object.Destroy(quickTint); quickTint = null; }
            quickTintPx = null;
            quickTintOf = -1;
        }

        /// <summary>The quick mask's switch, at the head of the painting tools' settings, and what it does.</summary>
        static void QuickRow()
        {
            bool on = design.quick != null;
            GUILayout.BeginHorizontal();
            bool now = GUILayout.Toggle(on, "Quick mask (Q)", toolStyle ?? GUI.skin.button, GUILayout.Width(118f));
            if (now != on) Later(() => QuickMask(now));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label(on ? "Painting the quick mask: black takes from what will be selected (shown red), white gives back. Q again, and what it has is selected."
                : "What is selected, as a picture over the flag to paint with any of these tools: white selected, black not.", Host.Small);
        }

        /// <summary>Where the clone brush copies from: a point of the chosen paint layer (or of its mask, painting on that).</summary>
        static void CloneFrom(Rect flag, Vector2 at)
        {
            Layer l = null;
            if (selected >= 0 && selected < design.layers.Count)
            {
                Layer chosen = design.layers[selected];
                l = onMask && chosen.mask != null ? chosen.mask : chosen.kind == Kind.Paint ? chosen : null;
            }
            if (design.quick != null) l = design.quick;
            string which = Strokes.does == Brushes.Heal ? "The healing brush" : "The clone brush";
            if (l == null || l.pixels == null) { Say(which + " copies from a paint layer with paint on it: choose one first."); return; }
            Strokes.CloneFrom(l, Strokes.ToLayer(l, at.x - flag.x, at.y - flag.y, flag.width, flag.height));
            Say(which + " copies from here: paint " + (Strokes.does == Brushes.Heal ? "over the mark." : "where it should go."));
        }

        static int middleOf = -1;       // (what is selected's middle, worked out again only when what is selected changes)
        static Vector2 middle;
        static Vector2? pointerAt;      // (the test calls' pointer over the flag, for what follows the pointer; none, the mouse's)

        /// <summary>Mend it from...: what is selected drawn again, fainter, its middle at the pointer: where it would be copied
        /// from if the flag were clicked there (as a paint program's patch tool drags its outline there).</summary>
        static void MendFromOutline(Rect area, Rect flag, Vector2 at)
        {
            if (middleOf != Selection.version)
            {
                middle = Selection.Middle();
                middleOf = Selection.version;
            }
            float dx = at.x - (flag.x + middle.x * flag.width / Selection.W), dy = at.y - (flag.y + middle.y * flag.height / Selection.H);
            GUI.BeginGroup(area);
            Color was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            GUI.DrawTexture(new Rect(flag.x + dx - area.x, flag.y + dy - area.y, flag.width, flag.height), Selection.Ants());
            GUI.color = was;
            GUI.EndGroup();
        }

        /// <summary>The chosen paint layer (or its mask, painting on that) with paint on it, for Mend it; none, saying why, if not.</summary>
        static Layer MendOn()
        {
            Layer l = null;
            if (selected >= 0 && selected < design.layers.Count)
            {
                Layer chosen = design.layers[selected];
                l = onMask && chosen.mask != null ? chosen.mask : chosen.kind == Kind.Paint ? chosen : null;
            }
            if (l == null || l.pixels == null) { Say("Mend it mends a paint layer's paint: choose one with paint on it."); return null; }
            return l;
        }

        /// <summary>Which layer is under a point of the window: the chosen one if it is there, else the topmost (none: -1). A paint
        /// layer is found only where it has paint: elsewhere the layers under it are seen.</summary>
        static int Pick(Rect flag, Vector2 at)
        {
            if (selected >= 0 && selected < design.layers.Count && Inside(design.layers[selected], flag, at)) return selected;
            for (int i = design.layers.Count - 1; i >= 0; i--)
            {
                Layer l = design.layers[i];
                if (l.hidden || l.typeMask || l.selOutline || l.kind == Kind.Adjust || l.kind == Kind.Group || !Inside(l, flag, at) || Groups.Hidden(design.layers, i)) continue;
                if (l.kind == Kind.Paint && Strokes.Alpha(l, Strokes.ToLayer(l, at.x - flag.x, at.y - flag.y, flag.width, flag.height)) < 16) continue;
                return i;
            }
            return -1;
        }

        static bool Inside(Layer l, Rect flag, Vector2 at)
        {
            Painter.Size(l, flag.height, out float hw, out float hh);
            float dx = at.x - (flag.x + l.x * flag.width), dy = at.y - (flag.y + l.y * flag.height);
            float t = l.turn * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t);
            float lx = dx * cos + dy * sin, ly = -dx * sin + dy * cos;
            // (slanted and distorted: see Painter.Warp)
            if (!Painter.Warp.Of(l.kind, hw, hh, l.slant, l.slantDown, l.pin).Unmap(ref lx, ref ly)) return false;
            if (Painter.Bent(l)) Painter.Unbend(l.bend, hw, ref lx, ref ly);
            // (warped: see Warps)
            if (Warps.Warped(l) && !Warps.FieldOf(l, hw, hh, 2f).Unmap(ref lx, ref ly)) return false;
            return Mathf.Abs(lx) <= hw && Mathf.Abs(ly) <= hh;
        }

        /// <summary>A dotted box round the chosen layer (round what is painted, on a paint layer), turned as it is, with the handles
        /// that size and turn it (`flag` the whole flag as drawn, only what is in `area` shown).</summary>
        static void Outline(Rect area, Rect flag, Layer l)
        {
            White();
            Vector2[] corners = Handles.Points(l, flag);
            Color was = GUI.color;
            // (warped by its own grid: the grid as a paint program's warp shows it, in place of the box and its handles)
            bool grids = Handles.Grids(l);
            if (grids) WarpGrid(area, flag, l);
            for (int k = 0; k < (grids ? 0 : 4); k++)
            {
                Vector2 a = corners[k], b = corners[(k + 1) % 4];
                int steps = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a, b) / 4f), 1, 4000);
                for (int i = 0; i <= steps; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                    if (!area.Contains(p)) continue;
                    GUI.color = (i & 1) == 0 ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0f, 0f, 0f, 0.9f);
                    GUI.DrawTexture(new Rect(p.x - 1f, p.y - 1f, 2f, 2f), white);
                }
            }
            // (the handles: white squares edged in black, at the corners and the sides' middles)
            if (Handles.Has(l) && !grids)
                for (int k = 0; k < 8; k++)
                {
                    Vector2 h = corners[k];
                    if (!area.Contains(h)) continue;
                    GUI.color = new Color(0f, 0f, 0f, 0.9f);
                    GUI.DrawTexture(new Rect(h.x - 4f, h.y - 4f, 9f, 9f), white);
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(h.x - 3f, h.y - 3f, 7f, 7f), white);
                }
            // (words along or inside a path that do not all fit: a plus in the box's bottom right handle, as a paint program marks
            // type that overflows its box)
            if (l.Along && l.leftOut > 0 && Handles.Has(l) && !grids && area.Contains(corners[2])) Overflowing(corners[2]);
            // (the knob that bends it: round, on a dotted stalk from its top's middle)
            if (Handles.Bends(l))
            {
                Vector2 kn = Handles.Knob(l, flag), stem = corners[4];
                int dots = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(stem, kn) / 4f), 1, 4000);
                for (int i = 1; i < dots; i++)
                {
                    Vector2 sp = Vector2.Lerp(stem, kn, i / (float)dots);
                    if (!area.Contains(sp)) continue;
                    GUI.color = (i & 1) == 0 ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0f, 0f, 0f, 0.9f);
                    GUI.DrawTexture(new Rect(sp.x - 1f, sp.y - 1f, 2f, 2f), white);
                }
                if (area.Contains(kn))
                    for (int pass = 0; pass < 2; pass++)
                    {
                        // (a round dot, a row at a time, edged in black)
                        float kr = pass == 0 ? 5.5f : 4.5f;
                        GUI.color = pass == 0 ? new Color(0f, 0f, 0f, 0.9f) : Color.white;
                        for (int row = -5; row <= 5; row++)
                        {
                            float half = kr * kr - row * row;
                            if (half <= 0f) continue;
                            half = Mathf.Sqrt(half);
                            GUI.DrawTexture(new Rect(kn.x - half, kn.y + row - 0.5f, 2f * half, 1f), white);
                        }
                    }
            }
            GUI.color = was;
        }

        /// <summary>The mark of words that do not all fit, on their box's bottom right handle at `h`: the handle bigger, a red plus
        /// in it, as a paint program marks type that overflows its box.</summary>
        static void Overflowing(Vector2 h)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.9f);
            GUI.DrawTexture(new Rect(h.x - 6f, h.y - 6f, 13f, 13f), white);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(h.x - 5f, h.y - 5f, 11f, 11f), white);
            GUI.color = new Color(0.85f, 0.1f, 0.1f, 1f);
            GUI.DrawTexture(new Rect(h.x - 3f, h.y - 0.5f, 7f, 2f), white);
            GUI.DrawTexture(new Rect(h.x - 0.5f, h.y - 3f, 2f, 7f), white);
        }

        /// <summary>A layer warped by its own grid, as a paint program's warp shows it: the lines between the grid's points
        /// (faint), its box's thirds each way as the warp draws them (fainter yellow), its box's edges so (dotted yellow and
        /// black), and the grid's sixteen points to drag (white squares edged in black).</summary>
        static void WarpGrid(Rect area, Rect flag, Layer l)
        {
            Func<float, float, Vector2> at = Handles.Drawing(l, flag);
            Vector2[] g = Handles.GridPoints(l, flag);
            var faint = new Color(1f, 1f, 1f, 0.45f);
            for (int k = 0; k < 16; k++)
            {
                if ((k & 3) < 3) Dots(area, new[] { g[k], g[k + 1] }, 6f, false, faint);
                if (k < 12) Dots(area, new[] { g[k], g[k + 4] }, 6f, false, faint);
            }
            var curve = new Vector2[49];
            for (int line = 0; line < 8; line++)
            {
                bool across = line < 4, edge = (line & 3) == 0 || (line & 3) == 3;
                float v = (line & 3) / 3f;
                for (int i = 0; i <= 48; i++) curve[i] = across ? at(i / 48f, v) : at(v, i / 48f);
                Dots(area, curve, 4f, edge, new Color(1f, 0.85f, 0.2f, 0.55f));
            }
            foreach (Vector2 h in g)
            {
                if (!area.Contains(h)) continue;
                GUI.color = new Color(0f, 0f, 0f, 0.9f);
                GUI.DrawTexture(new Rect(h.x - 4f, h.y - 4f, 9f, 9f), white);
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(h.x - 3f, h.y - 3f, 7f, 7f), white);
            }
        }

        /// <summary>Dots along a line through `points` (on the flag as drawn), `apart` points apart along it: yellow and black in
        /// turn with `two`, else all `one`; only those in `area`.</summary>
        static void Dots(Rect area, IList<Vector2> points, float apart, bool two, Color one)
        {
            float into = 0f;
            int n = 0;
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 a = points[i - 1], b = points[i];
                float length = Vector2.Distance(a, b), d = into;
                for (; d <= length; d += apart)
                {
                    // (never more than so many: a point taken far off the flag)
                    if (++n > 20000) return;
                    Vector2 p = length > 1e-4f ? Vector2.Lerp(a, b, d / length) : a;
                    if (!area.Contains(p)) continue;
                    GUI.color = two ? ((n & 1) == 0 ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0f, 0f, 0f, 0.9f)) : one;
                    GUI.DrawTexture(new Rect(p.x - 1f, p.y - 1f, 2f, 2f), white);
                }
                into = d - length;
            }
        }

        /// <summary>The brush's size, dotted round the pointer: an oval tip as it will be laid.</summary>
        static void Ring(Rect area, Rect flag, Vector2 at)
        {
            White();
            Layer l = selected >= 0 && selected < design.layers.Count && design.layers[selected].kind == Kind.Paint && !(onMask && shownMask) ? design.layers[selected] : null;
            // (the screen's points to one of the layer's: a new layer's, and a mask's, are the flag's)
            float across = l != null ? Mathf.Max(0.5f, l.w * flag.height) / l.pw : flag.width / Strokes.W;
            float r = Mathf.Max(1.5f, Strokes.size * 0.5f * across);
            Vector2 mx = new Vector2(r, 0f), my = new Vector2(0f, r);   // (the ring's own way across and down: a circle)
            float squash = Strokes.Takes(tool, Strokes.does) ? Strokes.Squash(Strokes.size * 0.5f) : 1f;
            if (squash != 1f && r > 3f)
            {
                // (an oval tip: its long way turned as the tip is, and as the layer lies on the flag, turned, slanted or flipped)
                float scale = flag.width / Strokes.W, rl = Strokes.size * 0.5f;
                Vector2 ox = new Vector2(scale, 0f), oy = new Vector2(0f, scale);
                if (l != null)
                {
                    Vector2 o = Strokes.ToFlag(l, 0f, 0f, Strokes.W, Strokes.H);
                    ox = (Strokes.ToFlag(l, 1f, 0f, Strokes.W, Strokes.H) - o) * scale;
                    oy = (Strokes.ToFlag(l, 0f, 1f, Strokes.W, Strokes.H) - o) * scale;
                }
                float rad = Strokes.tipAngle * Mathf.Deg2Rad, ca = Mathf.Cos(rad), sa = Mathf.Sin(rad);
                mx = (ox * ca + oy * sa) * rl;
                my = (oy * ca - ox * sa) * (rl / squash);
            }
            int steps = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * Mathf.Max(mx.magnitude, my.magnitude) / 4f), 8, 400);
            Color was = GUI.color;
            for (int i = 0; i < steps; i++)
            {
                float a = i * 2f * Mathf.PI / steps;
                Vector2 p = at + mx * Mathf.Cos(a) + my * Mathf.Sin(a);
                if (!area.Contains(p)) continue;
                GUI.color = (i & 1) == 0 ? new Color(1f, 1f, 1f, 0.95f) : new Color(0f, 0f, 0f, 0.9f);
                GUI.DrawTexture(new Rect(p.x - 1f, p.y - 1f, 2f, 2f), white);
            }
            GUI.color = was;
        }

        static void Layers()
        {
            GUILayout.Space(6f);
            // (shorter by the row of tools over the flag)
            layersAt = GUILayout.BeginScrollView(layersAt, GUILayout.Height(124f));
            int count = design.layers.Count;
            bool grouped = Groups.Count(design.layers) > 0;
            for (int i = count - 1; i >= 0; i--)
            {
                Layer l = design.layers[i];
                // (a closed group's layers not shown; each row in as far as the groups it is in, and faint in a hidden group)
                if (Groups.Closed(design.layers, i)) continue;
                int at = i, depth = Groups.Depth(design.layers, i);
                GUILayout.BeginHorizontal();
                bool seen = GUILayout.Toggle(!l.hidden, "", GUILayout.Width(22f));
                if (seen == l.hidden) l.hidden = !seen;
                // (a group's row with its + or - before its title; any other's title, while there are groups, where a group's
                // at its depth begins: a group's layers' titles further in than its own)
                float indent = 18f * Math.Min(depth, 6);
                if (l.kind == Kind.Group)
                {
                    if (indent > 0f) GUILayout.Space(indent);
                    if (GUILayout.Button(l.open ? "-" : "+", GUILayout.Width(22f))) Later(() => l.open = !l.open);
                }
                else if (grouped) GUILayout.Space(indent + 26f);
                Color tint = GUI.color;
                if (Groups.Hidden(design.layers, i)) GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * 0.55f);
                // (Ctrl+click on its row: what it covers selected, as a paint program's Ctrl+click on a layer's thumbnail, with Shift
                // added to what is selected, with Alt taken from it, with both only where they meet; the chosen layer stays chosen)
                Rect titleAt = GUILayoutUtility.GetRect(new GUIContent(l.Title), GUI.skin.button);
                Event pressed = Event.current;
                if (pressed.type == EventType.MouseDown && pressed.button == 0 && (pressed.control || pressed.command) && titleAt.Contains(pressed.mousePosition))
                {
                    Selection.How how = HowOf(pressed.shift, pressed.alt);
                    Later(() => SelectPainted(at, how));
                    pressed.Use();
                }
                if (GUI.Toggle(titleAt, i == selected, l.Title, GUI.skin.button) && i != selected) Later(() => { selected = at; view = View.Layer; onMask = false; });
                GUI.color = tint;
                GUI.enabled = Groups.CanStep(design.layers, i, true);
                if (GUILayout.Button("Up", GUILayout.Width(40f))) Later(() => Step(at, true));
                GUI.enabled = Groups.CanStep(design.layers, i, false);
                if (GUILayout.Button("Down", GUILayout.Width(52f))) Later(() => Step(at, false));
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
            if (GUILayout.Button("+ Paint")) Later(() =>
            {
                Add(new Layer { kind = Kind.Paint, x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f }, Form.Rectangle);
                if (!ToolPaints(tool)) tool = Tool.Brush;
            });
            if (GUILayout.Button("+ Adjust")) Later(() => AddAdjusting(Adjust.Way.Hue));
            if (GUILayout.Button("+ Group")) Later(GroupChosen);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = selected >= 0 && selected < count;
            // (a group's with all its layers)
            if (GUILayout.Button("A copy of it")) Later(() =>
            {
                if (selected < 0 || selected >= design.layers.Count) return;
                if (design.layers[selected].selOutline) { Say("The selection's outline has no copy: Enter keeps it so first."); return; }
                selected = Groups.CopyOf(design.layers, selected);
            });
            if (GUILayout.Button("Take it away")) Later(() =>
            {
                if (selected < 0 || selected >= design.layers.Count) return;
                selected = Groups.Remove(design.layers, selected);
                onMask = false;
            });
            GUI.enabled = selected > 0 && selected < count;
            if (GUILayout.Button("Merge down")) Later(() => MergeDown(selected));
            GUI.enabled = undo.Count > 0;
            if (GUILayout.Button("Undo")) Later(Undo);
            GUI.enabled = redo.Count > 0;
            if (GUILayout.Button("Redo")) Later(Redo);
            GUI.enabled = true;
            bool history = shownView == View.History;
            if (GUILayout.Toggle(history, "History", GUI.skin.button) != history) Later(() => view = view == View.History ? View.Layer : View.History);
            GUILayout.EndHorizontal();
        }

        static void Add(Layer l, Form form)
        {
            if (l.kind == Kind.Shape) l.Begin(form);
            // (over the chosen layer, in its group; a group chosen, in it at its top, as a paint program's new layer goes)
            if (selected >= 0 && selected < design.layers.Count && design.layers[selected].kind == Kind.Group) design.layers[selected].open = true;
            selected = Groups.Insert(design.layers, selected, l);
            view = View.Layer;
            colourOf = 0;
        }

        /// <summary>The layer at `at` (a group with its layers) one up the list or one down, as the list shows it: past the one
        /// next to it, into an open group next to it, or out of its group at its top or bottom (see Groups.Up). The chosen layer
        /// stays chosen.</summary>
        static void Step(int at, bool up)
        {
            Layer chosen = selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            if ((up ? Groups.Up(design.layers, at) : Groups.Down(design.layers, at)) < 0) return;
            if (chosen != null) selected = design.layers.IndexOf(chosen);
        }

        /// <summary>The chosen layer put in a group of its own where it is (Ctrl+G, "+ Group"), the group chosen; none chosen, an
        /// empty group at the top.</summary>
        static void GroupChosen()
        {
            string name = "Group " + (Groups.Count(design.layers) + 1);
            if (selected < 0 || selected >= design.layers.Count)
            {
                design.layers.Add(new Layer { kind = Kind.Group, text = name });
                selected = design.layers.Count - 1;
            }
            else selected = Groups.Group(design.layers, selected, name);
            view = View.Layer;
            onMask = false;
            Say("Grouped. Its box moves, sizes and turns all in it; a layer added while it is chosen goes in at its top, and Up and Down take a layer into a group next to it or out of its own.");
        }

        /// <summary>The chosen group let go of, its layers kept where they are (Ctrl+Shift+G); the highest of them chosen.</summary>
        static void UngroupChosen()
        {
            if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Group) { Say("Choose a group to ungroup: its row in the list."); return; }
            selected = Groups.Ungroup(design.layers, selected);
            view = View.Layer;
            onMask = false;
            Say("Ungrouped: its layers are where they were.");
        }

        /// <summary>A group's settings: its name, how much of what its layers make is seen, its layers' rows shown in the list or
        /// not, where its box is against the flag's (or what is selected's), and ungrouping it.</summary>
        static void GroupLayer(Layer l)
        {
            GUILayout.Label("<b>Group</b>: layers kept together. Its box, with the Move tool, moves, sizes and turns all of them; hidden, none is seen. A layer added while it is chosen goes in at its top; Up and Down take a layer into a group next to it, or out of its own.", Host.Rich);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", GUILayout.Width(62f));
            GUI.SetNextControlName(Typed + "group");
            l.text = GUILayout.TextField(l.text ?? "", 40);
            GUILayout.EndHorizontal();
            l.opacity = Row("Seen", l.opacity, 0f, 1f, Percent(l.opacity));
            GUILayout.Label("Its layers are painted as if it were not there, each over what is under it (a paint program's pass through); then as much of what they made is seen as it is.", Host.Small);
            bool open = GUILayout.Toggle(l.open, "Its layers' rows shown in the list (open)");
            if (open != l.open) Later(() => l.open = open);
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Ungroup (Ctrl+Shift+G)")) Later(UngroupChosen);
            if (GUILayout.Button("In the middle")) { Align(l, 1, new Rect(0f, 0f, 1f, 1f)); Align(l, 4, new Rect(0f, 0f, 1f, 1f)); }
            GUILayout.EndHorizontal();
            GUILayout.Label(Selection.Any ? "Its box against what is selected:" : "Its box against the flag's sides or middle:", Host.Small);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Across", GUILayout.Width(62f));
            for (int k = 0; k < 3; k++) if (GUILayout.Button(AlignNames[k])) Align(l, k, AlignTo());
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Down", GUILayout.Width(62f));
            for (int k = 3; k < 6; k++) if (GUILayout.Button(AlignNames[k])) Align(l, k, AlignTo());
            GUILayout.EndHorizontal();
            GridRow();
            snapOn = GUILayout.Toggle(snapOn, "Snap while moving or sizing it (Ctrl held: not)");
        }

        // ---- the history

        static string[] shownSteps = new string[0], shownStepKeys = new string[0];
        static int shownStepNow;
        static Vector2 historyAt;
        // (the keys and names of the steps kept for Undo, made once each: those steps are not changed; a name kept with the step
        // it was named after, as what came before a step can change when one the same as it is let go)
        static Dictionary<Design, string> stepKeys = new Dictionary<Design, string>();
        static Dictionary<Design, KeyValuePair<Design, string>> stepNames = new Dictionary<Design, KeyValuePair<Design, string>>();

        /// <summary>The steps Undo and Redo keep, the oldest first, each named by what was done to come to it (the same twice
        /// running shown once), and which of them is the design as it is.</summary>
        static void Steps(out string[] names, out string[] keys, out int now)
        {
            var states = new List<Design>(undo);
            states.Add(design);
            int at = states.Count - 1;
            for (int i = redo.Count - 1; i >= 0; i--) states.Add(redo[i]);
            var keptKeys = new Dictionary<Design, string>();
            var keptNames = new Dictionary<Design, KeyValuePair<Design, string>>();
            var n = new List<string>();
            var k = new List<string>();
            Design before = null;
            string beforeKey = null;
            now = 0;
            for (int i = 0; i < states.Count; i++)
            {
                Design d = states[i];
                bool kept = d != design;
                if (!kept || !stepKeys.TryGetValue(d, out string key)) key = d.Key();
                if (kept) keptKeys[d] = key;
                if (key == beforeKey)
                {
                    if (i == at) now = k.Count - 1;
                    continue;
                }
                string name;
                if (kept && stepNames.TryGetValue(d, out KeyValuePair<Design, string> named) && named.Key == before) name = named.Value;
                else name = before == null ? (dropped ? "The first step kept" : "As it began") : Design.Change(before, d);
                if (kept) keptNames[d] = new KeyValuePair<Design, string>(before, name);
                n.Add(name);
                k.Add(key);
                if (i == at) now = k.Count - 1;
                before = d;
                beforeKey = key;
            }
            stepKeys = keptKeys;
            stepNames = keptNames;
            names = n.ToArray();
            keys = k.ToArray();
        }

        /// <summary>The history: the steps kept, the oldest first; a click on one goes back to it, or on again to one undone.</summary>
        static void History()
        {
            GUILayout.Label("<b>History</b>: each change kept for Undo, the oldest first. Click one to go back to it, or on to one "
                + "gone back from (greyed); a change made then lets those after it go. The box at a step's left: the step the history "
                + "brush paints back (Y; the oldest kept, until one is chosen).", Host.Rich);
            historyAt = GUILayout.BeginScrollView(historyAt, GUILayout.Height(High - 216f));
            for (int i = 0; i < shownSteps.Length; i++)
            {
                int at = i;
                GUILayout.BeginHorizontal();
                // (the box at its left: the step the history brush paints back)
                bool source = i == shownSourceAt;
                if (GUILayout.Toggle(source, "", GUILayout.Width(26f)) && !source) Later(() => HistoryFromStep(shownStepKeys[at], shownSteps[at]));
                if (i > shownStepNow) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                if (GUILayout.Toggle(i == shownStepNow, shownSteps[i], GUI.skin.button) && i != shownStepNow) Later(() => GoTo(shownStepKeys[at]));
                GUI.color = Color.white;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.Label(shownSteps.Length + " steps: Undo keeps 80 at most (and the points of 40 paint layers), the oldest let go first.", Host.Small);
        }

        // ---- the history brush: the step it paints back, a copy of the design as it was then (the steps kept are changed when they
        // are gone back to), and the step's name; none chosen (or one of another flag): the oldest step kept
        static Design historyFrom;
        static string historyFromKey, historyFromName;
        // (a layer not yet a paint layer at that step, drawn as points as it would have been made one, kept for the next stroke)
        static Color32[] historyDrawn;
        static string historyDrawnKey;
        static int shownSourceAt = -1;      // (the step it paints back among those shown in the history, as last laid out)

        /// <summary>The step the history brush paints back: the one chosen, if it is of this flag, else the oldest step kept of it
        /// (none: there is no step before the design as it is).</summary>
        static Design HistorySource()
        {
            if (historyFrom != null && historyFrom.made == design.made) return historyFrom;
            foreach (Design d in undo) if (d.made == design.made) return d;
            return null;
        }

        static string KeyOf(Design d) => stepKeys.TryGetValue(d, out string k) ? k : d.Key();

        /// <summary>The history brush made to paint back the step kept with this key (so named in the history).</summary>
        static void HistoryFromStep(string key, string name)
        {
            Design found = design.Key() == key ? design : null;
            foreach (Design d in undo) if (found == null && KeyOf(d) == key) found = d;
            foreach (Design d in redo) if (found == null && KeyOf(d) == key) found = d;
            if (found == null) return;
            historyFrom = found.Copy();
            historyFromKey = key;
            historyFromName = name;
            Say("The history brush paints back: " + name + ".");
        }

        /// <summary>Which of the steps shown the history brush paints back (-1: none of them).</summary>
        static int SourceRow()
        {
            Design s = HistorySource();
            if (s == null) return -1;
            return Array.IndexOf(shownStepKeys, s == historyFrom ? historyFromKey : KeyOf(s));
        }

        /// <summary>What the history brush paints back, in words.</summary>
        static string HistoryFromName()
        {
            Design s = HistorySource();
            if (s == null) return "nothing yet (the history has no step before this one)";
            return s == historyFrom ? "\"" + historyFromName + "\"" : "the oldest step kept";
        }

        /// <summary>The history brush made ready to paint back the chosen paint layer, or its mask, as it was at its step: false,
        /// and why said, if there is nothing to paint back (no layer is made for it, as one is for the brush).</summary>
        static bool HistoryReady()
        {
            if (design.quick != null)
            {
                // (on the quick mask: the quick mask as it was at the history brush's step)
                Design step = HistorySource();
                if (step == null) { Say("Nothing to paint back yet: the history has no step before this one."); return false; }
                if (step.quick == null) { Say("The quick mask was not there at the history brush's step: choose a later one (the box at a step's left in the History)."); return false; }
                Strokes.historyPoints = step.quick.pixels;
                return true;
            }
            Layer chosen = selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            Layer on = chosen == null ? null : onMask && chosen.mask != null ? chosen.mask : chosen.kind == Kind.Paint ? chosen : null;
            if (on == null) { Say("The history brush paints back a paint layer, or a mask, as it was: choose one first."); return false; }
            if (!HistoryPoints(on, chosen, out Color32[] then, out string why)) { Say(why); return false; }
            Strokes.historyPoints = then;
            return true;
        }

        /// <summary>The points the history brush paints back on a paint layer, or on a layer's mask (`on`, of `owner`): the same
        /// layer's, or its mask's, at the history brush's step. A layer not a paint layer then, as it would have been made one
        /// then; a mask not there then, all clear (all shown), as one with nothing painted on it. False, and why, if the layer
        /// was not there then, or there is no step to paint back.</summary>
        static bool HistoryPoints(Layer on, Layer owner, out Color32[] points, out string why)
        {
            points = null;
            why = null;
            Design from = HistorySource();
            if (from == null) { why = "Nothing to paint back yet: the history has no step before this one."; return false; }
            Layer then = from.layers.Find(x => x.uid == owner.uid);
            if (then == null) { why = "This layer was not there at the history brush's step: choose a later one (the box at a step's left in the History)."; return false; }
            if (on != owner)
            {
                Layer m = then.mask;
                if (m != null && m.pixels != null && (m.pw != on.pw || m.ph != on.ph)) { why = "Its mask was another size at the history brush's step."; return false; }
                points = m != null ? m.pixels : null;
                return true;
            }
            if (then.kind == Kind.Adjust) { why = "It was an adjustment layer at the history brush's step, with nothing of its own to paint back."; return false; }
            if (then.kind != Kind.Paint)
            {
                if (on.pw != Strokes.W || on.ph != Strokes.H) { why = "Its points are another size than the flag's: it cannot be painted back."; return false; }
                // (drawn once for that step and layer, not again at each stroke: 17 ms on the game's thread, film paint25)
                string key = (from == historyFrom ? historyFromKey : KeyOf(from)) + "|" + owner.uid;
                if (key != historyDrawnKey)
                {
                    historyDrawn = AsPaint(then, out _);
                    historyDrawnKey = key;
                }
                points = historyDrawn;
                return true;
            }
            if (then.pixels != null && (then.pw != on.pw || then.ph != on.ph)) { why = "Its points were another size at the history brush's step."; return false; }
            points = then.pixels;
            return true;
        }

        /// <summary>Back, or on, to the step kept with this key, by Undo or Redo as often as it takes.</summary>
        static void GoTo(string key)
        {
            Strokes.End();
            if (design.Key() == key) return;
            bool back = false;
            foreach (Design d in undo) if (d.Key() == key) { back = true; break; }
            for (int i = 0; i < 400 && design.Key() != key; i++)
            {
                if (back ? undo.Count == 0 : redo.Count == 0) break;
                if (back) Undo();
                else Redo();
            }
        }

        // ---- gradients of any number of colours

        static int rampStop;                    // the stop chosen on the gradient's bar, and whether it is being dragged
        static bool rampDragging;
        static Texture2D rampTexture, layerRampTexture;
        static int rampDrawnPreset = -1, rampDrawnVersion = -1;
        static Color rampDrawnInk, rampDrawnInk2;
        static string layerRampDrawn;
        static Ramp rampDrawnOwn;
        static bool shownLayerRamp;             // the layer shown has its own gradient of more colours (as last laid out)

        /// <summary>The gradient's colours, the gradient tool's and the gradient map's, as a paint program's gradient editor shows
        /// them: the ones to begin from, the bar with its stops under it (a click on it puts a stop there, a stop dragged along it
        /// moves), and the chosen stop's colour, how much of it is seen and its place. Changing one makes it your own.</summary>
        static void RampEditor()
        {
            GUIStyle few = GridStyle();
            int preset = GUILayout.SelectionGrid(Strokes.rampPreset, Ramp.Names, 3, few);
            if (preset != Strokes.rampPreset) Later(() => { Strokes.rampPreset = preset; Strokes.rampChanged++; rampStop = 0; });
            Ramp r = Strokes.Colours;
            Rect bar = GUILayoutUtility.GetRect(40f, 20f, GUILayout.ExpandWidth(true));
            Rect marks = GUILayoutUtility.GetRect(40f, 12f, GUILayout.ExpandWidth(true));
            // (in from each side by half a stop's mark, so that the marks at its ends are seen whole)
            bar.xMin += 6f; bar.xMax -= 6f; marks.xMin += 6f; marks.xMax -= 6f;
            Event e = Event.current;
            int id = GUIUtility.GetControlID(0x52414D50, FocusType.Passive);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                {
                    if (e.button != 0 || !(bar.Contains(e.mousePosition) || marks.Contains(e.mousePosition))) break;
                    float t = Mathf.Clamp01((e.mousePosition.x - bar.x) / Math.Max(1f, bar.width));
                    // (on a stop, or near one: that stop chosen; anywhere else, a stop put there in the colour the gradient has there)
                    int near = -1;
                    float best = 6f;
                    for (int i = 0; i < r.Count; i++)
                    {
                        float d = Mathf.Abs(bar.x + r.Place(i) * bar.width - e.mousePosition.x);
                        if (d <= best) { best = d; near = i; }
                    }
                    if (near >= 0) rampStop = near;
                    else RampOwn(o => rampStop = o.Put(t, o.At(t)));
                    rampDragging = true;
                    GUIUtility.hotControl = id;
                    e.Use();
                    break;
                }
                case EventType.MouseDrag:
                {
                    if (GUIUtility.hotControl != id || !rampDragging) break;
                    float t = Mathf.Clamp01((e.mousePosition.x - bar.x) / Math.Max(1f, bar.width));
                    int k0 = Mathf.Clamp(rampStop, 0, r.Count - 1);
                    if (Mathf.Abs(r.Place(k0) - t) > 0.0005f) RampOwn(o => rampStop = o.Move(k0, t));
                    e.Use();
                    break;
                }
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    rampDragging = false;
                    e.Use();
                    break;
                case EventType.Repaint:
                {
                    if (rampTexture == null || rampDrawnPreset != Strokes.rampPreset || (Strokes.rampPreset == Ramp.Own && (rampDrawnOwn != Strokes.own || rampDrawnVersion != Strokes.own.version))
                        || rampDrawnInk != Strokes.ink || rampDrawnInk2 != Strokes.ink2)
                    {
                        Fill(ref rampTexture, r);
                        rampDrawnPreset = Strokes.rampPreset;
                        rampDrawnVersion = Strokes.own.version;
                        rampDrawnOwn = Strokes.own;
                        rampDrawnInk = Strokes.ink;
                        rampDrawnInk2 = Strokes.ink2;
                    }
                    Bar(bar, rampTexture);
                    White();
                    Color was = GUI.color;
                    int chosen = Mathf.Clamp(rampStop, 0, r.Count - 1);
                    for (int i = 0; i < r.Count; i++)
                    {
                        float x = Mathf.Round(bar.x + r.Place(i) * bar.width);
                        // (each stop a small square in its colour under the bar, edged in black, the chosen one in gold)
                        GUI.color = i == chosen ? new Color(1f, 0.85f, 0.2f, 1f) : Color.black;
                        GUI.DrawTexture(new Rect(x - 5f, marks.y, 11f, 11f), white);
                        Color c = r.Colour(i);
                        GUI.color = new Color(c.r, c.g, c.b, 1f);
                        GUI.DrawTexture(new Rect(x - 3f, marks.y + 2f, 7f, 7f), white);
                        GUI.color = i == chosen ? new Color(1f, 0.85f, 0.2f, 1f) : Color.black;
                        GUI.DrawTexture(new Rect(x, bar.yMax - 4f, 1f, 4f), white);
                    }
                    GUI.color = was;
                    break;
                }
            }
            // (the chosen stop: its colour from the brush's two, taken away, how much of it is seen, and its place)
            int k = Mathf.Clamp(rampStop, 0, r.Count - 1);
            Color now = r.Colour(k);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Stop " + (k + 1) + " of " + r.Count, GUILayout.Width(96f));
            if (GUILayout.Button("The colour", few)) RampOwn(o => o.Set(k, new Color(Strokes.ink.r, Strokes.ink.g, Strokes.ink.b, now.a)));
            if (GUILayout.Button("The second", few)) RampOwn(o => o.Set(k, new Color(Strokes.ink2.r, Strokes.ink2.g, Strokes.ink2.b, now.a)));
            bool could = GUI.enabled;
            GUI.enabled = could && r.Count > 2;
            if (GUILayout.Button("Take it away", few)) RampOwn(o => { if (o.Drop(k)) rampStop = Math.Max(0, k - 1); });
            GUI.enabled = could;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            float seen = Row("Seen", now.a, 0f, 1f, Percent(now.a));
            if (Mathf.Abs(seen - now.a) > 0.0005f) RampOwn(o => o.Set(k, new Color(now.r, now.g, now.b, seen)));
            float place = Row("Where", r.Place(k), 0f, 1f, Percent(r.Place(k)));
            if (Mathf.Abs(place - r.Place(k)) > 0.0005f) RampOwn(o => rampStop = o.Move(k, place));
        }

        /// <summary>A change to the gradient's colours: the gradient shown copied to be your own first, if it is not yet.</summary>
        static void RampOwn(Action<Ramp> change)
        {
            if (Strokes.rampPreset != Ramp.Own)
            {
                Strokes.own = Strokes.Colours.Copy();
                Strokes.rampPreset = Ramp.Own;
            }
            change(Strokes.own);
            Strokes.rampChanged++;
        }

        /// <summary>A layer's own gradient of more colours (its gradient overlay's, or its gradient map's), its bar shown if it has one,
        /// with a button to take the gradient tool's colours and one to go back to its two.</summary>
        static void LayerRamp(Layer l, string what)
        {
            GUIStyle few = GridStyle();
            if (Event.current.type == EventType.Layout) shownLayerRamp = !string.IsNullOrEmpty(l.ramp);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("The gradient tool's colours", few)) { string s = Strokes.Colours.ToString(); Later(() => l.ramp = s); }
            bool could = GUI.enabled;
            GUI.enabled = could && shownLayerRamp;
            if (GUILayout.Button("Its two colours", few)) Later(() => l.ramp = "");
            GUI.enabled = could;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (!shownLayerRamp) return;
            GUILayout.Label(what, Host.Small);
            Rect bar = GUILayoutUtility.GetRect(40f, 16f, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            Ramp r = l.Stops();
            if (r == null) return;
            if (layerRampTexture == null || layerRampDrawn != l.ramp)
            {
                Fill(ref layerRampTexture, r);
                layerRampDrawn = l.ramp;
            }
            Bar(bar, layerRampTexture);
        }

        /// <summary>A gradient's colours into a texture 256 by 1, made if there is none yet.</summary>
        static void Fill(ref Texture2D tex, Ramp r)
        {
            if (tex == null) tex = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color[] table = r.Table(256);
            tex.SetPixels(table);
            tex.Apply(false);
        }

        /// <summary>A gradient's bar: over the checks that show what is clear, its colours.</summary>
        static void Bar(Rect bar, Texture2D tex)
        {
            if (checker != null) GUI.DrawTextureWithTexCoords(bar, checker, new Rect(0f, 0f, bar.width / 8f, bar.height / 8f));
            if (tex != null) GUI.DrawTexture(bar, tex, ScaleMode.StretchToFill, true);
        }

        // ---- undoing

        /// <summary>The design as it is, kept for Undo, before anything the pointer or the keys may change (a stroke is one step).</summary>
        static void Remember()
        {
            if (design == null) return;
            string now = design.Key();
            // (changed since Undo or Redo: what Redo would have brought back is gone)
            if (redo.Count > 0 && now != afterUndo) redo.Clear();
            // (the same as the step kept last: only the layer chosen now kept with it, the one this step's change is made on)
            if (undo.Count > 0 && undo[undo.Count - 1].Key() == now) { undo[undo.Count - 1].chosen = selected; return; }
            Design kept = design.Copy();
            kept.chosen = selected;
            undo.Add(kept);
            if (undo.Count > 80) { undo.RemoveAt(0); dropped = true; }
            // (and no more than 40 sets of a paint layer's points kept by them, 26 MB: the oldest steps let go first)
            while (undo.Count > 1 && PointsKept() > 40) { undo.RemoveAt(0); dropped = true; }
        }

        static int PointsKept()
        {
            var kept = new HashSet<Color32[]>();
            foreach (Design d in undo)
            {
                foreach (Layer l in d.layers)
                {
                    if (l.pixels != null) kept.Add(l.pixels);
                    if (l.mask != null && l.mask.pixels != null) kept.Add(l.mask.pixels);
                }
                if (d.quick != null && d.quick.pixels != null) kept.Add(d.quick.pixels);
            }
            foreach (Design d in redo)
            {
                foreach (Layer l in d.layers)
                {
                    if (l.pixels != null) kept.Add(l.pixels);
                    if (l.mask != null && l.mask.pixels != null) kept.Add(l.mask.pixels);
                }
                if (d.quick != null && d.quick.pixels != null) kept.Add(d.quick.pixels);
            }
            return kept.Count;
        }

        static void Undo()
        {
            Strokes.End();
            string now = design.Key();
            while (undo.Count > 0)
            {
                Design back = undo[undo.Count - 1];
                undo.RemoveAt(undo.Count - 1);
                if (back.Key() == now) continue;
                design.chosen = selected;
                redo.Add(design);
                back.name = design.name;
                Layer quickWas = design.quick;
                design = back;
                selected = Chosen(back);
                afterUndo = design.Key();
                QuickSwapped(quickWas);
                return;
            }
        }

        static void Redo()
        {
            Strokes.End();
            if (redo.Count == 0) return;
            Design next = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            design.chosen = selected;
            if (undo.Count == 0 || undo[undo.Count - 1].Key() != design.Key()) undo.Add(design);
            else undo[undo.Count - 1].chosen = selected;
            next.name = design.name;
            Layer quickWas = design.quick;
            design = next;
            selected = Chosen(next);
            afterUndo = design.Key();
            QuickSwapped(quickWas);
        }

        /// <summary>The layer to choose on coming back to a step by Undo or Redo: the one chosen at that step (a paint program's
        /// history brings it back: Undo after a layer was added chooses the one chosen before it, not whichever is now where
        /// the added one was), or, none kept, the one at the same place in the list.</summary>
        static int Chosen(Design step) => Mathf.Clamp(step.chosen != int.MinValue ? step.chosen : selected, -1, design.layers.Count - 1);

        /// <summary>A layer made a paint layer: its look as points the size of the flag, to paint on (Undo brings it back as it was).
        /// It is seen as it was: its styles (a shadow, a bevel, the overlays and the rest) are painted into its points and so turned
        /// off on it, and its mask stays its mask (its look painted without it), but on a layer with a style, whose styles are made
        /// from it as it is masked: that mask is painted in too.</summary>
        static void MakePaint(int index)
        {
            if (index < 0 || index >= design.layers.Count) return;
            Layer l = design.layers[index];
            if (l.kind == Kind.Paint) return;
            l.pixels = AsPaint(l, out bool maskIn);
            l.pw = Strokes.W;
            l.ph = Strokes.H;
            l.kind = Kind.Paint;
            l.x = 0.5f; l.y = 0.5f; l.w = Design.Aspect; l.h = 1f; l.turn = 0f; l.slant = 0f; l.slantDown = 0f; l.pin = null;
            l.warp = Warps.Style.None; l.warpBy = 0f; l.grid = null;
            Unstyle(l);
            if (maskIn) l.mask = null;
            l.version = Strokes.Next();
            if (!ToolPaints(tool)) tool = Tool.Brush;
        }

        /// <summary>Whether a layer is drawn with a style: an overlay, or (not clipped: a clipped layer is drawn without them) a
        /// shadow or glow, an inner one, a satin or a bevel.</summary>
        static bool Styled(Layer l) => l.colourOver || l.gradientOver || l.patternOver || (!l.clipped && (l.shadow || l.inner || l.satin || l.bevel));

        /// <summary>The styles a layer is drawn with (see Styled) turned off, once they are painted into its points.</summary>
        static void Unstyle(Layer l)
        {
            l.colourOver = l.gradientOver = l.patternOver = false;
            if (!l.clipped) l.shadow = l.inner = l.satin = l.bevel = false;
        }

        /// <summary>A layer's points as a paint layer made from it has them: the layer seen alone and whole, its styles painted in,
        /// the size of the flag; its mask painted in too if it has a style and the mask has paint, else left out.</summary>
        static Color32[] AsPaint(Layer l, out bool maskIn)
        {
            var one = new Design { width = Strokes.W };
            Layer copy = l.Copy();
            copy.opacity = 1f;
            copy.hidden = false;
            maskIn = copy.mask != null && copy.mask.pixels != null && Styled(copy);
            if (!maskIn) copy.mask = null;
            one.layers.Add(copy);
            return Strokes.FromRaw(Painter.Paint(Snapshot(one), Strokes.W, Strokes.H), Strokes.W, Strokes.H);
        }

        // ---- the chosen layer's settings

        static readonly string[] Kinds = { "Shape", "Words", "Picture" };
        static readonly string[] Paints = { "One colour", "Fading", "Stripes" };
        static readonly string[] Runs = { "Across", "Down", "Rising", "Falling" };

        static void Settings()
        {
            settingsAt = GUILayout.BeginScrollView(settingsAt, GUILayout.Height(High - 92f));
            // (the Type tool's mask: words typed made a selection, not set on the flag, as a paint program's type mask tool)
            if (shownTool == Tool.Type)
                typeMasking = GUILayout.Toggle(typeMasking, "Type mask: words made a selection (T again)");
            if (selected < 0 || selected >= design.layers.Count)
            {
                GUILayout.Label("Choose a layer on the left, or add one.", Host.Rich);
                GUILayout.EndScrollView();
                return;
            }
            Layer l = design.layers[selected];
            if (shownKind == Kind.Group)
            {
                GroupLayer(l);
                GUILayout.EndScrollView();
                return;
            }
            if (shownKind == Kind.Adjust)
            {
                AdjustLayer(l);
                GUILayout.EndScrollView();
                return;
            }
            // (the selection's outline being sized and turned: where it is, and done with it, kept so or as it was)
            if (shownKind == Kind.Paint && shownSelOutline)
            {
                SelOutlinePanel(l);
                GUILayout.EndScrollView();
                return;
            }
            if (shownKind == Kind.Paint)
            {
                GUILayout.Label("<b>Paint layer</b>: paint on it with the Brush, the Line or the Fill (the tools over the flag). It is moved, sized and turned as a picture is.", Host.Rich);
                if (GUILayout.Button("Adjustments and filters")) Later(() => view = View.Adjust);
            }
            else
            {
                int kind = GUILayout.Toolbar(Mathf.Min((int)l.kind, Kinds.Length - 1), Kinds);
                if (kind != (int)l.kind && l.kind != Kind.Paint)
                {
                    l.kind = (Kind)kind;
                    if (l.kind == Kind.Text) l.h = Mathf.Min(l.h, 0.25f);
                    if (l.kind == Kind.Picture && string.IsNullOrEmpty(l.picture)) Later(() => { startFromFlag = false; view = View.Pictures; });
                }
                if (GUILayout.Button("Make it a paint layer, to paint on")) Later(() => MakePaint(selected));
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
                    // (more lines than one with Enter, as in a paint program's words; their letters set again, point words kept at
                    // the side they are aligned to, as a paint program's point type grows from where it was set)
                    string wordsWas = l.text, fontWas = l.font;
                    bool boldWas = l.bold;
                    float apartWas = l.spacing, linesWas = l.leading;
                    int alignWas = l.align;
                    if (l.typeMask)
                    {
                        // (the type mask: its words made a selection when done, as a paint program's type mask is committed by its
                        // tick; with Shift added to what is selected, with Alt taken from it, with both only where they meet)
                        GUILayout.Label("<b>Type mask</b>: the words show clear in the red over the flag, painted on it nowhere; done, their"
                            + " letters are selected (as when another tool or layer is chosen, or the flag is clicked).", Host.Rich);
                        if (GUILayout.Button("Done: select their letters"))
                        {
                            Selection.How maskHow = HowOf(Event.current.shift, Event.current.alt);
                            Later(() => Say(TypeMasked(l, maskHow)));
                        }
                    }
                    GUI.SetNextControlName(Typed + "text");
                    l.text = GUILayout.TextArea(l.text ?? "", 120);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Font", GUILayout.Width(44f));
                    GUILayout.Label(string.IsNullOrEmpty(l.font) ? "the game's own (Arial)" : l.font, GUILayout.ExpandWidth(true));
                    if (GUILayout.Button("Choose…", GUILayout.Width(80f))) Later(() => view = View.Fonts);
                    GUILayout.EndHorizontal();
                    l.bold = GUILayout.Toggle(l.bold, "Bold");
                    l.spacing = Row("Letters apart", l.spacing, -0.3f, 1f, Math.Abs(l.spacing) < 0.005f ? "as the font" : Percent(l.spacing));
                    if (Math.Abs(l.spacing) < 0.005f) l.spacing = 0f;
                    // (inside a path, the lines they are set in as far apart as this too)
                    if (shownLines || shownInside) l.leading = Row("Lines apart", l.leading, 0.5f, 2.5f, Percent(l.leading));
                    // (along a path, which way from where they are set the words go: on from it, round it or up to it; inside one,
                    // where in the room each line has its words are)
                    if (shownLines || shownAlong)
                    {
                        int align = GUILayout.Toolbar(l.align + 1, Aligns);
                        if (align != l.align + 1) l.align = align - 1;
                    }
                    if (!shownLines) GUILayout.Label("Enter begins another line.", Host.Small);
                    if (!shownAlong && GUILayout.Button("In a box, as paragraph type")) Later(() => WordsInBox(l));
                    if (shownAlong) AlongRows(l);
                    if (l.text != wordsWas || l.bold != boldWas || l.spacing != apartWas || l.leading != linesWas)
                        Anchored(l, Sources.Text(wordsWas, fontWas, boldWas, apartWas, linesWas, alignWas), alignWas);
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
            // (words along a path: the path's box, as a shape's; their letters' size in a row of their own, above)
            bool lettered = shownKind == Kind.Text && !shownAlong;
            if (!lettered) l.w = Row("Width", l.w, 0.02f, 2f, Percent(l.w));
            l.h = Row(lettered ? "Size" : "Height", l.h, 0.02f, lettered ? 0.8f : 1.2f, Percent(l.h));
            l.turn = Row("Turned", l.turn, -180f, 180f, l.turn.ToString("F0") + "°");
            // (slanted, as a paint program's free transform skews; Ctrl on a side's middle does it on the flag. Near nothing is
            // nothing, when the slider is moved: not a slant from the handles.)
            float slant = Row("Slanted", l.slant, -70f, 70f, l.slant.ToString("F0") + "°");
            if (slant != l.slant) l.slant = Math.Abs(slant) < 1.5f ? 0f : slant;
            float slantDown = Row("Slanted down", l.slantDown, -70f, 70f, l.slantDown.ToString("F0") + "°");
            if (slantDown != l.slantDown) l.slantDown = Math.Abs(slantDown) < 1.5f ? 0f : slantDown;
            if (shownKind != Kind.Paint && !shownAlong)
            {
                // (bent into an arc: words round a patch, a ribbon under an emblem; words along a path are set on it as it runs)
                // (which way in the label: "down 40%" was wider than the value's column, and ran into the slider, 17:55 on 2026-12-07)
                bool straight = Math.Abs(l.bend) < 0.005f;
                float bent = Row(straight ? "Bent" : l.bend > 0f ? "Bent up" : "Bent down", l.bend, -1f, 1f, straight ? "straight" : Percent(Math.Abs(l.bend)));
                l.bend = Math.Abs(bent) < 0.02f ? 0f : bent;
                // (distorted by Ctrl on a corner of its box, as a paint program's distort: its corners back where its slants put them)
                if (Painter.Pinned(l) && GUILayout.Button("Its corners back (not distorted)")) l.pin = null;
                // (warped, as a paint program's warp: by a style, as far as its slider says either way; or by its own grid, its
                // sixteen points dragged on the flag with the Move tool, a style it had made its grid, the same warp)
                if (shownKind != Kind.Group && shownKind != Kind.Adjust)
                {
                    // (three to a row: five were wider than the panel, and pushed its right side out of sight, 05:23)
                    int warpTo = GUILayout.SelectionGrid((int)l.warp, Warps.Names, 3, GridStyle());
                    if (warpTo != (int)l.warp)
                    {
                        var warpStyle = (Warps.Style)warpTo;
                        Later(() =>
                        {
                            Warps.Choose(l, warpStyle, Handles.Aspect(l));
                            if (warpStyle == Warps.Style.Grid) tool = Tool.Move;
                        });
                    }
                    if (shownWarp == Warps.Style.Grid)
                    {
                        GUILayout.Label("Its sixteen points are on the flag with the Move tool, in place of its box's handles: each goes where "
                            + "it is dragged, the layer drawn smoothly through them.", Host.Small);
                        if (Warps.Moves(l.grid) && GUILayout.Button("Its grid's points back where they began")) l.grid = new float[32];
                    }
                    else if (shownWarp != Warps.Style.None)
                    {
                        float warpBy = Row("How far", l.warpBy, -1f, 1f, Mathf.RoundToInt(l.warpBy * 100f) + "%");
                        l.warpBy = Math.Abs(warpBy) < 0.02f ? 0f : warpBy;
                    }
                }
            }
            l.opacity = Row("Seen", l.opacity, 0f, 1f, Percent(l.opacity));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("The whole flag")) { l.x = 0.5f; l.y = 0.5f; l.turn = 0f; l.slant = 0f; l.slantDown = 0f; l.pin = null; l.warp = Warps.Style.None; if (shownKind == Kind.Text && !shownAlong) l.h = 0.5f; else { l.w = Design.Aspect; l.h = 1f; } }
            // (its box's middle on the flag's: what is painted of a paint layer, as it is turned)
            if (GUILayout.Button("In the middle")) { Align(l, 1, new Rect(0f, 0f, 1f, 1f)); Align(l, 4, new Rect(0f, 0f, 1f, 1f)); }
            if (GUILayout.Button("Level")) l.turn = 0f;
            GUILayout.EndHorizontal();
            // (a paint program's align: the layer's box, the move tool's, against the flag's sides or middle, or what is selected's)
            GUILayout.Label(Selection.Any ? "Its box against what is selected:" : "Its box against the flag's sides or middle:", Host.Small);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Across", GUILayout.Width(62f));
            for (int k = 0; k < 3; k++) if (GUILayout.Button(AlignNames[k])) Align(l, k, AlignTo());
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Down", GUILayout.Width(62f));
            for (int k = 3; k < 6; k++) if (GUILayout.Button(AlignNames[k])) Align(l, k, AlignTo());
            GUILayout.EndHorizontal();
            GUILayout.Label("Sizes are of the flag's height, both ways (so a shape as wide as it is high is round), places of its width and height.", Host.Small);
            GridRow();
            // (the words short enough for the column: what it snaps to is in the Move tool's hint and the README)
            snapOn = GUILayout.Toggle(snapOn, "Snap while moving or sizing it (Ctrl held: not)");
            if (l.kind == Kind.Paint) mendLifted = GUILayout.Toggle(mendLifted, "Mend where selected paint is lifted from");

            GUILayout.Space(6f);
            GUILayout.Label("<b>With the layers under it</b>", Host.Rich);
            int blend = GUILayout.SelectionGrid((int)l.blend, Layer.BlendNames, 4, GridStyle());
            if (blend != (int)l.blend) l.blend = (Blend)blend;
            l.clipped = GUILayout.Toggle(l.clipped, "Only where the layer under it is (clipped to it)");
            Masking(l);
            Shadowing(l);
            InnerShadowing(l);
            Satining(l);
            ColourOverlaying(l);
            GradientOverlaying(l);
            PatternOverlaying(l);
            Bevelling(l);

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
                    case Form.Arrow:
                        l.detail = Row("Thickness", l.detail, 0.1f, 0.9f, Percent(l.detail));
                        break;
                    case Form.Sun:
                        l.count = Mathf.RoundToInt(Row("Rays", l.count, 4f, 40f, l.count.ToString()));
                        l.detail = Row("Disc", l.detail, 0.2f, 0.85f, Percent(l.detail));
                        break;
                    case Form.Path:
                    {
                        GUILayout.Label(PenAbout(l), Host.Small);
                        // (how the outline of the point the pen has chosen meets those before it, as a paint program's path
                        // operations, and how the next one begun with Shift will)
                        GUILayout.Label(PathOpAbout(l), Host.Small);
                        int pathOpWas = PathOpShown(l), pathOpNow = GUILayout.Toolbar(pathOpWas, PathOpNames);
                        if (pathOpNow != pathOpWas)
                        {
                            Paths.Op chosenOp = PathOps[pathOpNow];
                            Later(() => Say(PathOpSet(chosenOp)));
                        }
                        // (its outlines merged for good into the outlines of what they cover together, as a paint program's
                        // Merge Shape Components)
                        bool mergeCould = GUI.enabled;
                        GUI.enabled = mergeCould && Paths.Outlines(l.path) > 1;
                        if (GUILayout.Button("Merge its outlines into what they cover")) Later(() => Say(PathMerge()));
                        GUI.enabled = mergeCould;
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button("Select what it takes in"))
                        {
                            Selection.How how = HowOf(Event.current.shift, Event.current.alt);
                            Later(() => PathSelected(how));
                        }
                        bool could = GUI.enabled;
                        GUI.enabled = could && Paths.Editable(l);
                        if (GUILayout.Button("Stroke it with the brush")) Later(() => PathStroked(pathThin));
                        GUI.enabled = could;
                        GUILayout.EndHorizontal();
                        pathThin = GUILayout.Toggle(pathThin, "Stroked thin at its ends, as if pressed harder in the middle");
                        GUI.enabled = could && Paths.Editable(l);
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button("Words along it")) Later(() => WordsAlong(false));
                        if (GUILayout.Button("Words inside it")) Later(() => WordsAlong(true));
                        GUILayout.EndHorizontal();
                        GUI.enabled = could;
                        break;
                    }
                }
            }

            if (shownKind != Kind.Picture && shownKind != Kind.Paint)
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

        // ---- adjustment layers: an adjustment of all the layers under one, kept as a layer of its own

        static readonly Adjust.Way[] LayerWays =
        {
            Adjust.Way.Brightness, Adjust.Way.Hue, Adjust.Way.Levels, Adjust.Way.Curves, Adjust.Way.Exposure, Adjust.Way.Balance,
            Adjust.Way.Vibrance, Adjust.Way.Invert, Adjust.Way.Grey, Adjust.Way.Posterize, Adjust.Way.Threshold, Adjust.Way.Solarize,
            Adjust.Way.Map, Adjust.Way.Photo, Adjust.Way.Mixer, Adjust.Way.Selective,
        };

        // (the photo filter's two glasses ready to hand: a warming amber and a cooling blue, as a camera's are)
        static readonly Color WarmGlass = new Color(0.93f, 0.54f, 0f), CoolGlass = new Color(0f, 0.43f, 1f);
        static readonly string[] LayerWayNames = Array.ConvertAll(LayerWays, w => Adjust.Short[(int)w]);

        /// <summary>A new adjustment layer over the chosen one (the gradient map in the brush's two colours), chosen.</summary>
        static void AddAdjusting(Adjust.Way way)
        {
            Color first = way == Adjust.Way.Photo ? WarmGlass : Strokes.ink;
            // (a gradient map in the gradient tool's colours, if they are more than the two)
            string stops = way == Adjust.Way.Map && Strokes.rampPreset != 0 ? Strokes.Colours.ToString() : "";
            Add(new Layer { kind = Kind.Adjust, x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f, way = way, a = first, b = Strokes.ink2, ramp = stops }, Form.Rectangle);
            onMask = false;
        }

        /// <summary>An adjustment layer's settings: its way and the way's own, how much it is seen, and how it is mixed with the
        /// layers under it.</summary>
        static void AdjustLayer(Layer l)
        {
            GUILayout.Label("<b>Adjustment layer</b>: changes the colours of all the layers under it (clipped, of the one under it alone), "
                + "and can be changed again or taken away at any time. Its mask, painted black, keeps the change off a part.", Host.Rich);
            int at = Math.Max(0, Array.IndexOf(LayerWays, shownLayerWay));
            int pick = GUILayout.SelectionGrid(at, LayerWayNames, 3, GridStyle());
            if (pick != at)
            {
                Adjust.Way to = LayerWays[pick];
                Later(() => { l.way = to; l.wayValues = null; l.wayToggled = false; if (to == Adjust.Way.Photo) l.a = WarmGlass; });
            }
            GUILayout.Space(4f);
            int w = (int)shownLayerWay;
            GUILayout.Label("<b>" + Adjust.Names[w] + "</b>: " + Adjust.Help[w], Host.Rich);
            Adjust.Knob[] knobs = Adjust.Knobs[w];
            float[] v = l.Values;
            for (int k = 0; k < knobs.Length; k++)
            {
                // (of the selective colour's, the four inks of the colours chosen alone)
                if (!Adjust.Shown(shownLayerWay, v, k)) continue;
                float was = k < v.Length ? v[k] : knobs[k].start;
                float now = Row(knobs[k].name, was, knobs[k].min, knobs[k].max, knobs[k].Show(was));
                if (knobs[k].whole) now = Mathf.Round(now);
                if (k < v.Length) v[k] = now;
            }
            if (Adjust.Toggles[w] != null) l.wayToggled = GUILayout.Toggle(l.wayToggled, Adjust.Toggles[w]);
            if (shownLayerWay == Adjust.Way.Map || shownLayerWay == Adjust.Way.Photo)
            {
                // (its own colours, chosen as a shape's are: the map's darkest and lightest, or the photo filter's glass)
                bool two = shownLayerWay == Adjust.Way.Map;
                if (colourOf > (two ? 1 : 0)) colourOf = 0;
                if (two) LayerRamp(l, "Its gradient: the darkest at its start, the lightest at its end.");
                // (with a gradient of its own, its two colours are not used: not shown)
                if (!two || !shownLayerRamp)
                {
                    GUILayout.BeginHorizontal();
                    if (two)
                    {
                        Tab(0, "Darkest", l.a);
                        Tab(1, "Lightest", l.b);
                    }
                    else Tab(0, "The glass", l.a);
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
                    if (!two)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Space(18f);
                        if (GUILayout.Button("Warm (amber)")) mixed = WarmGlass;
                        if (GUILayout.Button("Cool (blue)")) mixed = CoolGlass;
                        GUILayout.FlexibleSpace();
                        GUILayout.EndHorizontal();
                    }
                    if (mixed != now) Set(l, colourOf, mixed);
                }
            }
            if (GUILayout.Button("Settings as they began")) { l.wayValues = null; l.wayToggled = false; }
            l.opacity = Row("Seen", l.opacity, 0f, 1f, Percent(l.opacity));
            GUILayout.Space(6f);
            GUILayout.Label("<b>With the layers under it</b>", Host.Rich);
            int blend = GUILayout.SelectionGrid((int)l.blend, Layer.BlendNames, 4, GridStyle());
            if (blend != (int)l.blend) l.blend = (Blend)blend;
            l.clipped = GUILayout.Toggle(l.clipped, "Only where the layer under it is (clipped to it)");
            Masking(l);
        }

        /// <summary>The chosen layer's mask: added, painted on, turned about, taken away.</summary>
        static void Masking(Layer l)
        {
            if (shownMask)
            {
                onMask = GUILayout.Toggle(onMask, "Paint on its mask (black hides it, white shows it)");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Turn the mask about")) InvertMask(l);
                if (GUILayout.Button("Take the mask away")) Later(() => { l.mask = null; onMask = false; });
                GUILayout.EndHorizontal();
            }
            else if (GUILayout.Button("Add a mask, to hide parts of it by painting")) Later(() =>
            {
                l.mask = Layer.NewMask();
                onMask = true;
                if (!ToolPaints(tool) || tool == Tool.Pick) tool = Tool.Brush;
                Strokes.ink = Color.black;
            });
        }

        /// <summary>A mask turned about: what it hid is shown, and what it showed hidden.</summary>
        static void InvertMask(Layer l)
        {
            Layer m = l.mask;
            if (m == null) return;
            Strokes.End();
            var now = new Color32[m.pw * m.ph];
            for (int i = 0; i < now.Length; i++)
            {
                Color32 c = m.pixels != null ? m.pixels[i] : default(Color32);
                float a = c.a / 255f;
                float shows = 1f - a + a * (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                byte grey = (byte)Mathf.Clamp(Mathf.RoundToInt((1f - shows) * 255f), 0, 255);
                now[i] = new Color32(grey, grey, grey, 255);
            }
            m.pixels = now;
            m.version = Strokes.Next();
        }

        /// <summary>The chosen layer and the one under it made one paint layer, as they are seen together.</summary>
        static void MergeDown(int index)
        {
            if (index <= 0 || index >= design.layers.Count) return;
            Layer upper = design.layers[index], lower = design.layers[index - 1];
            if (upper.kind == Kind.Group || lower.kind == Kind.Group) { Say("A group's row has nothing of its own to merge: merge two layers within a group, or ungroup it first."); return; }
            // (the selection's outline, or words typed with the type mask: painted on no flag, nothing of theirs to merge)
            if (upper.selOutline || lower.selOutline || upper.typeMask || lower.typeMask)
            {
                Say("The selection's outline, or words typed with the type mask, are on no flag to merge: done with them first (their Done button).");
                return;
            }
            if (Groups.Of(design.layers, index) != Groups.Of(design.layers, index - 1)) { Say("The layer under it is in another group: take it into the same group first (Up or Down)."); return; }
            if (upper.hidden || lower.hidden) { Say("Show both layers to put them together."); return; }
            if (lower.kind == Kind.Adjust) { Say("An adjustment layer has no paint of its own to merge into: merge it down instead, or move the layer under it."); return; }
            Strokes.End();
            var two = new Design { width = Strokes.W };
            Layer a = lower.Copy(), b = upper.Copy();
            a.clipped = false;
            two.layers.Add(a);
            two.layers.Add(b);
            byte[] raw = Painter.Paint(Snapshot(two), Strokes.W, Strokes.H);
            var merged = new Layer { kind = Kind.Paint, x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f, clipped = lower.clipped };
            // (the layer under it, made one with it: the same layer, for the history brush)
            merged.uid = lower.uid;
            merged.pixels = Strokes.FromRaw(raw, Strokes.W, Strokes.H);
            merged.version = Strokes.Next();
            Groups.Leaving(design.layers, index);
            design.layers.RemoveAt(index);
            design.layers[index - 1] = merged;
            selected = index - 1;
            onMask = false;
            Say("The two layers are one paint layer now (Undo parts them).");
        }

        static bool shownShadow, shownInner, shownSatin, shownColourOver, shownGradientOver, shownPatternOver, shownBevel, shownLines, shownAlong, shownInside;
        static int shownLeft;   // (how many letters the chosen words left out, as last painted: the note under their size)
        static Adjust.Way shownLayerWay;
        static Warps.Style shownWarp;          // (the chosen layer's warp's style, as last laid out)

        /// <summary>The chosen layer's bevel: on or off, how wide its edge is, how strongly it is lit, and where the light is.</summary>
        static void Bevelling(Layer l)
        {
            l.bevel = GUILayout.Toggle(l.bevel, "Raised, its edges lit and shaded (a bevel)");
            if (!shownBevel) return;
            l.bevelSize = Row("Its edge", l.bevelSize, 0.004f, 0.08f, Percent(l.bevelSize));
            l.bevelStrength = Row("Strength", l.bevelStrength, 0f, 1f, Percent(l.bevelStrength));
            l.bevelLight = Mathf.Round(Row("Light from", l.bevelLight, 0f, 360f, l.bevelLight.ToString("F0") + "°"));
        }

        /// <summary>The chosen layer's shadow or glow: on or off, its colour, where it falls, how soft, spread and strong it is.</summary>
        static void Shadowing(Layer l)
        {
            l.shadow = GUILayout.Toggle(l.shadow, "A shadow or glow under it (spread, an outline)");
            if (!shownShadow) return;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Shadow")) { l.shadowX = 0.02f; l.shadowY = 0.025f; l.shadowSoft = 0.03f; l.shadowSpread = 0f; l.shadowStrength = 0.6f; l.shadowColour = Color.black; }
            if (GUILayout.Button("Glow")) { l.shadowX = 0f; l.shadowY = 0f; l.shadowSoft = 0.05f; l.shadowSpread = 0.2f; l.shadowStrength = 0.8f; l.shadowColour = new Color(1f, 0.9f, 0.5f); }
            if (GUILayout.Button("Outline")) { l.shadowX = 0f; l.shadowY = 0f; l.shadowSoft = 0.012f; l.shadowSpread = 0.95f; l.shadowStrength = 1f; }
            GUILayout.EndHorizontal();
            // (the colours to choose from on a row of their own: with them, the row was wider than the column)
            GUILayout.BeginHorizontal();
            GUILayout.Label("Its colour", GUILayout.Width(96f));
            Host.Swatch(l.shadowColour, 30f, 18f);
            GUILayout.Space(6f);
            if (GUILayout.Button("The brush's")) l.shadowColour = Strokes.ink;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Space(100f);
            for (int i = 0; i < 8; i++) if (Host.Pick(Palette[i], 22f, 18f)) l.shadowColour = Palette[i];
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            l.shadowX = Row("Across", l.shadowX, -0.1f, 0.1f, Percent(l.shadowX));
            l.shadowY = Row("Down", l.shadowY, -0.1f, 0.1f, Percent(l.shadowY));
            l.shadowSoft = Row("Softness", l.shadowSoft, 0f, 0.1f, Percent(l.shadowSoft));
            l.shadowSpread = Row("Spread", l.shadowSpread, 0f, 1f, Percent(l.shadowSpread));
            l.shadowStrength = Row("Strength", l.shadowStrength, 0f, 1f, Percent(l.shadowStrength));
        }

        /// <summary>The chosen layer's inner shadow or glow: on or off, its colour, where it falls, how soft, spread and strong it is.</summary>
        static void InnerShadowing(Layer l)
        {
            l.inner = GUILayout.Toggle(l.inner, "A shadow or glow inside it (spread, an outline)");
            if (!shownInner) return;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Shadow")) { l.innerX = 0.01f; l.innerY = 0.015f; l.innerSoft = 0.02f; l.innerSpread = 0f; l.innerStrength = 0.6f; l.innerColour = Color.black; }
            if (GUILayout.Button("Glow")) { l.innerX = 0f; l.innerY = 0f; l.innerSoft = 0.04f; l.innerSpread = 0.1f; l.innerStrength = 0.8f; l.innerColour = new Color(1f, 0.95f, 0.7f); }
            if (GUILayout.Button("Outline")) { l.innerX = 0f; l.innerY = 0f; l.innerSoft = 0.01f; l.innerSpread = 0.95f; l.innerStrength = 1f; }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Its colour", GUILayout.Width(96f));
            Host.Swatch(l.innerColour, 30f, 18f);
            GUILayout.Space(6f);
            if (GUILayout.Button("The brush's")) l.innerColour = Strokes.ink;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Space(100f);
            for (int i = 0; i < 8; i++) if (Host.Pick(Palette[i], 22f, 18f)) l.innerColour = Palette[i];
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            l.innerX = Row("Across", l.innerX, -0.1f, 0.1f, Percent(l.innerX));
            l.innerY = Row("Down", l.innerY, -0.1f, 0.1f, Percent(l.innerY));
            l.innerSoft = Row("Softness", l.innerSoft, 0f, 0.1f, Percent(l.innerSoft));
            l.innerSpread = Row("Spread", l.innerSpread, 0f, 1f, Percent(l.innerSpread));
            l.innerStrength = Row("Strength", l.innerStrength, 0f, 1f, Percent(l.innerStrength));
        }

        /// <summary>The chosen layer's satin: on or off, its colour, its angle, how far apart its two copies are and how soft, how
        /// strong it is, and turned about.</summary>
        static void Satining(Layer l)
        {
            l.satin = GUILayout.Toggle(l.satin, "A satin over it (the soft shading of satin cloth)");
            if (!shownSatin) return;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Dark satin"))
            {
                l.satinColour = Color.black; l.satinAngle = 19f; l.satinDistance = 0.035f; l.satinSize = 0.045f; l.satinStrength = 0.5f; l.satinInvert = true;
            }
            if (GUILayout.Button("Sheen"))
            {
                l.satinColour = Color.white; l.satinAngle = 45f; l.satinDistance = 0.04f; l.satinSize = 0.05f; l.satinStrength = 0.6f; l.satinInvert = false;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Its colour", GUILayout.Width(96f));
            Host.Swatch(l.satinColour, 30f, 18f);
            GUILayout.Space(6f);
            if (GUILayout.Button("The brush's")) l.satinColour = Strokes.ink;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Space(100f);
            for (int i = 0; i < 8; i++) if (Host.Pick(Palette[i], 22f, 18f)) l.satinColour = Palette[i];
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            l.satinAngle = Mathf.Round(Row("Angle", l.satinAngle, 0f, 360f, l.satinAngle.ToString("F0") + "°"));
            l.satinDistance = Row("Apart", l.satinDistance, 0f, 0.15f, Percent(l.satinDistance));
            l.satinSize = Row("Softness", l.satinSize, 0f, 0.15f, Percent(l.satinSize));
            l.satinStrength = Row("Strength", l.satinStrength, 0f, 1f, Percent(l.satinStrength));
            l.satinInvert = GUILayout.Toggle(l.satinInvert, "Turned about (where its two copies agree)");
        }

        /// <summary>The chosen layer's colour overlay: on or off, its colour and how strong it is.</summary>
        static void ColourOverlaying(Layer l)
        {
            l.colourOver = GUILayout.Toggle(l.colourOver, "A colour laid over it (a colour overlay)");
            if (!shownColourOver) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Its colour", GUILayout.Width(96f));
            Host.Swatch(l.overColour, 30f, 18f);
            GUILayout.Space(6f);
            if (GUILayout.Button("The brush's")) l.overColour = Strokes.ink;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(100f);
                for (int i = 0; i < 8; i++) if (Host.Pick(Palette[row * 8 + i], 22f, 18f)) l.overColour = Palette[row * 8 + i];
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            l.overStrength = Row("Strength", l.overStrength, 0f, 1f, Percent(l.overStrength));
        }

        static readonly int[] Ends = { 14, 15, 4, 3, 0, 10, 5, 13 };   // (of the palette: white, black, gold, yellow, red, blue, green, brown)

        /// <summary>The chosen layer's gradient overlay: on or off, its two colours (gold, silver and bronze ready made, or the
        /// brush's two: its colour and its second), its shape, its angle on the flag and how strong it is.</summary>
        static void GradientOverlaying(Layer l)
        {
            l.gradientOver = GUILayout.Toggle(l.gradientOver, "A gradient laid over it (a gradient overlay)");
            if (!shownGradientOver) return;
            // (the buttons with less room about their words, and the shapes as small as the gradient tool's: five of each wider
            // than the column at the skin's own, and the whole column scrolled sideways, 19:44 on 2026-12-07)
            GUIStyle few = GridStyle();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Gold", few)) { l.gradientFrom = new Color(0.6f, 0.4f, 0.08f); l.gradientTo = new Color(1f, 0.9f, 0.52f); Later(() => l.ramp = ""); }
            if (GUILayout.Button("Silver", few)) { l.gradientFrom = new Color(0.42f, 0.44f, 0.48f); l.gradientTo = new Color(0.96f, 0.97f, 0.98f); Later(() => l.ramp = ""); }
            if (GUILayout.Button("Bronze", few)) { l.gradientFrom = new Color(0.4f, 0.22f, 0.08f); l.gradientTo = new Color(0.86f, 0.6f, 0.36f); Later(() => l.ramp = ""); }
            if (GUILayout.Button("The brush's", few)) { l.gradientFrom = Strokes.ink; l.gradientTo = Strokes.ink2; Later(() => l.ramp = ""); }
            if (GUILayout.Button("Swap", few)) { Color c = l.gradientFrom; l.gradientFrom = l.gradientTo; l.gradientTo = c; }
            GUILayout.EndHorizontal();
            LayerRamp(l, "Its gradient's colours, from its start to its end.");
            if (!shownLayerRamp)
            {
                l.gradientFrom = End("From", l.gradientFrom);
                l.gradientTo = End("To", l.gradientTo);
            }
            int style = GUILayout.Toolbar(l.gradientStyle, GradientNames, toolStyle ?? GUI.skin.button);
            if (style != l.gradientStyle) l.gradientStyle = style;
            l.gradientAngle = Mathf.Round(Row("Angle", l.gradientAngle, 0f, 360f, l.gradientAngle.ToString("F0") + "°"));
            l.gradientStrength = Row("Strength", l.gradientStrength, 0f, 1f, Percent(l.gradientStrength));
        }

        static readonly string[] PatternNames = { "Stripes", "Checks", "Dots", "Grid", "Chevrons", "Waves", "Stars", "Diamonds" };

        /// <summary>The chosen layer's pattern overlay: on or off, which pattern, its colour, how big each repeat is (a share of the
        /// flag's height), its angle on the flag and how strong it is.</summary>
        static void PatternOverlaying(Layer l)
        {
            l.patternOver = GUILayout.Toggle(l.patternOver, "A pattern laid over it (a pattern overlay)");
            if (!shownPatternOver) return;
            int style = GUILayout.SelectionGrid(l.patternStyle, PatternNames, 4, toolStyle ?? GUI.skin.button);
            if (style != l.patternStyle) l.patternStyle = style;
            l.patternColour = End("Its colour", l.patternColour);
            l.patternSize = Row("Size", l.patternSize, 0.02f, 0.5f, Percent(l.patternSize));
            l.patternAngle = Mathf.Round(Row("Angle", l.patternAngle, 0f, 360f, l.patternAngle.ToString("F0") + "°"));
            l.patternStrength = Row("Strength", l.patternStrength, 0f, 1f, Percent(l.patternStrength));
        }

        /// <summary>One end of a gradient overlay: its colour, and eight to choose from beside it.</summary>
        static Color End(string name, Color c)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, GUILayout.Width(96f));
            Host.Swatch(c, 30f, 18f);
            GUILayout.Space(6f);
            for (int i = 0; i < 8; i++) if (Host.Pick(Palette[Ends[i]], 22f, 18f)) c = Palette[Ends[i]];
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            return c;
        }

        static readonly string[] Shapes = { "Box", "Oval", "Lasso", "Wand", "Colour" };
        static readonly string[] RangeNames = { "Clicked", "Reds", "Yellows", "Greens", "Cyans", "Blues", "Magentas", "Highlights", "Midtones", "Shadows" };
        static readonly string[] RangeWords = { "clicked", "reds", "yellows", "greens", "cyans", "blues", "magentas", "highlights", "midtones", "shadows" };
        static readonly string[] Aligns = { "To the left", "In the middle", "To the right" };
        static readonly string[] Mirrors = { "No", "Left-right", "Top-bottom", "Both" };
        static readonly string[] Rounds = { "No", "2", "3", "4", "5", "6", "8" };
        static readonly int[] RoundOf = { 0, 2, 3, 4, 5, 6, 8 };
        static readonly string[] GradientNames = { "Straight", "Round", "Both ways", "Diamond", "Around" };
        static readonly string[] Grids = { "None", "Halves", "Thirds", "Quarters", "Eighths" };
        static readonly int[] GridOf = { 0, 2, 3, 4, 8 };
        static int grid;
        static readonly string[] BrushDoes = { "Paints", "Smudges", "Blurs", "Sharpens", "Lightens", "Darkens", "Clones", "Recolours", "More colour", "Less colour", "Pushes", "Bloats", "Puckers", "Twirls", "Paints back", "Heals", "Heals spots" };
        static readonly string[] BrushHelp =
        {
            "",
            "Drags the colours it starts on along the stroke, as a finger in wet paint: the more strength, the further.",
            "Softens what it passes over, more with each stroke.",
            "Makes what it passes over crisper, more with each stroke.",
            "Lightens what it passes over, more with each stroke.",
            "Darkens what it passes over, more with each stroke.",
            "Copies another part of the layer: Alt-click where to copy from, then paint where it should go. The distance between them is kept from stroke to stroke.",
            "Gives what it passes over the colour, keeping its light and dark: to change a painted emblem's colour without painting it again.",
            "Makes what it passes over more colourful, keeping its light and dark (a sponge): the dull colours the most.",
            "Makes what it passes over greyer, keeping its light and dark (a sponge): all the way to grey in time.",
            "Pushes what it passes over along the stroke, as a finger in clay: the colours moved, not mixed (a forward warp).",
            "Swells what is under it out from its middle while it is held, as if blown up from beneath (a bloat).",
            "Draws what is under it in toward its middle while it is held, as if pulled in from beneath (a pucker).",
            "Turns what is under it round its middle while it is held, clockwise or the other way, as paint stirred (a twirl).",
            "Paints back the layer (or its mask) as it was at a step of the history, a paint program's history brush: the step chosen by the box at its left in the History.",
            "Copies another part of the layer as the clone brush does (Alt-click where to copy from), but when the stroke is let go the copy takes the colour and light of where it lands and meets what is round it without a seam: to mend a mark with paint from elsewhere.",
            "Paint over a mark (a speck, a scratch, a stray line): when the stroke is let go it is mended from the best match near it, made to meet what is round it without a seam. Nothing to Alt-click.",
        };
        static float selectBy = 4f;     // how far a selection is softened, grown or shrunk, and how wide its outline is
        static int outlineWhere;        // the outline inside the selection's edge, on it, or outside it
        static bool mendPicking;        // Mend it from...: the next click on the flag says where to copy from
        static bool mendLifted;         // where paint is lifted from, onto a layer of its own, mended (a paint program's content-aware move)
        static readonly string[] OutlineWhere = { "Inside", "On its edge", "Outside" };

        static void SelectPanel()
        {
            int shape = GUILayout.Toolbar((int)selectShape, Shapes);
            if (shape != (int)selectShape) selectShape = (Selection.Shape)shape;
            if (shownShape == Selection.Shape.Wand)
            {
                Strokes.tolerance = Row("Tolerance", Strokes.tolerance, 0f, 1f, Percent(Strokes.tolerance));
                Strokes.joined = GUILayout.Toggle(Strokes.joined, "Only the part joined to where it is clicked");
            }
            // (by colour, across the whole flag as seen, as a paint program's Color Range: what it takes, and how far past that a
            // point is still selected in part)
            if (shownShape == Selection.Shape.Colour)
            {
                // (four to a row: five, Highlights the widest, made the panel wider than its place and cut off its right side)
                int rangeBy = GUILayout.SelectionGrid((int)Selection.range, RangeNames, 4);
                if (rangeBy != (int)Selection.range) Selection.RangeChosen((Selection.Range)rangeBy);
                if (shownRange == Selection.Range.Clicked || shownRange >= Selection.Range.Highlights)
                    Selection.fuzziness = Mathf.Round(Row("Fuzziness", Selection.fuzziness, 0f, 200f, Selection.fuzziness.ToString("F0")));
                if (shownRange >= Selection.Range.Highlights)
                {
                    Selection.rangeFrom = Mathf.Round(Row("Lightness from", Selection.rangeFrom, 0f, 255f, Selection.rangeFrom.ToString("F0")));
                    Selection.rangeTo = Mathf.Round(Row("Lightness to", Selection.rangeTo, 0f, 255f, Selection.rangeTo.ToString("F0")));
                }
                if (shownRange != Selection.Range.Clicked && GUILayout.Button("Select them"))
                    Say(SelectRange(Vector2.zero, HowOf(Event.current.shift, Event.current.alt)));
            }
            GUILayout.Label(shownShape == Selection.Shape.Wand ? "Click on the flag: every point " + (Strokes.joined ? "joined to it " : "") + "in a colour near its own (as the flag is seen) is selected."
                : shownShape == Selection.Shape.Colour ? RangeHelp()
                : "Drag on the flag" + (shownShape == Selection.Shape.Lasso ? " round what to select." : " from corner to corner.") + " A click without dragging selects nothing.", Host.Small);
            GUILayout.Label("Shift adds to what is selected, Alt takes from it, both keep only where they meet; Ctrl+click on a layer's row selects what it"
                + " covers. The brush, the line, the fill and the eraser paint only within it.", Host.Small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Select all")) Selection.All();
            if (GUILayout.Button("Select none")) Selection.None();
            if (GUILayout.Button("Turn it about")) Selection.Invert();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = shownKind == Kind.Paint || shownKind == Kind.Shape || shownKind == Kind.Text || shownKind == Kind.Picture;
            if (GUILayout.Button(shownKind == Kind.Paint ? "Select what the layer has painted" : "Select what the layer covers"))
                SelectPainted(HowOf(Event.current.shift, Event.current.alt));
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            selectBy = Mathf.Round(Row("By", selectBy, 1f, 32f, selectBy.ToString("F0") + " px"));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = Selection.Any;
            if (GUILayout.Button("Soften its edge")) Selection.Feather(selectBy);
            if (GUILayout.Button("Grow it")) Selection.Grow((int)selectBy);
            if (GUILayout.Button("Shrink it")) Selection.Grow(-(int)selectBy);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            // (as a paint program's Select > Modify > Border and Smooth)
            GUILayout.BeginHorizontal();
            GUI.enabled = Selection.Any;
            if (GUILayout.Button("A border along its edge")) Selection.Border(selectBy);
            if (GUILayout.Button("Smooth it")) Selection.Smooth((int)selectBy);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            // (its outline sized, turned, slanted or distorted by the Move tool's handles, what is in it left where it is, as a paint
            // program's Transform Selection)
            GUI.enabled = Selection.Any;
            if (GUILayout.Button("Size and turn its outline")) Later(() => Say(SelOutlineBegin()));
            GUI.enabled = true;
            // (selections kept with the flag, as a paint program's Save Selection and Load Selection, its alpha channels: each a row,
            // its name a button that makes it what is selected again, with Shift added, with Alt taken away, with both met)
            GUILayout.Label("<b>Kept selections</b>, saved with the flag", Host.Rich);
            for (int kRow = 0; kRow < shownKept; kRow++)
            {
                KeptSelection kOne = kRow < design.kept.Count ? design.kept[kRow] : null;
                GUILayout.BeginHorizontal();
                if (GUILayout.Toggle(keptAt == kRow, "", GUILayout.Width(18f)) && keptAt != kRow && kOne != null)
                {
                    keptAt = kRow;
                    keptName = kOne.name;
                }
                GUI.enabled = design.quick == null;
                // (it may be narrower than its name: a long name cut short, not the panel made wider than its place)
                if (GUILayout.Button(kOne != null ? kOne.name : "", GUILayout.MinWidth(40f)) && kOne != null)
                    Say(LoadKept(kRow, keptTurned, HowOf(Event.current.shift, Event.current.alt)));
                GUI.enabled = true;
                if (GUILayout.Button("Let go", GUILayout.Width(56f)) && kOne != null)
                {
                    int kGo = kRow;
                    Later(() => Say(ForgetKept(kGo)));
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            GUI.enabled = Selection.Any;
            if (GUILayout.Button("Keep what is selected", GUILayout.MinWidth(40f))) Later(() => Say(KeepSelected(-1, Selection.How.New)));
            GUI.enabled = Selection.Any && keptAt >= 0 && keptAt < shownKept;
            if (GUILayout.Button("Into the chosen one", GUILayout.MinWidth(40f)))
            {
                Selection.How kHow = HowOf(Event.current.shift, Event.current.alt);
                int kInto = keptAt;
                Later(() => Say(KeepSelected(kInto, kHow)));
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (shownKept > 0)
            {
                keptTurned = GUILayout.Toggle(keptTurned, "Turned about (what it does not select)");
                GUILayout.BeginHorizontal();
                GUI.enabled = keptAt >= 0 && keptAt < shownKept;
                keptName = GUILayout.TextField(keptName ?? "", 40, GUILayout.MinWidth(60f));
                if (GUILayout.Button("Name it", GUILayout.Width(70f)))
                {
                    int kNameAt = keptAt;
                    string kNameIs = keptName;
                    Later(() => Say(NameKept(kNameAt, kNameIs)));
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("Keep what is selected keeps it with the flag, saved in its file; a kept one's name makes it what is selected again"
                + " (Shift adds it, Alt takes it away, both keep only where they meet), and Into the chosen one puts what is selected into the"
                + " one ticked, in its place, or with Shift added to it, Alt taken from it, both met with it.", Host.Small);
            GUILayout.Space(6f);
            GUILayout.Label("<b>What is selected</b>, of the chosen layer", Host.Rich);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fill it with the colour")) { Layer l = PaintLayer(false); if (l != null) Strokes.FillAll(l); }
            GUI.enabled = Selection.Any;
            if (GUILayout.Button("Outline it")) { Layer l = PaintLayer(false); if (l != null) Strokes.Outline(l, selectBy, outlineWhere - 1); }
            GUI.enabled = (shownKind == Kind.Paint || design.quick != null) && Selection.Any;
            if (GUILayout.Button("Clear it"))
            {
                if (design.quick != null) Strokes.Clear(design.quick);
                else if (selected >= 0 && selected < design.layers.Count && design.layers[selected].kind == Kind.Paint) Strokes.Clear(design.layers[selected]);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Its outline", GUILayout.Width(62f));
            outlineWhere = GUILayout.Toolbar(outlineWhere, OutlineWhere, toolStyle ?? GUI.skin.button);
            GUILayout.EndHorizontal();
            GUILayout.Label("Outline it paints the edge of what is selected in the colour, as wide as By (Select all, then Outline it: a border round the flag).", Host.Small);
            GUILayout.BeginHorizontal();
            GUI.enabled = Selection.Any;
            if (GUILayout.Button("Mend it")) { mendPicking = false; Layer ml = MendOn(); if (ml != null) Say(Strokes.Mend(ml, null)); }
            if (GUILayout.Button(mendPicking ? "Now click where to copy from" : "Mend it from..."))
                mendPicking = !mendPicking;
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Label(mendPicking ? "Click the flag where what is selected is to be copied from: its outline follows the pointer, its middle at it; this button again, not."
                : "Mend it fills what is selected of a paint layer from the best match near it, made to meet what is round it without a seam (a paint program's content-aware fill); Mend it from..., then a click on the flag, from there (its patch tool).", Host.Small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy")) { if (CopySelected(false)) Say("Copied."); }
            GUI.enabled = shownKind == Kind.Paint;
            if (GUILayout.Button("Cut")) { if (CopySelected(true)) Say("Cut."); }
            GUI.enabled = true;
            if (GUILayout.Button("Copy as seen")) { CopySeen(); Say("Copied, as the flag is seen."); }
            GUI.enabled = Selection.HasCopied;
            if (GUILayout.Button("Paste")) Later(Paste);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy to a layer of its own")) Lift(false);
            GUI.enabled = shownKind == Kind.Paint;
            if (GUILayout.Button("Cut to a layer of its own")) Lift(true);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Label("With the Move tool, a drag within what is selected of a paint layer lifts that paint onto a layer of its own and moves it.", Host.Small);
            mendLifted = GUILayout.Toggle(mendLifted, "Mend where selected paint is lifted from");
            GUILayout.Label("On, where it was (Cut to a layer of its own, a drag within it with the Move tool, Ctrl+T) is mended as Mend it mends: a paint program's content-aware move. In the layer's panel too.", Host.Small);
            GUILayout.Space(4f);
        }

        /// <summary>How a selection made is put with what is selected, from the keys held, as a paint program's: Shift adds to
        /// it, Alt takes from it, both keep only where they meet.</summary>
        static Selection.How HowOf(bool shift, bool alt) => shift && alt ? Selection.How.Within : shift ? Selection.How.Add
            : alt ? Selection.How.Take : Selection.How.New;

        /// <summary>A selection by colour made from the flag as seen, as a paint program's Color Range (see Selection.Ranged):
        /// `at` the point clicked, in the flag's points (for the colour clicked; the rest take no point), put with what is
        /// selected as `how` says. In words: what it took, and what is selected now.</summary>
        static string SelectRange(Vector2 at, Selection.How how)
        {
            if (front == null) return "A moment: the flag is still being painted.";
            Selection.Range r = Selection.range;
            float[] cover = Selection.Ranged(front, frontW, frontH, at, r, Selection.fuzziness, Selection.rangeFrom, Selection.rangeTo);
            if (cover == null) return "Click on the flag, on the colour to select.";
            Selection.Wand(cover, frontW, frontH, how);
            string fuzz = "fuzziness " + Selection.fuzziness.ToString("F0");
            string what = r == Selection.Range.Clicked ? "the colour clicked, " + fuzz
                : r < Selection.Range.Highlights ? "the " + RangeNames[(int)r].ToLowerInvariant()
                : "the " + RangeNames[(int)r].ToLowerInvariant() + ", lightness " + Selection.rangeFrom.ToString("F0") + " to "
                    + Selection.rangeTo.ToString("F0") + ", " + fuzz;
            string put = how == Selection.How.Add ? ", added to what is selected" : how == Selection.How.Take ? ", taken from what is selected"
                : how == Selection.How.Within ? ", kept only where it meets what is selected" : "";
            return "By colour: " + what + put + "; " + SelectedSaid() + ".";
        }

        /// <summary>What is selected kept with the flag: a new kept selection (Selection 1, 2...), or put into the one at `into`
        /// (in its place, added to it, taken from it or met with it), as a paint program's Save Selection.</summary>
        static string KeepSelected(int into, Selection.How how)
        {
            if (design == null || !Selection.Any) return "Nothing is selected to keep.";
            Remember();
            if (into >= 0 && into < design.kept.Count)
            {
                KeptSelection was = design.kept[into];
                design.kept[into] = new KeptSelection { name = was.name, mask = Selection.Into(was.mask, how) };
                keptAt = into;
                return "Kept into " + was.name + (how == Selection.How.Add ? ", added to it" : how == Selection.How.Take ? ", taken from it"
                    : how == Selection.How.Within ? ", kept only where they meet" : ", in its place") + ".";
            }
            int n = 1;
            while (design.kept.Exists(k => k.name == "Selection " + n)) n++;
            design.kept.Add(new KeptSelection { name = "Selection " + n, mask = Selection.Into(null, Selection.How.New) });
            keptAt = design.kept.Count - 1;
            keptName = "Selection " + n;
            return "Kept what is selected as Selection " + n + ": " + SelectedSaid() + ".";
        }

        /// <summary>A kept selection made what is selected (turned about, if so; with Shift added, with Alt taken away, with both
        /// met), as a paint program's Load Selection.</summary>
        static string LoadKept(int at, bool turned, Selection.How how)
        {
            if (design == null || at < 0 || at >= design.kept.Count) return "No such kept selection.";
            KeptSelection one = design.kept[at];
            keptAt = at;
            keptName = one.name;
            Selection.Load(one.mask, turned, how);
            return one.name + (turned ? ", turned about," : "") + (how == Selection.How.Add ? " added to what is selected" : how == Selection.How.Take
                ? " taken from what is selected" : how == Selection.How.Within ? " kept only where it meets what is selected" : " selected") + "; "
                + SelectedSaid() + ".";
        }

        /// <summary>A kept selection let go (Undo brings it back).</summary>
        static string ForgetKept(int at)
        {
            if (design == null || at < 0 || at >= design.kept.Count) return "No such kept selection.";
            Remember();
            string was = design.kept[at].name;
            design.kept.RemoveAt(at);
            if (keptAt > at) keptAt--;
            else if (keptAt == at) keptAt = Math.Min(at, design.kept.Count - 1);
            keptName = keptAt >= 0 && keptAt < design.kept.Count ? design.kept[keptAt].name : "";
            return "Let go of the kept selection " + was + ".";
        }

        /// <summary>A kept selection named again.</summary>
        static string NameKept(int at, string to)
        {
            if (design == null || at < 0 || at >= design.kept.Count) return "No such kept selection.";
            to = (to ?? "").Trim();
            if (to.Length == 0) return "A name, first.";
            KeptSelection was = design.kept[at];
            if (was.name == to) return to + " is its name already.";
            Remember();
            design.kept[at] = new KeptSelection { name = to, mask = was.mask };
            keptName = to;
            return "The kept selection " + was.name + " named " + to + ".";
        }

        /// <summary>The selection by colour's help, for what it takes as the window is laid out.</summary>
        static string RangeHelp()
        {
            if (shownRange == Selection.Range.Clicked)
                return "Click on the flag: every point, wherever it is, is selected as much as its colour is near the one clicked (as the flag is"
                    + " seen): wholly that colour, not at all as far off as the fuzziness or further.";
            if (shownRange < Selection.Range.Highlights)
                return "Select them (or click on the flag): every point as much as it is one of the " + RangeNames[(int)shownRange].ToLowerInvariant()
                    + ", as the selective colour measures it (a red wholly, an orange half, a grey not at all).";
            return "Select them (or click on the flag): every point whose lightness is within these wholly, the less the further beyond, not at all"
                + " as far beyond as the fuzziness.";
        }

        /// <summary>What the chosen layer covers, selected (see below).</summary>
        static bool SelectPainted(Selection.How how) => SelectPainted(selected, how);

        /// <summary>What layer `at` covers, selected, as a paint program's Ctrl+click on a layer's thumbnail: a paint layer's
        /// paint, or a shape, words or a picture as drawn alone, its outline with it but none of its styles (see Covered); a
        /// group's, what its layers that are seen cover together. Put with what is selected as `how` says.</summary>
        static bool SelectPainted(int at, Selection.How how)
        {
            Layer l = at >= 0 && at < design.layers.Count ? design.layers[at] : null;
            // (the selection's outline being sized kept so first, as another selection ends a paint program's Transform
            // Selection; Ctrl+click on its own row, only that)
            Layer sized = SelOutlineOf();
            if (sized != null)
            {
                string kept = SelOutlineDone(sized, true);
                if (l == sized) { Say(kept); return Selection.Any; }
                at = l != null ? design.layers.IndexOf(l) : -1;
            }
            float[] cover = null;
            if (l != null && l.kind == Kind.Group)
            {
                for (int k = Groups.Start(design.layers, at); k < at; k++)
                {
                    Layer one = design.layers[k];
                    float[] its = one.hidden ? null : CoverOf(one);
                    if (its == null) continue;
                    if (cover == null) cover = its;
                    else for (int p = 0; p < cover.Length; p++) cover[p] = Math.Max(cover[p], its[p]);
                }
                if (cover == null) { Say("Nothing in " + l.Title + " covers anything of the flag."); return false; }
            }
            else if (l != null) cover = CoverOf(l);
            if (cover == null) { Say("Choose a paint layer with paint on it, a shape, words, a picture or a group."); return false; }
            Selection.Wand(cover, Strokes.W, Strokes.H, how);
            // (nothing left selected: by a cover of nothing, by one taking all that was selected, or by one not meeting it)
            Say(!Selection.Any ? (how == Selection.How.Take ? "Nothing is left selected: " + l.Title + " covers all that was."
                    : how == Selection.How.Within ? "Nothing is selected: what " + l.Title + " covers and what was selected do not meet."
                    : "Nothing is selected: " + l.Title + " covers nothing there.")
                : how == Selection.How.Add ? "What " + l.Title + " covers, added to what is selected."
                : how == Selection.How.Take ? "What " + l.Title + " covers, taken from what is selected."
                : how == Selection.How.Within ? "Selected only where " + l.Title + " covers what was selected."
                : "Selected: what " + l.Title + " covers.");
            return Selection.Any;
        }

        /// <summary>How much of each of the flag's points a layer covers (see Covered; a paint layer, its paint), or none for one
        /// that draws nothing of its own (a group's row, an adjustment, a paint layer not painted on).</summary>
        static float[] CoverOf(Layer l)
        {
            if (l.kind == Kind.Shape || l.kind == Kind.Text || l.kind == Kind.Picture) return Covered(l, true);
            return l.kind == Kind.Paint && l.pixels != null ? Strokes.Covers(l) : null;
        }

        static readonly string[] ToolTitles = { "Move", "Brush", "Eraser", "Line", "Fill", "Pick a colour", "Hand", "Select", "Gradient", "Pen", "Type" };
        static Color[] shownRecent = new Color[0];   // (the colours used lately, as they were when the window was last laid out)

        /// <summary>The brush's settings, for the tools that paint or take a colour, and the chosen paint layer's own.</summary>
        static void BrushPanel()
        {
            settingsAt = GUILayout.BeginScrollView(settingsAt, GUILayout.Height(High - 92f));
            GUILayout.Label("<b>" + ToolTitles[(int)shownTool] + "</b>", Host.Rich);
            QuickRow();
            if (shownTool == Tool.Select) SelectPanel();
            else mendPicking = false;
            if (shownTool == Tool.Brush)
            {
                int d = GUILayout.SelectionGrid((int)Strokes.does, BrushDoes, 4, GridStyle());
                if (d != (int)Strokes.does) Strokes.does = (Brushes)d;
                if (shownDoes != Brushes.Paint) GUILayout.Label(BrushHelp[(int)shownDoes], Host.Small);
                if (shownDoes == Brushes.Twirl) Strokes.twirlBack = GUILayout.Toggle(Strokes.twirlBack, "The other way (anticlockwise)");
                if (shownDoes == Brushes.History)
                {
                    GUILayout.Label("It paints back: " + HistoryFromName() + ".", Host.Small);
                    if (GUILayout.Button("Choose the step (the History)")) Later(() => view = View.History);
                }
            }
            if (shownTool == Tool.Brush || shownTool == Tool.Eraser || shownTool == Tool.Line)
            {
                if (shownTool != Tool.Brush || shownDoes == Brushes.Paint || shownDoes == Brushes.Recolour)
                {
                    // (painted on both sides of the flag's middle at once, for emblems the same on both sides; and turned round it,
                    // for a star's points or a wheel's spokes)
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Mirrored", GUILayout.Width(62f));
                    Strokes.mirror = GUILayout.Toolbar(Strokes.mirror, Mirrors, toolStyle ?? GUI.skin.button);
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Turned", GUILayout.Width(62f));
                    int turnedAt = Math.Max(0, Array.IndexOf(RoundOf, Strokes.round));
                    Strokes.round = RoundOf[GUILayout.Toolbar(turnedAt, Rounds, toolStyle ?? GUI.skin.button)];
                    GUILayout.EndHorizontal();
                }
                Strokes.size = Mathf.Round(Row("Size", Strokes.size, 1f, 128f, Strokes.size.ToString("F0") + " px"));
                Strokes.hardness = Row("Hardness", Strokes.hardness, 0f, 1f, Percent(Strokes.hardness));
                if (shownTool != Tool.Line) Strokes.smoothing = Row("Smoothing", Strokes.smoothing, 0f, 1f, Percent(Strokes.smoothing));
                if (Strokes.Takes(shownTool, shownDoes))
                {
                    // (the tip, as a paint program's brush settings shape it: folded away until wanted)
                    tipShown = GUILayout.Toggle(tipShown, "The tip: its shape, spacing and scatter");
                    if (tipShown)
                    {
                        // (or made from what is painted, as a paint program's brush made from a selection; the switch to it on a row
                        // of its own: beside the button, its words were past the panel's edge, 04:52)
                        if (GUILayout.Button(Selection.Any ? "Make it from what is selected" : "Make it from the chosen layer")) Later(MakeTip);
                        if (Strokes.HasMade) Strokes.useMade = GUILayout.Toggle(Strokes.useMade, "The made one (" + Strokes.madeW + " by " + Strokes.madeH + ")");
                        if (Strokes.Made) GUILayout.Label("Made from what is painted: its own edges, the hardness not used.", Host.Small);
                        Strokes.roundness = Row("Roundness", Strokes.roundness, 0.05f, 1f, Percent(Strokes.roundness));
                        Strokes.tipAngle = Mathf.Round(Row("Angle", Strokes.tipAngle, -90f, 90f, Strokes.tipAngle.ToString("F0") + "°"));
                        Strokes.spacing = Row("Spacing", Strokes.spacing, 0.01f, 2f, Percent(Strokes.spacing));
                        Strokes.scatter = Row("Scatter", Strokes.scatter, 0f, 2f, Percent(Strokes.scatter));
                        Strokes.sizeJitter = Row("Sizes vary", Strokes.sizeJitter, 0f, 1f, Percent(Strokes.sizeJitter));
                        Strokes.angleJitter = Row("Angles vary", Strokes.angleJitter, 0f, 1f, Percent(Strokes.angleJitter));
                        GUILayout.Label("Scatter puts each dab to one side of the stroke or the other by chance; sizes and angles vary "
                            + "by chance at each dab, as much as set. The clone, healing and history brushes take the tip too.", Host.Small);
                        if (GUILayout.Button("Round again, nothing by chance")) Strokes.TipAsBegun();
                    }
                }
            }
            if (shownTool != Tool.Pick && shownTool != Tool.Select) Strokes.strength = Row("Strength", Strokes.strength, 0.02f, 1f, Percent(Strokes.strength));
            if (shownTool == Tool.Brush || shownTool == Tool.Line || shownTool == Tool.Fill || shownTool == Tool.Gradient)
                Strokes.keepClear = GUILayout.Toggle(Strokes.keepClear, "Keep clear parts clear (change the colour only)");
            if (shownTool == Tool.Gradient)
            {
                Strokes.gradient = (Gradients)GUILayout.Toolbar((int)Strokes.gradient, GradientNames, toolStyle ?? GUI.skin.button);
                RampEditor();
                GUILayout.Label("Drag across the flag: the gradient's start where the drag begins, its end where it ends; Round, Diamond and Around "
                    + "spread from where it begins, Both ways to each side of it. Shift keeps it to every eighth of a turn.", Host.Small);
            }
            if (shownTool == Tool.Fill)
            {
                Strokes.tolerance = Row("Tolerance", Strokes.tolerance, 0f, 1f, Percent(Strokes.tolerance));
                Strokes.seenAll = GUILayout.Toggle(Strokes.seenAll, "By the colours seen, not this layer's alone");
                Strokes.joined = GUILayout.Toggle(Strokes.joined, "Only the part joined to where it is clicked");
                Strokes.smooth = GUILayout.Toggle(Strokes.smooth, "Smooth edges");
            }
            if (shownTool != Tool.Eraser)
            {
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                GUILayout.Label("<b>Colour</b>", Host.Rich, GUILayout.Width(54f));
                // (the two colours: the one the mixer is on chosen by its button, X swaps them, D makes them black and white)
                int m = GUILayout.Toolbar(mixing, new[] { "The colour", "The second" }, GUILayout.Width(170f));
                if (m != mixing) mixing = m;
                Host.Swatch(Strokes.ink, 22f, 20f);
                Host.Swatch(Strokes.ink2, 22f, 20f);
                if (GUILayout.Button("Swap")) Strokes.Swap();
                if (GUILayout.Button("B/W")) { Strokes.ink = Color.black; Strokes.ink2 = Color.white; }
                GUILayout.EndHorizontal();
                Color now = mixing == 0 ? Strokes.ink : Strokes.ink2;
                Color mixed = Host.Mixer(now, Typed + (mixing == 0 ? "ink" : "ink2"));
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
                if (shownRecent.Length > 0)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Used lately", Host.Small, GUILayout.Width(70f));
                    foreach (Color c in shownRecent)
                    {
                        if (Host.Pick(c, 30f, 20f)) mixed = c;
                        GUILayout.Space(3f);
                    }
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                }
                // (as numbers, to match a colour exactly)
                Color32 m32 = mixed;
                float r = Mathf.Round(Row("Red", m32.r, 0f, 255f, m32.r.ToString())), g = Mathf.Round(Row("Green", m32.g, 0f, 255f, m32.g.ToString())), b = Mathf.Round(Row("Blue", m32.b, 0f, 255f, m32.b.ToString()));
                if (r != m32.r || g != m32.g || b != m32.b) mixed = new Color32((byte)r, (byte)g, (byte)b, 255);
                if (mixed != now)
                {
                    mixed.a = 1f;
                    if (mixing == 0) Strokes.ink = mixed;
                    else Strokes.ink2 = mixed;
                }
            }
            GUILayout.Space(8f);
            Layer l = selected >= 0 && selected < design.layers.Count ? design.layers[selected] : null;
            if (l != null && shownMask)
            {
                onMask = GUILayout.Toggle(onMask, "Paint on its mask (black hides it, white shows it)");
                GUILayout.Space(4f);
            }
            if (l != null && shownKind == Kind.Paint)
            {
                GUILayout.Label("<b>The paint layer</b>", Host.Rich);
                l.opacity = Row("Seen", l.opacity, 0f, 1f, Percent(l.opacity));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Clear it")) Strokes.Clear(l);
                if (GUILayout.Button("Fill it with the colour")) Strokes.FillAll(l);
                if (GUILayout.Button("Adjust")) Later(() => view = View.Adjust);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Turn it over across")) Strokes.Mirror(l, true);
                if (GUILayout.Button("Turn it over down")) Strokes.Mirror(l, false);
                GUILayout.EndHorizontal();
            }
            else GUILayout.Label("The Brush, the Line and the Fill paint on a paint layer: if the chosen layer is not one, a new one is made over it at the first stroke.", Host.Small);
            GUILayout.Space(6f);
            GUILayout.Label("The wheel over the flag zooms in and out; the right button, or the Hand, moves the view. Alt-click takes a colour from the flag. Shift-click draws a straight line from where the last stroke ended; with the Line, Shift keeps it to every eighth of a turn. A stroke is one step for Undo. Turned paints each stroke that many times round the flag's middle (a star's points, a wheel's spokes), and mirrored as well if Mirrored is on.", Host.Small);
            GUILayout.Space(4f);
            GridRow();
            GUILayout.Space(4f);
            GUILayout.Label(KeysHelp, Host.Small);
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

        // ---- adjustments and filters

        static Adjust.Way adjustWay, shownWay;
        // (the way last chosen in each of the menus, gone back to when its tab is)
        static readonly Adjust.Way?[] lastInMenu = new Adjust.Way?[Adjust.Menus.Length];
        static bool placingFlare;                     // the lens flare's light being put where the flag is clicked
        static Color32[] adjustFrom, adjustPreview;   // the points adjusted, and as they would be
        static Layer adjustOn;
        static bool adjustDirty = true;
        static int adjustVersion, adjustSeed = 1, adjustSelection = -1;
        static Vector2 adjustAt;
        static Previewing adjustJob;                  // the adjustment being worked out on its own thread, if one is
        static int adjustJobs;
        static long adjustWorst;

        // (an adjustment's preview, worked out on a thread of its own from its settings as they were when it began)
        sealed class Previewing
        {
            public Layer on;
            public Color32[] from, made, map;
            public int mw, mh;
            public Ramp ramp;
            public Adjust.Way way;
            public float[] v, within;
            public bool toggled;
            public float amount;
            public int w, h, seed;
            public string failed;
            public long ticks;                  // how long it took, on its own thread
            public volatile bool done;
        }

        static readonly Color[] adjustInks = new Color[2];
        static int adjustRampSeen = -1;

        static string AdjustKey => adjustPreview != null ? "|adjusting " + adjustVersion : "";

        /// <summary>What is adjusted: the chosen paint layer, or its mask while painting on that.</summary>
        static Layer AdjustTarget()
        {
            if (design.quick != null) return design.quick;
            if (selected < 0 || selected >= design.layers.Count) return null;
            Layer l = design.layers[selected];
            if (onMask && l.mask != null) return l.mask;
            return l.kind == Kind.Paint ? l : null;
        }

        /// <summary>The lens flare's light put at a point of the window on the flag.</summary>
        static void PlaceFlare(Rect flag, Vector2 at) => PlaceFlareAt(ToSelection(flag, at));

        /// <summary>The lens flare's light put at a point of the flag (in the selection's points): across and down the layer
        /// adjusted, as shares of it (as it lies on the flag, moved, sized or turned).</summary>
        static void PlaceFlareAt(Vector2 s)
        {
            Layer t = AdjustTarget();
            if (t == null || t.pw <= 0 || t.ph <= 0) return;
            Vector2 p = Strokes.ToLayer(t, s.x, s.y, Selection.W, Selection.H);
            float[] v = Adjust.values[(int)(adjustWay == Adjust.Way.Lighting ? Adjust.Way.Lighting : Adjust.Way.Flare)];
            if (adjustWay == Adjust.Way.Lighting && v.Length > 3 && Mathf.Clamp((int)Math.Round(v[2]), 0, 2) == 2)
            {
                // (a light from far away has no place: the click says the side it comes from, as seen from the layer's middle)
                float fromX = t.pw * 0.5f - p.x, fromY = t.ph * 0.5f - p.y;
                if (fromX * fromX + fromY * fromY < 1f) return;
                float angle = Mathf.Repeat(Mathf.Round(Mathf.Atan2(-fromY, fromX) * Mathf.Rad2Deg), 360f);
                if (angle == v[3]) return;
                v[3] = angle;
                adjustDirty = true;
                return;
            }
            float across = Mathf.Clamp(Mathf.Round(p.x / t.pw * 100f), 0f, 100f), down = Mathf.Clamp(Mathf.Round(p.y / t.ph * 100f), 0f, 100f);
            if (across == v[0] && down == v[1]) return;
            v[0] = across;
            v[1] = down;
            adjustDirty = true;
        }

        /// <summary>The adjustment as it would be, made again when its settings, the points or what is selected change. It is
        /// worked out on a thread of its own, the flag showing the last one made till the next is done: a slider moved faster than
        /// that skips the values between, and the game's frames do not wait for any of them.</summary>
        static void AdjustPreview()
        {
            Layer t = AdjustTarget();
            if (t == null || t.pixels == null) { DropAdjust(); return; }
            // (the ways that take the brush's colours: made again when those change, as by the Swap or B/W under them)
            bool inks = adjustWay == Adjust.Way.Map || adjustWay == Adjust.Way.Clouds || adjustWay == Adjust.Way.Photo || adjustWay == Adjust.Way.DiffClouds
                || adjustWay == Adjust.Way.Fibers || adjustWay == Adjust.Way.Lighting || adjustWay == Adjust.Way.Tiles || adjustWay == Adjust.Way.Pointillize
                || adjustWay == Adjust.Way.DiffuseGlow || adjustWay == Adjust.Way.Grain || adjustWay == Adjust.Way.StainedGlass
                || adjustWay == Adjust.Way.ColoredPencil || adjustWay == Adjust.Way.NeonGlow;
            if (t != adjustOn || t.pixels != adjustFrom || adjustSelection != Selection.version || (inks && (adjustInks[0] != Strokes.ink || adjustInks[1] != Strokes.ink2))
                || (adjustWay == Adjust.Way.Map && adjustRampSeen != Strokes.rampChanged)) adjustDirty = true;
            if (adjustJob != null)
            {
                if (!adjustJob.done) return;
                Previewing job = adjustJob;
                adjustJob = null;
                adjustJobs++;
                adjustWorst = Math.Max(adjustWorst, job.ticks);
                if (job.failed != null) Debug.LogError("[FlagStudio] " + Adjust.Names[(int)job.way] + " could not be worked out: " + job.failed);
                // (seen only if it was made from the points adjusted now)
                else if (job.on == t && job.from == t.pixels)
                {
                    adjustPreview = job.made;
                    adjustVersion++;
                    touched = true;
                }
            }
            if (!adjustDirty) return;
            adjustDirty = false;
            // (one made from other points than these put away, not shown over them, till the new one is done)
            if (adjustPreview != null && (t != adjustOn || t.pixels != adjustFrom)) { adjustPreview = null; adjustVersion++; touched = true; }
            adjustOn = t;
            adjustFrom = t.pixels;
            adjustSelection = Selection.version;
            adjustInks[0] = Strokes.ink; adjustInks[1] = Strokes.ink2;
            adjustRampSeen = Strokes.rampChanged;
            int w = (int)adjustWay;
            var next = new Previewing
            {
                on = t, from = adjustFrom, way = adjustWay, v = (float[])Adjust.values[w].Clone(), toggled = Adjust.toggled[w], within = Strokes.Within(t),
                amount = Adjust.amount, w = t.pw, h = t.ph, seed = adjustSeed, ramp = adjustWay == Adjust.Way.Map ? Strokes.Colours.Copy() : null
            };
            if (adjustWay == Adjust.Way.Displace && Mathf.Clamp((int)Math.Round(next.v[2]), 0, 2) == 2)
            {
                // (the displace filter's map: the nearest paint layer under this one, as it is now)
                Layer under = PaintUnder(t);
                if (under != null) { next.map = under.pixels; next.mw = under.pw; next.mh = under.ph; }
            }
            adjustJob = next;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                long began = System.Diagnostics.Stopwatch.GetTimestamp();
                try { next.made = Adjust.Apply(next.way, next.v, next.toggled, next.from, next.w, next.h, next.within, next.amount, next.seed, next.ramp, next.map, next.mw, next.mh); }
                catch (Exception ex) { next.failed = ex.ToString(); next.made = null; }
                next.ticks = System.Diagnostics.Stopwatch.GetTimestamp() - began;
                next.done = true;
            });
        }

        /// <summary>The nearest paint layer under this one in the list, with paint on it (the displace filter's map); null if none,
        /// or if this one is not in the list (a mask).</summary>
        static Layer PaintUnder(Layer t)
        {
            int at = design.layers.IndexOf(t);
            for (int i = at - 1; i >= 0; i--)
            {
                Layer l = design.layers[i];
                if (l != null && l.kind == Kind.Paint && l.pixels != null && l.pw > 0 && l.ph > 0 && l.pixels.Length >= l.pw * l.ph) return l;
            }
            return null;
        }

        /// <summary>The preview brought up to the settings as they are now: the one on its thread waited for, and another made if
        /// they changed since it began (Apply takes what the settings say, not what was last seen).</summary>
        static void AdjustNow()
        {
            for (int pass = 0; pass < 3; pass++)
            {
                if (adjustJob != null) while (!adjustJob.done) Thread.Sleep(1);
                AdjustPreview();
                if (adjustJob == null && !adjustDirty) return;
            }
        }

        static void DropAdjust()
        {
            if (adjustPreview != null) touched = true;
            adjustPreview = null;
            adjustFrom = null;
            adjustOn = null;
            adjustDirty = true;
            // (one still being worked out left to finish on its thread, and not looked at)
            adjustJob = null;
        }

        /// <summary>The adjustment made: the layer's points those seen (one step for Undo).</summary>
        static bool ApplyAdjust()
        {
            Layer t = AdjustTarget();
            if (t == null) return false;
            AdjustNow();
            if (adjustPreview == null || t.pixels != adjustFrom) return false;
            Remember();
            t.pixels = adjustPreview;
            t.version = Strokes.Next();
            // (difference clouds applied again are other clouds: so, again and again, veins as of marble)
            if (adjustWay == Adjust.Way.DiffClouds) adjustSeed++;
            Say(Adjust.Names[(int)adjustWay] + ": done. Undo takes it back.");
            DropAdjust();
            touched = true;
            return true;
        }

        static void Adjusting()
        {
            Layer t = AdjustTarget();
            bool mask = t != null && selected >= 0 && selected < design.layers.Count && t == design.layers[selected].mask;
            GUILayout.Label("<b>Adjustments and filters</b>, of " + (t != null && t == design.quick ? "the quick mask" : mask ? "the chosen layer's mask" : "the chosen paint layer"), Host.Rich);
            if (t == null || t.pixels == null)
            {
                GUILayout.Label(t == null ? "Choose a paint layer, or make one of the chosen layer (Make it a paint layer, in its settings)." : "Nothing is painted on it yet.", Host.Rich);
                if (GUILayout.Button("Back")) Later(() => view = View.Layer);
                return;
            }
            // (in groups, as a paint program's menus: a tab for each, and the chosen group's ways under them)
            int menu = Adjust.MenuOf(shownWay);
            lastInMenu[menu] = shownWay;
            int pickMenu = GUILayout.SelectionGrid(menu, Adjust.Menus, 5, toolStyle ?? GUI.skin.button);
            if (pickMenu != menu) Later(() => { adjustWay = lastInMenu[pickMenu] ?? Adjust.InMenu(pickMenu)[0]; adjustDirty = true; });
            GUILayout.Space(2f);
            Adjust.Way[] inMenu = Adjust.InMenu(menu);
            int at = Array.IndexOf(inMenu, shownWay);
            int way = GUILayout.SelectionGrid(at, Adjust.ShortIn(menu), 5, toolStyle ?? GUI.skin.button);
            if (way != at && way >= 0) Later(() => { adjustWay = inMenu[way]; adjustDirty = true; });
            GUILayout.Space(4f);
            int w = (int)shownWay;
            // (the settings' room: less by a row of buttons for each row past four, the menus' tabs and the chosen one's ways)
            int rows = (Adjust.Menus.Length + 4) / 5 + (inMenu.Length + 4) / 5;
            adjustAt = GUILayout.BeginScrollView(adjustAt, GUILayout.Height(High - 330f - 24f * Math.Max(0, rows - 4)));
            GUILayout.Label("<b>" + Adjust.Names[w] + "</b>: " + Adjust.Help[w], Host.Rich);
            Adjust.Knob[] knobs = Adjust.Knobs[w];
            for (int k = 0; k < knobs.Length; k++)
            {
                if (!Adjust.Shown(shownWay, Adjust.values[w], k)) continue;
                float was = Adjust.values[w][k];
                float now = Row(knobs[k].name, was, knobs[k].min, knobs[k].max, knobs[k].Show(was));
                if (knobs[k].whole) now = Mathf.Round(now);
                if (now != was) { Adjust.values[w][k] = now; adjustDirty = true; }
            }
            if (Adjust.Toggles[w] != null)
            {
                bool on = GUILayout.Toggle(Adjust.toggled[w], Adjust.Toggles[w]);
                if (on != Adjust.toggled[w]) { Adjust.toggled[w] = on; adjustDirty = true; }
            }
            if ((shownWay == Adjust.Way.Noise || shownWay == Adjust.Way.Clouds || shownWay == Adjust.Way.Crystallize || shownWay == Adjust.Way.DiffClouds
                || shownWay == Adjust.Way.Fibers || shownWay == Adjust.Way.Displace || shownWay == Adjust.Way.OceanRipple || shownWay == Adjust.Way.Glass
                || shownWay == Adjust.Way.DiffuseGlow || shownWay == Adjust.Way.Craquelure || shownWay == Adjust.Way.Grain || shownWay == Adjust.Way.MosaicTiles
                || shownWay == Adjust.Way.Patchwork || shownWay == Adjust.Way.StainedGlass || shownWay == Adjust.Way.Texturizer || shownWay == Adjust.Way.AngledStrokes
                || shownWay == Adjust.Way.Crosshatch || shownWay == Adjust.Way.DarkStrokes || shownWay == Adjust.Way.InkOutlines || shownWay == Adjust.Way.Spatter
                || shownWay == Adjust.Way.SprayedStrokes || shownWay == Adjust.Way.SumiE || shownWay == Adjust.Way.ColoredPencil || shownWay == Adjust.Way.DryBrush
                || shownWay == Adjust.Way.FilmGrain || shownWay == Adjust.Way.Fresco || shownWay == Adjust.Way.PaintDaubs || shownWay == Adjust.Way.PaletteKnife)
                && GUILayout.Button("Another throw of it")) { adjustSeed++; adjustDirty = true; }
            if (shownWay == Adjust.Way.Map)
            {
                // (the gradient tool's colours, changed here as there: the map's darkest to its lightest)
                RampEditor();
                GUILayout.Label("The gradient tool's colours, its start for the darkest and its end for the lightest; the colour and the second are the brush's.", Host.Small);
            }
            else if (shownWay == Adjust.Way.Clouds || shownWay == Adjust.Way.DiffClouds || shownWay == Adjust.Way.Fibers || shownWay == Adjust.Way.DiffuseGlow
                || shownWay == Adjust.Way.Grain || shownWay == Adjust.Way.StainedGlass || shownWay == Adjust.Way.ColoredPencil || shownWay == Adjust.Way.NeonGlow)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("The colours", GUILayout.Width(96f));
                Host.Swatch(Strokes.ink, 22f, 20f);
                Host.Swatch(Strokes.ink2, 22f, 20f);
                if (GUILayout.Button("Swap")) Strokes.Swap();
                if (GUILayout.Button("B/W")) { Strokes.ink = Color.black; Strokes.ink2 = Color.white; }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Label("The brush's two colours (chosen with the Brush: The colour, The second).", Host.Small);
            }
            else if (shownWay == Adjust.Way.Photo)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("The glass", GUILayout.Width(96f));
                Host.Swatch(Strokes.ink, 22f, 20f);
                if (GUILayout.Button("Warm (amber)")) Strokes.ink = WarmGlass;
                if (GUILayout.Button("Cool (blue)")) Strokes.ink = CoolGlass;
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Label("The brush's colour (chosen with the Brush: The colour).", Host.Small);
            }
            GUILayout.Space(4f);
            float amount = Row("Amount", Adjust.amount, 0f, 1f, Percent(Adjust.amount));
            if (amount != Adjust.amount) { Adjust.amount = amount; adjustDirty = true; }
            GUILayout.Label(Selection.Any ? "Only what is selected is changed, as much as it is selected." : "All of it is changed: select a part first (the Select tool) to change only that.", Host.Small);
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Apply")) Later(() => { if (ApplyAdjust()) view = View.Layer; });
            if (GUILayout.Button("Settings as they began")) { Adjust.Reset(shownWay); adjustDirty = true; }
            if (GUILayout.Button("Back")) Later(() => view = View.Layer);
            GUILayout.EndHorizontal();
            GUILayout.Label("The flag shows it as it would be; nothing is changed till Apply.", Host.Small);
        }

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
            Selection.None();
            design = d;
            selected = design.layers.Count - 1;
            view = View.Layer;
            colourOf = 0;
            keptAt = -1;
            keptName = "";
        }

        static void OpenDesign(string name)
        {
            try
            {
                Design d = Design.Load(ConfigNode.Load(Path.Combine(Designs, name + ".cfg"))?.GetNode("FLAGDESIGN"));
                if (d == null) { Say("Could not read the design " + name + "."); return; }
                Strokes.Read(d, Designs);
                Selection.None();
                if (string.IsNullOrEmpty(d.name)) d.name = name;
                design = d;
                selected = design.layers.Count - 1;
                view = View.Layer;
                colourOf = 0;
                keptAt = -1;
                keptName = "";
            }
            catch (Exception ex) { Say("Could not read the design " + name + ": " + ex.Message); }
        }

        static void Forget(string name)
        {
            try { File.Delete(Path.Combine(Designs, name + ".cfg")); Strokes.Forget(Designs, name); Say("Forgot the design " + name + " (its flag stays)."); }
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
                Strokes.Keep(design, Designs, "_working");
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
                if (File.Exists(path))
                {
                    Design d = Design.Load(ConfigNode.Load(path)?.GetNode("FLAGDESIGN"));
                    if (d != null) Strokes.Read(d, Designs);
                    return d;
                }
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
            if (Livery.Shown)
            {
                // (with Livery Studio's studio open, the flag goes to it as a picture: the agency's flag is not what is being made)
                if (GUILayout.Button("Place with Livery Studio", GUILayout.Width(180f))) Later(ToLivery);
            }
            else
            {
                GUI.enabled = HighLogic.CurrentGame != null;
                if (GUILayout.Button("Use as agency flag", GUILayout.Width(150f))) Later(() => Save("agency"));
            }
            GUI.enabled = Craft;
            if (GUILayout.Button(HighLogic.LoadedSceneIsFlight ? "Use on this vessel" : "Use on this craft", GUILayout.Width(140f))) Later(() => Save("craft"));
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(design.width >= 512 ? "512 x 320" : "256 x 160", GUILayout.Width(86f))) design.width = design.width >= 512 ? 256 : 512;
            if (GUILayout.Button("New, open…", GUILayout.Width(100f))) Later(() => view = View.Open);
            if (GUILayout.Button("Close", GUILayout.Width(64f))) Later(Close);
            GUILayout.EndHorizontal();
            string hint = shownTool == Tool.Move && shownSelOutline ? SelOutlineHint
                : shownTool == Tool.Move ? "Drag on the flag to move the chosen layer, its box's handles to size it (Shift: either way alone; Alt: about its middle; Ctrl on a side's middle: slant it; on a corner: distort it, with Alt in perspective), just outside a corner to turn it (Shift: by 15°), the knob over it to bend it; moved or sized, it snaps (Ctrl: not)." : shownTool == Tool.Hand ? "Drag on the flag to move the view of it; the wheel zooms."
                : shownTool == Tool.Pick ? "Click on the flag to take its colour there."
                : shownTool == Tool.Type && typeMasking ? "The type mask: click on the flag, or drag a box, for words made a selection, not set on it;"
                    + " typed in the panel they show clear in the red, and once done (its button, another tool or layer chosen, or a click on the"
                    + " flag) their letters are selected."
                : shownTool == Tool.Type ? "Click on the flag to set words there, as a paint program's point type, or drag a box to set them inside it,"
                    + " in lines as wide as it is (its paragraph type); a click on words chooses them. Type them in the panel."
                : shownTool == Tool.Pen ? "Click on the flag to put a path's points down, drag to bend it through them, click its first point to close it (Enter: done as it is; Shift: along every eighth of a turn); on a path, drag its points and handles (Alt: a corner), click its outline to add a point, Ctrl-click one to take it away; Ctrl+Enter selects what it takes in."
                : "Paint on the flag: the wheel zooms, the right button moves the view.";
            GUILayout.Label(Time.unscaledTime < sayUntil ? said : hint + (Livery.Shown
                ? " Place with Livery Studio hands the flag over as a picture, to place with a click on the craft (no file is written)."
                : " Saved flags go into GameData/FlagStudio/Flags, a flag folder like any other."), Host.Small);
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
            Settle();
            string name = Clean(design.name);
            if (name.Length == 0) name = "My flag";
            design.name = name;
            try
            {
                int W = design.width, H = design.Height;
                byte[] png = Png();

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
                Strokes.Keep(design, Designs, name);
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

        /// <summary>
        /// The flag handed to Livery Studio as a picture (its button at the foot, while Livery Studio's studio is open): painted as
        /// Save paints it, but not saved, and no flag changes; there it waits for a click on the craft, and the designer closes to
        /// let the click through. Livery Studio's own words where it does not take it (busy, say).
        /// </summary>
        static void ToLivery()
        {
            Settle();
            string name = Clean(design.name);
            if (name.Length == 0) name = "My flag";
            try
            {
                byte[] png = Png();
                if (Livery.Hand(png, name, out string error))
                {
                    Kit.Log(Studio.Name, "handed " + name + " to Livery Studio (" + design.width + " by " + design.Height + ", " + png.Length + " bytes)");
                    Say("Handed to Livery Studio as " + name + ": click the craft to place it.");
                    Close();
                }
                else Say(error);
            }
            catch (Exception ex)
            {
                Kit.Log(Studio.Name, "could not hand " + name + " to Livery Studio: " + ex);
                Say("Could not hand it over: " + ex.Message);
            }
        }

        /// <summary>The flag as it is, at its size, as a PNG's bytes.</summary>
        static byte[] Png()
        {
            int W = design.width, H = design.Height;
            byte[] raw = Painter.Paint(Snapshot(design), W, H);
            var texture = new Texture2D(W, H, TextureFormat.RGBA32, false);
            try
            {
                texture.LoadRawTextureData(raw);
                texture.Apply(false);
                return texture.EncodeToPNG();
            }
            finally { UnityEngine.Object.Destroy(texture); }
        }

        /// <summary>What is half done made whole first, as a paint program does before it saves.</summary>
        static void Settle()
        {
            // (the type mask's words being typed made a selection first, as a paint program commits its type: they are no part of
            // the flag, and the design's file would keep them as words)
            Layer typingMask = TypeMaskOf();
            if (typingMask != null) TypeMasked(typingMask, Selection.How.New);
            // (and the selection's outline being sized kept so, as a paint program commits its Transform Selection: it is no part of
            // the flag, and the design's file would keep it as paint)
            for (int outlinesDone = 0; outlinesDone < 8; outlinesDone++)
            {
                Layer sizedOutline = SelOutlineOf();
                if (sizedOutline == null) break;
                SelOutlineDone(sizedOutline, true);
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

        /// <summary>The flag as the test call's handles take it to be drawn: as many points high as the selection's.</summary>
        static Rect TestFlag() => new Rect(0f, 0f, Selection.H * Design.Aspect, Selection.H);

        /// <summary>
        /// For the tests (Studio.Probe "design ..."): "start N" (one of the starting designs), "name TEXT", "words TEXT" (a layer of
        /// words), "font NAME" (the chosen words'), "picture URL" (a layer of it), "view fonts|pictures|open|layer", "fonts" (how many),
        /// "move X Y" (the chosen layer, as fractions of the flag), "save", "agency", "craft", "tolivery" (as the buttons), "said", "layers";
        /// the paint tools: "tool NAME", "brush SIZE HARDNESS STRENGTH TOLERANCE", "ink RRGGBB", "stroke brush|eraser|line X Y X Y ...
        /// [shift]" (or "down ...", then "drag X Y" and "up" over frames), "fill X Y", "pick X Y", "seen X Y" (the flag as last
        /// painted), "zoom N [X Y]", "select N", "makepaint", "newpaint", "clear", "undo", "redo", "open NAME", "counts"; "blend NAME", "clip on|off",
        /// "mask add|remove|invert|on|off", "merge"; "sel box|oval|lasso|wand|all|none|invert ...", "copy", "cut", "copyseen", "paste",
        /// "lift [copy]", "mendlifted on|off", "copyway"; "adjust WAY [values] [amount A] [on]", "adjust apply|back", "quick invert|grey"; "ink2 RRGGBB", "swap",
        /// "toclear on|off" (a "stroke gradient X Y X Y" drags the gradient), "gradient straight|round|bothways|diamond|around";
        /// "mirrored NAME", "turned N", "grid N", "joined on|off", "does NAME", "clonefrom X Y", "spotfrom", "mend [X Y]", "sel painted [add|take]",
        /// "smoothing S" (0 to 1), "tip ROUNDNESS ANGLE SPACING [SCATTER] [SIZES] [ANGLES]|round|made|made on|made off" (the brush's tip; made: from what is selected of the chosen layer), "outline WIDTH
        /// inside|on|outside", "mendpick on|off" and "pointer X Y|off" (Mend it from...'s outline, and the brush's ring),
        /// "seldrag X0 Y0 X1 Y1 [STEPS]", "nudge DX DY";
        /// "handles", "handle 0-7 X Y|0-7 by DX DY|bend [by] X Y|turn DEGREES [free] [middle] [slant] [snap]", "hit X Y", "freetransform" (the
        /// move tool's free transform, and the knob that bends a layer; g0-g15 for "handle", a warp's grid's points), "pin X0 Y0 X1 Y1
        /// X2 Y2 X3 Y3|off" (its corners moved: distorted), "warp none|arch|bulge|flag|wave|rise|squeeze|inflate [BY]|grid [32
        /// numbers|flat]" (warped);
        /// "group [NAME]", "ungroup", "fold open|closed", "raise", "lower", "hide on|off", "opacity V" (layer groups, and the chosen
        /// layer's place in the list, its eye and how much it is seen); "key [ctrl+][shift+][alt+]NAME" (a shortcut).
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
                    Add(new Layer { kind = Kind.Text, text = rest.Length > 0 ? rest.Replace("\\n", "\n") : "KERBAL", x = 0.5f, y = 0.8f, h = 0.16f, a = Color.white, bold = true }, Form.Rectangle);
                    return "words added";
                case "move":
                    if (selected < 0 || selected >= design.layers.Count) return "no layer chosen";
                    string[] xy = rest.Split(' ');
                    if (xy.Length < 2 || !float.TryParse(xy[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
                        || !float.TryParse(xy[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)) return "move X Y";
                    Remember();
                    if (design.layers[selected].kind == Kind.Group)
                    {
                        // (a group's box's middle there, all its layers with it)
                        Layer mg = design.layers[selected];
                        if (Groups.Fit(design.layers, selected, TestFlag())) Groups.Shift(design.layers, selected, x - mg.x, y - mg.y);
                        return "moved to " + x + ", " + y + ": " + Placed(mg);
                    }
                    design.layers[selected].x = x;
                    design.layers[selected].y = y;
                    return "moved to " + x + ", " + y;
                case "size":
                {
                    // size HEIGHT [WIDTH]: the chosen layer's height (its letters' size, for words) and width, fractions of the flag's height
                    if (selected < 0 || selected >= design.layers.Count) return "no layer chosen";
                    float[] zv = Floats(rest);
                    if (zv.Length < 1) return "size HEIGHT [WIDTH]";
                    Remember();
                    Layer zl = design.layers[selected];
                    if (zl.kind == Kind.Group)
                    {
                        // (a group's box as high as that, about its middle, keeping its shape: its layers sized as much)
                        Rect zf = TestFlag();
                        if (!Groups.Fit(design.layers, selected, zf)) return "an empty group";
                        Handles.Was zwas = Handles.Keep(zl);
                        Handles.Was[] zthem = Groups.Keep(design.layers, selected);
                        zl.w = zwas.w * zv[0] / Math.Max(1e-4f, zwas.h);
                        zl.h = zv[0];
                        Groups.Follow(design.layers, selected, zf, zwas, zthem);
                        return "sized " + zl.h + ": " + Placed(zl);
                    }
                    zl.h = zv[0];
                    if (zv.Length > 1) zl.w = zv[1];
                    return "sized " + zl.h + (zv.Length > 1 ? " by " + zl.w : "");
                }
                case "turn":
                {
                    // turn DEGREES [OUTLINE RRGGBB]: the chosen layer turned (clockwise, as its row), and its outline (a fraction of
                    // the flag's height) in a colour
                    if (selected < 0 || selected >= design.layers.Count) return "no layer chosen";
                    string[] tp = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    float[] tv = Floats(rest);
                    if (tv.Length < 1) return "turn DEGREES [OUTLINE RRGGBB]";
                    Remember();
                    Layer tl = design.layers[selected];
                    if (tl.kind == Kind.Group)
                    {
                        // (all its layers turned so far about its box's middle)
                        Rect tf = TestFlag();
                        if (!Groups.Fit(design.layers, selected, tf)) return "an empty group";
                        Handles.Was twas = Handles.Keep(tl);
                        Handles.Was[] tthem = Groups.Keep(design.layers, selected);
                        tl.turn = tv[0];
                        Groups.Follow(design.layers, selected, tf, twas, tthem);
                        return "turned " + tv[0] + " about its middle: " + Placed(tl);
                    }
                    tl.turn = tv[0];
                    if (tv.Length > 1) tl.outline = tv[1];
                    if (tp.Length > 2 && ColorUtility.TryParseHtmlString("#" + tp[2], out Color tc)) tl.line = tc;
                    return "turned " + tl.turn + ", its outline " + tl.outline;
                }
                case "focus":
                    // (focus NAME: the keys to the designer's field of that name, as a click in it gives them; "focus none": to nothing)
                    focusNext = rest == "none" ? "" : Typed + (rest.Length > 0 ? rest : "name");
                    return "the keys go to " + (focusNext.Length > 0 ? focusNext : "nothing") + " from the next frame";
                case "typing": return "typing " + typing + "; the keys locked from the game: " + InputLockManager.IsLocked(ControlTypes.KEYBOARDINPUT);
                case "text":
                {
                    if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Text) return "no words chosen";
                    Remember();
                    // (\n in the command a new line; point words kept at the side they are aligned to, as the panel keeps them)
                    Layer txl = design.layers[selected];
                    Glyphs txg = Sources.Text(txl.text, txl.font, txl.bold, txl.spacing, txl.leading, txl.align);
                    txl.text = rest.Replace("\\n", "\n");
                    Anchored(txl, txg, txl.align);
                    return "the words are " + rest + Sides(txl);
                }
                case "spacing":
                {
                    // spacing LETTERS [LINES [left|middle|right]]: the chosen words' letters apart (a fraction of their size), their
                    // lines apart (of the font's own line) and where each line is
                    if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Text) return "no words chosen";
                    float[] sv = Floats(rest);
                    if (sv.Length < 1) return "spacing LETTERS [LINES [left|middle|right]]";
                    Remember();
                    Layer sl = design.layers[selected];
                    sl.spacing = sv[0];
                    if (sv.Length > 1) sl.leading = sv[1];
                    if (rest.Contains("left")) sl.align = -1;
                    else if (rest.Contains("right")) sl.align = 1;
                    else if (rest.Contains("middle")) sl.align = 0;
                    return "letters " + sl.spacing + " apart, lines " + sl.leading + ", " + (sl.align < 0 ? "to the left" : sl.align > 0 ? "to the right" : "in the middle");
                }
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
                // (the paint tools, as the pointer would use them: places as fractions of the flag's width and height from its top left)
                case "selshape":
                {
                    // selshape box|oval|lasso|wand|colour: the Select tool chosen, and its shape, as its row of buttons sets it
                    int k = Array.FindIndex(Shapes, n => n.Equals(rest.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (k < 0) return "selshape " + string.Join("|", Shapes).ToLowerInvariant();
                    tool = Tool.Select;
                    selectShape = (Selection.Shape)k;
                    return "the Select tool's shape is " + selectShape;
                }
                case "tool":
                {
                    int k = Array.FindIndex(ToolNames, n => n.Equals(rest, StringComparison.OrdinalIgnoreCase));
                    if (k < 0) return "tool " + string.Join("|", ToolNames);
                    tool = (Tool)k;
                    return "the tool is " + tool;
                }
                case "brush":
                {
                    float[] v = Floats(rest);
                    if (v.Length > 0) Strokes.size = Mathf.Clamp(Mathf.Round(v[0]), 1f, 128f);
                    if (v.Length > 1) Strokes.hardness = Mathf.Clamp01(v[1]);
                    if (v.Length > 2) Strokes.strength = Mathf.Clamp01(v[2]);
                    if (v.Length > 3) Strokes.tolerance = Mathf.Clamp01(v[3]);
                    return "brush " + Strokes.size + " px, hardness " + Strokes.hardness + ", strength " + Strokes.strength + ", tolerance " + Strokes.tolerance;
                }
                case "tip":
                {
                    // tip ROUNDNESS ANGLE SPACING [SCATTER] [SIZES] [ANGLES] (fractions but the angle, in degrees), or tip round: the
                    // brush's tip, its settings unfolded in the panel
                    tipShown = true;
                    if (rest.Trim() == "round") Strokes.TipAsBegun();
                    else if (rest.Trim() == "made") { MakeTip(); return said + " | " + Strokes.TipSaid(); }
                    else if (rest.Trim() == "made on" || rest.Trim() == "made off") Strokes.useMade = rest.Trim() == "made on";
                    else
                    {
                        float[] tipv = Floats(rest);
                        if (tipv.Length > 0) Strokes.roundness = Mathf.Clamp(tipv[0], 0.05f, 1f);
                        if (tipv.Length > 1) Strokes.tipAngle = Mathf.Clamp(tipv[1], -90f, 90f);
                        if (tipv.Length > 2) Strokes.spacing = Mathf.Clamp(tipv[2], 0.01f, 2f);
                        if (tipv.Length > 3) Strokes.scatter = Mathf.Clamp(tipv[3], 0f, 2f);
                        if (tipv.Length > 4) Strokes.sizeJitter = Mathf.Clamp01(tipv[4]);
                        if (tipv.Length > 5) Strokes.angleJitter = Mathf.Clamp01(tipv[5]);
                    }
                    return Strokes.TipSaid();
                }
                case "ink":
                    if (!ColorUtility.TryParseHtmlString("#" + rest, out Color ink)) return "ink RRGGBB";
                    Strokes.ink = ink;
                    return "the colour is " + ColorUtility.ToHtmlStringRGB(Strokes.ink);
                case "down":
                case "stroke":
                {
                    // down brush|eraser|line X Y [shift] (then drag X Y, up, over frames); stroke brush|eraser|line X Y X Y ... [shift]
                    string[] p = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 3) return what + " brush|eraser|line X Y" + (what == "stroke" ? " [X Y ...]" : "") + " [shift]";
                    Tool t = p[0] == "eraser" ? Tool.Eraser : p[0] == "line" ? Tool.Line : p[0] == "gradient" ? Tool.Gradient : Tool.Brush;
                    bool shift = p[p.Length - 1] == "shift";
                    float[] v = Floats(string.Join(" ", p, 1, p.Length - 1));
                    if (v.Length < 2) return what + " brush|eraser|line X Y";
                    Remember();
                    if (t == Tool.Brush && Strokes.does == Brushes.History && !HistoryReady()) return said;
                    Layer l = PaintLayer(t == Tool.Eraser);
                    if (l == null) return said;
                    testing = true;
                    Strokes.Begin(l, Strokes.ToLayer(l, v[0] * Strokes.W, v[1] * Strokes.H, Strokes.W, Strokes.H), t, shift);
                    if (what == "down") return t + " down on " + l.Title;
                    for (int i = 2; i + 1 < v.Length; i += 2) Strokes.Drag(Strokes.ToLayer(l, v[i] * Strokes.W, v[i + 1] * Strokes.H, Strokes.W, Strokes.H), shift);
                    Strokes.End();
                    testing = false;
                    return t + " stroke through " + (v.Length / 2) + " points on " + l.Title;
                }
                case "drag":
                {
                    float[] v = Floats(rest);
                    if (!Strokes.Painting || v.Length < 2) return "no stroke (down first), or drag X Y";
                    Layer l = Strokes.Target;
                    Strokes.Drag(Strokes.ToLayer(l, v[0] * Strokes.W, v[1] * Strokes.H, Strokes.W, Strokes.H), rest.EndsWith("shift", StringComparison.Ordinal));
                    return "dragged";
                }
                case "hold":
                {
                    // hold SECONDS: the button held still that long (the bloat, the pucker and the twirl work while it is)
                    float[] v = Floats(rest);
                    if (!Strokes.Painting || v.Length < 1) return "no stroke (down first), or hold SECONDS";
                    for (float left = Math.Min(v[0], 30f); left > 0.0001f; left -= 0.1f) Strokes.Hold(Math.Min(0.1f, left));
                    return "held " + v[0].ToString("F1") + " s";
                }
                case "twirlback":
                    Strokes.twirlBack = rest.Trim() == "on";
                    return Strokes.twirlBack ? "the twirl anticlockwise" : "the twirl clockwise";
                case "movedown":
                {
                    // movedown, then moveby DX DY [free] (parts of the flag; free: as with Ctrl held) over frames, then up: the chosen
                    // layer moved as the Move tool moves it, snapping as it does, the line it rests on shown until up
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Remember();
                    sizing = Handles.None;
                    movingOf = null;
                    if (design.layers[selected].kind == Kind.Group)
                        Groups.Fit(design.layers, selected, shownFlag.width > 0f ? shownFlag : new Rect(0f, 0f, Strokes.W, Strokes.H));
                    moveTesting = true;
                    return "moving " + design.layers[selected].Title;
                }
                case "moveby":
                {
                    float[] v = Floats(rest);
                    if (!moveTesting || selected < 0 || selected >= design.layers.Count || v.Length < 2) return "movedown first, then moveby DX DY [free]";
                    Rect f = shownFlag.width > 0f ? shownFlag : new Rect(0f, 0f, Strokes.W, Strokes.H);
                    Layer l = design.layers[selected];
                    MoveLayer(l, f, new Vector2(v[0] * f.width, v[1] * f.height), rest.Trim().EndsWith("free", StringComparison.Ordinal));
                    return Placed(l) + "; across it rests on " + (Snap.whatX ?? "nothing") + ", down on " + (Snap.whatY ?? "nothing");
                }
                case "align":
                {
                    // align left|across|right|top|down|bottom: the chosen layer's box against the flag's (or what is selected's)
                    int k = Array.IndexOf(new[] { "left", "across", "right", "top", "down", "bottom" }, rest.Trim());
                    if (k < 0) return "align left|across|right|top|down|bottom";
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Remember();
                    Layer l = design.layers[selected];
                    Align(l, k, AlignTo());
                    return "aligned " + rest.Trim() + " to " + (Selection.Any ? "what is selected" : "the flag") + ": " + Placed(l);
                }
                case "type":
                {
                    // type X Y [X1 Y1]: the Type tool pressed at X Y (fractions of the flag) and let go there, or at X1 Y1 (a drag)
                    float[] tyv = Floats(rest);
                    if (tyv.Length < 2) return "type X Y [X1 Y1]";
                    Rect tyf = TestFlag();
                    Vector2 tya = new Vector2(tyf.x + tyv[0] * tyf.width, tyf.y + tyv[1] * tyf.height);
                    Vector2 tyb = tyv.Length >= 4 ? new Vector2(tyf.x + tyv[2] * tyf.width, tyf.y + tyv[3] * tyf.height) : tya;
                    tool = Tool.Type;
                    string tys = TypeAt(tyf, tya, tyb);
                    return tys + (selected >= 0 && selected < design.layers.Count ? " " + Placed(design.layers[selected]) : "");
                }
                case "typemask":
                {
                    // typemask on|off: the Type tool's mask switched (T again); typemask done [add|take|within]: the words being typed
                    // with it made a selection (its button, with Shift, Alt or both)
                    string tm = rest.Trim();
                    if (tm == "on" || tm == "off") { typeMasking = tm == "on"; return typeMasking ? "the type mask on" : "the type mask off"; }
                    if (!tm.StartsWith("done")) return "typemask on|off|done [add|take|within]";
                    Selection.How tmHow = tm.EndsWith("add") ? Selection.How.Add : tm.EndsWith("take") ? Selection.How.Take
                        : tm.EndsWith("within") ? Selection.How.Within : Selection.How.New;
                    string tmSaid = TypeMasked(TypeMaskOf(), tmHow);
                    bool tmAny = Selection.Bounds(out int tmX0, out int tmY0, out int tmX1, out int tmY1);
                    return tmSaid + (tmAny ? " Selected from " + tmX0 + "," + tmY0 + " to " + tmX1 + "," + tmY1 + "." : "");
                }
                case "snap":
                    snapOn = rest.Trim() != "off";
                    return snapOn ? "snapping while moving or sizing" : "no snapping";
                case "seldrag":
                {
                    // seldrag X0 Y0 X1 Y1 [STEPS]: the Select tool's drag from one point of the flag to another (fractions of it),
                    // as the mouse would make it: within what is selected its outline moved, else a new one drawn
                    float[] v = Floats(rest);
                    if (v.Length < 4) return "seldrag X0 Y0 X1 Y1 [STEPS]";
                    Rect f = shownFlag.width > 0f ? shownFlag : new Rect(0f, 0f, Strokes.W, Strokes.H);
                    Vector2 a = new Vector2(f.x + v[0] * f.width, f.y + v[1] * f.height), b = new Vector2(f.x + v[2] * f.width, f.y + v[3] * f.height);
                    tool = Tool.Select;
                    selHow = Selection.How.New;
                    Down(Tool.Select, f, a, false);
                    bool moving = selMoving;
                    int steps = v.Length > 4 ? Math.Max(1, (int)v[4]) : 8;
                    for (int i = 1; i <= steps; i++) Dragged(Tool.Select, f, Vector2.Lerp(a, b, i / (float)steps), false);
                    Selected(f, b);
                    if (!Selection.Bounds(out int x0, out int y0, out int x1, out int y1)) return (moving ? "moved: " : "drawn: ") + "nothing selected";
                    return (moving ? "its outline moved: " : "drawn anew: ") + "from " + x0 + "," + y0 + " to " + x1 + "," + y1;
                }
                case "nudge":
                {
                    // nudge DX DY: the arrow keys (points of the flag), as the tool chosen has them
                    float[] v = Floats(rest);
                    if (v.Length < 2) return "nudge DX DY";
                    bool did = Nudge((int)v[0], (int)v[1]);
                    string selBox = Selection.Bounds(out int x0, out int y0, out int x1, out int y1) ? "; selected from " + x0 + "," + y0 + " to " + x1 + "," + y1 : "";
                    return (did ? "nudged" : "nothing to nudge") + selBox + (selected >= 0 && selected < design.layers.Count ? "; " + Placed(design.layers[selected]) : "");
                }
                case "mendpick":
                    mendPicking = rest.Trim() != "off";
                    return mendPicking ? "Mend it from...: choosing where to copy from" : "not choosing where to copy from";
                case "pointer":
                {
                    // pointer X Y|off: the pointer over the flag (fractions of it) for what follows it, as if the mouse were there
                    float[] pv = Floats(rest);
                    pointerAt = pv.Length >= 2 ? new Vector2(pv[0], pv[1]) : (Vector2?)null;
                    return pointerAt.HasValue ? "the pointer at " + pv[0] + ", " + pv[1] : "the pointer the mouse's";
                }
                case "copyway":
                    // (how the chosen layer is copied: taken as its own points, or painted alone)
                    return selected >= 0 && selected < design.layers.Count && Painter.AsItsPoints(design.layers[selected], Strokes.W, Strokes.H)
                        ? "taken as its points" : "painted alone";
                case "mendlifted":
                    mendLifted = rest.Trim() != "off";
                    return mendLifted ? "where paint is lifted from, mended" : "where paint is lifted from, left clear";
                case "up":
                    Strokes.End();
                    testing = false;
                    moveTesting = false;
                    movingOf = null;
                    Snap.lineX = Snap.lineY = float.NaN;
                    return "up";
                case "fill":
                {
                    float[] v = Floats(rest);
                    if (v.Length < 2) return "fill X Y";
                    if (front == null) return "the flag is not painted yet";
                    Remember();
                    Layer l = PaintLayer(false);
                    if (l == null) return said;
                    return FillAt(l, v[0], v[1]) ? "filled on " + (l == design.quick ? "the quick mask" : l.Title) : "nothing filled";
                }
                case "pick":
                {
                    float[] v = Floats(rest);
                    if (v.Length < 2 || front == null) return "pick X Y (the flag painted)";
                    Strokes.Pick(front, frontW, frontH, new Vector2(v[0] * frontW, v[1] * frontH));
                    return "the colour is " + ColorUtility.ToHtmlStringRGB(Strokes.ink);
                }
                case "seen":
                {
                    float[] v = Floats(rest);
                    if (v.Length < 2 || front == null) return "seen X Y (the flag painted)";
                    int sx = Mathf.Clamp((int)(v[0] * frontW), 0, frontW - 1), sy = Mathf.Clamp((int)(v[1] * frontH), 0, frontH - 1);
                    int o = ((frontH - 1 - sy) * frontW + sx) * 4;
                    return "seen " + front[o] + "," + front[o + 1] + "," + front[o + 2] + "," + front[o + 3] + (painting != null ? " (a painting under way)" : "");
                }
                case "zoom":
                {
                    float[] v = Floats(rest);
                    if (v.Length < 1) return "zoom N [X Y]";
                    zoom = Mathf.Clamp(v[0], 1f, MostZoom);
                    if (v.Length >= 3) look = new Vector2(v[1], v[2]);
                    Hold();
                    return "zoom " + zoom + ", the middle at " + look.x.ToString("F3") + ", " + look.y.ToString("F3");
                }
                case "select":
                    int.TryParse(rest, out int which);
                    selected = Mathf.Clamp(which, -1, design.layers.Count - 1);
                    view = View.Layer;
                    return selected >= 0 ? design.layers[selected].Title : "none";
                case "newpaint":
                    // (a new, empty paint layer at the top, chosen: in no group)
                    Remember();
                    selected = -1;
                    Add(new Layer { kind = Kind.Paint, x = 0.5f, y = 0.5f, w = Design.Aspect, h = 1f }, Form.Rectangle);
                    return "a new paint layer at the top: " + design.layers.Count + " layers";
                case "adjustlayer":
                {
                    // adjustlayer WAY [v1 v2 ...] [on]: a new adjustment layer over the chosen one; adjustlayer set [v1 ...] [on]: the
                    // chosen one's settings
                    string[] p = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 0) return "adjustlayer " + string.Join("|", LayerWayNames).ToLowerInvariant() + " [settings] [on] | adjustlayer set [settings] [on]";
                    Layer al;
                    if (p[0] == "set")
                    {
                        if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Adjust) return "choose an adjustment layer";
                        Remember();
                        al = design.layers[selected];
                    }
                    else
                    {
                        int wi = Array.FindIndex(LayerWayNames, n => n.Equals(p[0], StringComparison.OrdinalIgnoreCase));
                        if (wi < 0) return "no such adjustment layer: " + p[0];
                        Remember();
                        AddAdjusting(LayerWays[wi]);
                        al = design.layers[selected];
                    }
                    float[] vals = al.Values;
                    if (al.way == Adjust.Way.Selective)
                    {
                        // (by name: "reds 0 -50 0 0 blues ...", the four inks after each name its own)
                        int sat = 0;
                        for (int i = 1; i < p.Length; i++)
                        {
                            int named = Adjust.SelectiveNamed(p[i]);
                            if (named >= 0) { vals[0] = named; sat = 1 + named * 4; continue; }
                            if (float.TryParse(p[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) && sat < vals.Length) vals[sat++] = f;
                        }
                    }
                    else
                    {
                        float[] av = Floats(string.Join(" ", p, 1, p.Length - 1));
                        for (int i = 0; i < av.Length && i < vals.Length; i++) vals[i] = av[i];
                    }
                    al.wayToggled = Array.IndexOf(p, "on") > 0;
                    return al.Title + " (" + string.Join(", ", Array.ConvertAll(vals, x => x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))) + (al.wayToggled ? ", on" : "") + ")";
                }
                case "history":
                {
                    // history: the steps, the design as it is marked *; history N: back or on to step N; history show: the view
                    Steps(out string[] names, out string[] keys, out int now);
                    if (rest == "show") { view = View.History; return "the history shown: " + names.Length + " steps"; }
                    if (rest.Length > 0)
                    {
                        if (!int.TryParse(rest, out int to) || to < 0 || to >= keys.Length) return "no step " + rest + " of " + keys.Length;
                        GoTo(keys[to]);
                        Steps(out names, out keys, out now);
                    }
                    var listed = new List<string>();
                    for (int i = 0; i < names.Length; i++) listed.Add((i == now ? "*" : "") + i + " " + names[i]);
                    return string.Join("; ", listed.ToArray());
                }
                case "slant":
                {
                    // slant DEGREES [DOWN]: the chosen layer slanted across (its top to the right for more than nothing) and down
                    // (its right side down), -70 to 70
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    float[] slv = Floats(rest);
                    if (slv.Length < 1) return "slant DEGREES [DOWN]";
                    Remember();
                    Layer sll = design.layers[selected];
                    sll.slant = Mathf.Clamp(slv[0], -70f, 70f);
                    if (slv.Length > 1) sll.slantDown = Mathf.Clamp(slv[1], -70f, 70f);
                    return sll.Title + " slanted " + sll.slant.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " across and "
                        + sll.slantDown.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " down";
                }
                case "bend":
                {
                    // bend B: the chosen layer bent into an arc, -1 to 1 (0 straight)
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    float[] bv = Floats(rest);
                    Remember();
                    design.layers[selected].bend = bv.Length > 0 ? Mathf.Clamp(bv[0], -1f, 1f) : 0f;
                    return design.layers[selected].Title + " bent " + design.layers[selected].bend.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                        + (Painter.Bent(design.layers[selected]) ? "" : " (not bent: a paint layer, or straight)");
                }
                case "pin":
                {
                    // pin X0 Y0 X1 Y1 X2 Y2 X3 Y3|off: the chosen layer's corners (top left, top right, bottom right, bottom left) each
                    // moved so far across and down from where its slants put them, in parts of its width and height, as a paint
                    // program's distort; off: none
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Layer pinL = design.layers[selected];
                    float[] pinV = Floats(rest);
                    bool pinOff = rest.Trim() == "off";
                    if (!pinOff && pinV.Length != 8) return "pin X0 Y0 X1 Y1 X2 Y2 X3 Y3|off";
                    Remember();
                    if (pinOff) pinL.pin = null;
                    else
                    {
                        for (int pinK = 0; pinK < 8; pinK++) pinV[pinK] = Mathf.Clamp(pinV[pinK], -4f, 4f);
                        pinL.pin = pinV;
                    }
                    Painter.Size(pinL, TestFlag().height, out float pinHw, out float pinHh);
                    bool pinDrawn = Painter.Warp.Of(pinL.kind, pinHw, pinHh, pinL.slant, pinL.slantDown, pinL.pin).pinned;
                    return pinL.Title + (pinDrawn ? " distorted" : !Painter.Pinned(pinL) ? " not distorted" + (pinOff ? "" : " (a paint or an adjustment layer never is)")
                        : " not distorted (its corners so would fold it over itself)");
                }
                case "warp":
                {
                    // warp none|arch|bulge|flag|wave|rise|squeeze|inflate [BY]|grid [N0 ... N31|flat]: the chosen layer (a shape,
                    // words or a picture) warped by that style as far as BY (-1 to 1; half way, if it was not warped so and none is
                    // given), or by its own grid (made from the style it had, if it had one; the 32 numbers its sixteen points'
                    // moves across and down, in parts of its width and height, its rows from the top; flat: none moved)
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Layer wl = design.layers[selected];
                    string[] wp = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    const string WarpUse = "warp none|arch|bulge|arcabove|arcbelow|rise|shellabove|shellbelow|squeeze|flag|wave|fish|inflate|fisheye|twist [BY]"
                        + "|grid [32 numbers|flat]";
                    int wi = wp.Length < 1 ? -1 : Array.FindIndex(Enum.GetNames(typeof(Warps.Style)), wn => string.Equals(wn, wp[0], StringComparison.OrdinalIgnoreCase));
                    if (wi < 0) return WarpUse;
                    var ws = (Warps.Style)wi;
                    float[] wv = Floats(string.Join(" ", wp, 1, wp.Length - 1));
                    if (ws == Warps.Style.Grid && wv.Length != 0 && wv.Length != 32) return WarpUse;
                    Remember();
                    Warps.Choose(wl, ws, Handles.Aspect(wl));
                    if (ws == Warps.Style.Grid)
                    {
                        if (wv.Length == 32)
                        {
                            for (int wk = 0; wk < 32; wk++) wv[wk] = Mathf.Clamp(wv[wk], -4f, 4f);
                            wl.grid = wv;
                        }
                        else if (wp.Length > 1 && wp[1] == "flat") wl.grid = new float[32];
                    }
                    else if (ws != Warps.Style.None && wv.Length > 0) wl.warpBy = Mathf.Clamp(wv[0], -1f, 1f);
                    return wl.Title + ": " + Warps.Said(wl) + (Handles.Bends(wl) ? "" : " (only a shape, words or a picture is warped)");
                }
                case "makepaint":
                    Remember();
                    MakePaint(selected);
                    return selected >= 0 && selected < design.layers.Count ? design.layers[selected].Title : "none";
                case "clear":
                    if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Paint) return "no paint layer chosen";
                    Remember();
                    Strokes.Clear(design.layers[selected]);
                    return "cleared";
                case "blend":
                {
                    if (selected < 0 || selected >= design.layers.Count) return "no layer chosen";
                    int k = Array.FindIndex(Layer.BlendNames, n => n.Replace(" ", "").Equals(rest.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
                    if (k < 0) return "blend " + string.Join("|", Layer.BlendNames);
                    Remember();
                    design.layers[selected].blend = (Blend)k;
                    return design.layers[selected].Title;
                }
                case "clip":
                    if (selected < 0 || selected >= design.layers.Count) return "no layer chosen";
                    Remember();
                    design.layers[selected].clipped = rest != "off";
                    return design.layers[selected].Title;
                case "mask":
                {
                    if (selected < 0 || selected >= design.layers.Count) return "no layer chosen";
                    Layer l = design.layers[selected];
                    Remember();
                    switch (rest)
                    {
                        case "add": l.mask = Layer.NewMask(); onMask = true; break;
                        case "remove": l.mask = null; onMask = false; break;
                        case "invert": InvertMask(l); break;
                        case "off": onMask = false; break;
                        default: onMask = l.mask != null; break;
                    }
                    return l.Title + "; painting on " + (onMask ? "its mask" : "the layers");
                }
                case "flareat":
                {
                    // flareat X Y: the lens flare's light put at a point of the flag (shares of it), as a click there puts it
                    float[] v = Floats(rest);
                    if (v.Length < 2) return "flareat X Y";
                    if (shownView != View.Adjust || (adjustWay != Adjust.Way.Flare && adjustWay != Adjust.Way.Lighting)) return "adjust flare or lighting first";
                    PlaceFlareAt(new Vector2(v[0] * Selection.W, v[1] * Selection.H));
                    AdjustPreview();
                    float[] fv = Adjust.values[(int)adjustWay];
                    if (adjustWay == Adjust.Way.Lighting && fv.Length > 3 && Mathf.Clamp((int)Math.Round(fv[2]), 0, 2) == 2) return "the light from far away at " + fv[3] + "°";
                    return (adjustWay == Adjust.Way.Flare ? "the flare's light at " : "the light at ") + fv[0] + "% across and " + fv[1] + "% down the layer";
                }
                case "adjust":
                {
                    // adjust WAY [v1 v2 ...] [amount A] [on]; adjust apply; adjust back
                    string[] p = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    // (a name of two words, as Oil paint, is given as one: oilpaint)
                    if (p.Length == 0) return "adjust " + string.Join("|", Adjust.Short).Replace(" ", "").ToLowerInvariant() + " | menu NAME | throw | apply | back";
                    if (p[0] == "apply") { bool done = ApplyAdjust(); view = View.Layer; return done ? "applied: " + said : "nothing to apply"; }
                    if (p[0] == "back") { DropAdjust(); view = View.Layer; return "back"; }
                    // (as "Another throw of it" pressed: the way looked at made again from other throws of the dice)
                    if (p[0] == "throw")
                    {
                        if (shownView != View.Adjust) return "adjust a way first";
                        adjustSeed++;
                        adjustDirty = true;
                        AdjustPreview();
                        return "another throw of " + Adjust.Names[(int)adjustWay] + " (" + adjustSeed + ")";
                    }
                    if (p[0] == "menu")
                    {
                        // (as a menu's tab clicked: its way last chosen, or its first)
                        int mi = p.Length > 1 ? Array.FindIndex(Adjust.Menus, n => n.Replace(" ", "").Equals(p[1], StringComparison.OrdinalIgnoreCase)) : -1;
                        if (mi < 0) return "adjust menu " + string.Join("|", Adjust.Menus).Replace(" ", "").ToLowerInvariant();
                        if (shownView != View.Adjust) return "adjust a way first";
                        adjustWay = lastInMenu[mi] ?? Adjust.InMenu(mi)[0];
                        adjustDirty = true;
                        AdjustPreview();
                        return "the " + Adjust.Menus[mi] + " menu (" + string.Join(", ", Adjust.ShortIn(mi)) + "): looking at " + Adjust.Names[(int)adjustWay];
                    }
                    int wi = Array.FindIndex(Adjust.Short, n => n.Replace(" ", "").Equals(p[0], StringComparison.OrdinalIgnoreCase));
                    if (wi < 0) return "no such adjustment: " + p[0];
                    adjustWay = (Adjust.Way)wi;
                    Adjust.toggled[wi] = Array.IndexOf(p, "on") > 0;
                    Adjust.amount = 1f;
                    int k = 0;
                    for (int i = 1; i < p.Length; i++)
                    {
                        if (p[i] == "amount" && i + 1 < p.Length) { float.TryParse(p[++i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out Adjust.amount); continue; }
                        // (the selective colour's colours by name: the four inks after it are theirs)
                        int named = wi == (int)Adjust.Way.Selective ? Adjust.SelectiveNamed(p[i]) : -1;
                        if (named >= 0) { Adjust.values[wi][0] = named; k = 1 + named * 4; continue; }
                        if (float.TryParse(p[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) && k < Adjust.values[wi].Length) Adjust.values[wi][k++] = f;
                    }
                    view = shownView = View.Adjust;
                    adjustDirty = true;
                    AdjustPreview();
                    return adjustPreview != null || adjustJob != null ? "looking at " + Adjust.Names[wi] + " (" + string.Join(", ", Array.ConvertAll(Adjust.values[wi], x => x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))) + ")" : "nothing to adjust: choose a paint layer with paint on it";
                }
                case "key":
                {
                    // key [ctrl+][shift+][alt+]NAME (a KeyCode's name: Z, LeftBracket, Alpha5, Delete...)
                    string[] p = rest.Split('+');
                    if (p.Length == 0 || string.IsNullOrEmpty(p[p.Length - 1])) return "key [ctrl+][shift+][alt+]NAME";
                    if (!Enum.TryParse(p[p.Length - 1], true, out KeyCode code)) return "no such key: " + p[p.Length - 1];
                    // (only the keys the designer watches for: the others never reach it)
                    if (Array.IndexOf(Watched, code) < 0) return "not a key the designer watches for: " + code;
                    bool kc = Array.IndexOf(p, "ctrl") >= 0, ks = Array.IndexOf(p, "shift") >= 0, ka = Array.IndexOf(p, "alt") >= 0;
                    bool done = Shortcut(code, kc, ks, ka);
                    return (done ? "did " : "nothing for ") + rest + ": tool " + tool + (tool == Tool.Brush ? " (" + Strokes.does + ")" : "") + ", select " + selectShape + ", size " + Strokes.size + ", hardness " + Strokes.hardness
                        + ", strength " + Strokes.strength + ", colours " + ColorUtility.ToHtmlStringRGB(Strokes.ink) + "/" + ColorUtility.ToHtmlStringRGB(Strokes.ink2)
                        + ", selected " + (Selection.Any ? "some" : "none") + ", zoom " + zoom + ", view " + view + ", " + design.layers.Count + " layers; " + said;
                }
                case "ink2":
                {
                    if (!ColorUtility.TryParseHtmlString("#" + rest.Trim().TrimStart('#'), out Color c2)) return "ink2 RRGGBB";
                    Strokes.ink2 = c2;
                    return "second colour " + ColorUtility.ToHtmlStringRGB(c2);
                }
                case "swap": Strokes.Swap(); return "colour " + ColorUtility.ToHtmlStringRGB(Strokes.ink) + ", second " + ColorUtility.ToHtmlStringRGB(Strokes.ink2);
                case "toclear":
                    Strokes.rampPreset = rest.Trim() != "off" ? 1 : 0;
                    Strokes.rampChanged++;
                    return "the gradient " + Ramp.Names[Strokes.rampPreset];
                case "ramp":
                {
                    // ramp two|clear|white|stripes|spectrum|copper|chrome|gold|sunset|sea|own [STOPS]: the gradient tool's colours (the
                    // gradient map's too), your own given as "0:RRGGBB[AA] 0.5:RRGGBB[AA] ..."; ramp put T | move K T | drop K | set K
                    // RRGGBB[AA]: your own changed as its editor changes it
                    string[] p = rest.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 0) return "ramp " + string.Join("|", Ramp.Words) + " [STOPS] | put T | move K T | drop K | set K RRGGBB[AA]";
                    string rargs = p.Length > 1 ? p[1] : "";
                    float[] nv = Floats(rargs);
                    switch (p[0])
                    {
                        case "put": if (nv.Length < 1) return "ramp put T"; RampOwn(o => rampStop = o.Put(nv[0], o.At(nv[0]))); break;
                        case "move": if (nv.Length < 2) return "ramp move K T"; RampOwn(o => rampStop = o.Move(Mathf.Clamp((int)nv[0], 0, o.Count - 1), nv[1])); break;
                        case "drop": if (nv.Length < 1) return "ramp drop K"; RampOwn(o => o.Drop((int)nv[0])); break;
                        case "set":
                        {
                            string[] sp = rargs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                            Ramp one = sp.Length == 2 ? Ramp.Parse("0:" + sp[1] + " 1:" + sp[1]) : null;
                            if (one == null || !int.TryParse(sp[0], out int sk)) return "ramp set K RRGGBB[AA]";
                            RampOwn(o => o.Set(Mathf.Clamp(sk, 0, o.Count - 1), one.Colour(0)));
                            break;
                        }
                        default:
                        {
                            int k = Array.IndexOf(Ramp.Words, p[0].ToLowerInvariant());
                            if (k < 0) return "ramp " + string.Join("|", Ramp.Words) + " [STOPS]";
                            if (k == Ramp.Own && rargs.Length > 0)
                            {
                                Ramp given = Ramp.Parse(rargs);
                                if (given == null) return "ramp own 0:RRGGBB[AA] 1:RRGGBB[AA] ...";
                                given.source = null;
                                Strokes.own = given;
                            }
                            Strokes.rampPreset = k;
                            Strokes.rampChanged++;
                            break;
                        }
                    }
                    return "the gradient: " + Ramp.Names[Strokes.rampPreset] + ", " + Strokes.Colours;
                }
                case "keepclear": Strokes.keepClear = rest.Trim() != "off"; return "clear parts kept clear " + Strokes.keepClear;
                case "joined": Strokes.joined = rest.Trim() != "off"; return "joined only " + Strokes.joined;
                case "historybrush":
                {
                    // historybrush N: the history brush paints back step N (as "history" lists them); historybrush: what it paints back
                    Steps(out string[] hn, out string[] hk, out int hnow);
                    if (rest.Trim().Length > 0)
                    {
                        if (!int.TryParse(rest.Trim(), out int to) || to < 0 || to >= hk.Length) return "no step " + rest + " of " + hk.Length;
                        HistoryFromStep(hk[to], hn[to]);
                    }
                    return "the history brush paints back " + HistoryFromName() + " (now step " + hnow + " of " + hk.Length + ")";
                }
                case "spotfrom":
                    // spotfrom: where the spot healing brush took its copy from at its last stroke
                    return Strokes.spotFound ? "the spot healing brush copied from " + Strokes.spotBy.x.ToString("F0") + " across and "
                        + Strokes.spotBy.y.ToString("F0") + " down" : "the spot healing brush found no copy (filled from what is round it)";
                case "mend":
                {
                    // mend [X Y]: what is selected of the chosen paint layer mended, from the best match near it, or (a place given,
                    // as fractions of the flag) from there, its middle there: as the buttons Mend it and Mend it from...
                    float[] v = Floats(rest);
                    Layer ml = MendOn();
                    if (ml == null) return said;
                    Remember();
                    Vector2? from = null;
                    if (v.Length >= 2) from = Strokes.ToLayer(ml, v[0] * Strokes.W, v[1] * Strokes.H, Strokes.W, Strokes.H);
                    Say(Strokes.Mend(ml, from));
                    return said;
                }
                case "clonefrom":
                {
                    // clonefrom X Y: where the clone brush (or the healing brush) copies from, as fractions of the flag
                    float[] v = Floats(rest);
                    if (v.Length < 2) return "clonefrom X Y";
                    Rect f = new Rect(0f, 0f, Strokes.W, Strokes.H);
                    CloneFrom(f, new Vector2(v[0] * Strokes.W, v[1] * Strokes.H));
                    return said;
                }
                case "scroll":
                {
                    // scroll Y: the settings (or the adjustments') scrolled down to Y points, to see their lower rows
                    float[] yv = Floats(rest);
                    float down = yv.Length > 0 ? Math.Max(0f, yv[0]) : 0f;
                    settingsAt.y = down;
                    adjustAt.y = down;
                    return "scrolled to " + down;
                }
                case "smoothing":
                {
                    float[] sv = Floats(rest);
                    Strokes.smoothing = sv.Length > 0 ? Mathf.Clamp01(sv[0]) : 0f;
                    Strokes.lag = Strokes.smoothing * 24f;
                    return "smoothing " + Percent(Strokes.smoothing) + " (pulled on a string " + Strokes.lag.ToString("0.#") + " points long)";
                }
                case "outline":
                {
                    // outline WIDTH inside|on|outside: the selection's edge painted on the chosen paint layer (or a new one)
                    string[] op = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    float[] ov = Floats(rest);
                    int side = Array.IndexOf(op, "outside") >= 0 ? 1 : Array.IndexOf(op, "on") >= 0 ? 0 : -1;
                    if (!Selection.Any) return "nothing selected";
                    Remember();
                    Layer ol = PaintLayer(false);
                    if (ol == null) return said;
                    Strokes.Outline(ol, ov.Length > 0 ? ov[0] : 4f, side);
                    return "outlined " + (side < 0 ? "inside" : side > 0 ? "outside" : "on its edge") + ", " + (ov.Length > 0 ? ov[0] : 4f) + " points wide";
                }
                case "turned":
                {
                    float[] tv = Floats(rest);
                    int times = tv.Length > 0 ? (int)tv[0] : 0;
                    Strokes.round = times >= 2 ? Math.Min(times, 12) : 0;
                    return Strokes.round >= 2 ? "turned round " + Strokes.round + " times" : "not turned";
                }
                case "gradient":
                {
                    if (!Enum.TryParse(rest.Replace(" ", ""), true, out Gradients gs)) return "gradient straight|round|bothways|diamond|around";
                    Strokes.gradient = gs;
                    return "the gradient " + gs;
                }
                case "mirrored":
                {
                    int m = Array.FindIndex(Mirrors, x => x.Equals(rest.Trim(), StringComparison.OrdinalIgnoreCase));
                    Strokes.mirror = m < 0 ? 0 : m;
                    return "mirrored " + Mirrors[Strokes.mirror];
                }
                case "grid":
                {
                    int g = Array.IndexOf(GridOf, (int)(Floats(rest).Length > 0 ? Floats(rest)[0] : 0));
                    grid = g < 0 ? 0 : g;
                    return Grids[grid];
                }
                case "bevel":
                {
                    // bevel off | bevel EDGE STRENGTH LIGHT (the edge a fraction of the flag's height, the light in degrees)
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Layer bl = design.layers[selected];
                    Remember();
                    if (rest.Trim() == "off") { bl.bevel = false; return "no bevel"; }
                    float[] bv = Floats(rest);
                    bl.bevel = true;
                    if (bv.Length > 0) bl.bevelSize = bv[0];
                    if (bv.Length > 1) bl.bevelStrength = bv[1];
                    if (bv.Length > 2) bl.bevelLight = bv[2];
                    return "a bevel on " + bl.Title;
                }
                case "shadow":
                {
                    // shadow off | shadow RRGGBB ACROSS DOWN SOFT SPREAD STRENGTH (fractions of the flag's height)
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Layer l = design.layers[selected];
                    Remember();
                    if (rest.Trim() == "off") { l.shadow = false; return "no shadow"; }
                    string[] p = rest.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 1 || !ColorUtility.TryParseHtmlString("#" + p[0], out Color sc)) return "shadow RRGGBB ACROSS DOWN SOFT SPREAD STRENGTH";
                    float[] v = Floats(p.Length > 1 ? p[1] : "");
                    l.shadow = true;
                    l.shadowColour = sc;
                    if (v.Length > 0) l.shadowX = v[0];
                    if (v.Length > 1) l.shadowY = v[1];
                    if (v.Length > 2) l.shadowSoft = v[2];
                    if (v.Length > 3) l.shadowSpread = v[3];
                    if (v.Length > 4) l.shadowStrength = v[4];
                    return "a shadow on " + l.Title;
                }
                case "inner":
                {
                    // inner off | inner RRGGBB ACROSS DOWN SOFT SPREAD STRENGTH (fractions of the flag's height)
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Layer l = design.layers[selected];
                    Remember();
                    if (rest.Trim() == "off") { l.inner = false; return "no inner shadow"; }
                    string[] p = rest.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 1 || !ColorUtility.TryParseHtmlString("#" + p[0], out Color ic)) return "inner RRGGBB ACROSS DOWN SOFT SPREAD STRENGTH";
                    float[] v = Floats(p.Length > 1 ? p[1] : "");
                    l.inner = true;
                    l.innerColour = ic;
                    if (v.Length > 0) l.innerX = v[0];
                    if (v.Length > 1) l.innerY = v[1];
                    if (v.Length > 2) l.innerSoft = v[2];
                    if (v.Length > 3) l.innerSpread = v[3];
                    if (v.Length > 4) l.innerStrength = v[4];
                    return "an inner shadow on " + l.Title;
                }
                case "satin":
                {
                    // satin off | satin RRGGBB ANGLE APART SOFT STRENGTH [straight] (apart and soft as fractions of the flag's height;
                    // straight: where the copies differ, not turned about)
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Layer l = design.layers[selected];
                    Remember();
                    if (rest.Trim() == "off") { l.satin = false; return "no satin"; }
                    string[] p = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 1 || !ColorUtility.TryParseHtmlString("#" + p[0], out Color sc)) return "satin RRGGBB ANGLE APART SOFT STRENGTH [straight]";
                    float[] v = Floats(string.Join(" ", p, 1, p.Length - 1));
                    l.satin = true;
                    l.satinColour = sc;
                    if (v.Length > 0) l.satinAngle = v[0];
                    if (v.Length > 1) l.satinDistance = v[1];
                    if (v.Length > 2) l.satinSize = v[2];
                    if (v.Length > 3) l.satinStrength = v[3];
                    l.satinInvert = Array.IndexOf(p, "straight") < 0;
                    return "a satin on " + l.Title;
                }
                case "overlay":
                {
                    // overlay off | overlay RRGGBB [STRENGTH]
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Layer l = design.layers[selected];
                    Remember();
                    if (rest.Trim() == "off") { l.colourOver = false; return "no colour overlay"; }
                    string[] p = rest.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 1 || !ColorUtility.TryParseHtmlString("#" + p[0], out Color oc)) return "overlay RRGGBB [STRENGTH]";
                    float[] v = Floats(p.Length > 1 ? p[1] : "");
                    l.colourOver = true;
                    l.overColour = oc;
                    if (v.Length > 0) l.overStrength = v[0];
                    return "a colour overlay on " + l.Title;
                }
                case "pattern":
                {
                    // pattern off | pattern stripes|checks|dots|grid|chevrons|waves|stars|diamonds [RRGGBB] [SIZE [ANGLE [STRENGTH]]]
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Layer l = design.layers[selected];
                    Remember();
                    if (rest.Trim() == "off") { l.patternOver = false; return "no pattern overlay"; }
                    string[] p = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    int style = p.Length > 0 ? Array.FindIndex(PatternNames, n => n.Equals(p[0], StringComparison.OrdinalIgnoreCase)) : -1;
                    if (style < 0) return "pattern off | pattern " + string.Join("|", PatternNames).ToLowerInvariant() + " [RRGGBB] [SIZE [ANGLE [STRENGTH]]]";
                    l.patternOver = true;
                    l.patternStyle = style;
                    int first = 1;
                    if (p.Length > 1 && p[1].Length == 6 && p[1].IndexOf('.') < 0 && ColorUtility.TryParseHtmlString("#" + p[1], out Color patternInk)) { l.patternColour = patternInk; first = 2; }
                    float[] v = Floats(string.Join(" ", p, first, p.Length - first));
                    if (v.Length > 0) l.patternSize = Mathf.Clamp(v[0], 0.01f, 1f);
                    if (v.Length > 1) l.patternAngle = v[1];
                    if (v.Length > 2) l.patternStrength = Mathf.Clamp01(v[2]);
                    return "a pattern overlay (" + PatternNames[style] + ") on " + l.Title;
                }
                case "gradientover":
                {
                    // gradientover off | gradientover RRGGBB RRGGBB [ANGLE [STRENGTH]] [straight|round|both|diamond|around] | gradientover
                    // ramp (the gradient tool's colours) | gradientover two (its own two again)
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Layer l = design.layers[selected];
                    Remember();
                    if (rest.Trim() == "off") { l.gradientOver = false; return "no gradient overlay"; }
                    if (rest.Trim() == "ramp") { l.gradientOver = true; l.ramp = Strokes.Colours.ToString(); return "a gradient overlay in the gradient tool's colours: " + l.ramp; }
                    if (rest.Trim() == "two") { l.ramp = ""; return "the gradient overlay in its own two colours"; }
                    string[] p = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 2 || !ColorUtility.TryParseHtmlString("#" + p[0], out Color from) || !ColorUtility.TryParseHtmlString("#" + p[1], out Color to))
                        return "gradientover RRGGBB RRGGBB [ANGLE [STRENGTH]] [straight|round|both|diamond|around]";
                    l.gradientOver = true;
                    l.gradientFrom = from;
                    l.gradientTo = to;
                    for (int i = 2; i < p.Length; i++)
                    {
                        int style = Array.IndexOf(StyleWords, p[i].ToLowerInvariant());
                        if (style >= 0) l.gradientStyle = style;
                    }
                    float[] v = Floats(string.Join(" ", p, 2, p.Length - 2));
                    if (v.Length > 0) l.gradientAngle = v[0];
                    if (v.Length > 1) l.gradientStrength = v[1];
                    return "a gradient overlay on " + l.Title;
                }
                case "does":
                {
                    if (!Enum.TryParse(rest.Trim(), true, out Brushes b)) return "does paint|smudge|blur|sharpen|lighten|darken|clone|recolour|saturate|desaturate|push|bloat|pucker|twirl|history|heal|spotheal";
                    Strokes.does = b;
                    return "the brush " + b;
                }
                case "mirror":
                {
                    if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Paint) return "choose a paint layer";
                    Remember();
                    Strokes.Mirror(design.layers[selected], rest.Trim() != "down");
                    return "turned over " + (rest.Trim() != "down" ? "across" : "down");
                }
                case "quick":
                {
                    int wi = Array.FindIndex(Adjust.Short, n => n.Equals(rest.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (wi < 0) return "quick invert|grey";
                    QuickAdjust((Adjust.Way)wi);
                    return said;
                }
                case "form":
                {
                    // form NAME [COUNT] [DETAIL]: the chosen shape layer made that shape, its own settings as it starts (or as given)
                    string[] fp = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    int fi = fp.Length > 0 ? Array.FindIndex(Layer.FormNames, n => n.Equals(fp[0], StringComparison.OrdinalIgnoreCase)) : -1;
                    if (fi < 0) return "form " + string.Join("|", Layer.FormNames) + " [count] [detail]";
                    if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Shape) return "choose a shape layer";
                    Remember();
                    Layer fl = design.layers[selected];
                    fl.Begin((Form)fi);
                    float[] fv = Floats(string.Join(" ", fp, 1, fp.Length - 1));
                    if (fv.Length > 0) fl.count = Mathf.RoundToInt(fv[0]);
                    if (fv.Length > 1) fl.detail = fv[1];
                    return "the shape is " + Layer.FormNames[fi] + " (count " + fl.count + ", detail " + fl.detail.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "): " + fl.Title;
                }
                case "quickmask":
                {
                    // quickmask [on|off]: the quick mask begun or left, as Q does; and how much of the flag it selects (or, left, what is)
                    string qr = rest.Trim();
                    if (qr == "on" || qr == "off") QuickMask(qr == "on");
                    else if (qr.Length > 0) return "quickmask [on|off]";
                    string qInks = "colours " + ColorUtility.ToHtmlStringRGB(Strokes.ink) + "/" + ColorUtility.ToHtmlStringRGB(Strokes.ink2);
                    if (design.quick == null)
                    {
                        if (!Selection.Bounds(out int qx0, out int qy0, out int qx1, out int qy1)) return "no quick mask; nothing selected; " + qInks + "; " + said;
                        int qCount = 0;
                        foreach (byte qb in Selection.Mask) if (qb >= 128) qCount++;
                        return "no quick mask; selected " + qCount + " points, from " + qx0 + "," + qy0 + " to " + qx1 + "," + qy1 + "; " + qInks + "; " + said;
                    }
                    int qWhole = 0, qPart = 0;
                    Color32[] qPx = design.quick.pixels != null && design.quick.pixels.Length == Strokes.W * Strokes.H ? design.quick.pixels : null;
                    for (int i = 0; i < Strokes.W * Strokes.H; i++)
                    {
                        float qv = QuickAt(qPx, i);
                        if (qv >= 0.999f) qWhole++;
                        else if (qv > 0.001f) qPart++;
                    }
                    return "the quick mask: " + qWhole + " points selected wholly, " + qPart + " in part; tool " + tool + ", " + qInks + ", selected " + (Selection.Any ? "some" : "none") + "; " + said;
                }
                case "sel":
                {
                    // sel box|oval X0 Y0 X1 Y1 [add|take|within]; sel lasso X Y X Y ... [add|take|within]; sel wand X Y [add|take|within];
                    // sel layer N [add|take|within] (a Ctrl+click on layer N's row); sel transform [done|cancel] (the selection's
                    // outline to be sized and turned, as its button; or done with, kept so or as it was); sel all|none|invert|bounds;
                    // sel said (how many points are selected wholly and in part, and the most one in part is); sel colour X Y [fuzz F]
                    // (by the colour there), or sel colour reds|yellows|greens|cyans|blues|magentas, or sel colour
                    // highlights|midtones|shadows [from A] [to B] [fuzz F] (each with [add|take|within]); sel border W (a band along its
                    // edge, W wide); sel smooth R (each point as most round it are, out to R); sel keep [N [add|take|within]] (what is
                    // selected kept as a new one, or put into the Nth, from 1); sel load N [turned] [add|take|within]; sel letgo N; sel
                    // name N NAME; sel kept (each kept one, how much it selects)
                    string[] p = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 0) return "sel box|oval|lasso|wand|layer|transform|all|none|invert|bounds ...";
                    string selLast = p[p.Length - 1];
                    var how = selLast == "add" ? Selection.How.Add : selLast == "take" ? Selection.How.Take : selLast == "within" ? Selection.How.Within
                        : Selection.How.New;
                    float[] v = Floats(string.Join(" ", p, 1, p.Length - 1));
                    var at = new List<Vector2>();
                    for (int i = 0; i + 1 < v.Length; i += 2) at.Add(new Vector2(v[i] * Selection.W, v[i + 1] * Selection.H));
                    switch (p[0])
                    {
                        case "box": if (at.Count < 2) return "sel box X0 Y0 X1 Y1"; Selection.Box(at[0], at[1], how); break;
                        case "oval": if (at.Count < 2) return "sel oval X0 Y0 X1 Y1"; Selection.Oval(at[0], at[1], how); break;
                        case "lasso": Selection.Lasso(at, how); break;
                        case "wand":
                        {
                            if (at.Count < 1 || front == null) return "sel wand X Y (the flag painted)";
                            float[] cover = Strokes.RegionSeen(front, frontW, frontH, new Vector2(v[0] * frontW, v[1] * frontH));
                            if (cover != null) Selection.Wand(cover, frontW, frontH, how);
                            break;
                        }
                        case "colour":
                        {
                            int rcWord = p.Length > 1 ? Array.IndexOf(RangeWords, p[1]) : -1;
                            if (rcWord <= 0 && v.Length < 2)
                                return "sel colour X Y [fuzz F] | reds|yellows|greens|cyans|blues|magentas | highlights|midtones|shadows [from A] [to B]"
                                    + " [fuzz F] (each [add|take|within])";
                            Selection.RangeChosen(rcWord > 0 ? (Selection.Range)rcWord : Selection.Range.Clicked);
                            for (int rcI = 1; rcI + 1 < p.Length; rcI++)
                            {
                                if (!float.TryParse(p[rcI + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float rcV))
                                    continue;
                                if (p[rcI] == "fuzz") Selection.fuzziness = rcV;
                                else if (p[rcI] == "from") Selection.rangeFrom = rcV;
                                else if (p[rcI] == "to") Selection.rangeTo = rcV;
                            }
                            var rcTime = System.Diagnostics.Stopwatch.StartNew();
                            string rcSaid = SelectRange(rcWord > 0 ? Vector2.zero : new Vector2(v[0] * frontW, v[1] * frontH), how);
                            return rcSaid + " (" + rcTime.Elapsed.TotalMilliseconds.ToString("F1") + " ms)";
                        }
                        case "painted": if (!SelectPainted(how)) return said; break;
                        case "layer": if (v.Length < 1) return "sel layer N [add|take|within]"; if (!SelectPainted((int)v[0], how)) return said; break;
                        case "transform":
                        {
                            string tw = p.Length > 1 ? p[1] : "";
                            if (tw == "done" || tw == "cancel")
                            {
                                Layer tOut = SelOutlineOf();
                                if (tOut == null) return "no selection's outline";
                                Say(SelOutlineDone(tOut, tw == "done"));
                            }
                            else if (tw.Length > 0) return "sel transform [done|cancel]";
                            else Say(SelOutlineBegin());
                            string tSel = "nothing selected";
                            if (Selection.Bounds(out int tx0, out int ty0, out int tx1, out int ty1))
                            {
                                int tc = 0;
                                foreach (byte tb in Selection.Mask) if (tb >= 128) tc++;
                                tSel = "selected " + tc + " points, from " + tx0 + "," + ty0 + " to " + tx1 + "," + ty1;
                            }
                            Layer tNow = SelOutlineOf();
                            return tSel + "; " + (tNow != null ? "the outline at " + Placed(tNow) : "no outline") + "; chosen "
                                + (selected >= 0 && selected < design.layers.Count ? design.layers[selected].Title : "none") + ", tool " + tool + "; " + said;
                        }
                        case "keep": return v.Length > 0 ? KeepSelected((int)v[0] - 1, how) : KeepSelected(-1, Selection.How.New);
                        case "load":
                            if (v.Length < 1) return "sel load N [turned] [add|take|within]";
                            return LoadKept((int)v[0] - 1, Array.IndexOf(p, "turned") > 0, how);
                        case "letgo": if (v.Length < 1) return "sel letgo N"; return ForgetKept((int)v[0] - 1);
                        case "name": if (v.Length < 1 || p.Length < 3) return "sel name N NAME"; return NameKept((int)v[0] - 1, string.Join(" ", p, 2, p.Length - 2));
                        case "kept":
                        {
                            var kl = new System.Text.StringBuilder();
                            for (int ki = 0; ki < design.kept.Count; ki++)
                            {
                                int kw = 0, kpart = 0;
                                byte[] km = design.kept[ki].mask;
                                if (km != null) foreach (byte kb in km) { if (kb == 255) kw++; else if (kb > 0) kpart++; }
                                kl.Append(ki + 1).Append(". ").Append(design.kept[ki].name).Append(": ").Append(kw).Append(" wholly, ").Append(kpart)
                                    .Append(" in part; ");
                            }
                            return design.kept.Count + " kept" + (design.kept.Count > 0 ? ": " + kl : "") + (keptAt >= 0 ? " (chosen: " + (keptAt + 1) + ")" : "");
                        }
                        case "said": return SelectedSaid();
                        case "all": Selection.All(); break;
                        case "none": Selection.None(); break;
                        case "invert": Selection.Invert(); break;
                        case "feather": Selection.Feather(v.Length > 0 ? v[0] : 4f); break;
                        case "grow": Selection.Grow(v.Length > 0 ? (int)v[0] : 4); break;
                        case "shrink": Selection.Grow(-(v.Length > 0 ? (int)v[0] : 4)); break;
                        case "border":
                        {
                            var bdTime = System.Diagnostics.Stopwatch.StartNew();
                            Selection.Border(v.Length > 0 ? v[0] : 4f);
                            return SelectedSaid() + " (" + bdTime.Elapsed.TotalMilliseconds.ToString("F1") + " ms)";
                        }
                        case "smooth":
                        {
                            var smTime = System.Diagnostics.Stopwatch.StartNew();
                            Selection.Smooth(v.Length > 0 ? (int)v[0] : 4);
                            return SelectedSaid() + " (" + smTime.Elapsed.TotalMilliseconds.ToString("F1") + " ms)";
                        }
                    }
                    if (!Selection.Bounds(out int x0, out int y0, out int x1, out int y1)) return "nothing selected";
                    int count = 0;
                    foreach (byte b in Selection.Mask) if (b >= 128) count++;
                    return "selected " + count + " points, from " + x0 + "," + y0 + " to " + x1 + "," + y1;
                }
                case "copy": return CopySelected(false) ? "copied" : said;
                case "cut": Remember(); return CopySelected(true) ? "cut" : said;
                case "copyseen": CopySeen(); return "copied as seen";
                case "paste": Remember(); Paste(); return "pasted: " + design.layers[selected].Title;
                case "lift": Lift(rest != "copy"); return "lifted (from the next frame)";
                case "handles":
                {
                    // the chosen layer's handles, as fractions of the flag (the corners, then the sides' middles)
                    if (selected < 0 || selected >= design.layers.Count) return "no layer chosen";
                    Rect hf = TestFlag();
                    if (design.layers[selected].kind == Kind.Group) Groups.Fit(design.layers, selected, hf);
                    var hs = new System.Text.StringBuilder("handles of " + design.layers[selected].Title + ":");
                    foreach (Vector2 hp in Handles.Points(design.layers[selected], hf)) hs.Append(" (" + (hp.x / hf.width).ToString("F3") + ", " + (hp.y / hf.height).ToString("F3") + ")");
                    if (Handles.Grids(design.layers[selected]))
                    {
                        // (and its warp's grid's points, g0 to g15)
                        hs.Append(" grid");
                        foreach (Vector2 gp in Handles.GridPoints(design.layers[selected], hf))
                            hs.Append(" (" + (gp.x / hf.width).ToString("F3") + ", " + (gp.y / hf.height).ToString("F3") + ")");
                    }
                    if (Handles.Bends(design.layers[selected]))
                    {
                        // (and the knob that bends it)
                        Vector2 kp = Handles.Knob(design.layers[selected], hf);
                        hs.Append(" knob (" + (kp.x / hf.width).ToString("F3") + ", " + (kp.y / hf.height).ToString("F3") + ")");
                    }
                    return hs.ToString();
                }
                case "handle":
                {
                    // handle 0-7 X Y [free] [middle] [slant] [snap], or handle 0-7 by DX DY [free] [middle] [slant] [snap] (slant: as
                    // with Ctrl held, a side's middle slanting it, a corner distorting a shape, words or a picture, in perspective with
                    // middle, as with Alt): that handle of the chosen layer
                    // dragged to X Y (fractions of the flag), or by DX DY from where it is, as the move tool's (with snap, snapping as it
                    // does, the line it rests on shown until "up"); handle turn DEGREES [free]: turned that far from its box's top right
                    // corner; handle bend X Y|bend by DX DY [free]: the knob that bends it, dragged; handle g0-g15 X Y|g0-g15 by DX DY:
                    // a point of the warp's grid of a layer warped by its own (its rows from the top), dragged; then let go
                    string[] hp = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    const string HandleUse = "handle 0-7 X Y|0-7 by DX DY|bend [by] X Y|g0-g15 [by] X Y|turn DEGREES [free] [middle] [slant] [snap], a layer"
                        + " chosen (a shape, words or a picture to bend, or warped by its grid for g0-g15)";
                    if (hp.Length < 2 || selected < 0 || selected >= design.layers.Count) return HandleUse;
                    Layer hl = design.layers[selected];
                    bool turning = hp[0] == "turn", bending = hp[0] == "bend", by = hp.Length > 1 && hp[1] == "by";
                    int gn = -1;
                    bool gridding = hp[0].Length > 1 && hp[0][0] == 'g' && int.TryParse(hp[0].Substring(1), out gn) && gn >= 0 && gn < 16;
                    int hk = turning ? Handles.Turn : bending ? (Handles.Bends(hl) ? Handles.Bend : Handles.None)
                        : gridding ? (Handles.Grids(hl) ? Handles.Grid0 + gn : Handles.None)
                        : int.TryParse(hp[0], out int hn) && hn >= 0 && hn < 8 ? hn : Handles.None;
                    float[] hv = Floats(string.Join(" ", hp, by ? 2 : 1, hp.Length - (by ? 2 : 1)));
                    if (hk == Handles.None || hv.Length < (turning ? 1 : 2)) return HandleUse;
                    Rect hf = TestFlag();
                    if (hl.kind == Kind.Group && !Groups.Fit(design.layers, selected, hf)) return "an empty group";
                    Vector2 hfrom = bending ? Handles.Knob(hl, hf) : gridding ? Handles.GridPoints(hl, hf)[gn] : Handles.Points(hl, hf)[turning ? 1 : hk], hto;
                    if (turning)
                    {
                        Vector2 pivot = Handles.Pivot(hl, hf);
                        float ht = hv[0] * Mathf.Deg2Rad;
                        Vector2 arm = hfrom - pivot;
                        hto = pivot + new Vector2(arm.x * Mathf.Cos(ht) - arm.y * Mathf.Sin(ht), arm.x * Mathf.Sin(ht) + arm.y * Mathf.Cos(ht));
                    }
                    else hto = by ? hfrom + new Vector2(hv[0] * hf.width, hv[1] * hf.height) : new Vector2(hv[0] * hf.width, hv[1] * hf.height);
                    Remember();
                    Handles.Was hwas = Handles.Keep(hl);
                    Handles.Was[] hthem = Groups.Keep(design.layers, selected);
                    bool hsnap = Array.IndexOf(hp, "snap") >= 0;
                    if (hsnap)
                    {
                        Snap.Begin(hl, Groups.SnapTo(design.layers, selected), GridOf[Mathf.Clamp(grid, 0, GridOf.Length - 1)]);
                        hto = Snap.Sized(hl, hf, hk, hwas, hfrom, hto, rest.Contains("free"), rest.Contains("middle"), SnapNear / hf.width, SnapNear / hf.height, snapOn);
                        moveTesting = true;
                    }
                    Handles.Drag(hl, hf, hk, hwas, hfrom, hto, rest.Contains("free"), rest.Contains("middle"), rest.Contains("slant"));
                    if (hl.kind == Kind.Group) Groups.Follow(design.layers, selected, hf, hwas, hthem);
                    Sized();
                    return "handle " + hp[0] + ": " + hl.Title + " at " + hl.x.ToString("F3") + ", " + hl.y.ToString("F3") + ", " + hl.w.ToString("F3") + " by "
                        + hl.h.ToString("F3") + ", turned " + hl.turn.ToString("F1")
                        + (Painter.Slanted(hl) ? ", slanted " + hl.slant.ToString("F2") + " and " + hl.slantDown.ToString("F2") + " down" : "")
                        + (Painter.Bent(hl) ? ", bent " + hl.bend.ToString("F2") : "")
                        + (Painter.Pinned(hl) ? ", its corners moved " + string.Join(" ", Array.ConvertAll(hl.pin,
                            pinPart => pinPart.ToString("F3", System.Globalization.CultureInfo.InvariantCulture))) : "")
                        + (Warps.Warped(hl) ? ", " + Warps.Said(hl) : "")
                        + (Selection.Any ? "; selected carried" : "")
                        + (hsnap ? "; across it rests on " + (Snap.whatX ?? "nothing") + ", down on " + (Snap.whatY ?? "nothing") : "");
                }
                case "hit":
                {
                    // hit X Y: which handle of the chosen layer is there (fractions of the flag, the flag 320 points high)
                    float[] hv = Floats(rest);
                    if (hv.Length < 2 || selected < 0 || selected >= design.layers.Count) return "hit X Y, a layer chosen";
                    Rect hf = TestFlag();
                    if (design.layers[selected].kind == Kind.Group) Groups.Fit(design.layers, selected, hf);
                    return "hit " + Handles.Hit(design.layers[selected], hf, new Vector2(hv[0] * hf.width, hv[1] * hf.height), 6f);
                }
                case "freetransform": FreeTransform(); return "free transform (from the next frame)";
                case "pen": return PenTest(rest);
                case "group":
                    // group [NAME]: the chosen layer put in a group of its own (none chosen, an empty group at the top), named so
                    Remember();
                    GroupChosen();
                    if (rest.Length > 0 && selected >= 0) design.layers[selected].text = rest;
                    return said + " | " + (selected >= 0 ? design.layers[selected].Title : "none");
                case "ungroup": Remember(); UngroupChosen(); return said + " | " + (selected >= 0 ? design.layers[selected].Title : "none");
                case "fold":
                    // fold open|closed: the chosen group's layers' rows shown in the list or not
                    if (selected < 0 || selected >= design.layers.Count || design.layers[selected].kind != Kind.Group) return "choose a group";
                    design.layers[selected].open = rest != "closed";
                    return design.layers[selected].open ? "open" : "closed";
                case "raise":
                case "lower":
                    // the chosen layer (a group with its layers) one up the list or one down, as its row's Up and Down
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Remember();
                    Step(selected, what == "raise");
                    return Test("layers");
                case "hide":
                    // hide on|off: the chosen layer (or group) hidden, as its eye in the list
                    if (selected < 0 || selected >= design.layers.Count) return "choose a layer";
                    Remember();
                    design.layers[selected].hidden = rest != "off";
                    return design.layers[selected].Title + (design.layers[selected].hidden ? " hidden" : " shown");
                case "opacity":
                {
                    // opacity V: how much of the chosen layer (or group) is seen, 0 to 1
                    float[] ov = Floats(rest);
                    if (ov.Length < 1 || selected < 0 || selected >= design.layers.Count) return "opacity V, a layer chosen";
                    Remember();
                    design.layers[selected].opacity = Mathf.Clamp01(ov[0]);
                    return design.layers[selected].Title + " seen " + design.layers[selected].opacity;
                }
                case "merge": Remember(); MergeDown(selected); return said + " | " + (selected >= 0 ? design.layers[selected].Title : "none");
                case "undo": Undo(); return "undone: " + design.layers.Count + " layers, " + undo.Count + " steps back and " + redo.Count + " forward";
                case "redo": Redo(); return "redone: " + design.layers.Count + " layers, " + undo.Count + " steps back and " + redo.Count + " forward";
                case "open": OpenDesign(rest); return said + " | " + design.name + ", " + design.layers.Count + " layers";
                case "save": Save(null); return said;
                case "agency": Save("agency"); return said;
                case "craft": Save("craft"); return said;
                case "tolivery": ToLivery(); return said + (open ? " (the designer open)" : " (the designer closed)");
                case "layers":
                    // (the lowest first: ">" for each group a layer is in, and how many layers a group holds)
                    var s = new StringBuilder();
                    for (int i = 0; i < design.layers.Count; i++)
                        s.Append(i == selected ? "*" : "").Append('>', Groups.Depth(design.layers, i)).Append(design.layers[i].Title)
                         .Append(design.layers[i].kind == Kind.Group ? " (" + design.layers[i].members + (design.layers[i].hidden ? ", hidden" : "")
                            + (design.layers[i].open ? "" : ", closed") + ")" : "")
                         .Append(string.IsNullOrEmpty(design.layers[i].ramp) ? "" : " [" + design.layers[i].ramp + "]").Append("; ");
                    return s.ToString();
                default: return said + " | painted " + (painted ?? "nothing") .Length + " | " + (design != null ? design.name + ", " + design.layers.Count + " layers" : "no design");
            }
        }

        static readonly string[] StyleWords = { "straight", "round", "both", "diamond", "around" };

        static float[] Floats(string text)
        {
            var got = new List<float>();
            foreach (string part in (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (float.TryParse(part, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) got.Add(v);
            return got.ToArray();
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
