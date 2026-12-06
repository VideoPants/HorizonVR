using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HorizonVR.EditorTools
{
    /// <summary>
    /// Seats task props on explicit support colliders (worktop, shelf, case tray),
    /// never on the top of a whole furniture mesh.
    /// </summary>
    public static class SurfaceSnapper
    {
        const float GapLimit = 0.002f;
        const float PartialLimit = 0.01f;
        const float SeatGap = 0.0005f;

        [MenuItem("HorizonVR/Snap Props To Surfaces")]
        public static void SnapMenu()
        {
            var fails = Run(false, "Docs/SURFACE_REPORT.txt");
            Debug.Log(fails == 0 ? "Surface snap passed." : "Surface snap failures: " + fails);
        }

        [MenuItem("HorizonVR/Verify Props On Surfaces")]
        public static void VerifyMenu()
        {
            var fails = Run(true, "Docs/SURFACE_REPORT.txt");
            if (fails > 0)
                Debug.LogError("Surface verify failures: " + fails);
            else
                Debug.Log("Surface verify passed.");
        }

        public static int Run(bool verifyOnly, string reportPath)
        {
            var report = new StringBuilder();
            int fails = 0;
            int partials = 0;
            var supports = RebuildSupports();
            Physics.SyncTransforms();

            var props = CollectProps();
            // Seat the case before its tray exists so the case cannot snap onto the tray.
            var deferred = new List<GameObject>();
            foreach (var prop in props)
            {
                if (IsInsideCase(prop))
                {
                    deferred.Add(prop);
                    continue;
                }
                if (!Seat(prop, supports, verifyOnly, preferTray: false, report, ref fails, ref partials))
                    fails++;
            }

            var tray = CreateCaseTray();
            if (tray != null)
                supports.Add(tray);
            Physics.SyncTransforms();

            foreach (var prop in deferred)
            {
                if (!Seat(prop, supports, verifyOnly, preferTray: true, report, ref fails, ref partials))
                    fails++;
            }

            report.Insert(0, "fails=" + fails + " partials=" + partials + " props=" + props.Count + "\n");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath) ?? "Docs");
            File.WriteAllText(reportPath, report.ToString());
            RemoveSupports();
            return fails;
        }

        static bool Seat(GameObject prop, List<Collider> supports, bool verifyOnly, bool preferTray, StringBuilder report, ref int fails, ref int partials)
        {
            var bounds = WorldBounds(prop);
            if (bounds.size.sqrMagnitude < 1e-8f)
            {
                report.AppendLine("FAIL " + prop.name + " no-renderers");
                return false;
            }

            var hits = Sample(bounds, supports, prop, preferTray);
            if (hits.Count == 0)
            {
                report.AppendLine("FAIL " + prop.name + " no-support");
                return false;
            }

            float min = hits[0];
            float max = hits[0];
            for (int i = 1; i < hits.Count; i++)
            {
                if (hits[i] < min) min = hits[i];
                if (hits[i] > max) max = hits[i];
            }
            bool partial = hits.Count < 5 || (max - min) > PartialLimit;
            float seat = max;
            float gap = bounds.min.y - seat;
            if (!verifyOnly)
            {
                prop.transform.position += Vector3.up * (seat + SeatGap - bounds.min.y);
                Physics.SyncTransforms();
                bounds = WorldBounds(prop);
                gap = bounds.min.y - (seat + SeatGap);
            }

            bool bad = Mathf.Abs(gap) > GapLimit;
            if (partial)
            {
                partials++;
                report.AppendLine("PARTIAL " + prop.name + " cornerDelta=" + (max - min).ToString("F4", CultureInfo.InvariantCulture));
            }
            report.AppendLine((bad ? "FAIL " : "PASS ") + prop.name
                + " gap=" + gap.ToString("F4", CultureInfo.InvariantCulture)
                + " supportY=" + seat.ToString("F4", CultureInfo.InvariantCulture));
            return !bad;
        }

        static List<float> Sample(Bounds bounds, List<Collider> supports, GameObject prop, bool preferTray)
        {
            var result = new List<float>(5);
            var points = new[]
            {
                new Vector3(bounds.center.x, 0f, bounds.center.z),
                new Vector3(bounds.min.x + 0.002f, 0f, bounds.min.z + 0.002f),
                new Vector3(bounds.min.x + 0.002f, 0f, bounds.max.z - 0.002f),
                new Vector3(bounds.max.x - 0.002f, 0f, bounds.min.z + 0.002f),
                new Vector3(bounds.max.x - 0.002f, 0f, bounds.max.z - 0.002f),
            };
            float startY = bounds.min.y + 0.12f;
            foreach (var p in points)
            {
                if (TryHit(new Vector3(p.x, startY, p.z), supports, prop, preferTray, out float y))
                    result.Add(y);
            }
            return result;
        }

        static bool TryHit(Vector3 origin, List<Collider> supports, GameObject prop, bool preferTray, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.normal.y < 0.85f)
                    continue;
                if (!supports.Contains(hit.collider))
                    continue;
                if (hit.collider.transform.IsChildOf(prop.transform))
                    continue;
                bool tray = hit.collider.name.Contains("CaseTray");
                if (preferTray && !tray)
                    continue;
                if (!preferTray && tray)
                    continue;
                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    y = hit.point.y;
                    found = true;
                }
            }
            return found;
        }

        static List<GameObject> CollectProps()
        {
            var list = new List<GameObject>();
            foreach (var rootName in new[] { "TaskObjects", "Clutter" })
            {
                var root = GameObject.Find(rootName);
                if (root == null)
                    continue;
                for (int i = 0; i < root.transform.childCount; i++)
                {
                    var child = root.transform.GetChild(i).gameObject;
                    if (!child.activeInHierarchy)
                        continue;
                    if (child.name.StartsWith("Support_"))
                        continue;
                    list.Add(child);
                }
            }
            return list;
        }

        static bool IsInsideCase(GameObject prop)
        {
            return prop.name.Contains("Motherboard") || prop.name.Contains("PowerSupply");
        }

        public static float DominantUpWorldY(GameObject go)
        {
            var bounds = WorldBounds(go);
            const int bins = 24;
            var counts = new int[bins];
            var sum = new float[bins];
            float span = Mathf.Max(0.0001f, bounds.size.y);
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;
                var data = Mesh.AcquireReadOnlyMeshData(mesh);
                var md = data[0];
                using var verts = new Unity.Collections.NativeArray<Vector3>(md.vertexCount, Unity.Collections.Allocator.Temp);
                using var normals = new Unity.Collections.NativeArray<Vector3>(md.vertexCount, Unity.Collections.Allocator.Temp);
                md.GetVertices(verts);
                md.GetNormals(normals);
                var matrix = filter.transform.localToWorldMatrix;
                var normalMatrix = matrix.inverse.transpose;
                for (int i = 0; i < verts.Length; i++)
                {
                    var n = normalMatrix.MultiplyVector(normals[i]);
                    if (n.sqrMagnitude < 1e-6f || n.normalized.y < 0.85f)
                        continue;
                    float y = matrix.MultiplyPoint3x4(verts[i]).y;
                    int bin = Mathf.Clamp((int)((y - bounds.min.y) / span * (bins - 1)), 0, bins - 1);
                    counts[bin]++;
                    sum[bin] += y;
                }
                data.Dispose();
            }
            int best = 0;
            for (int i = 1; i < bins; i++)
                if (counts[i] > counts[best])
                    best = i;
            if (counts[best] < 12)
                return bounds.max.y;
            return sum[best] / counts[best];
        }

        static List<Collider> RebuildSupports()
        {
            RemoveSupports();
            var list = new List<Collider>();
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            foreach (var t in all)
            {
                if (t.name.StartsWith("Support_"))
                    continue;
                Collider made = null;
                if (t.name == "PW01_Workbench" || t.name.StartsWith("KitchenCounter") || t.name == "KW01_Sink" || t.name == "KA01_Appliance_Stove")
                {
                    float y = DominantUpWorldY(t.gameObject);
                    var b = WorldBounds(t.gameObject);
                    const float inset = 0.96f;
                    made = Box("Support_" + t.name, new Vector3(b.center.x, y, b.center.z), new Vector3(b.size.x * inset, 0.006f, b.size.z * inset));
                }
                else if (t.name is "PrepTable_Top" or "PartsStation_Top" or "WallShelf_Board" || t.name.StartsWith("Shelf_"))
                {
                    var b = WorldBounds(t.gameObject);
                    made = t.GetComponent<Collider>();
                    if (made == null)
                        made = t.gameObject.AddComponent<BoxCollider>();
                    made.name = t.name;
                    EnvironmentRoomBuilder.SetFurnitureLayer(t.gameObject);
                }
                if (made != null)
                    list.Add(made);
            }
            return list;
        }

        static Collider CreateCaseTray()
        {
            var pc = GameObject.Find("PK01_PCCase");
            if (pc == null)
                return null;
            var b = WorldBounds(pc);
            var center = new Vector3(b.center.x, b.min.y + 0.02f, b.center.z);
            return Box("Support_CaseTray", center, new Vector3(Mathf.Max(0.12f, b.size.x * 0.9f), 0.006f, Mathf.Max(0.08f, b.size.z * 0.9f)));
        }

        static Collider Box(string name, Vector3 center, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = new Vector3(center.x, center.y - size.y * 0.5f, center.z);
            go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null)
                Object.DestroyImmediate(renderer);
            EnvironmentRoomBuilder.SetFurnitureLayer(go);
            return go.GetComponent<Collider>();
        }

        public static void RemoveSupports()
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            var kill = new List<GameObject>();
            foreach (var t in all)
            {
                if (t != null && t.name.StartsWith("Support_"))
                    kill.Add(t.gameObject);
            }
            foreach (var go in kill)
                Object.DestroyImmediate(go);
        }

        public static Bounds WorldBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            Bounds bounds = default;
            bool any = false;
            foreach (var renderer in renderers)
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;
                if (!any)
                {
                    bounds = renderer.bounds;
                    any = true;
                }
                else
                    bounds.Encapsulate(renderer.bounds);
            }
            return any ? bounds : new Bounds(go.transform.position, Vector3.zero);
        }
    }
}
