using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FlagStudio
{
    /// <summary>
    /// Clicks on this mod's windows kept from the game's own buttons under them. The windows are drawn by Unity's immediate
    /// interface (OnGUI), which the game's own interface (its lists, buttons and toggles: Unity's UI, with an event system of its
    /// own) knows nothing of: worked by hand (2026-12-07), a click on the designer went on through it to the game's list of flags
    /// behind it (its Cancel pressed, its list scrolled by a drag on the preview) and to the buildings' buttons (a centre-of-lift
    /// marker turned on by a click in the name field). The game's input locks stop the game's own controls (the craft, the camera,
    /// the list of parts), not those. So a rectangle of the UI's own, which draws nothing, is put where each window is, on a canvas
    /// over all of the game's, every frame: the UI's clicks, its wheel and its pointer stop at it. It is taken away as soon as it
    /// is not put again (a frame later at most, whatever happens to the scene).
    /// </summary>
    static class Blocker
    {
        static GameObject canvas;
        static readonly List<GameObject> pads = new List<GameObject>();
        static int used, putAt = -10;

        internal static void Begin() => used = 0;

        /// <summary>A rectangle of the screen, in pixels from its top left, kept from the game's interface this frame.</summary>
        internal static void Cover(Rect r)
        {
            if (r.width < 1f || r.height < 1f) return;
            if (canvas == null) Make();
            if (used == pads.Count) pads.Add(Pad());
            GameObject pad = pads[used++];
            var rt = (RectTransform)pad.transform;
            rt.anchoredPosition = new Vector2(r.x, Screen.height - r.yMax);
            rt.sizeDelta = new Vector2(r.width, r.height);
            if (!pad.activeSelf) pad.SetActive(true);
        }

        /// <summary>The rectangles not put again this frame taken away.</summary>
        internal static void End()
        {
            putAt = Time.frameCount;
            Hide(used);
        }

        internal static void Clear()
        {
            used = 0;
            End();
        }

        static void Hide(int from)
        {
            for (int i = from; i < pads.Count; i++)
                if (pads[i] != null && pads[i].activeSelf) pads[i].SetActive(false);
        }

        /// <summary>For the tests: the rectangles kept (in pixels from the bottom left), whether the UI finds the pointer over itself, and
        /// the game's controls under them (Check).</summary>
        internal static string Said()
        {
            var s = new StringBuilder();
            int on = 0;
            foreach (GameObject pad in pads)
            {
                if (pad == null || !pad.activeSelf) continue;
                on++;
                var rt = (RectTransform)pad.transform;
                s.Append(" [").Append(rt.anchoredPosition.x.ToString("F0")).Append(", ").Append(rt.anchoredPosition.y.ToString("F0"))
                 .Append(", ").Append(rt.sizeDelta.x.ToString("F0")).Append(" x ").Append(rt.sizeDelta.y.ToString("F0")).Append(']');
            }
            bool over = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            return on + " kept from the game's interface (pixels from the bottom left):" + s + "; the pointer over the interface: " + over
                + "; " + Check();
        }

        /// <summary>For the tests: each of the game's own buttons, toggles and scrolled lists whose middle is under a rectangle here,
        /// and whether a click there finds the rectangle first, as the game's event system sorts what is under the pointer.</summary>
        static string Check()
        {
            EventSystem es = EventSystem.current;
            if (es == null) return "no event system";
            if (canvas == null) return "nothing kept yet";
            int under = 0, kept = 0;
            var missed = new StringBuilder();
            var hits = new List<RaycastResult>();
            var corners = new Vector3[4];
            var found = new List<Behaviour>();
            found.AddRange(Object.FindObjectsOfType<Selectable>());
            found.AddRange(Object.FindObjectsOfType<ScrollRect>());
            foreach (Behaviour b in found)
            {
                var rt = b.transform as RectTransform;
                if (rt == null || !b.isActiveAndEnabled || b.transform.IsChildOf(canvas.transform)) continue;
                Canvas root = b.GetComponentInParent<Canvas>();
                if (root == null) continue;
                root = root.rootCanvas;
                Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
                rt.GetWorldCorners(corners);
                Vector2 mid = (RectTransformUtility.WorldToScreenPoint(cam, corners[0]) + RectTransformUtility.WorldToScreenPoint(cam, corners[2])) * 0.5f;
                if (!Covered(mid)) continue;
                under++;
                hits.Clear();
                es.RaycastAll(new PointerEventData(es) { position = mid }, hits);
                GameObject first = hits.Count > 0 ? hits[0].gameObject : null;
                if (first != null && first.transform.IsChildOf(canvas.transform)) kept++;
                else missed.Append(' ').Append(b.name).Append(first != null ? " (" + first.name + " first)" : " (nothing found)");
            }
            return under + " of the game's controls under them, " + kept + " of those kept from clicks" + (missed.Length > 0 ? "; not kept:" + missed : "");
        }

        static bool Covered(Vector2 p)
        {
            foreach (GameObject pad in pads)
            {
                if (pad == null || !pad.activeSelf) continue;
                var rt = (RectTransform)pad.transform;
                Vector2 at = rt.anchoredPosition, size = rt.sizeDelta;
                if (p.x >= at.x && p.x <= at.x + size.x && p.y >= at.y && p.y <= at.y + size.y) return true;
            }
            return false;
        }

        static void Make()
        {
            canvas = new GameObject("FlagStudio clicks kept");
            Object.DontDestroyOnLoad(canvas);
            var c = canvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 32000;     // (over the game's own canvases, which the event system asks after this one)
            canvas.AddComponent<GraphicRaycaster>();
            canvas.AddComponent<Keeper>();
        }

        static GameObject Pad()
        {
            var pad = new GameObject("window", typeof(RectTransform));
            pad.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)pad.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            // (an image wholly clear: drawn as nothing, but found by the UI's clicks as any image is)
            var image = pad.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;
            pad.SetActive(false);
            return pad;
        }

        /// <summary>Takes the rectangles away when they were not put again (the mod's frame skipped, a scene loading).</summary>
        sealed class Keeper : MonoBehaviour
        {
            void LateUpdate()
            {
                if (Time.frameCount - putAt > 1)
                {
                    used = 0;
                    Hide(0);
                }
            }
        }
    }
}
