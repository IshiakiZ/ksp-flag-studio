using System;
using System.Reflection;
using Keystone;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// Livery Studio (SoySauce's paint program for craft in the VAB and SPH), when it is installed too. A "Flag Studio" button beside
    /// its "Choose image..." opens the designer, and the designer's "Place with Livery Studio" hands the flag over as a picture,
    /// which waits there for a click on the craft, as a picture chosen from a file does. Found through the hook Livery Studio keeps
    /// for other mods (LiveryStudio.StudioApi, from its 1.0.3; MODDING.md in its repository), by reflection: neither mod needs the
    /// other, nothing of Livery Studio's is shipped here, and a livery keeps the picture when Flag Studio is gone. Nothing is
    /// saved by the hand-over and no flag changes.
    /// </summary>
    static class Livery
    {
        const string Id = "FlagStudio";
        const string Label = "Flag Studio";
        const string Tip = "Make a flag or a picture in Flag Studio's designer, then place it on the craft";

        static bool looked;
        static PropertyInfo studioOpen;
        static Func<bool> isOpen;
        static MethodInfo addSource, offerImage;
        static int version;
        static bool offered;
        static string trouble = "";

        /// <summary>Livery Studio's studio on the screen this frame (read once a frame, in Tick).</summary>
        internal static bool Shown { get; private set; }

        /// <summary>Livery Studio's hook found (it is installed, at 1.0.3 or later).</summary>
        internal static bool There => Find();

        static bool Find()
        {
            if (looked) return offerImage != null;
            looked = true;
            try
            {
                // (looked for among the assemblies the game loaded, not by Type.GetType's assembly-qualified name: without Livery
                // Studio that has KSP's add-on binder write "Cannot resolve assembly: LiveryStudio" in the log, twice; seen 2026-12-15)
                Type api = null;
                foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                    if (a != null && a.assembly != null && (a.name == "LiveryStudio" || a.assembly.GetName().Name == "LiveryStudio"))
                    {
                        api = a.assembly.GetType("LiveryStudio.StudioApi", false);
                        if (api != null) break;
                    }
                if (api == null) return false;   // (not installed, or older than its hook)
                const BindingFlags Pub = BindingFlags.Public | BindingFlags.Static;
                FieldInfo v = api.GetField("Version", Pub);
                version = v != null && v.IsLiteral && v.FieldType == typeof(int) ? (int)v.GetRawConstantValue() : 0;
                studioOpen = api.GetProperty("StudioOpen", Pub);
                addSource = api.GetMethod("AddImageSource", Pub, null, new[] { typeof(string), typeof(string), typeof(string), typeof(Action) }, null);
                offerImage = api.GetMethod("OfferImage", Pub, null, new[] { typeof(byte[]), typeof(string), typeof(string).MakeByRefType() }, null);
                if (version < 1 || studioOpen == null || studioOpen.PropertyType != typeof(bool) || addSource == null || offerImage == null
                    || offerImage.ReturnType != typeof(bool))
                {
                    trouble = "Livery Studio's hook is not as expected (its version " + version + ")";
                    Kit.Log(Studio.Name, trouble + ": left alone");
                    studioOpen = null; addSource = null; offerImage = null;
                    return false;
                }
                // (read each frame: a delegate, which neither boxes the answer nor goes through reflection's invoke)
                isOpen = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), studioOpen.GetGetMethod());
                Kit.Log(Studio.Name, "Livery Studio found (its hook's version " + version + ")");
                return true;
            }
            catch (Exception ex)
            {
                trouble = "Livery Studio's hook could not be read: " + ex.Message;
                Kit.Log(Studio.Name, trouble);
                studioOpen = null; isOpen = null; addSource = null; offerImage = null;
                return false;
            }
        }

        /// <summary>In the VAB and SPH: the button put beside Livery Studio's "Choose image..." (the same id again replaces it, so
        /// this is safe at every visit).</summary>
        internal static void Offer()
        {
            if (!HighLogic.LoadedSceneIsEditor || !Find()) return;
            try
            {
                addSource.Invoke(null, new object[] { Id, Label, Tip, (Action)Pressed });
                if (!offered) Kit.Log(Studio.Name, "the button put in Livery Studio");
                offered = true;
            }
            catch (Exception ex)
            {
                trouble = "the button could not be put in Livery Studio: " + Inner(ex).Message;
                Kit.Log(Studio.Name, trouble);
            }
        }

        /// <summary>The button pressed, in Livery Studio: the designer opened over its studio (left open if it is).</summary>
        static void Pressed()
        {
            if (!Designer.Open) Designer.Toggle();
            Designer.FromLivery();
        }

        /// <summary>Once a frame: whether Livery Studio's studio is on the screen.</summary>
        internal static void Tick()
        {
            bool shown = false;
            if (isOpen != null && HighLogic.LoadedSceneIsEditor)
            {
                try { shown = isOpen(); }
                catch (Exception) { shown = false; }
            }
            Shown = shown;
        }

        /// <summary>A picture (PNG) handed to Livery Studio, to wait for a click on the craft there; false and why, if it is not
        /// taken (Livery Studio's own words: not open, busy, not a picture).</summary>
        internal static bool Hand(byte[] png, string name, out string error)
        {
            error = null;
            if (!Find()) { error = "Livery Studio isn't installed (1.0.3 or later is needed)."; return false; }
            try
            {
                var arguments = new object[] { png, name, null };
                bool taken = (bool)offerImage.Invoke(null, arguments);
                error = arguments[2] as string;
                if (!taken && string.IsNullOrEmpty(error)) error = "Livery Studio didn't take it.";
                return taken;
            }
            catch (Exception ex)
            {
                error = "Livery Studio could not take it: " + Inner(ex).Message;
                Kit.Log(Studio.Name, error);
                return false;
            }
        }

        static Exception Inner(Exception ex) => ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;

        /// <summary>For the tests: what is known of Livery Studio.</summary>
        internal static string Describe()
        {
            if (!Find()) return "Livery Studio: not found" + (trouble.Length > 0 ? " (" + trouble + ")" : "");
            return "Livery Studio: hook version " + version + ", the button " + (offered ? "put in" : "not put in")
                + ", its studio " + (Shown ? "open" : "closed") + (trouble.Length > 0 ? "; " + trouble : "");
        }
    }
}
