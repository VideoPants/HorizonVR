using HorizonVR.Core;
using UnityEngine;

namespace HorizonVR.Interaction
{
    /// <summary>Finds the closest Zone around a point (higher priority wins ties), ignoring the dropped object.</summary>
    public static class ZoneFinder
    {
        static readonly Collider[] Hits = new Collider[32];

        public static Zone FindAt(Vector3 position, float radius, Transform ignore)
        {
            var count = Physics.OverlapSphereNonAlloc(position, radius, Hits, ~0, QueryTriggerInteraction.Collide);
            Zone best = null;
            var bestDistance = float.MaxValue;
            const float tie = 0.01f;
            for (var i = 0; i < count; i++)
            {
                if (ignore != null && Hits[i].transform.IsChildOf(ignore)) continue;
                var zone = Hits[i].GetComponentInParent<Zone>();
                if (zone == null || (ignore != null && zone.transform.IsChildOf(ignore))) continue;
                var distance = Vector3.Distance(Hits[i].ClosestPoint(position), position);
                var closer = distance < bestDistance - tie;
                var sameButHigher = best != null && Mathf.Abs(distance - bestDistance) <= tie && zone.Priority > best.Priority;
                if (best == null || closer || sameButHigher)
                {
                    best = zone;
                    bestDistance = distance;
                }
            }

            return best;
        }
    }
}
