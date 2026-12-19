using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlagStudio
{
    /// <summary>
    /// Layer groups, as a paint program's: layers kept together in a folder, moved, sized and turned, hidden and seen as one.
    /// A group is a row of its own in the list of layers (Kind.Group), over its layers: `members` of the layers under it are
    /// in it, those of groups in it among them, so that the list, the lowest first, stays one list for painting, saving and
    /// the history. Its layers are painted as if it were not there, each over what is under it (a paint program's "pass
    /// through"), and then as much of what they made is seen as the group is, what was under them showing through the rest; a
    /// hidden group hides them all. Its box on the flag, for the move tool, goes round its layers' boxes as they are drawn, not
    /// turned: its place and size are kept on its own row only for that. Moved, sized or turned by it, each of its layers is
    /// carried as the box's points are, sized as much (both ways alike: a group is never squashed) and turned as much.
    /// </summary>
    static class Groups
    {
        /// <summary>The lowest of a group's layers in the list (the group's own row at `g`, over them).</summary>
        public static int Start(IList<Layer> ls, int g) => Math.Max(0, g - Math.Max(0, ls[g].members));

        /// <summary>The group the layer at `i` is in (the nearest, when groups are in groups), or -1.</summary>
        public static int Of(IList<Layer> ls, int i)
        {
            for (int j = i + 1; j < ls.Count; j++)
                if (ls[j].kind == Kind.Group && Start(ls, j) <= i) return j;
            return -1;
        }

        /// <summary>How many groups the layer at `i` is in.</summary>
        public static int Depth(IList<Layer> ls, int i)
        {
            int n = 0;
            for (int g = Of(ls, i); g >= 0; g = Of(ls, g)) n++;
            return n;
        }

        /// <summary>Whether a group the layer at `i` is in is hidden (the layer not seen, whatever its own eye says).</summary>
        public static bool Hidden(IList<Layer> ls, int i)
        {
            for (int g = Of(ls, i); g >= 0; g = Of(ls, g)) if (ls[g].hidden) return true;
            return false;
        }

        /// <summary>Whether a group the layer at `i` is in is closed in the list (the layer's row not shown).</summary>
        public static bool Closed(IList<Layer> ls, int i)
        {
            for (int g = Of(ls, i); g >= 0; g = Of(ls, g)) if (!ls[g].open) return true;
            return false;
        }

        /// <summary>How many groups there are (for a new one's name).</summary>
        public static int Count(IList<Layer> ls)
        {
            int n = 0;
            foreach (Layer l in ls) if (l.kind == Kind.Group) n++;
            return n;
        }

        // ---- the list as a tree, for changing it

        sealed class Node
        {
            public Layer l;
            public List<Node> kids;               // a group's layers, the lowest first
        }

        static List<Node> Tree(IList<Layer> ls) => Tree(ls, 0, ls.Count);

        /// <summary>The layers from `lo` up to `hi` (not it) as a tree, the lowest first, each group with its own.</summary>
        static List<Node> Tree(IList<Layer> ls, int lo, int hi)
        {
            var top = new List<Node>();
            int i = hi - 1;
            while (i >= lo)
            {
                Layer l = ls[i];
                var n = new Node { l = l };
                if (l.kind == Kind.Group)
                {
                    int from = Math.Max(lo, i - Math.Max(0, l.members));
                    n.kids = Tree(ls, from, i);
                    i = from - 1;
                }
                else i--;
                top.Add(n);
            }
            top.Reverse();
            return top;
        }

        /// <summary>The tree as a list again, each group's count of its layers made right.</summary>
        static void Flat(List<Node> nodes, List<Layer> into)
        {
            foreach (Node n in nodes)
            {
                if (n.kids != null)
                {
                    int was = into.Count;
                    Flat(n.kids, into);
                    n.l.members = into.Count - was;
                }
                into.Add(n.l);
            }
        }

        static void Set(List<Layer> ls, List<Node> tree)
        {
            var into = new List<Layer>(ls.Count + 1);
            Flat(tree, into);
            ls.Clear();
            ls.AddRange(into);
        }

        /// <summary>Where a layer is in the tree: the list it is in (its group's, or the top) and its place there, and its group.</summary>
        static bool Find(List<Node> nodes, Layer l, out List<Node> list, out int at, out Node group)
        {
            for (int k = 0; k < nodes.Count; k++)
            {
                if (nodes[k].l == l) { list = nodes; at = k; group = null; return true; }
                if (nodes[k].kids != null && Find(nodes[k].kids, l, out list, out at, out group))
                {
                    if (group == null) group = nodes[k];
                    return true;
                }
            }
            list = null; at = -1; group = null;
            return false;
        }

        /// <summary>The groups' counts of their layers made right, as the list reads (a design opened from a file).</summary>
        public static void Tidy(List<Layer> ls)
        {
            bool any = false;
            foreach (Layer l in ls) if (l.kind == Kind.Group) { any = true; break; }
            if (any) Set(ls, Tree(ls));
        }

        /// <summary>The layer at `i` put in a group of its own where it was (a paint program's Group, on one layer); the group's
        /// place in the list.</summary>
        public static int Group(List<Layer> ls, int i, string name)
        {
            if (i < 0 || i >= ls.Count) return i;
            List<Node> tree = Tree(ls);
            if (!Find(tree, ls[i], out List<Node> list, out int at, out _)) return i;
            var g = new Layer { kind = Kind.Group, text = name ?? "", x = 0.5f, y = 0.5f, w = 0.5f, h = 0.5f };
            list[at] = new Node { l = g, kids = new List<Node> { list[at] } };
            Set(ls, tree);
            return ls.IndexOf(g);
        }

        /// <summary>A group taken away, its layers kept where they were; the place of the highest of them (or what is now there).</summary>
        public static int Ungroup(List<Layer> ls, int g)
        {
            if (g < 0 || g >= ls.Count || ls[g].kind != Kind.Group) return g;
            List<Node> tree = Tree(ls);
            if (!Find(tree, ls[g], out List<Node> list, out int at, out _)) return g;
            List<Node> kids = list[at].kids ?? new List<Node>();
            list.RemoveAt(at);
            list.InsertRange(at, kids);
            Set(ls, tree);
            return Math.Min(g - 1, ls.Count - 1) >= 0 ? Math.Min(g - 1, ls.Count - 1) : (ls.Count > 0 ? 0 : -1);
        }

        /// <summary>The layer (a group with its layers) at `i` moved one up the list as it is shown: over the one over it in its
        /// group, into the bottom of an open group over it (past a closed one), and out over its group when it is the highest in
        /// it; its new place, or -1 when it cannot go up.</summary>
        public static int Up(List<Layer> ls, int i) => Step(ls, i, true);

        /// <summary>The same, down: under the one under it, into the top of an open group under it, out under its group.</summary>
        public static int Down(List<Layer> ls, int i) => Step(ls, i, false);

        static int Step(List<Layer> ls, int i, bool up)
        {
            if (i < 0 || i >= ls.Count) return -1;
            Layer l = ls[i];
            List<Node> tree = Tree(ls);
            if (!Find(tree, l, out List<Node> list, out int at, out Node group)) return -1;
            Node n = list[at];
            int next = up ? at + 1 : at - 1;
            if (next >= 0 && next < list.Count)
            {
                Node o = list[next];
                list.RemoveAt(at);
                if (o.kids != null && o.l.open)
                {
                    if (up) o.kids.Insert(0, n);
                    else o.kids.Add(n);
                }
                else list.Insert(next, n);
            }
            else
            {
                if (group == null) return -1;
                if (!Find(tree, group.l, out List<Node> outer, out int gat, out _)) return -1;
                list.RemoveAt(at);
                outer.Insert(up ? gat + 1 : gat, n);
            }
            Set(ls, tree);
            return ls.IndexOf(l);
        }

        /// <summary>Whether the layer at `i` can go up (or down) the list.</summary>
        public static bool CanStep(IList<Layer> ls, int i, bool up)
        {
            if (i < 0 || i >= ls.Count) return false;
            int g = Of(ls, i);
            // (in a group, or at the top or the bottom of the list among those in none)
            if (g >= 0) return true;
            if (up) return i < ls.Count - 1;
            int low = ls[i].kind == Kind.Group ? Start(ls, i) : i;
            return low > 0;
        }

        /// <summary>A new layer over the chosen one, in its group (into a chosen group, at its top, as a paint program's new layer
        /// goes); none chosen, at the top of the list. Its place.</summary>
        public static int Insert(List<Layer> ls, int chosen, Layer l)
        {
            if (chosen < 0 || chosen >= ls.Count) { ls.Add(l); return ls.Count - 1; }
            List<Node> tree = Tree(ls);
            if (!Find(tree, ls[chosen], out List<Node> list, out int at, out _)) { ls.Add(l); return ls.Count - 1; }
            var n = new Node { l = l, kids = l.kind == Kind.Group ? new List<Node>() : null };
            if (list[at].kids != null) list[at].kids.Add(n);
            else list.Insert(at + 1, n);
            Set(ls, tree);
            return ls.IndexOf(l);
        }

        /// <summary>The layer at `i` taken away (a group with all its layers); the place of the one to choose then.</summary>
        public static int Remove(List<Layer> ls, int i)
        {
            if (i < 0 || i >= ls.Count) return -1;
            int from = ls[i].kind == Kind.Group ? Start(ls, i) : i;
            List<Node> tree = Tree(ls);
            if (!Find(tree, ls[i], out List<Node> list, out int at, out _)) return -1;
            list.RemoveAt(at);
            Set(ls, tree);
            return Math.Min(from, ls.Count - 1);
        }

        /// <summary>Before the layer at `i` is taken out of the list by hand (merged down): the groups it is in hold one fewer.</summary>
        public static void Leaving(IList<Layer> ls, int i)
        {
            for (int g = Of(ls, i); g >= 0; g = Of(ls, g)) ls[g].members = Math.Max(0, ls[g].members - 1);
        }

        /// <summary>A copy of the layer at `i` over it (a group's with copies of all its layers), a little to the right and down;
        /// its place.</summary>
        public static int CopyOf(List<Layer> ls, int i)
        {
            if (i < 0 || i >= ls.Count) return i;
            List<Node> tree = Tree(ls);
            if (!Find(tree, ls[i], out List<Node> list, out int at, out _)) return i;
            Node c = Copied(list[at]);
            list.Insert(at + 1, c);
            Set(ls, tree);
            return ls.IndexOf(c.l);
        }

        static Node Copied(Node n)
        {
            Layer c = n.l.Copy();
            c.uid = Layer.NewUid();
            if (c.kind != Kind.Group)
            {
                c.x = Mathf.Min(1.5f, c.x + 0.03f);
                c.y = Mathf.Min(1.5f, c.y + 0.03f);
            }
            var r = new Node { l = c };
            if (n.kids != null)
            {
                r.kids = new List<Node>();
                foreach (Node k in n.kids) r.kids.Add(Copied(k));
            }
            return r;
        }

        /// <summary>The layers the one at `moving` (a group with its layers) may come to rest against as it is moved or sized: those
        /// seen, not it nor in it, and no group's row.</summary>
        public static List<Layer> SnapTo(IList<Layer> ls, int moving)
        {
            int from = moving >= 0 && moving < ls.Count && ls[moving].kind == Kind.Group ? Start(ls, moving) : moving;
            var o = new List<Layer>(ls.Count);
            for (int i = 0; i < ls.Count; i++)
            {
                if (i >= from && i <= moving) continue;
                Layer l = ls[i];
                if (l.kind == Kind.Group || l.hidden || Hidden(ls, i)) continue;
                o.Add(l);
            }
            return o;
        }

        /// <summary>The nearest group the layers from `lo` to `hi` are all in, or -1.</summary>
        public static int Around(IList<Layer> ls, int lo, int hi)
        {
            for (int g = Of(ls, lo); g >= 0; g = Of(ls, g)) if (g > hi) return g;
            return -1;
        }

        /// <summary>A group and all its layers moved by `dx` across and `dy` down (parts of the flag's width and height).</summary>
        public static void Shift(IList<Layer> ls, int g, float dx, float dy)
        {
            if (g < 0 || g >= ls.Count) return;
            for (int i = Start(ls, g); i <= g; i++)
            {
                Layer l = ls[i];
                if (l.kind == Kind.Adjust) continue;
                l.x = Mathf.Clamp(l.x + dx, -0.5f, 1.5f);
                l.y = Mathf.Clamp(l.y + dy, -0.5f, 1.5f);
            }
        }

        // ---- a group's box, moved, sized and turned

        /// <summary>A group's box made round all its layers' boxes (as the move tool's handles go round each, on `flag` as drawn),
        /// not turned, kept on its own row as its place (of the flag's width and height) and size (of the flag's height, as a
        /// shape's); false if none of them has a box.</summary>
        public static bool Fit(IList<Layer> ls, int g, Rect flag)
        {
            if (g < 0 || g >= ls.Count || ls[g].kind != Kind.Group || flag.width <= 0f || flag.height <= 0f) return false;
            float ax = float.MaxValue, ay = float.MaxValue, bx = float.MinValue, by = float.MinValue;
            for (int i = Start(ls, g); i < g; i++)
            {
                Layer l = ls[i];
                if (l.kind == Kind.Group || !Handles.Has(l)) continue;
                foreach (Vector2 p in Handles.Points(l, flag))
                {
                    ax = Math.Min(ax, p.x); ay = Math.Min(ay, p.y);
                    bx = Math.Max(bx, p.x); by = Math.Max(by, p.y);
                }
            }
            if (ax > bx || ay > by) return false;
            Layer gr = ls[g];
            gr.x = ((ax + bx) * 0.5f - flag.x) / flag.width;
            gr.y = ((ay + by) * 0.5f - flag.y) / flag.height;
            gr.w = Math.Max(0.002f, (bx - ax) / flag.height);
            gr.h = Math.Max(0.002f, (by - ay) / flag.height);
            gr.turn = 0f; gr.slant = 0f; gr.slantDown = 0f; gr.bend = 0f; gr.pin = null;
            return true;
        }

        /// <summary>A group's layers as a drag of its box begins (to carry them from).</summary>
        public static Handles.Was[] Keep(IList<Layer> ls, int g)
        {
            if (g < 0 || g >= ls.Count || ls[g].kind != Kind.Group) return null;
            int from = Start(ls, g);
            var was = new Handles.Was[g - from];
            for (int i = from; i < g; i++) was[i - from] = Handles.Keep(ls[i]);
            return was;
        }

        /// <summary>A group's layers carried as its box has gone since a drag began (`was` the box then, `them` its layers then,
        /// as Keep kept them): each one's middle where the box takes it, sized as much as the box (both ways alike) and turned as
        /// much. On `flag` as drawn.</summary>
        public static void Follow(IList<Layer> ls, int g, Rect flag, Handles.Was was, Handles.Was[] them)
        {
            if (g < 0 || g >= ls.Count || them == null || ls[g].kind != Kind.Group) return;
            Layer gr = ls[g];
            int from = Start(ls, g);
            if (g - from != them.Length) return;
            float s = was.h > 1e-6f ? gr.h / was.h : 1f;
            float d = (gr.turn - was.turn) * Mathf.Deg2Rad, cos = Mathf.Cos(d), sin = Mathf.Sin(d);
            for (int i = from; i < g; i++)
            {
                Layer l = ls[i];
                if (l.kind == Kind.Group || l.kind == Kind.Adjust) continue;
                Handles.Was m = them[i - from];
                // (its middle from the box's, in the flag's points as drawn, sized and turned as the box is, then back)
                float rx = (m.x - was.x) * flag.width, ry = (m.y - was.y) * flag.height;
                float nx = s * (rx * cos - ry * sin), ny = s * (rx * sin + ry * cos);
                l.x = Mathf.Clamp(gr.x + nx / flag.width, -0.5f, 1.5f);
                l.y = Mathf.Clamp(gr.y + ny / flag.height, -0.5f, 1.5f);
                if (l.kind == Kind.Text && !l.Along) l.h = Mathf.Clamp(m.h * s, 0.004f, 4f);
                else
                {
                    l.w = Mathf.Clamp(m.w * s, 0.002f, 8f);
                    l.h = Mathf.Clamp(m.h * s, 0.002f, 8f);
                    // (words along a path: their letters as much bigger as their path, the group sized as one picture is)
                    if (l.Along) l.wordSize = Mathf.Clamp(m.wordSize * s, 0.02f, 0.4f);
                }
                l.turn = Around(m.turn + gr.turn - was.turn);
            }
        }

        static float Around(float a)
        {
            a %= 360f;
            if (a > 180f) a -= 360f;
            else if (a <= -180f) a += 360f;
            return a;
        }

        // ---- painting

        /// <summary>For the painter: which groups begin at each place in the list (their lowest layer there), the outermost first;
        /// none if there are no groups.</summary>
        public static List<int>[] Begins(IList<Layer> ls)
        {
            List<int>[] begin = null;
            for (int g = 0; g < ls.Count; g++)
            {
                if (ls[g].kind != Kind.Group) continue;
                if (begin == null) begin = new List<int>[ls.Count];
                int from = Start(ls, g);
                if (begin[from] == null) begin[from] = new List<int>();
                begin[from].Insert(0, g);
            }
            return begin;
        }
    }
}
