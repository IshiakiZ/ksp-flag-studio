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
    /// The flag folders, watched while the game runs: every folder named Flags, FlagsAgency or FlagsOrganization in GameData (as the
    /// game's list of flags has them; not in a PluginData folder, which the game does not load from). A picture there (PNG or JPG)
    /// that is new or changed is read again and put into the game's own texture for that flag, the same one, so that everything
    /// already showing it (the flag pole, the craft's flags, the flags planted on other worlds) shows the new picture at once; a new
    /// one is added to the game's list of textures, so that the list of flags has it the next time it is opened. A GIF is read here
    /// (GifReader) and played (Moving).
    ///
    /// The folders are looked through on a thread of the mod's own, once a second (and the folders themselves found again every 20
    /// seconds); a file is read once it has stayed the same for a moment, so that one being written is not read half done. What the
    /// game itself loaded as it started is left alone, unless it has changed since.
    /// </summary>
    static class Live
    {
        /// <summary>A file read by the watcher, for the game's own thread to put in place.</summary>
        sealed class Found
        {
            public string url, path;
            public byte[] bytes;        // a PNG or a JPG, as it is in the file (the game reads those itself)
            public Gif gif;             // a GIF, read here
            public string failed;
        }

        // ---- between the watcher and the game's thread
        static readonly object gate = new object();
        static readonly Queue<Found> found = new Queue<Found>();
        static Thread watcher;
        static volatile int generation;
        static volatile bool again;
        static long beat;                                   // (when the game's thread was last here, in ticks: the watcher stops without it)
        static string gameData;
        static DateTime began;                              // (when the game started)
        static HashSet<string> loaded;                      // the textures the game had loaded itself when the watching began
        static float restartAt;

        // ---- the watcher's own
        sealed class Seen { public string url; public long size; public DateTime written, steadySince; public bool waiting, gif, hidden; public int tries; }
        static readonly Dictionary<string, Seen> seen = new Dictionary<string, Seen>(StringComparer.OrdinalIgnoreCase);
        static readonly TimeSpan Settle = TimeSpan.FromSeconds(0.5);
        static volatile int folderCount, fileCount;

        // ---- counts, for the mod's page
        internal static int Reloaded, Added, Failed;
        static string lastChanged = "", lastFailed = "";

        /// <summary>Once a frame, on the game's thread: the watcher kept going (or stopped), and what it has read put in place.</summary>
        internal static void Step()
        {
            Interlocked.Exchange(ref beat, DateTime.UtcNow.Ticks);
            if (Studio.Watching) Begin();
            else if (watcher != null) { generation++; watcher = null; }
            Use();
        }

        /// <summary>Read every flag file again (the button on the mod's page): after a change to how GIFs are read, say.</summary>
        internal static void Again()
        {
            again = true;
            if (!Studio.Watching) Kit.Log(Studio.Name, "not watching the flag folders: turn that on to read them again");
        }

        static void Begin()
        {
            if (watcher != null && watcher.IsAlive) return;
            if (Time.realtimeSinceStartup < restartAt) return;
            if (gameData == null)
            {
                gameData = Path.GetFullPath(Path.Combine(KSPUtil.ApplicationRootPath, "GameData"));
                if (!gameData.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)) gameData += Path.DirectorySeparatorChar;
                began = DateTime.UtcNow.AddSeconds(-Time.realtimeSinceStartup);
            }
            if (loaded == null)
            {
                loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (GameDatabase.TextureInfo info in GameDatabase.Instance.databaseTexture)
                    if (info != null && info.name != null) loaded.Add(info.name);
            }
            // (once in ten seconds at most: a watcher that stops at once, over and over, would otherwise be started in every frame)
            restartAt = Time.realtimeSinceStartup + 10f;
            int mine = ++generation;
            watcher = new Thread(() => Watch(mine)) { IsBackground = true, Name = "Flag Studio", Priority = System.Threading.ThreadPriority.BelowNormal };
            watcher.Start();
        }

        // ---- the watcher

        static void Watch(int mine)
        {
            List<string> folders = null;
            DateTime foldersAt = DateTime.MinValue;
            try
            {
                while (generation == mine)
                {
                    DateTime now = DateTime.UtcNow;
                    // (the game's thread has not been here for ten seconds: the game is shut, or a new copy of the mod has taken this one's place)
                    if (now.Ticks - Interlocked.Read(ref beat) > TimeSpan.TicksPerSecond * 10) break;
                    bool all = again;
                    if (all) again = false;
                    if (folders == null || all || now >= foldersAt)
                    {
                        folders = Folders();
                        foldersAt = now.AddSeconds(20);
                    }
                    DateTime due;
                    lock (seen) due = Look(folders, now, all);
                    // (a second to the next look, or less where a file seen changing will have settled before then: it is read as soon as it has)
                    for (int n = 0; n < 8 && generation == mine && !again && DateTime.UtcNow < due; n++) Thread.Sleep(125);
                }
            }
            catch (ThreadAbortException) { }
            catch (Exception ex) { Kit.Log(Studio.Name, "stopped watching the flag folders: " + ex); }
        }

        /// <summary>Every folder in GameData whose name says it holds flags (not in a PluginData folder: the game does not load those).</summary>
        static List<string> Folders()
        {
            var list = new List<string>();
            Walk(gameData, 0, list);
            folderCount = list.Count;
            return list;
        }

        static void Walk(string folder, int depth, List<string> list)
        {
            string[] under;
            try { under = Directory.GetDirectories(folder); }
            catch (Exception) { return; }
            foreach (string sub in under)
            {
                string name = Path.GetFileName(sub);
                if (string.Equals(name, "PluginData", StringComparison.OrdinalIgnoreCase)) continue;
                if (IsFlagFolder(name)) list.Add(sub);
                // (ten deep at most: a folder that is a link to one above it would go on for ever)
                if (depth < 10) Walk(sub, depth + 1, list);
            }
        }

        internal static bool IsFlagFolder(string name) =>
            string.Equals(name, "Flags", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "FlagsAgency", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "FlagsOrganization", StringComparison.OrdinalIgnoreCase);

        static bool IsPicture(string kind) => kind == ".png" || kind == ".jpg" || kind == ".jpeg";

        sealed class File1 { public string path, url; public long size; public DateTime written; public bool gif; }

        /// <summary>One look through the flag folders: what is new or changed since the last, read once it has settled. Back: when the
        /// first file still settling will have settled (never, if none is).</summary>
        static DateTime Look(List<string> folders, DateTime now, bool all)
        {
            DateTime due = DateTime.MaxValue;
            // (at the very first look the files the game loaded itself as it started are left as they are, if they have not changed since)
            bool first = seen.Count == 0;
            lock (gate)
            {
                foreach (KeyValuePair<string, Seen> one in wrote) seen[one.Key] = one.Value;
                wrote.Clear();
            }
            var files = new List<File1>();
            var gifs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in folders)
            {
                string[] names;
                try { names = Directory.GetFiles(folder); }
                catch (Exception) { continue; }
                foreach (string path in names)
                {
                    string kind = Path.GetExtension(path).ToLowerInvariant();
                    bool gif = kind == ".gif";
                    if (!gif && !IsPicture(kind)) continue;
                    var info = new FileInfo(path);
                    var one = new File1 { path = path, gif = gif };
                    try { one.size = info.Length; one.written = info.LastWriteTimeUtc; }
                    catch (Exception) { continue; }
                    if (!path.StartsWith(gameData, StringComparison.OrdinalIgnoreCase)) continue;
                    string within = path.Substring(gameData.Length).Replace('\\', '/');
                    one.url = within.Substring(0, within.Length - kind.Length);
                    files.Add(one);
                    if (gif) gifs.Add(one.url);
                }
            }
            fileCount = files.Count;

            var here = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (File1 one in files)
            {
                here.Add(one.path);
                if (!seen.TryGetValue(one.path, out Seen s))
                {
                    s = new Seen { url = one.url, size = one.size, written = one.written, gif = one.gif, steadySince = now };
                    s.waiting = !(first && !one.gif && one.written <= began && loaded.Contains(one.url));
                    if (first) s.steadySince = DateTime.MinValue;
                    seen[one.path] = s;
                }
                else if (s.size != one.size || s.written != one.written)
                {
                    s.size = one.size; s.written = one.written; s.steadySince = now; s.waiting = true; s.tries = 0;
                }
                else if (all) { s.waiting = true; s.tries = 0; }

                // A picture with a GIF of the same name beside it: the GIF is the flag. Once the GIF has gone the picture is again.
                if (!one.gif && gifs.Contains(one.url)) { s.hidden = true; continue; }
                if (s.hidden) { s.hidden = false; s.waiting = true; s.tries = 0; s.steadySince = DateTime.MinValue; }

                if (s.waiting && now - s.steadySince >= Settle && Take(one, s)) s.waiting = false;
                else if (s.waiting && s.steadySince + Settle > now && s.steadySince + Settle < due) due = s.steadySince + Settle;
            }
            // (files that have gone are forgotten: one put back is new again)
            if (here.Count < seen.Count)
            {
                var gone = new List<string>();
                foreach (string path in seen.Keys) if (!here.Contains(path)) gone.Add(path);
                foreach (string path in gone) seen.Remove(path);
            }
            return due;
        }

        /// <summary>Read one file. False: not now (it is being written, say), at the next look.</summary>
        static bool Take(File1 one, Seen s)
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(one.path); }
            catch (Exception) { return ++s.tries >= 30 ? Give(one, "could not be read") : false; }
            var read = new Found { url = one.url, path = one.path };
            if (one.gif)
            {
                try { read.gif = GifReader.Read(bytes, Studio.Largest, Studio.MostBytes); }
                catch (Exception ex) { read.failed = ex.Message; }
            }
            else if (Whole(bytes)) read.bytes = bytes;
            // (not all there: a file still being written that stopped growing for a moment. Read again at the next look, five times.)
            else return ++s.tries >= 5 ? Give(one, "is not a whole PNG or JPG") : false;
            lock (gate) found.Enqueue(read);
            return true;
        }

        static bool Give(File1 one, string why)
        {
            lock (gate) found.Enqueue(new Found { url = one.url, path = one.path, failed = why });
            return true;
        }

        /// <summary>Whether a file is a whole PNG or JPG: its beginning and its end where they should be (the game turns a picture it cannot read into a red question mark).</summary>
        static bool Whole(byte[] b)
        {
            int n = b.Length;
            if (n > 20 && b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G')
                return b[n - 8] == 'I' && b[n - 7] == 'E' && b[n - 6] == 'N' && b[n - 5] == 'D';
            if (n > 4 && b[0] == 0xFF && b[1] == 0xD8)
            {
                // (the end of a JPG: some programs put a little more after it)
                for (int i = n - 2; i >= Math.Max(2, n - 4096); i--)
                    if (b[i] == 0xFF && b[i + 1] == 0xD9) return true;
                return false;
            }
            return false;
        }

        // ---- on the game's thread

        static void Use()
        {
            float until = Time.realtimeSinceStartup + 0.005f;
            for (;;)
            {
                Found one;
                lock (gate)
                {
                    if (found.Count == 0) return;
                    one = found.Dequeue();
                }
                try { Put(one); }
                catch (Exception ex)
                {
                    Failed++;
                    lastFailed = one.url + ": " + ex.Message;
                    Kit.Log(Studio.Name, "could not use " + one.path + ": " + ex);
                }
                if (Time.realtimeSinceStartup > until) return;
            }
        }

        static void Put(Found one)
        {
            if (one.failed != null)
            {
                Failed++;
                lastFailed = Path.GetFileName(one.path) + " " + one.failed;
                Kit.Log(Studio.Name, one.path + ": " + one.failed);
                return;
            }
            GameDatabase.TextureInfo info = GameDatabase.Instance.GetTextureInfo(one.url);
            Texture2D now = info != null ? info.texture : null;
            if (one.gif != null)
            {
                Texture2D shown = Moving.Play(one.url, one.gif, now);
                if (info == null) { Add(one, shown); Added++; }
                else { if (info.texture != shown) info.texture = shown; Reloaded++; }
                Kit.Log(Studio.Name, one.url + ": a GIF of " + one.gif.frames.Count + " frames at " + one.gif.width + " by " + one.gif.height +
                    (one.gif.frames.Count != one.gif.fromFrames || one.gif.width != one.gif.fromWidth ? " (from " + one.gif.fromFrames + " at " + one.gif.fromWidth + " by " + one.gif.fromHeight + ")" : "") +
                    (one.gif.cut ? ", the file ending early" : ""));
            }
            else
            {
                Moving.Stop(one.url);
                if (now != null)
                {
                    if (!Load(now, one.bytes))
                    {
                        Failed++;
                        lastFailed = Path.GetFileName(one.path) + " could not be read";
                        Kit.Log(Studio.Name, one.path + " could not be read as a picture");
                        return;
                    }
                    Reloaded++;
                }
                else
                {
                    var made = new Texture2D(2, 2, TextureFormat.ARGB32, true);
                    if (!Load(made, one.bytes))
                    {
                        UnityEngine.Object.Destroy(made);
                        Failed++;
                        lastFailed = Path.GetFileName(one.path) + " could not be read";
                        Kit.Log(Studio.Name, one.path + " could not be read as a picture");
                        return;
                    }
                    Add(one, made);
                    Added++;
                    now = made;
                }
                Kit.Log(Studio.Name, one.url + (info != null ? " changed" : " added") + ", " + now.width + " by " + now.height);
            }
            lastChanged = one.url;
            Designer.FlagsChanged();
        }

        /// <summary>A picture's file into a texture, as the game itself loads a flag: then made smaller on the graphics card where its sides allow (by fours).</summary>
        internal static bool Load(Texture2D texture, byte[] bytes)
        {
            if (!texture.LoadImage(bytes, false)) return false;
            if (texture.width % 4 == 0 && texture.height % 4 == 0) texture.Compress(true);
            texture.Apply(true);
            return true;
        }

        /// <summary>A texture into the game's list of textures, under the flag's name, as the game would have put it there had it been there as the game started.</summary>
        static void Add(Found one, Texture2D texture) => Add(one.url, one.path, texture);

        internal static void Add(string url, string path, Texture2D texture)
        {
            texture.name = url;
            UrlDir.UrlFile file = null;
            try
            {
                int slash = url.LastIndexOf('/');
                UrlDir folder = slash > 0 ? GameDatabase.Instance.root.GetDirectory(url.Substring(0, slash)) : null;
                if (folder != null) file = new UrlDir.UrlFile(folder, new FileInfo(path));
            }
            catch (Exception) { }
            var info = new GameDatabase.TextureInfo(file, texture, false, true, false) { name = url };
            GameDatabase.Instance.databaseTexture.Add(info);
        }

        /// <summary>
        /// A file this mod has written itself (the designer's), and already put in place: not to be read again by the watcher as a
        /// change. (Handed to it to take at its next look: it may be in the middle of reading a long GIF, which the game is not to wait for.)
        /// </summary>
        internal static void Wrote(string path, string url)
        {
            try
            {
                var info = new FileInfo(path);
                lock (gate) wrote.Add(new KeyValuePair<string, Seen>(path, new Seen { url = url, size = info.Length, written = info.LastWriteTimeUtc, steadySince = DateTime.MinValue }));
            }
            catch (Exception) { }
        }

        static readonly List<KeyValuePair<string, Seen>> wrote = new List<KeyValuePair<string, Seen>>();

        internal static string GameData
        {
            get
            {
                if (gameData == null)
                {
                    gameData = Path.GetFullPath(Path.Combine(KSPUtil.ApplicationRootPath, "GameData"));
                    if (!gameData.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)) gameData += Path.DirectorySeparatorChar;
                    began = DateTime.UtcNow.AddSeconds(-Time.realtimeSinceStartup);
                }
                return gameData;
            }
        }

        /// <summary>A few lines for the mod's page.</summary>
        internal static string Describe()
        {
            var say = new StringBuilder();
            if (!Studio.Watching) say.Append("Not watching the flag folders.");
            else if (folderCount == 0) say.Append("Looking for the flag folders…");
            else say.Append("Watching ").Append(folderCount).Append(folderCount == 1 ? " flag folder (" : " flag folders (").Append(fileCount).Append(fileCount == 1 ? " picture)." : " pictures).");
            if (Reloaded + Added > 0)
                say.Append(" Since the game started: ").Append(Reloaded).Append(" changed, ").Append(Added).Append(" new. The last: ").Append(lastChanged).Append('.');
            if (Failed > 0) say.Append("\n<color=#ffb060>").Append(Failed == 1 ? "One file" : Failed + " files").Append(" could not be used, the last: ").Append(lastFailed).Append(".</color>");
            return say.ToString();
        }
    }
}
