using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// The animated flags, played. Each keeps the one texture the game knows the flag by (so that everything showing the flag, the
    /// pole, the craft, the flags planted on other worlds, shows it moving with nothing else done), and each of its frames as a
    /// texture of its own on the graphics card: a frame is shown by copying it over that one there, which costs next to nothing.
    /// The frames are put on the graphics card a few at a time (3 ms a frame at most), the first at once. They play by the clock,
    /// not by the game's time: as fast in time warp, and stopped while the game is paused.
    /// </summary>
    static class Moving
    {
        sealed class Flag
        {
            public string url;
            public Texture2D shown;          // the game's texture for the flag
            public Texture2D[] frames;       // on the graphics card
            public List<byte[]> raw;         // what is still to go there (all of it, kept, where textures cannot be copied there)
            public int[] delays;             // milliseconds
            public int total, made, at;
            public float into;               // milliseconds into the frame shown
            public long bytes;
        }

        static readonly Dictionary<string, Flag> byUrl = new Dictionary<string, Flag>(StringComparer.OrdinalIgnoreCase);
        static readonly List<Flag> flags = new List<Flag>();
        static int copies;                   // (whether the graphics card copies textures: 0 not asked yet, 1 it does, -1 not)

        internal static int Count => flags.Count;

        static bool Copies
        {
            get
            {
                if (copies == 0) copies = (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) != 0 ? 1 : -1;
                return copies > 0;
            }
        }

        /// <summary>A GIF read, played as the flag; its first frame shown at once. Gives back the texture showing it: the game's own one, where it could be used.</summary>
        internal static Texture2D Play(string url, Gif gif, Texture2D existing)
        {
            Stop(url);
            Texture2D shown = existing;
            bool fits = false;
            if (shown != null)
            {
                try { fits = shown.Resize(gif.width, gif.height, TextureFormat.RGBA32, true); }
                catch (Exception) { fits = false; }
            }
            if (!fits) shown = new Texture2D(gif.width, gif.height, TextureFormat.RGBA32, true) { name = url };
            shown.LoadRawTextureData(gif.frames[0]);
            shown.Apply(false, false);
            var flag = new Flag { url = url, shown = shown, frames = new Texture2D[gif.frames.Count], raw = gif.frames, delays = gif.delays.ToArray(), bytes = gif.Bytes };
            foreach (int d in flag.delays) flag.total += d;
            byUrl[url] = flag;
            flags.Add(flag);
            return shown;
        }

        /// <summary>The flag no longer played (a picture in its place): its frames let go. The texture the game knows it by stays.</summary>
        internal static void Stop(string url)
        {
            if (!byUrl.TryGetValue(url, out Flag flag)) return;
            byUrl.Remove(url);
            flags.Remove(flag);
            foreach (Texture2D frame in flag.frames) if (frame != null) UnityEngine.Object.Destroy(frame);
        }

        internal static bool Plays(string url) => byUrl.ContainsKey(url);

        /// <summary>Once a frame: a few more frames onto the graphics card, and each flag on to the frame it should be showing now.</summary>
        internal static void Step()
        {
            if (flags.Count == 0) return;
            float until = Time.realtimeSinceStartup + 0.003f;
            for (int f = 0; f < flags.Count; f++)
            {
                Flag flag = flags[f];
                if (flag.shown == null) { Stop(flag.url); f--; continue; }      // (taken away by something else)
                while (flag.made < flag.frames.Length && Time.realtimeSinceStartup < until)
                {
                    if (Copies)
                    {
                        var frame = new Texture2D(flag.shown.width, flag.shown.height, TextureFormat.RGBA32, true) { name = flag.url + " " + flag.made };
                        frame.LoadRawTextureData(flag.raw[flag.made]);
                        frame.Apply(false, true);                 // (onto the graphics card, and its copy here let go)
                        flag.frames[flag.made] = frame;
                        flag.raw[flag.made] = null;
                    }
                    flag.made++;
                }
            }
            bool on = Studio.Playing;
            if (on && Time.timeScale <= 0f) return;                // (paused: each stays where it is)
            float step = Time.unscaledDeltaTime * 1000f * Studio.Speed;
            for (int f = 0; f < flags.Count; f++)
            {
                Flag flag = flags[f];
                if (flag.made < flag.frames.Length || flag.frames.Length < 2 || flag.total <= 0) continue;
                if (!on)
                {
                    // (GIFs turned off: each on its first frame)
                    if (flag.at != 0) Show(flag, 0);
                    flag.into = 0f;
                    continue;
                }
                flag.into += step;
                if (flag.into >= flag.total) flag.into %= flag.total;
                int was = flag.at;
                while (flag.into >= flag.delays[flag.at])
                {
                    flag.into -= flag.delays[flag.at];
                    flag.at = (flag.at + 1) % flag.delays.Length;
                }
                if (flag.at != was) Show(flag, flag.at);
            }
        }

        static void Show(Flag flag, int i)
        {
            flag.at = i;
            if (Copies)
            {
                if (flag.frames[i] != null) Graphics.CopyTexture(flag.frames[i], flag.shown);
            }
            else if (flag.raw[i] != null)
            {
                flag.shown.LoadRawTextureData(flag.raw[i]);
                flag.shown.Apply(false, false);
            }
        }

        internal static string Describe()
        {
            if (flags.Count == 0) return "";
            long bytes = 0;
            int frames = 0;
            foreach (Flag flag in flags) { bytes += flag.bytes; frames += flag.frames.Length; }
            var say = new StringBuilder();
            say.Append(flags.Count == 1 ? "1 flag moving: " : flags.Count + " flags moving: ");
            for (int i = 0; i < flags.Count && i < 6; i++) say.Append(i > 0 ? ", " : "").Append(flags[i].url);
            if (flags.Count > 6) say.Append(", …");
            say.Append(". ").Append(frames).Append(" frames, ").Append((bytes / 1048576.0).ToString("F0")).Append(" MB on the graphics card.");
            return say.ToString();
        }
    }
}
