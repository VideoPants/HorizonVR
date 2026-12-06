using UnityEngine;
using UnityEngine.AI;

namespace HorizonVR
{
    /// <summary>
    /// Where to stand to reach a target: the planned spot if it is walkable, else the walkable point on rings around
    /// the target that is closest to the planned spot (deep workbenches, counters against a wall).
    /// </summary>
    public static class WalkableSpot
    {
        static readonly float[] Radii = { 0.6f, 0.8f, 1.0f };
        const int Directions = 16;

        public static Vector3 Find(Vector3 preferred, Vector3 target)
        {
            if (NavMesh.SamplePosition(preferred, out var hit, 0.15f, NavMesh.AllAreas)) return hit.position;
            foreach (var radius in Radii)
            {
                var found = false;
                var best = preferred;
                var bestDistance = float.MaxValue;
                for (var i = 0; i < Directions; i++)
                {
                    var angle = i * Mathf.PI * 2f / Directions;
                    var candidate = target + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    candidate.y = preferred.y;
                    if (!NavMesh.SamplePosition(candidate, out var h, 0.2f, NavMesh.AllAreas)) continue;
                    var d = (h.position - preferred).sqrMagnitude;
                    if (d >= bestDistance) continue;
                    best = h.position;
                    bestDistance = d;
                    found = true;
                }

                if (found) return best;
            }

            return NavMesh.SamplePosition(preferred, out hit, 1f, NavMesh.AllAreas) ? hit.position : preferred;
        }
    }
}
