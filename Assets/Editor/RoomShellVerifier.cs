using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HorizonVR.EditorTools
{
    /// <summary>
    /// Casts inward rays through the room shell and fails if any miss the walls, floor, ceiling, door leaf, or glass.
    /// </summary>
public static class RoomShellVerifier
        {
            static Transform ShellRoot;
        [MenuItem("HorizonVR/Verify Room Shell")]
        public static void VerifyMenu()
        {
            int fails = Verify("Docs/SHELL_REPORT.txt");
            if (fails > 0)
                Debug.LogError("Room shell leaks: " + fails);
            else
                Debug.Log("Room shell sealed.");
        }

        public static int Verify(string reportPath)
        {
            var shell = GameObject.Find("Shell");
            var report = new StringBuilder();
            ShellRoot = shell != null ? shell.transform : null;
            if (shell == null)
            {
                report.AppendLine("FAIL shell-missing");
                Write(reportPath, report, 1);
                return 1;
            }

            var bounds = SurfaceSnapper.WorldBounds(shell);
            int fails = 0;
            var dirs = Directions();
            float inset = 0.2f;
            var min = bounds.min + new Vector3(inset, 0.15f, inset);
            var max = bounds.max - new Vector3(inset, 0.12f, inset);

            for (float x = min.x; x <= max.x; x += 0.25f)
            {
                for (float z = min.z; z <= max.z; z += 0.25f)
                {
                    var origin = new Vector3(x, Mathf.Clamp(bounds.center.y, min.y, max.y), z);
                    foreach (var dir in dirs)
                    {
                        if (!HitSeals(origin, dir, bounds))
                        {
                            fails++;
                            report.AppendLine("FAIL grid " + origin.ToString("F2") + " dir " + dir.ToString("F2"));
                            if (fails > 40)
                                break;
                        }
                    }
                    if (fails > 40)
                        break;
                }
                if (fails > 40)
                    break;
            }

            var ceiling = GameObject.Find("Ceiling");
            float y = ceiling != null
                ? SurfaceSnapper.WorldBounds(ceiling).min.y - 0.04f
                : bounds.max.y - 0.2f;
            for (float x = min.x; x <= max.x; x += 0.05f)
            {
                fails += Perimeter(report, new Vector3(x, y, min.z), bounds);
                fails += Perimeter(report, new Vector3(x, y, max.z), bounds);
            }
            for (float z = min.z; z <= max.z; z += 0.05f)
            {
                fails += Perimeter(report, new Vector3(min.x, y, z), bounds);
                fails += Perimeter(report, new Vector3(max.x, y, z), bounds);
            }

            RasterFaces(bounds, report, ref fails);
            report.Insert(0, "fails=" + fails + " shell=" + bounds.min.ToString("F2") + " -> " + bounds.max.ToString("F2") + "\n");
            Write(reportPath, report, fails);
            return fails;
        }

        static int Perimeter(StringBuilder report, Vector3 origin, Bounds bounds)
        {
            var upOut = (Vector3.up + (origin - bounds.center).normalized).normalized;
            if (HitSeals(origin, upOut, bounds) && HitSeals(origin, Vector3.up, bounds))
                return 0;
            report.AppendLine("FAIL perimeter " + origin.ToString("F2"));
            return 1;
        }

        static void RasterFaces(Bounds bounds, StringBuilder report, ref int fails)
        {
            Raster(bounds, report, ref fails, true, bounds.min.x + 0.08f);
            Raster(bounds, report, ref fails, true, bounds.max.x - 0.08f);
            Raster(bounds, report, ref fails, false, bounds.min.z + 0.08f);
            Raster(bounds, report, ref fails, false, bounds.max.z - 0.08f);
        }

        static void Raster(Bounds bounds, StringBuilder report, ref int fails, bool alongX, float plane)
        {
            if (fails > 40)
                return;
            float a0 = alongX ? bounds.min.z + 0.35f : bounds.min.x + 0.35f;
            float a1 = alongX ? bounds.max.z - 0.35f : bounds.max.x - 0.35f;
            float y0 = bounds.min.y + 0.35f;
            float y1 = bounds.max.y - 0.35f;
            for (float a = a0; a <= a1; a += 0.05f)
            {
                for (float y = y0; y <= y1; y += 0.05f)
                {
                    var origin = alongX
                        ? new Vector3(bounds.center.x, y, a)
                        : new Vector3(a, y, bounds.center.z);
                    var dir = alongX ? new Vector3(Mathf.Sign(plane - bounds.center.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(plane - bounds.center.z));
                    if (dir.sqrMagnitude < 0.1f)
                        continue;
                    float expected = alongX ? Mathf.Abs(plane - origin.x) : Mathf.Abs(plane - origin.z);
                    if (!HitSeals(origin, dir, bounds, expected + 0.35f))
                    {
                        fails++;
                        report.AppendLine("FAIL face " + origin.ToString("F2") + " -> " + dir.ToString("F1"));
                        if (fails > 40)
                            return;
                    }
                }
            }
        }

        static bool HitSeals(Vector3 origin, Vector3 dir, Bounds bounds, float maxDistance = 8f)
        {
            var hits = Physics.RaycastAll(origin, dir.normalized, maxDistance, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            RaycastHit chosen = default;
            bool any = false;
            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.distance < 0.02f)
                    continue;
                if (!IsSeal(hit.collider.gameObject))
                    continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    chosen = hit;
                    any = true;
                }
            }
            if (!any)
                return false;
            var expanded = bounds;
            expanded.Expand(0.5f);
            if (!expanded.Contains(chosen.point) && chosen.distance > 0.5f)
                return false;
            return true;
        }

        static bool IsSeal(GameObject go)
        {
            var n = go.name;
            if (n.StartsWith("Support_") || n.StartsWith("Shot_") || n == "ScaleReference")
                return false;
            if (ShellRoot != null && go.transform.IsChildOf(ShellRoot))
                return true;
            return n.StartsWith("Door") || n.StartsWith("Window") || n.Contains("Glass") || n.StartsWith("Wall_") || n.StartsWith("Floor") || n.StartsWith("Ceiling") || n.StartsWith("Skirting");
        }

        static List<Vector3> Directions()
        {
            var list = new List<Vector3>
            {
                Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back
            };
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                        list.Add(new Vector3(x, y, z).normalized);
                    list.Add(new Vector3(x, 0f, y).normalized);
                    list.Add(new Vector3(x, y, 0f).normalized);
                    list.Add(new Vector3(0f, x, y).normalized);
                }
            }
            return list;
        }

        static void Write(string path, StringBuilder report, int fails)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "Docs");
            File.WriteAllText(path, report.ToString());
            if (fails == 0)
                Debug.Log("Shell sealed. Wrote " + path);
        }
    }
}
