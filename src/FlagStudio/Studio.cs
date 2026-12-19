// Flag Studio: the game's flags as pictures that can be changed while it runs, animated GIF flags, and a flag designer in the game.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Keystone;
using UnityEngine;

#if !DEV
[assembly: KSPAssembly("FlagStudio", 0, 1)]
[assembly: KSPAssemblyDependency("Keystone", 0, 11)]
#endif

namespace FlagStudio
{
    /// <summary>Puts the mod's page in Keystone's window as the game starts, so that it is there in every scene.</summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public sealed class StudioAtStart : MonoBehaviour
    {
        void Awake() { Studio.Setup(); Destroy(gameObject); }
    }

    /// <summary>
    /// The mod in each scene: hands what the watcher has read to the game (Live), moves the animated flags on (Moving), and draws
    /// the designer (Designer) and the small row of buttons beside the game's own list of flags.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public sealed class Studio : MonoBehaviour
    {
        public const string Version = "0.2.2";
        internal const string Name = "Flag Studio";

        internal static Mod mod;
        static Toggle on, gifs;
        static Slider speed, largest, memory;
        static Hotkey opener;

        /// <summary>The settings added after Fine(true) are fine details: on the page only in Keystone's Advanced view, until Fine(false).</summary>
        static void Fine(bool fine) { try { if (fine) Advanced(mod); else Simple(mod); } catch (Exception) { } }
        [MethodImpl(MethodImplOptions.NoInlining)] static void Advanced(Mod page) => page.Advanced();
        [MethodImpl(MethodImplOptions.NoInlining)] static void Simple(Mod page) => page.Simple();

        internal static bool Watching => on == null || on.Value;
        internal static bool Playing => gifs == null || gifs.Value;
        internal static float Speed => speed != null ? speed.Value : 1f;
        internal static int Largest => largest != null ? Mathf.RoundToInt(largest.Value) : 512;
        internal static long MostBytes => (long)((memory != null ? memory.Value : 96f) * 1048576f);

        public static void Setup()
        {
            if (mod != null && Kit.Find(Name) == mod) return;
            mod = Kit.Register(Name, Version,
                "Flags you can change while the game runs: save a picture into a flag folder and it is on the flag pole, your craft and the list of flags at once. GIFs there are flags that move. And a flag designer, in the game.");
            on = mod.Toggle("on", "Flags change as you save them", true,
                "Watch every folder named Flags, FlagsAgency or FlagsOrganization in GameData: a picture saved there (PNG, JPG or GIF), new or changed, is shown at once wherever that flag is, on the flag pole, on your craft, on the flags planted on other worlds and in the game's list of flags. Off: the flags are as the game loaded them when it started.");
            gifs = mod.Toggle("gifs", "Animated GIF flags", true,
                "A GIF in a flag folder is a flag that moves, wherever the flag is shown. A GIF and a picture with the same name: the GIF is the flag (and the picture again if the GIF is taken away). Off: they stand still on their first frame.");
            speed = mod.Slider("speed", "How fast they play", 1f, 0.25f, 4f, "x", 2,
                "1: as fast as the GIF says, as a web browser plays it. They stop while the game is paused.");
            opener = mod.Hotkey("designer", "Open the designer", KeyCode.None, true,
                "A key for the flag designer. The designer is also on this page, and in a row of buttons beside the game's own list of flags.");
            Fine(true);
            largest = mod.Slider("largest", "Largest side of a moving flag", 512f, 128f, 1024f, " px", 0,
                "A bigger GIF is made smaller as it is read, to this many points on its longest side. The game's own flags are 256 by 160.");
            memory = mod.Slider("memory", "Most memory one moving flag may take", 96f, 16f, 512f, " MB", 0,
                "On the graphics card, every frame of it together. A longer GIF is made smaller still, then has frames left out (each shown longer), to keep within this.");
            Fine(false);
        }

        static Studio here;

        // ---- pictures of a flag where the game shows it, for the tests: through a camera of the tests' own, from in front of it

        /// <summary>The largest thing drawn in this scene with a flag's texture (the flag pole's cloth, a part's flag), or null.</summary>
        static Renderer Showing(string url)
        {
            Texture2D texture = GameDatabase.Instance.GetTexture(url, false);
            if (texture == null) return null;
            Renderer best = null;
            float size = 0f;
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty("_MainTex") || m.mainTexture != texture) continue;
                    float s = r.bounds.size.magnitude;
                    if (s > size) { size = s; best = r; }
                    break;
                }
            }
            return best;
        }

        static Camera lens;
        static bool lensFromPlayer;
        static RenderTexture lensTarget;
        static Texture2D lensRead;

        static Texture2D Picture(Renderer r, int w, int h)
        {
            Bounds b = r.bounds;
            // (from the side the flag faces, by its mesh's normals: a part's flag is drawn on one side only; a cloth, on the flag pole,
            // from the side of the player's camera)
            Vector3 normal = Vector3.zero;
            Mesh mesh = r is SkinnedMeshRenderer skinned ? skinned.sharedMesh : r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
            if (mesh != null && mesh.isReadable) foreach (Vector3 n in mesh.normals) normal += n;
            normal = normal.sqrMagnitude > 1e-6f ? r.transform.TransformDirection(normal).normalized : r.transform.forward;
            Camera player = Camera.main;
            if (r is SkinnedMeshRenderer && player != null && Vector3.Dot(player.transform.position - b.center, normal) < 0f) normal = -normal;
            // ("lensfrom player": from where the player's camera is, whatever way the flag faces)
            if (lensFromPlayer && player != null && (player.transform.position - b.center).sqrMagnitude > 1e-4f) normal = (player.transform.position - b.center).normalized;
            if (lens == null)
            {
                lens = new GameObject("Flag Studio's test lens").AddComponent<Camera>();
                lens.enabled = false;
                UnityEngine.Object.DontDestroyOnLoad(lens.gameObject);
            }
            if (lensTarget == null || lensTarget.width != w || lensTarget.height != h)
            {
                if (lensTarget != null) lensTarget.Release();
                lensTarget = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                lensRead = new Texture2D(w, h, TextureFormat.RGB24, false);
            }
            float size = Mathf.Max(b.extents.magnitude, 0.05f);
            lens.fieldOfView = 30f;
            lens.aspect = (float)w / h;
            lens.nearClipPlane = Mathf.Max(0.005f, size * 0.05f);
            lens.farClipPlane = size * 400f;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color(0.42f, 0.47f, 0.52f);
            lens.cullingMask = 1 | (1 << 15) | (1 << 16) | (1 << 17) | (1 << 19) | (1 << r.gameObject.layer);
            lens.transform.position = b.center + normal * (size / Mathf.Tan(15f * Mathf.Deg2Rad) * 1.15f);
            // (the world's up: away from the middle of the world the flag is on, but in the buildings where craft are made)
            CelestialBody world = HighLogic.LoadedSceneIsEditor ? null : FlightGlobals.currentMainBody ?? FlightGlobals.GetHomeBody();
            lens.transform.LookAt(b.center, world != null ? (b.center - world.position).normalized : Vector3.up);
            lens.targetTexture = lensTarget;
            lens.Render();
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = lensTarget;
            lensRead.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            lensRead.Apply(false);
            RenderTexture.active = was;
            lens.targetTexture = null;
            return lensRead;
        }

        static System.Collections.IEnumerator Film(Renderer r, string folder, int frames)
        {
            System.IO.Directory.CreateDirectory(folder);
            var times = new System.Text.StringBuilder();
            float began = Time.unscaledTime;
            for (int i = 0; i < frames && r != null; i++)
            {
                yield return new WaitForEndOfFrame();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "f" + i.ToString("D5") + ".jpg"), Picture(r, 384, 240).EncodeToJPG(92));
                times.Append((Time.unscaledTime - began).ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append(' ')
                    .Append(Time.unscaledDeltaTime.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "times.txt"), times.ToString());
        }

        void Awake()
        {
            here = this;
            Setup();
            mod.Panel = Panel;
            mod.Status = Say;
            if (HighLogic.LoadedSceneIsEditor) Livery.Offer();
        }

        void OnDestroy()
        {
            if (here == this) here = null;
            if (mod != null && mod.Panel == Panel) mod.Panel = null;
            if (mod != null && mod.Status == Say) mod.Status = null;
            Designer.SceneEnds();
        }

        void Update()
        {
            Livery.Tick();
            if (GameDatabase.Instance == null || !GameDatabase.Instance.IsReady()) return;
            if (HighLogic.LoadedScene == GameScenes.LOADING || HighLogic.LoadedScene == GameScenes.LOADINGBUFFER) return;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            Live.Step();
            Moving.Step();
            if (opener != null && opener.Pressed) Designer.Toggle();
            Designer.Step();
            Spent(false, began);
        }

        void OnGUI()
        {
            if (HighLogic.LoadedScene == GameScenes.LOADING || HighLogic.LoadedScene == GameScenes.LOADINGBUFFER) return;
            // (Livery Studio's studio fills the screen while it is open, and takes every click, wheel and key left to it: this mod's
            // windows are drawn over it then, and given each event first, to keep what falls on them; a lower depth is nearer.
            // Without Livery Studio the depth is left alone, as it always was.)
            if (Livery.There) GUI.depth = Livery.Shown ? -500 : 0;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            Designer.Draw();
            Designer.Beside();
            Spent(true, began);
        }

        // ---- what it costs a frame, for the tests: the last 600 frames, the main thread's share (the watcher's thread and the
        // designer's painting are not on it)

        const int Frames = 600;
        static readonly double[] updates = new double[Frames], guis = new double[Frames];
        static int frameNow = -1;

        internal static void Spent(bool gui, long began)
        {
            int frame = Time.frameCount;
            int at = frame % Frames;
            if (frame != frameNow) { frameNow = frame; updates[at] = 0; guis[at] = 0; }
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (gui) guis[at] += ms; else updates[at] += ms;
        }

        static string Costs()
        {
            double sumU = 0, sumG = 0, worstU = 0, worstG = 0, worstBoth = 0;
            int now = Time.frameCount % Frames, n = 0;
            for (int i = 0; i < Frames; i++)
            {
                if (i == now) continue;
                n++;
                sumU += updates[i]; sumG += guis[i];
                worstU = Math.Max(worstU, updates[i]); worstG = Math.Max(worstG, guis[i]);
                worstBoth = Math.Max(worstBoth, updates[i] + guis[i]);
            }
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "last {0} frames: Update mean {1:F3} ms, worst {2:F3}; OnGUI mean {3:F3} ms, worst {4:F3}; both worst {5:F3}",
                n, sumU / n, worstU, sumG / n, worstG, worstBoth);
        }

        /// <summary>
        /// For the tests through the AI Bridge (dev_call FlagStudio.Studio Probe ARG): "" (what it is doing), "costs" (what it costs a
        /// frame), "has URL" (a flag's texture), "flags" (how many flags the game has), "agency URL" (the agency's flag set, as the
        /// game's list of flags sets it), "open", "close" (the designer), "design ..." (the designer's own: see Designer.Test),
        /// "livery" (what is known of Livery Studio).
        /// </summary>
        public static string Probe(string arg)
        {
            string[] w = (arg ?? "").Trim().Split(new[] { ' ' }, 2);
            string what = w[0].ToLowerInvariant(), rest = w.Length > 1 ? w[1].Trim() : "";
            switch (what)
            {
                case "lensfrom": lensFromPlayer = rest == "player"; return "the test lens looks from " + (lensFromPlayer ? "the player's camera" : "the side the flag faces");
                case "costs": return Costs();
                case "look":
                case "film":
                    // ("look URL PATH": a picture of the flag where it is shown, from in front of it; "film URL FOLDER FRAMES": one a
                    // frame, f00000.jpg on, with times.txt, as the motion tool takes them. The url may have spaces in it, as a flag's
                    // name may: the path, and the count of frames, are the last words.)
                    var p = new List<string>(rest.Split(' '));
                    int frames = 90;
                    if (what == "film" && p.Count > 2 && int.TryParse(p[p.Count - 1], out frames)) p.RemoveAt(p.Count - 1);
                    if (p.Count < 2) return what + " URL PATH" + (what == "film" ? " FRAMES" : "");
                    string to = p[p.Count - 1];
                    string url = string.Join(" ", p.GetRange(0, p.Count - 1).ToArray());
                    Renderer shown = Showing(url);
                    if (shown == null) return "nothing shows " + url + " here";
                    if (what == "look")
                    {
                        System.IO.File.WriteAllBytes(to, Picture(shown, 640, 400).EncodeToPNG());
                        return "a picture of " + url + " on " + shown.name + " (" + shown.GetType().Name + ") in " + to;
                    }
                    if (here == null) return "no scene";
                    here.StartCoroutine(Film(shown, to, Mathf.Clamp(frames, 2, 2000)));
                    return "filming " + frames + " frames of " + url + " on " + shown.name + " into " + to;
                case "open": if (!Designer.Open) Designer.Toggle(); return "the designer is open";
                case "close": if (Designer.Open) Designer.Toggle(); return "the designer is closed";
                case "design": return Designer.Test(rest);
                case "livery": return Livery.Describe();
                case "agency":
                    if (HighLogic.CurrentGame == null) return "no game";
                    HighLogic.CurrentGame.flagURL = rest;
                    GameEvents.onFlagSelect.Fire(rest);
                    return "the agency's flag is " + rest;
                case "has":
                    GameDatabase.TextureInfo info = GameDatabase.Instance.GetTextureInfo(rest);
                    if (info == null || info.texture == null) return "no texture " + rest;
                    Texture2D t = info.texture;
                    return rest + ": " + t.width + " by " + t.height + ", " + t.format + ", " + t.mipmapCount + " mips" + (Moving.Plays(rest) ? ", moving" : "");
                case "flags":
                    int count = 0;
                    var ours = new System.Text.StringBuilder();
                    foreach (GameDatabase.TextureInfo one in GameDatabase.Instance.databaseTexture)
                    {
                        if (one == null || one.name == null) continue;
                        string folder = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(one.name.Replace('/', System.IO.Path.DirectorySeparatorChar)) ?? "");
                        if (!Live.IsFlagFolder(folder)) continue;
                        count++;
                        if (one.name.StartsWith("FlagStudio/", StringComparison.OrdinalIgnoreCase)) ours.Append(one.name).Append("; ");
                    }
                    return count + " flags; Flag Studio's: " + ours;
                default:
                    return HighLogic.LoadedScene + "; designer " + (Designer.Open ? "open" : "closed") + "; " + Live.Describe() + " " + Moving.Describe()
                        + (HighLogic.CurrentGame != null ? "; agency flag " + HighLogic.CurrentGame.flagURL : "");
            }
        }

        // ---- the mod's page in Keystone's window

        static string said = "";
        static float sayAt = -1f;

        /// <summary>The words on the mod's line in the list of mods (kept for a second at a time: asked once a frame).</summary>
        static string Say()
        {
            if (Time.unscaledTime < sayAt) return said;
            sayAt = Time.unscaledTime + 1f;
            int moving = Moving.Count;
            string text = moving == 1 ? "1 flag moving" : moving > 1 ? moving + " flags moving" : "";
            int changed = Live.Reloaded + Live.Added;
            if (changed > 0) text += (text.Length > 0 ? "; " : "") + changed + (changed == 1 ? " flag changed" : " flags changed") + " since the game started";
            if (!Watching) text = text.Length > 0 ? text + "; not watching" : "not watching the flag folders";
            return said = text;
        }

        static void Panel()
        {
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Designer.Open ? "Close the flag designer" : "Open the flag designer", GUILayout.Width(200f))) Designer.Toggle();
            if (GUILayout.Button("Read every flag again", GUILayout.Width(170f))) Live.Again();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label(Live.Describe(), Host.Small);
            string moving = Moving.Describe();
            if (moving.Length > 0) GUILayout.Label(moving, Host.Small);
            if (Livery.There)
                GUILayout.Label("Livery Studio is installed too: in the VAB and SPH its Image and stamp tool has a Flag Studio button,"
                    + " which opens the designer to make a picture for the craft.", Host.Small);
        }
    }
}
