using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// A* on a square grid, 8 directions, no corner cutting (a diagonal step is allowed
    /// only when both neighbouring orthogonal cells are walkable). Pure C#, no scene access.
    /// </summary>
    public static class GridPathfinder
    {
        const float Straight = 1f;
        const float Diagonal = 1.41421356f;
        const int MaxIterations = 50000;

        static readonly Vector2Int[] Dirs =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
        };

        /// <summary>
        /// Returns the cells from start to goal inclusive, or null when there is no path.
        /// <paramref name="walkable"/> must return false for cells outside the map.
        /// </summary>
        public static List<Vector2Int> FindPath(Vector2Int start, Vector2Int goal, Func<Vector2Int, bool> walkable)
        {
            if (!walkable(start) || !walkable(goal)) return null;
            if (start == goal) return new List<Vector2Int> { start };

            var open = new List<Vector2Int> { start };
            var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
            var gScore = new Dictionary<Vector2Int, float> { [start] = 0f };
            var fScore = new Dictionary<Vector2Int, float> { [start] = Heuristic(start, goal) };
            var closed = new HashSet<Vector2Int>();

            int iterations = 0;
            while (open.Count > 0 && iterations++ < MaxIterations)
            {
                // Pick the open node with the lowest f (maps are small, a linear scan is fine).
                int best = 0;
                for (int i = 1; i < open.Count; i++)
                    if (fScore[open[i]] < fScore[open[best]]) best = i;
                Vector2Int current = open[best];
                if (current == goal) return Reconstruct(cameFrom, current);

                open.RemoveAt(best);
                closed.Add(current);

                foreach (var d in Dirs)
                {
                    var next = current + d;
                    if (closed.Contains(next) || !walkable(next)) continue;
                    bool diagonal = d.x != 0 && d.y != 0;
                    if (diagonal && (!walkable(new Vector2Int(current.x + d.x, current.y)) ||
                                     !walkable(new Vector2Int(current.x, current.y + d.y))))
                        continue; // no corner cutting

                    float tentative = gScore[current] + (diagonal ? Diagonal : Straight);
                    if (gScore.TryGetValue(next, out float known) && tentative >= known) continue;

                    cameFrom[next] = current;
                    gScore[next] = tentative;
                    fScore[next] = tentative + Heuristic(next, goal);
                    if (!open.Contains(next)) open.Add(next);
                }
            }
            return null;
        }

        // Octile distance: exact for an obstacle-free 8-connected grid.
        static float Heuristic(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return Straight * (dx + dy) + (Diagonal - 2f * Straight) * Mathf.Min(dx, dy);
        }

        static List<Vector2Int> Reconstruct(Dictionary<Vector2Int, Vector2Int> cameFrom, Vector2Int current)
        {
            var path = new List<Vector2Int> { current };
            while (cameFrom.TryGetValue(current, out var prev))
            {
                current = prev;
                path.Add(current);
            }
            path.Reverse();
            return path;
        }
    }
}
