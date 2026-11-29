using UnityEngine;
using static HorizonVR.Scenarios.PCAssembly.PCAssemblyIds;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Zones for the PC build: the workbench (slot row), the motherboard (CPU socket, two RAM slots, PCIe slot, SSD
    /// spot) and the case (motherboard tray, PSU bay, fan mount). Spots are measured from the models' bounds and keep
    /// each part's resting orientation; RAM and the GPU stand up in their slots.
    /// </summary>
    public static class PCAssemblyFits
    {
        public static float SurfaceY(Transform parts)
        {
            var y = float.MaxValue;
            foreach (Transform t in parts) y = Mathf.Min(y, t.position.y);
            return y;
        }

        public static void Build(Transform bench, Transform parts)
        {
            var surface = SurfaceY(parts);
            var top = W.WorldBounds(bench.gameObject);
            var benchAnchor = W.Anchor(bench, new Vector3(top.min.x + 0.3f, surface, top.min.z + 0.18f));
            W.MakeZone(bench.gameObject, Workbench, 0, false, 0.16f, benchAnchor);

            var board = parts.Find(Motherboard);
            var b = W.WorldBounds(board.gameObject);
            var pcb = b.min.y + 0.006f;
            var contents = W.Anchor(board, new Vector3(b.center.x, pcb, b.center.z), "Contents");
            var boardZone = W.MakeZone(board.gameObject, Motherboard, 2, true, 0.06f, contents);
            Fit(boardZone, contents, Cpu, "Socket", new Vector3(b.center.x + 0.015f, pcb + 0.006f, b.center.z + 0.085f), Rest(parts, Cpu));
            var upright = Quaternion.AngleAxis(90f, Vector3.forward);
            Fit(boardZone, contents, "ram", "RamSlot_A", new Vector3(b.center.x - 0.07f, pcb + 0.036f, b.center.z + 0.085f), upright * Rest(parts, Ram1));
            Fit(boardZone, contents, "ram", "RamSlot_B", new Vector3(b.center.x - 0.088f, pcb + 0.036f, b.center.z + 0.085f), upright * Rest(parts, Ram2));
            Fit(boardZone, contents, Gpu, "PcieSlot", new Vector3(b.center.x + 0.01f, pcb + 0.1f, b.center.z + 0.0f),
                Quaternion.AngleAxis(90f, Vector3.right) * Rest(parts, Gpu));
            Fit(boardZone, contents, Ssd, "M2Slot", new Vector3(b.center.x - 0.06f, pcb + 0.008f, b.center.z - 0.13f), Rest(parts, Ssd));

            var pcCase = parts.Find(Case);
            var c = W.WorldBounds(pcCase.gameObject);
            var floor = c.min.y + 0.02f;
            var inside = W.Anchor(pcCase, new Vector3(c.center.x, floor, c.center.z), "Contents");
            var caseZone = W.MakeZone(pcCase.gameObject, Case, 1, true, 0.12f, inside);
            Fit(caseZone, inside, Motherboard, "MotherboardTray", new Vector3(c.center.x - 0.09f, floor + 0.01f, c.center.z + 0.04f), Rest(parts, Motherboard));
            Fit(caseZone, inside, PowerSupply, "PsuBay", new Vector3(c.center.x + 0.19f, floor + 0.045f, c.center.z - 0.17f), Rest(parts, PowerSupply));
            Fit(caseZone, inside, Fan, "FanMount", new Vector3(c.center.x + 0.19f, floor + 0.05f, c.center.z + 0.16f), Rest(parts, Fan));
        }

        static Quaternion Rest(Transform parts, string id) => parts.Find(id).rotation;

        static void Fit(Core.Zone zone, Transform parent, string match, string name, Vector3 position, Quaternion rotation)
        {
            var spot = W.Child(parent, name);
            spot.SetPositionAndRotation(position, rotation);
            zone.SetFit(match, spot);
            UnityEditor.EditorUtility.SetDirty(zone);
        }
    }
}
