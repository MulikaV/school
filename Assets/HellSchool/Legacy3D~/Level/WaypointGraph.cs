using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Tiny navigation graph. NPCs walk straight between connected nodes,
    /// so no NavMesh package or baking is required for the prototype.
    /// </summary>
    public class WaypointGraph
    {
        readonly Dictionary<string, Vector3> nodes = new Dictionary<string, Vector3>();
        readonly Dictionary<string, List<string>> edges = new Dictionary<string, List<string>>();

        public void Add(string id, float x, float z)
        {
            nodes[id] = new Vector3(x, 0f, z);
            if (!edges.ContainsKey(id)) edges[id] = new List<string>();
        }

        public void Link(string a, string b)
        {
            if (!nodes.ContainsKey(a) || !nodes.ContainsKey(b))
            {
                Debug.LogError($"WaypointGraph: unknown node in link {a}-{b}");
                return;
            }
            if (!edges[a].Contains(b)) edges[a].Add(b);
            if (!edges[b].Contains(a)) edges[b].Add(a);
        }

        public bool Has(string id) => nodes.ContainsKey(id);
        public Vector3 Pos(string id) => nodes.TryGetValue(id, out var p) ? p : Vector3.zero;
        public IEnumerable<KeyValuePair<string, Vector3>> Nodes => nodes;
        public IEnumerable<KeyValuePair<string, List<string>>> Edges => edges;

        static bool Clear(Vector3 a, Vector3 b)
        {
            // low ray: desks, tables and the fountain (all under 1 m) must block a straight walk
            Vector3 from = a + Vector3.up * 0.4f, to = b + Vector3.up * 0.4f;
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            return !Physics.Raycast(from, d / len, len, Layout.SightMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Nearest node that can be reached in a straight line (falls back to plain nearest).</summary>
        public string Nearest(Vector3 p)
        {
            string best = null, bestAny = null;
            float bestD = float.MaxValue, bestAnyD = float.MaxValue;
            foreach (var kv in nodes)
            {
                float d = (kv.Value - p).sqrMagnitude;
                if (d < bestAnyD) { bestAnyD = d; bestAny = kv.Key; }
                if (d < bestD && Clear(p, kv.Value)) { bestD = d; best = kv.Key; }
            }
            return best ?? bestAny;
        }

        /// <summary>Shortest path (Dijkstra) between two nodes, as positions, including both ends.</summary>
        public List<Vector3> Path(string from, string to)
        {
            var result = new List<Vector3>();
            if (from == null || to == null || !nodes.ContainsKey(from) || !nodes.ContainsKey(to)) return result;
            var dist = new Dictionary<string, float>();
            var prev = new Dictionary<string, string>();
            var open = new List<string>();
            foreach (var k in nodes.Keys) dist[k] = float.MaxValue;
            dist[from] = 0f;
            open.Add(from);
            while (open.Count > 0)
            {
                string u = open[0];
                foreach (var o in open) if (dist[o] < dist[u]) u = o;
                open.Remove(u);
                if (u == to) break;
                foreach (var v in edges[u])
                {
                    float alt = dist[u] + Vector3.Distance(nodes[u], nodes[v]);
                    if (alt < dist[v])
                    {
                        if (dist[v] == float.MaxValue) open.Add(v);
                        dist[v] = alt;
                        prev[v] = u;
                    }
                }
            }
            if (from != to && !prev.ContainsKey(to)) return result;
            for (string c = to; c != null; c = prev.TryGetValue(c, out var p) ? p : null)
            {
                result.Insert(0, nodes[c]);
                if (c == from) break;
            }
            return result;
        }

        /// <summary>Path from an arbitrary position to a node.</summary>
        public List<Vector3> PathFrom(Vector3 start, string to)
        {
            var path = Path(Nearest(start), to);
            if (path.Count > 1 && Clear(start, path[1]))
                path.RemoveAt(0); // skip the first node if we can cut the corner
            return path;
        }

        /// <summary>Path from an arbitrary position to an arbitrary point.</summary>
        public List<Vector3> PathTo(Vector3 start, Vector3 target)
        {
            string goal = Nearest(target);
            var path = PathFrom(start, goal);
            if (Clear(path.Count > 0 ? path[path.Count - 1] : start, target))
                path.Add(new Vector3(target.x, 0f, target.z));
            return path;
        }

        /// <summary>The level's graph. Node names are referenced by the coach's routine.</summary>
        public static WaypointGraph BuildSchool()
        {
            var g = new WaypointGraph();
            // corridor spine
            g.Add("cW", -20f, 0f);
            g.Add("cTrophy", -16f, 0f);
            g.Add("tTrophy", -16f, -1.75f);
            g.Add("cA", Layout.ADoorX, 0f);
            g.Add("cFount", 2f, 0f);
            g.Add("fFount", 2f, -1.95f);
            g.Add("cB", Layout.BDoorX, 0f);
            g.Add("cE", 20.2f, 0f);
            g.Link("cW", "cTrophy"); g.Link("cTrophy", "tTrophy"); g.Link("cTrophy", "cA");
            g.Link("cA", "cFount"); g.Link("cFount", "fFount"); g.Link("cFount", "cB"); g.Link("cB", "cE");

            // Room 104: coach
            g.Add("aDoor", Layout.ADoorX, 3.0f);
            g.Add("aIn", Layout.ADoorX, 4.3f);
            g.Add("aFront", Layout.ADoorX, 11.2f);
            g.Add("aBoard", -11f, 13.95f);
            g.Add("aBehind", -8.9f, 13.6f);
            g.Add("aChair", Layout.CoachChair.x, Layout.CoachChair.z);
            g.Add("aMirror", -16.7f, 12f);
            g.Link("cA", "aDoor"); g.Link("aDoor", "aIn"); g.Link("aIn", "aFront");
            g.Link("aFront", "aBoard"); g.Link("aFront", "aBehind"); g.Link("aBoard", "aBehind");
            g.Link("aBehind", "aChair"); g.Link("aFront", "aMirror");

            // Room 108: homeroom
            g.Add("bDoor", Layout.BDoorX, 3.0f);
            g.Add("bIn", Layout.BDoorX, 4.3f);
            g.Add("bFront", Layout.BDoorX, 11.2f);
            g.Link("cB", "bDoor"); g.Link("bDoor", "bIn"); g.Link("bIn", "bFront");
            return g;
        }
    }
}
