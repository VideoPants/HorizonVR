using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HorizonVR.EditorTools
{
    /// <summary>
    /// Builds CookingGuidance and PCAssembly at human scale from RoomSpec.
    /// Authoring X is the player's right; FlipX mirrors it once into world space.
    /// </summary>
    public static class EnvironmentRoomBuilder
    {
        const string MatDir = "Assets/Materials/Rooms";
        const string TexDir = "Assets/Textures/Rooms";
        const string AvatarPath = "Assets/Prefabs/HorizonAvatar.prefab";
        const string LightingPath = "Assets/Settings/EnvironmentLighting.lighting";

        public static class RoomSpec
        {
            public const float Width = 5.6f;
            public const float Depth = 4.8f;
            public const float Height = 2.7f;
            public const float WallT = 0.14f;
            public const float Worktop = 0.91f;
            public const float BenchTop = 0.92f;
            public const float StationTop = 0.90f;
            public const float FridgeH = 1.80f;
            public const float CaseH = 0.46f;
            public const float Eye = 1.62f;
        }

        enum Fit { Worktop, Height, MaxAxis, UniformScale, SeatHeight }

        struct Hole
        {
            public float Center;
            public float Width;
            public float Sill;
            public float Height;
            public bool Door;
        }

        struct Mats
        {
            public Material Wall;
            public Material WallBand;
            public Material Ceiling;
            public Material Floor;
            public Material Tile;
            public Material Cabinet;
            public Material Upper;
            public Material Wood;
            public Material Worktop;
            public Material Metal;
            public Material Dark;
            public Material Plant;
            public Material Accent;
            public Material Decal;
            public Material Glass;
            public Material Exterior;
            public Material Sky;
            public Material Bulb;
            public Material Lawn;
            public Material Canopy;
            public Material Trunk;
            public Material Horizon;
            public Material Peg;
            public Material ToolRed;
            public Material ToolYellow;
            public Material Steel;
            public Material BinA;
            public Material BinB;
            public Material BinC;
            public Material EmissiveCyan;
            public Material EmissiveMagenta;
            public Material Screen;
            public Material PlayMat;
        }

        static readonly Dictionary<string, float> PartScale = new Dictionary<string, float>();
        public static int FurnitureLayer { get; private set; }

        static float FlipX(float x) => RoomSpec.Width - x;
        static Vector3 FlipPoint(Vector3 v) => new Vector3(FlipX(v.x), v.y, v.z);

        [MenuItem("HorizonVR/Build Environment Rooms")]
        public static void BuildAll()
        {
            EnsureFurnitureLayer();
            PartScale.Clear();
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory("Assets/Settings");
            Directory.CreateDirectory("Docs");
            ApplyLightingAsset();
            var kitchen = MakeMaterials(true);
            var workshop = MakeMaterials(false);
            BuildKitchen(kitchen);
            BuildWorkshop(workshop);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/CookingGuidance.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/PCAssembly.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/HorizonVR_StaticEnvironment.unity", false),
                new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", false),
            };
            AssetDatabase.SaveAssets();
            File.WriteAllText("Docs/SURFACE_REPORT.txt", File.ReadAllText("Docs/SURFACE_REPORT_kitchen.txt") + "\n" + File.ReadAllText("Docs/SURFACE_REPORT_workshop.txt"));
            File.WriteAllText("Docs/SHELL_REPORT.txt", File.ReadAllText("Docs/SHELL_REPORT_kitchen.txt") + "\n" + File.ReadAllText("Docs/SHELL_REPORT_workshop.txt"));
            int fails = WriteScaleAudit();
            Debug.Log(fails == 0 ? "Environment rooms built. Scale audit passed." : "Environment rooms built. Scale failures: " + fails);
        }

        [MenuItem("HorizonVR/Audit Scale")]
        public static void AuditScaleMenu()
        {
            int fails = WriteScaleAudit();
            if (fails > 0)
                Debug.LogError("Scale audit failures: " + fails);
            else
                Debug.Log("Scale audit passed.");
        }

        public static void OpenBuiltScene(int index)
        {
            var path = index == 0
                ? "Assets/Scenes/CookingGuidance.unity"
                : "Assets/Scenes/PCAssembly.unity";
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        static void BuildKitchen(Mats m)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var env = Folder("Environment");
            var shell = Folder("Shell", env.transform);
            var exterior = Folder("Exterior", env.transform);
            var furniture = Folder("Furniture", env.transform);
            var tasks = Folder("TaskObjects", env.transform);
            var clutter = Folder("Clutter", env.transform);
            var play = Folder("PlayArea", env.transform);

            var window = new Hole { Center = 1.5f, Width = 1.2f, Sill = 1.0f, Height = 1.2f, Door = false };
            var door = new Hole { Center = 4.85f, Width = 0.90f, Sill = 0f, Height = 2.05f, Door = true };
            BuildShell(shell.transform, m, window, true, door, false);
            DressOpening(shell.transform, m, window, true, false, true);
            DressOpening(shell.transform, m, door, false, true, true);
            ExteriorKitchen(exterior.transform, m);
            Skirting(shell.transform, m.Wood, door.Center, true);

            PlaceModel("Assets/Art/CC0/refrigerator/refrigerator.obj", furniture.transform, "KR01_Fridge",
                Quaternion.identity, 0.55f, 0f, Fit.Height, RoomSpec.FridgeH, 0f, "fridge", 0f, true, 0.02f);
            PlaceModel("Assets/Art/CC0/kitchen-counter/kitchen-counter.obj", furniture.transform, "KitchenCounter_0",
                Quaternion.identity, 1.39f, 0f, Fit.Worktop, RoomSpec.Worktop, 0f, "counter", 0f, true, 0.02f);
            PlaceModel("Assets/Art/CC0/kitchen-sink/kitchen-sink.obj", furniture.transform, "KW01_Sink",
                Quaternion.identity, 2.22f, 0f, Fit.Worktop, RoomSpec.Worktop, 0f, "sink", 0f, true, 0.02f);
            PlaceModel("Assets/Art/CC0/kitchen-counter/kitchen-counter.obj", furniture.transform, "KitchenCounter_1",
                Quaternion.identity, 3.05f, 0f, Fit.Worktop, RoomSpec.Worktop, 0f, "counter", 0f, true, 0.02f);
            PlaceModel("Assets/Art/CC0/oven/oven.obj", furniture.transform, "KA01_Appliance_Stove",
                Quaternion.identity, 3.70f, 0f, Fit.Worktop, RoomSpec.Worktop, 0f, "stove", 0f, true, 0.02f);

            Hood(furniture.transform, m.Metal, 3.70f);
            UpperCabinets(furniture.transform, m);
            Backsplash(shell.transform, m.Tile);
            var shelf = WallShelf(furniture.transform, m.Wood);

            Island(furniture.transform, m.Worktop, m.Wood);
            PlaceModel("Assets/Art/CC0/mixing-bowl/mixing-bowl.obj", tasks.transform, "KB01_Bowl",
                Quaternion.identity, 2.15f, 2.05f, Fit.MaxAxis, 0.26f, RoomSpec.Worktop, "bowl", 0f, false, 0f);
            PlaceModel("Assets/Art/CC0/Kenney/tomato.fbx", tasks.transform, "KT01_Tomato",
                Quaternion.identity, 2.55f, 2.25f, Fit.MaxAxis, 0.09f, RoomSpec.Worktop, "tomato", 0f, false, 0f);
            PlaceModel("Assets/Art/CC0/Kenney/cooking-spoon.fbx", tasks.transform, "KS01_Spoon",
                Quaternion.Euler(0f, 25f, 0f), 2.75f, 2.05f, Fit.MaxAxis, 0.26f, RoomSpec.Worktop, "spoon", 0f, false, 0f);
            PlaceModel("Assets/Art/CC0/Kenney/cooking-spoon.fbx", tasks.transform, "KS02_Spoon",
                Quaternion.Euler(0f, -15f, 0f), 2.85f, 2.22f, Fit.MaxAxis, 0.26f, RoomSpec.Worktop, "spoon", 0f, false, 0f);
            var runner = Primitive(tasks.transform, "Runner", PrimitiveType.Cube, m.Accent,
                new Vector3(2.45f, RoomSpec.Worktop + 0.004f, 2.15f), new Vector3(0.55f, 0.008f, 0.28f));
            Ignore(runner);

            PlaceModel("Assets/Art/CC0/cutting-board/cutting-board.obj", clutter.transform, "CuttingBoard",
                Quaternion.identity, 2.85f, 0.36f, Fit.MaxAxis, 0.38f, RoomSpec.Worktop, "board", 0f, false, 0f);
            PlaceModel("Assets/Art/CC0/cutlery-set/cutlery-set.obj", clutter.transform, "Cutlery",
                Quaternion.identity, 3.25f, 0.32f, Fit.MaxAxis, 0.18f, RoomSpec.Worktop, "cutlery", 0f, false, 0f);
            var pot = Primitive(tasks.transform, "Placeholder_Pot", PrimitiveType.Cylinder, m.Dark,
                new Vector3(3.55f, RoomSpec.Worktop + 0.06f, 0.36f), new Vector3(0.20f, 0.12f, 0.20f));
            var lid = Primitive(pot.transform, "Placeholder_PotLid", PrimitiveType.Cylinder, m.Metal,
                new Vector3(3.55f, RoomSpec.Worktop + 0.13f, 0.36f), new Vector3(0.14f, 0.02f, 0.14f));
            Ignore(lid);
            Primitive(tasks.transform, "Placeholder_Pan", PrimitiveType.Cylinder, m.Metal,
                new Vector3(3.90f, RoomSpec.Worktop + 0.015f, 0.40f), new Vector3(0.24f, 0.03f, 0.24f));
            PlaceModel("Assets/Art/CC0/cheese-wheel/cheese-wheel.obj", tasks.transform, "Loaf",
                Quaternion.identity, 3.55f, 0.52f, Fit.MaxAxis, 0.14f, RoomSpec.Worktop, "loaf", 0f, false, 0f);

            PlantOn(shelf, new Vector3(-0.18f, 0.02f, 0.02f), m.Plant, m.Dark);
            CanisterOn(shelf, new Vector3(0.12f, 0.02f, 0.02f), m.Dark);
            RailOn(shelf, new Vector3(0.28f, 0.03f, 0.02f), m.Wood);
            HookAndTowel(furniture.transform, m, new Vector3(2.55f, 1.32f, 0.04f));

            PlayArea(play.transform, m.Decal, null, new Vector2(1.10f, 3.00f), new Vector2(4.10f, 4.60f), new Vector3(1.7f, 0.02f, 3.7f));
            ScalePole(env.transform, new Vector3(0.40f, 0f, 4.30f));
            Shot("cooking_guidance", new Vector3(1.60f, 0f, 3.90f), RoomSpec.Eye, new Vector3(2.45f, 0f, 2.15f), 0.9f);
            Shot("cooking_overview", new Vector3(0.45f, 0f, 4.35f), 2.4f, new Vector3(3.2f, 0f, 1.2f), 1.0f);
            Shot("cooking_counter", new Vector3(2.35f, 0f, 1.75f), 1.55f, new Vector3(2.9f, 0f, 0.35f), 1.0f);
            Shot("cooking_table", new Vector3(2.45f, 0f, 3.20f), RoomSpec.Eye, new Vector3(2.45f, 0f, 2.15f), 0.7f);
            Shot("cooking_avatar", new Vector3(2.90f, 0f, 4.20f), 1.50f, new Vector3(4.0f, 0f, 1.8f), 1.0f);
            Shot("cooking_corners", new Vector3(4.40f, 0f, 3.50f), 1.70f, new Vector3(5.45f, 0f, 1.50f), 1.4f);
            Shot("cooking_scale_ref", new Vector3(1.50f, 0f, 3.40f), RoomSpec.Eye, new Vector3(0.40f, 0f, 4.30f), 0.9f);

            var sun = FinishRoom(m, true, Hex("FFE2B0"), 0.8f, 90f,
                new Vector3(1.60f, 0f, 3.90f), new Vector3(2.45f, 0.9f, 2.15f),
                new Vector3(4.80f, 0f, 2.60f), new Vector3(2.45f, 0.9f, 2.15f),
                "Placeholder_Amb_Kitchen");
            BakedPoint("Pendant", Hex("FFD9A0"), 2f, 3.5f, new Vector3(2.45f, 2.15f, 2.15f));
            Primitive(furniture.transform, "PendantShade", PrimitiveType.Cylinder, m.Metal,
                new Vector3(2.45f, 2.28f, 2.15f), new Vector3(0.28f, 0.06f, 0.28f));
            BakedPoint("UnderCabinet_A", Hex("FFE2B8"), 0.6f, 1.6f, new Vector3(1.70f, 1.40f, 0.45f));
            BakedPoint("UnderCabinet_B", Hex("FFE2B8"), 0.6f, 1.6f, new Vector3(2.60f, 1.40f, 0.45f));
            Probes(new[]
            {
                new Vector3(1.6f, 0.4f, 3.4f), new Vector3(2.6f, 0.4f, 3.4f), new Vector3(3.6f, 0.4f, 3.4f),
                new Vector3(1.6f, 1.3f, 4.2f), new Vector3(2.6f, 1.3f, 4.2f), new Vector3(3.6f, 1.3f, 4.2f),
                new Vector3(2.45f, 0.4f, 2.15f), new Vector3(2.45f, 1.2f, 2.15f),
                new Vector3(1.8f, 0.5f, 0.45f), new Vector3(3.2f, 0.5f, 0.45f), new Vector3(3.2f, 1.3f, 0.45f),
                new Vector3(4.6f, 0.5f, 2.6f), new Vector3(4.6f, 1.4f, 2.6f),
            });
            SetStatic(shell);
            SetStatic(exterior);
            SetStatic(furniture);
            SetStatic(play);
            RenderSettings.sun = sun;
            int snapFails = SurfaceSnapper.Run(false, "Docs/SURFACE_REPORT_kitchen.txt");
            int shellFails = RoomShellVerifier.Verify("Docs/SHELL_REPORT_kitchen.txt");
            if (snapFails > 0) Debug.LogError("Kitchen surface failures: " + snapFails);
            if (shellFails > 0) Debug.LogError("Kitchen shell failures: " + shellFails);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/CookingGuidance.unity");
        }

        static void BuildWorkshop(Mats m)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var env = Folder("Environment");
            var shell = Folder("Shell", env.transform);
            var exterior = Folder("Exterior", env.transform);
            var furniture = Folder("Furniture", env.transform);
            var tasks = Folder("TaskObjects", env.transform);
            var clutter = Folder("Clutter", env.transform);
            var play = Folder("PlayArea", env.transform);

            var window = new Hole { Center = 3.4f, Width = 1.0f, Sill = 1.30f, Height = 0.8f, Door = false };
            var door = new Hole { Center = 0.70f, Width = 0.90f, Sill = 0f, Height = 2.05f, Door = true };
            BuildShell(shell.transform, m, window, false, door, true);
            DressOpening(shell.transform, m, window, true, false, false);
            DressOpening(shell.transform, m, door, false, true, false);
            ExteriorWorkshop(exterior.transform, m);
            Skirting(shell.transform, m.Steel, door.Center, true);

            PlaceModel("Assets/Art/CC0/workbench/workbench.obj", furniture.transform, "PW01_Workbench",
                Quaternion.identity, 2.45f, 1.00f, Fit.Worktop, RoomSpec.BenchTop, 0f, null, 2.0f, false, 0f);
            var pc = PlaceCase(tasks.transform);
            PlaceModel("Assets/Art/CC0/motherboard/motherboard.obj", tasks.transform, "PM01_Motherboard",
                Quaternion.Euler(90f, 180f, 0f), 0f, 0f, Fit.UniformScale, 1f, 0f, "board", 0f, false, 0f);
            PlaceModel("Assets/Art/CC0/power-supply-unit/power-supply-unit.obj", tasks.transform, "PS01_PowerSupply",
                Quaternion.Euler(0f, 180f, 0f), 0f, 0f, Fit.Height, 0.086f, 0f, "psu", 0f, false, 0f);
            PositionInsideCase(pc);

            float top = RoomSpec.BenchTop;
            PlaceModel("Assets/Art/CC0/cpu-cooler/cpu-cooler.obj", tasks.transform, "CPUCooler_Bench",
                Quaternion.identity, 2.15f, 1.05f, Fit.SeatHeight, 0.16f, top, "cooler", 0f, false, 0f);
            PlaceModel("Assets/Art/CC0/cpu/cpu.obj", tasks.transform, "PU01_CPU_Bench",
                Quaternion.identity, 2.40f, 0.95f, Fit.MaxAxis, 0.06f, top, "cpu", 0f, false, 0f);
            PlaceModel("Assets/Art/CC0/ram-stick/ram-stick.obj", tasks.transform, "PR01_RAM_Stick",
                Quaternion.Euler(90f, 0f, 0f), 2.58f, 1.05f, Fit.UniformScale, 1f, top, "ram", 0f, false, 0f);
            PlaceModel("Assets/Art/CC0/ssd/ssd.obj", tasks.transform, "PD01_SSD",
                Quaternion.identity, 2.78f, 0.95f, Fit.MaxAxis, 0.10f, top, "ssd", 0f, false, 0f);
            Primitive(tasks.transform, "Placeholder_HDD", PrimitiveType.Cube, m.Metal,
                new Vector3(2.98f, top + 0.013f, 1.00f), new Vector3(0.147f, 0.026f, 0.102f));
            Primitive(tasks.transform, "Placeholder_Bracket_B1", PrimitiveType.Cube, m.Accent,
                new Vector3(3.16f, top + 0.006f, 0.95f), new Vector3(0.08f, 0.012f, 0.04f));
            Primitive(tasks.transform, "Placeholder_Bracket_B2", PrimitiveType.Cube, m.Dark,
                new Vector3(3.30f, top + 0.006f, 1.05f), new Vector3(0.08f, 0.012f, 0.04f));
            PlaceModel("Assets/Art/CC0/graphics-card/graphics-card.obj", tasks.transform, "PG01_GPU",
                Quaternion.Euler(0f, 90f, 0f), 2.35f, 1.22f, Fit.MaxAxis, 0.28f, top, "gpu", 0f, false, 0f);

            Station(furniture.transform, m.Worktop, m.Steel);
            PlaceModel("Assets/Art/CC0/cpu/cpu.obj", tasks.transform, "PU01_CPU_Station",
                Quaternion.identity, 0.42f, 2.20f, Fit.MaxAxis, 0.06f, RoomSpec.StationTop, "cpu", 0f, false, 0f);
            PlaceModel("Assets/Art/CC0/cpu-cooler/cpu-cooler.obj", tasks.transform, "CPUCooler_Station",
                Quaternion.identity, 0.70f, 2.35f, Fit.SeatHeight, 0.16f, RoomSpec.StationTop, "cooler", 0f, false, 0f);
            var screws = new GameObject("ScrewTray");
            screws.transform.SetParent(tasks.transform, true);
            screws.transform.position = FlipPoint(new Vector3(0.95f, RoomSpec.StationTop, 2.20f));
            for (int i = 0; i < 4; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = "Placeholder_Screw_" + i;
                s.transform.SetParent(screws.transform, false);
                s.transform.localPosition = new Vector3((i - 1.5f) * 0.012f, 0.006f, ((i % 2) - 0.5f) * 0.012f);
                s.transform.localScale = Vector3.one * 0.010f;
                s.GetComponent<Renderer>().sharedMaterial = m.Metal;
            }
            Primitive(tasks.transform, "Placeholder_Bracket_B1_Station", PrimitiveType.Cube, m.Accent,
                new Vector3(0.40f, RoomSpec.StationTop + 0.005f, 2.42f), new Vector3(0.08f, 0.01f, 0.05f));
            Primitive(tasks.transform, "Placeholder_Bracket_B2_Station", PrimitiveType.Cube, m.Metal,
                new Vector3(0.58f, RoomSpec.StationTop + 0.005f, 2.42f), new Vector3(0.08f, 0.01f, 0.05f));
            Primitive(tasks.transform, "Placeholder_Backplate", PrimitiveType.Cube, m.Dark,
                new Vector3(0.85f, RoomSpec.StationTop + 0.004f, 2.42f), new Vector3(0.10f, 0.008f, 0.08f));
            Primitive(clutter.transform, "Towel", PrimitiveType.Cube, m.Accent,
                new Vector3(0.62f, RoomSpec.StationTop + 0.008f, 2.18f), new Vector3(0.22f, 0.012f, 0.16f));

            Pegboard(furniture.transform, m);
            Shelves(furniture.transform, clutter.transform, m);
            Lamp(clutter.transform, new Vector3(3.25f, RoomSpec.BenchTop, 0.82f), m.Metal, m.Bulb);
            Monitor(furniture.transform, m);
            Posters(shell.transform, m);
            Primitive(furniture.transform, "Headphones", PrimitiveType.Cube, m.Dark,
                new Vector3(2.15f, 1.55f, 0.06f), new Vector3(0.18f, 0.16f, 0.04f));

            PlayArea(play.transform, m.Decal, m.PlayMat, new Vector2(1.10f, 2.40f), new Vector2(4.00f, 4.20f), new Vector3(2.3f, 0.02f, 3.2f));
            ScalePole(env.transform, new Vector3(5.15f, 0f, 4.30f));
            Shot("pc_assembly", new Vector3(2.24f, 0f, 3.36f), RoomSpec.Eye, new Vector3(2.45f, 0f, 1.00f), 0.9f);
            Shot("pc_overview", new Vector3(5.15f, 0f, 4.35f), 2.4f, new Vector3(2.2f, 0f, 1.0f), 1.0f);
            Shot("pc_bench", new Vector3(2.50f, 0f, 2.10f), 1.50f, new Vector3(2.40f, 0f, 1.05f), 0.95f);
            Shot("pc_parts", new Vector3(1.70f, 0f, 3.20f), 1.50f, new Vector3(0.65f, 0f, 2.30f), 0.85f);
            Shot("pc_shelves", new Vector3(3.20f, 0f, 1.90f), 1.55f, new Vector3(4.30f, 0f, 0.25f), 1.2f);
            Shot("pc_corners", new Vector3(2.60f, 0f, 3.90f), 1.80f, new Vector3(0.15f, 0f, 3.40f), 1.5f);
            Shot("pc_scale_ref", new Vector3(4.40f, 0f, 3.50f), RoomSpec.Eye, new Vector3(5.15f, 0f, 4.30f), 0.9f);

            var sun = FinishRoom(m, false, Hex("BCD4FF"), 0.5f, -90f,
                new Vector3(2.24f, 0f, 3.36f), new Vector3(2.45f, 0.9f, 1.00f),
                new Vector3(4.70f, 0f, 2.40f), new Vector3(2.45f, 0.9f, 1.00f),
                "Placeholder_Amb_Workshop");
            BakedPoint("CeilingFill", Hex("8EC5FF"), 2f, 4.5f, new Vector3(2.8f, 2.35f, 2.4f));
            BakedPoint("LedCyan", Hex("19E6FF"), 1.2f, 2.2f, new Vector3(2.9f, 2.05f, 0.25f));
            BakedPoint("LedMagenta", Hex("B44BFF"), 1.0f, 1.8f, new Vector3(4.6f, 0.55f, 0.35f));
            BakedSpot("MonitorSpot", Hex("4FD8FF"), 1.4f, 2.2f, 70f, new Vector3(5.2f, 1.45f, 3.2f), new Vector3(4.2f, 1.2f, 3.2f));
            Probes(new[]
            {
                new Vector3(1.6f, 0.4f, 2.8f), new Vector3(2.6f, 0.4f, 2.8f), new Vector3(3.5f, 0.4f, 2.8f),
                new Vector3(1.6f, 1.3f, 3.6f), new Vector3(2.6f, 1.3f, 3.6f), new Vector3(3.5f, 1.3f, 3.6f),
                new Vector3(2.45f, 0.5f, 1.0f), new Vector3(2.45f, 1.3f, 1.0f),
                new Vector3(0.65f, 0.4f, 2.3f), new Vector3(0.65f, 1.2f, 2.3f),
                new Vector3(4.6f, 0.5f, 2.4f), new Vector3(4.6f, 1.4f, 0.4f),
            });
            SetStatic(shell);
            SetStatic(exterior);
            SetStatic(furniture);
            SetStatic(play);
            RenderSettings.sun = sun;
            int snapFails = SurfaceSnapper.Run(false, "Docs/SURFACE_REPORT_workshop.txt");
            int shellFails = RoomShellVerifier.Verify("Docs/SHELL_REPORT_workshop.txt");
            if (snapFails > 0) Debug.LogError("Workshop surface failures: " + snapFails);
            if (shellFails > 0) Debug.LogError("Workshop shell failures: " + shellFails);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/PCAssembly.unity");
        }

        static void PositionInsideCase(GameObject pc)
        {
            if (pc == null)
                return;
            var b = BoundsOf(pc);
            var board = GameObject.Find("PM01_Motherboard");
            var psu = GameObject.Find("PS01_PowerSupply");
            if (board != null)
            {
                var bb = BoundsOf(board);
                board.transform.position += new Vector3(b.center.x - bb.center.x, b.min.y + 0.03f - bb.min.y, b.center.z - bb.center.z);
            }
            if (psu != null)
            {
                var pb = BoundsOf(psu);
                psu.transform.position += new Vector3(b.center.x - pb.center.x, b.min.y + 0.02f - pb.min.y, (b.min.z + 0.1f) - pb.center.z);
            }
        }

        static GameObject PlaceCase(Transform parent)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/CC0/pc-case/pc-case_body_only.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/CC0/pc-case/pc-case.obj");
            GameObject go;
            if (prefab == null)
            {
                Debug.LogError("Missing pc-case");
                return Primitive(parent, "PK01_PCCase", PrimitiveType.Cube, LoadMat("Metal"), new Vector3(1.75f, RoomSpec.BenchTop + 0.23f, 1f), new Vector3(0.21f, RoomSpec.CaseH, 0.45f));
            }
            var src = prefab.GetComponentInChildren<MeshRenderer>();
            if (mesh != null && src != null && src.GetComponent<MeshFilter>().sharedMesh != null &&
                mesh.subMeshCount == src.GetComponent<MeshFilter>().sharedMesh.subMeshCount)
            {
                go = new GameObject("PK01_PCCase");
                go.transform.SetParent(parent, false);
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = src.sharedMaterials;
            }
            else
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.name = "PK01_PCCase";
                go.transform.SetParent(parent, false);
                HideNamed(go, "side_panel");
            }
            go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            go.transform.position = Vector3.zero;
            go.transform.localScale = Vector3.one;
            var bounds = BoundsOf(go);
            float scale = RoomSpec.CaseH / Mathf.Max(0.001f, bounds.size.y);
            go.transform.localScale = Vector3.one * scale;
            bounds = BoundsOf(go);
            var world = FlipPoint(new Vector3(1.75f, 0f, 1.00f));
            go.transform.position += new Vector3(world.x - bounds.center.x, RoomSpec.BenchTop - bounds.min.y, world.z - bounds.center.z);
            return go;
        }

        static GameObject PlaceModel(string path, Transform parent, string name, Quaternion rotation, float authorX, float authorZ, Fit fit, float target, float contactY, string partKey, float targetWidth, bool alignMinZ, float zMin)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError("Missing model " + path + " for " + name);
                return Primitive(parent, name, PrimitiveType.Cube, LoadMat("Accent"), new Vector3(authorX, contactY + 0.05f, authorZ), Vector3.one * 0.1f);
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.transform.rotation = rotation;

            float scale;
            if (!string.IsNullOrEmpty(partKey) && PartScale.TryGetValue(partKey, out scale))
            {
                go.transform.localScale = Vector3.one * scale;
            }
            else
            {
                var basisBounds = BoundsOf(go);
                float basis;
                if (fit == Fit.Worktop)
                    basis = Mathf.Max(0.001f, SurfaceSnapper.DominantUpWorldY(go) - basisBounds.min.y);
                else if (fit == Fit.Height || fit == Fit.SeatHeight)
                    basis = Mathf.Max(0.001f, basisBounds.size.y);
                else if (fit == Fit.MaxAxis)
                    basis = Mathf.Max(basisBounds.size.x, Mathf.Max(basisBounds.size.y, basisBounds.size.z));
                else
                    basis = 1f;
                scale = fit == Fit.UniformScale ? target : target / basis;
                if (!string.IsNullOrEmpty(partKey))
                    PartScale[partKey] = scale;
                go.transform.localScale = Vector3.one * scale;
            }

            if (targetWidth > 0.01f)
            {
                var wide = BoundsOf(go);
                if (wide.size.x > 0.001f)
                {
                    var s = go.transform.localScale;
                    s.x *= targetWidth / wide.size.x;
                    go.transform.localScale = s;
                }
            }

            var b = BoundsOf(go);
            float worldX = FlipX(authorX);
            float dx = worldX - b.center.x;
            float dz = alignMinZ ? zMin - b.min.z : authorZ - b.center.z;
            float dy = (fit == Fit.Worktop || fit == Fit.Height) ? 0f - b.min.y : contactY - b.min.y;
            go.transform.position += new Vector3(dx, dy, dz);
            return go;
        }

        static void BuildShell(Transform parent, Mats m, Hole window, bool windowOnRight, Hole door, bool workshopBand)
        {
            float t = RoomSpec.WallT;
            float w = RoomSpec.Width;
            float d = RoomSpec.Depth;
            float h = RoomSpec.Height;
            Primitive(parent, "Floor", PrimitiveType.Cube, m.Floor,
                new Vector3(w * 0.5f, -0.05f, d * 0.5f), new Vector3(w + t * 2f, 0.1f, d + t * 2f));
            Primitive(parent, "Ceiling", PrimitiveType.Cube, m.Ceiling,
                new Vector3(w * 0.5f, h + 0.05f, d * 0.5f), new Vector3(w + t * 2f, 0.1f, d + t * 2f));
            WallAlongX(parent, "Wall_Back", m.Wall, -t * 0.5f, -t, w + t, h, t, null);
            WallAlongX(parent, "Wall_Front", m.Wall, d + t * 0.5f, -t, w + t, h, t, new[] { door });
            var leftHoles = windowOnRight ? null : new[] { window };
            var rightHoles = windowOnRight ? new[] { window } : null;
            WallAlongZ(parent, "Wall_Left", m.WallBand != null ? m.Wall : m.Wall, -t * 0.5f, 0f, d, h, t, leftHoles);
            WallAlongZ(parent, "Wall_Right", m.Wall, w + t * 0.5f, 0f, d, h, t, rightHoles);
            if (m.WallBand != null)
            {
                Primitive(parent, "WallBand_Back", PrimitiveType.Cube, m.WallBand,
                    new Vector3(w * 0.5f, 1.15f, 0.01f), new Vector3(w, 2.3f, 0.02f));
            }
        }

        static void WallAlongX(Transform parent, string name, Material mat, float zCenter, float x0, float x1, float height, float t, Hole[] holes)
        {
            float cursor = x0;
            if (holes != null)
            {
                System.Array.Sort(holes, (a, b) => a.Center.CompareTo(b.Center));
                foreach (var hole in holes)
                {
                    float left = hole.Center - hole.Width * 0.5f;
                    float right = hole.Center + hole.Width * 0.5f;
                    if (left > cursor + 0.001f)
                        Slab(parent, name + "_L", mat, (cursor + left) * 0.5f, height * 0.5f, zCenter, left - cursor, height, t);
                    if (hole.Sill > 0.01f)
                        Slab(parent, name + "_Sill", mat, hole.Center, hole.Sill * 0.5f, zCenter, hole.Width, hole.Sill, t);
                    float head = hole.Sill + hole.Height;
                    if (head < height - 0.001f)
                        Slab(parent, name + "_Head", mat, hole.Center, (head + height) * 0.5f, zCenter, hole.Width, height - head, t);
                    cursor = right;
                }
            }
            if (cursor < x1 - 0.001f)
                Slab(parent, name, mat, (cursor + x1) * 0.5f, height * 0.5f, zCenter, x1 - cursor, height, t);
        }

        static void WallAlongZ(Transform parent, string name, Material mat, float xCenter, float z0, float z1, float height, float t, Hole[] holes)
        {
            float cursor = z0;
            if (holes != null)
            {
                foreach (var hole in holes)
                {
                    float left = hole.Center - hole.Width * 0.5f;
                    float right = hole.Center + hole.Width * 0.5f;
                    if (left > cursor + 0.001f)
                        Slab(parent, name + "_A", mat, xCenter, height * 0.5f, (cursor + left) * 0.5f, t, height, left - cursor);
                    if (hole.Sill > 0.01f)
                        Slab(parent, name + "_Sill", mat, xCenter, hole.Sill * 0.5f, hole.Center, t, hole.Sill, hole.Width);
                    float head = hole.Sill + hole.Height;
                    if (head < height - 0.001f)
                        Slab(parent, name + "_Head", mat, xCenter, (head + height) * 0.5f, hole.Center, t, height - head, hole.Width);
                    cursor = right;
                }
            }
            if (cursor < z1 - 0.001f)
                Slab(parent, name, mat, xCenter, height * 0.5f, (cursor + z1) * 0.5f, t, height, z1 - cursor);
        }

        static void Slab(Transform parent, string name, Material mat, float x, float y, float z, float sx, float sy, float sz)
        {
            Primitive(parent, name, PrimitiveType.Cube, mat, new Vector3(x, y, z), new Vector3(sx, sy, sz));
        }

        static void DressOpening(Transform parent, Mats m, Hole hole, bool alongZ, bool isDoor, bool positiveOutside)
        {
            float t = RoomSpec.WallT;
            float frame = 0.06f;
            float depth = t + 0.02f;
            Vector3 center;
            Vector3 leafSize;
            if (!alongZ)
            {
                float z = hole.Door || isDoor ? RoomSpec.Depth + 0.01f : 0f;
                if (!isDoor)
                    z = RoomSpec.Depth;
                // front door sits on the front wall; this branch is X-aligned walls (front/back)
                z = isDoor ? RoomSpec.Depth : 0f;
                center = new Vector3(hole.Center, hole.Sill + hole.Height * 0.5f, z);
                TrimAround(parent, m.Wood, center, hole.Width, hole.Height, frame, depth, true);
                leafSize = new Vector3(hole.Width + 0.02f, hole.Height + 0.02f, 0.03f);
            }
            else
            {
                float x = positiveOutside ? RoomSpec.Width : 0f;
                center = new Vector3(x, hole.Sill + hole.Height * 0.5f, hole.Center);
                TrimAround(parent, m.Wood, center, hole.Width, hole.Height, frame, depth, false);
                leafSize = new Vector3(0.03f, hole.Height + 0.02f, hole.Width + 0.02f);
            }

            if (isDoor)
            {
                var leaf = Primitive(parent, "DoorLeaf", PrimitiveType.Cube, m.Wood, center + new Vector3(0f, 0f, alongZ ? 0f : -0.02f), leafSize);
                if (alongZ)
                    leaf.transform.position += positiveOutside ? Vector3.left * 0.02f : Vector3.right * 0.02f;
            }
            else
            {
                var glass = Primitive(parent, "WindowGlass", PrimitiveType.Cube, m.Glass, center, leafSize);
                var col = glass.GetComponent<Collider>();
                if (col != null)
                    col.isTrigger = true;
                var sill = Primitive(parent, "WindowSill", PrimitiveType.Cube, m.Wood,
                    center + Vector3.down * (hole.Height * 0.5f + 0.02f) + (alongZ
                        ? (positiveOutside ? Vector3.left * 0.05f : Vector3.right * 0.05f)
                        : Vector3.forward * 0.05f),
                    alongZ ? new Vector3(0.08f, 0.04f, hole.Width + 0.08f) : new Vector3(hole.Width + 0.08f, 0.04f, 0.08f));
                Ignore(sill);
            }
        }

        static void TrimAround(Transform parent, Material mat, Vector3 center, float width, float height, float frame, float depth, bool alongX)
        {
            if (alongX)
            {
                Primitive(parent, "Frame_L", PrimitiveType.Cube, mat, center + Vector3.left * (width * 0.5f), new Vector3(frame, height, depth));
                Primitive(parent, "Frame_R", PrimitiveType.Cube, mat, center + Vector3.right * (width * 0.5f), new Vector3(frame, height, depth));
                Primitive(parent, "Frame_T", PrimitiveType.Cube, mat, center + Vector3.up * (height * 0.5f), new Vector3(width, frame, depth));
                if (center.y - height * 0.5f > 0.05f)
                    Primitive(parent, "Frame_B", PrimitiveType.Cube, mat, center + Vector3.down * (height * 0.5f), new Vector3(width, frame, depth));
            }
            else
            {
                Primitive(parent, "Frame_L", PrimitiveType.Cube, mat, center + Vector3.back * (width * 0.5f), new Vector3(depth, height, frame));
                Primitive(parent, "Frame_R", PrimitiveType.Cube, mat, center + Vector3.forward * (width * 0.5f), new Vector3(depth, height, frame));
                Primitive(parent, "Frame_T", PrimitiveType.Cube, mat, center + Vector3.up * (height * 0.5f), new Vector3(depth, frame, width));
                if (center.y - height * 0.5f > 0.05f)
                    Primitive(parent, "Frame_B", PrimitiveType.Cube, mat, center + Vector3.down * (height * 0.5f), new Vector3(depth, frame, width));
            }
        }

        static void Skirting(Transform parent, Material mat, float doorCenter, bool doorOnFront)
        {
            float h = 0.10f;
            float t = 0.025f;
            float y = h * 0.5f;
            float w = RoomSpec.Width;
            float d = RoomSpec.Depth;
            Primitive(parent, "Skirting_Back", PrimitiveType.Cube, mat, new Vector3(w * 0.5f, y, t * 0.5f), new Vector3(w, h, t));
            if (doorOnFront)
            {
                float left = doorCenter - 0.50f;
                float right = doorCenter + 0.50f;
                if (left > 0.05f)
                    Primitive(parent, "Skirting_Front_A", PrimitiveType.Cube, mat, new Vector3(left * 0.5f, y, d - t * 0.5f), new Vector3(left, h, t));
                if (right < w - 0.05f)
                    Primitive(parent, "Skirting_Front_B", PrimitiveType.Cube, mat, new Vector3((right + w) * 0.5f, y, d - t * 0.5f), new Vector3(w - right, h, t));
            }
            else
            {
                Primitive(parent, "Skirting_Front", PrimitiveType.Cube, mat, new Vector3(w * 0.5f, y, d - t * 0.5f), new Vector3(w, h, t));
            }
            Primitive(parent, "Skirting_Left", PrimitiveType.Cube, mat, new Vector3(t * 0.5f, y, d * 0.5f), new Vector3(t, h, d));
            Primitive(parent, "Skirting_Right", PrimitiveType.Cube, mat, new Vector3(w - t * 0.5f, y, d * 0.5f), new Vector3(t, h, d));
        }

        static void ExteriorKitchen(Transform parent, Mats m)
        {
            float x = RoomSpec.Width + 2.2f;
            Primitive(parent, "Lawn", PrimitiveType.Cube, m.Lawn, new Vector3(x, -0.02f, 1.6f), new Vector3(4.2f, 0.04f, 4.5f));
            Primitive(parent, "TreeTrunk", PrimitiveType.Cylinder, m.Trunk, new Vector3(x + 0.3f, 0.55f, 1.3f), new Vector3(0.18f, 1.1f, 0.18f));
            Primitive(parent, "TreeCanopy_A", PrimitiveType.Sphere, m.Canopy, new Vector3(x + 0.3f, 1.55f, 1.3f), new Vector3(1.1f, 0.7f, 1.0f));
            Primitive(parent, "TreeCanopy_B", PrimitiveType.Sphere, m.Canopy, new Vector3(x + 0.55f, 1.35f, 1.55f), new Vector3(0.7f, 0.55f, 0.7f));
            Primitive(parent, "TreeCanopy_C", PrimitiveType.Sphere, m.Plant, new Vector3(x + 0.05f, 1.25f, 1.05f), new Vector3(0.6f, 0.5f, 0.6f));
            Primitive(parent, "Horizon", PrimitiveType.Cube, m.Horizon, new Vector3(x + 2.4f, 1.6f, 1.6f), new Vector3(0.1f, 3.2f, 8f));
            Hall(parent, m.Dark, new Vector3(4.85f, 1.1f, RoomSpec.Depth + 0.7f));
        }

        static void ExteriorWorkshop(Transform parent, Mats m)
        {
            float x = -2.0f;
            Primitive(parent, "Lawn", PrimitiveType.Cube, m.Lawn, new Vector3(x, -0.02f, 3.4f), new Vector3(3.6f, 0.04f, 3.2f));
            Primitive(parent, "Hedge", PrimitiveType.Cube, m.Canopy, new Vector3(x - 0.2f, 0.55f, 3.4f), new Vector3(0.5f, 1.1f, 2.4f));
            Primitive(parent, "Horizon", PrimitiveType.Cube, m.Horizon, new Vector3(x - 2.4f, 0.4f, 3.4f), new Vector3(0.08f, 0.5f, 6f));
            Hall(parent, m.Dark, new Vector3(0.70f, 1.1f, RoomSpec.Depth + 0.7f));
        }

        static void Hall(Transform parent, Material mat, Vector3 authorCenter)
        {
            Primitive(parent, "DarkHall", PrimitiveType.Cube, mat, authorCenter, new Vector3(1.3f, 2.3f, 0.8f));
        }

        static void Hood(Transform parent, Material metal, float authorX)
        {
            Primitive(parent, "RangeHood", PrimitiveType.Cube, metal, new Vector3(authorX, 1.80f, 0.22f), new Vector3(0.76f, 0.30f, 0.42f));
            Primitive(parent, "RangeHoodDuct", PrimitiveType.Cube, metal, new Vector3(authorX, 2.25f, 0.16f), new Vector3(0.30f, 0.60f, 0.30f));
        }

        static void UpperCabinets(Transform parent, Mats m)
        {
            float[] centers = { 1.34f, 2.05f, 2.76f };
            foreach (var x in centers)
            {
                var body = Primitive(parent, "UpperCabinet", PrimitiveType.Cube, m.Upper, new Vector3(x, 1.80f, 0.175f), new Vector3(0.66f, 0.70f, 0.35f));
                Primitive(body.transform, "Door", PrimitiveType.Cube, m.Upper, new Vector3(x, 1.80f, 0.36f), new Vector3(0.58f, 0.62f, 0.02f));
                Primitive(body.transform, "Handle", PrimitiveType.Cube, m.Metal, new Vector3(x + 0.22f, 1.72f, 0.39f), new Vector3(0.012f, 0.10f, 0.02f));
            }
        }

        static void Backsplash(Transform parent, Material tile)
        {
            Primitive(parent, "Backsplash", PrimitiveType.Cube, tile, new Vector3(2.50f, 1.18f, 0.012f), new Vector3(3.00f, 0.54f, 0.02f));
        }

        static Transform WallShelf(Transform parent, Material wood)
        {
            var board = Primitive(parent, "WallShelf_Board", PrimitiveType.Cube, wood, new Vector3(1.70f, 1.21f, 0.10f), new Vector3(0.70f, 0.02f, 0.16f));
            Primitive(parent, "WallShelf_Bracket_L", PrimitiveType.Cube, wood, new Vector3(1.42f, 1.14f, 0.08f), new Vector3(0.04f, 0.12f, 0.10f));
            Primitive(parent, "WallShelf_Bracket_R", PrimitiveType.Cube, wood, new Vector3(1.98f, 1.14f, 0.08f), new Vector3(0.04f, 0.12f, 0.10f));
            return board.transform;
        }

        static void PlantOn(Transform shelf, Vector3 local, Material leaf, Material pot)
        {
            var root = new GameObject("PlantPot");
            root.transform.SetParent(shelf, false);
            root.transform.localPosition = local;
            var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = "Pot";
            p.transform.SetParent(root.transform, false);
            p.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            p.transform.localScale = new Vector3(0.12f, 0.05f, 0.12f);
            p.GetComponent<Renderer>().sharedMaterial = pot;
            var l = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            l.name = "Plant";
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            l.transform.localScale = new Vector3(0.16f, 0.12f, 0.16f);
            l.GetComponent<Renderer>().sharedMaterial = leaf;
        }

        static void CanisterOn(Transform shelf, Vector3 local, Material mat)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.name = "Canister";
            c.transform.SetParent(shelf, false);
            c.transform.localPosition = local + Vector3.up * 0.07f;
            c.transform.localScale = new Vector3(0.08f, 0.07f, 0.08f);
            c.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static void RailOn(Transform shelf, Vector3 local, Material mat)
        {
            var r = GameObject.CreatePrimitive(PrimitiveType.Cube);
            r.name = "WoodRail";
            r.transform.SetParent(shelf, false);
            r.transform.localPosition = local;
            r.transform.localScale = new Vector3(0.22f, 0.03f, 0.04f);
            r.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static void HookAndTowel(Transform parent, Mats m, Vector3 author)
        {
            Primitive(parent, "TowelHook", PrimitiveType.Cube, m.Metal, author, new Vector3(0.08f, 0.03f, 0.04f));
            Primitive(parent, "WallTowel", PrimitiveType.Cube, m.Accent, author + new Vector3(0f, -0.16f, 0.02f), new Vector3(0.16f, 0.28f, 0.02f));
        }

        static void Island(Transform parent, Material topMat, Material legMat)
        {
            Primitive(parent, "PrepTable_Top", PrimitiveType.Cube, topMat, new Vector3(2.45f, 0.89f, 2.15f), new Vector3(1.50f, 0.04f, 0.80f));
            float y = 0.435f;
            Primitive(parent, "PrepTable_Leg", PrimitiveType.Cube, legMat, new Vector3(1.82f, y, 1.85f), new Vector3(0.06f, 0.87f, 0.06f));
            Primitive(parent, "PrepTable_Leg", PrimitiveType.Cube, legMat, new Vector3(3.08f, y, 1.85f), new Vector3(0.06f, 0.87f, 0.06f));
            Primitive(parent, "PrepTable_Leg", PrimitiveType.Cube, legMat, new Vector3(1.82f, y, 2.45f), new Vector3(0.06f, 0.87f, 0.06f));
            Primitive(parent, "PrepTable_Leg", PrimitiveType.Cube, legMat, new Vector3(3.08f, y, 2.45f), new Vector3(0.06f, 0.87f, 0.06f));
        }

        static void Station(Transform parent, Material topMat, Material legMat)
        {
            Primitive(parent, "PartsStation_Top", PrimitiveType.Cube, topMat, new Vector3(0.65f, 0.88f, 2.30f), new Vector3(0.90f, 0.04f, 0.60f));
            float y = 0.43f;
            Primitive(parent, "PartsStation_Leg", PrimitiveType.Cube, legMat, new Vector3(0.28f, y, 2.08f), new Vector3(0.05f, 0.86f, 0.05f));
            Primitive(parent, "PartsStation_Leg", PrimitiveType.Cube, legMat, new Vector3(1.02f, y, 2.08f), new Vector3(0.05f, 0.86f, 0.05f));
            Primitive(parent, "PartsStation_Leg", PrimitiveType.Cube, legMat, new Vector3(0.28f, y, 2.52f), new Vector3(0.05f, 0.86f, 0.05f));
            Primitive(parent, "PartsStation_Leg", PrimitiveType.Cube, legMat, new Vector3(1.02f, y, 2.52f), new Vector3(0.05f, 0.86f, 0.05f));
        }

        static void Pegboard(Transform parent, Mats m)
        {
            Primitive(parent, "ToolRack", PrimitiveType.Cube, m.Peg, new Vector3(2.90f, 1.65f, 0.02f), new Vector3(1.00f, 0.70f, 0.025f));
            float[] xs = { 2.60f, 2.80f, 3.05f, 3.25f };
            for (int i = 0; i < xs.Length; i++)
            {
                var peg = Primitive(parent, "Peg_" + i, PrimitiveType.Cylinder, m.Metal, new Vector3(xs[i], 1.85f, 0.05f), new Vector3(0.02f, 0.04f, 0.02f));
                peg.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            Primitive(parent, "Tool_Screwdriver", PrimitiveType.Cube, m.ToolRed, new Vector3(2.60f, 1.62f, 0.05f), new Vector3(0.03f, 0.22f, 0.03f));
            Primitive(parent, "Tool_Wrench", PrimitiveType.Cube, m.ToolYellow, new Vector3(2.80f, 1.58f, 0.05f), new Vector3(0.16f, 0.04f, 0.03f));
            Primitive(parent, "Tool_Pliers", PrimitiveType.Cube, m.ToolRed, new Vector3(3.10f, 1.55f, 0.05f), new Vector3(0.05f, 0.18f, 0.03f));
            Primitive(parent, "Tool_Level", PrimitiveType.Cube, m.ToolYellow, new Vector3(3.28f, 1.72f, 0.05f), new Vector3(0.22f, 0.04f, 0.03f));
        }

        static void Shelves(Transform parent, Transform clutter, Mats m)
        {
            float x = 4.65f;
            Primitive(parent, "ShelfUpright_L", PrimitiveType.Cube, m.Steel, new Vector3(3.92f, 0.95f, 0.20f), new Vector3(0.04f, 1.90f, 0.40f));
            Primitive(parent, "ShelfUpright_R", PrimitiveType.Cube, m.Steel, new Vector3(5.38f, 0.95f, 0.20f), new Vector3(0.04f, 1.90f, 0.40f));
            float[] tops = { 0.15f, 0.65f, 1.15f, 1.65f };
            var bins = new[] { m.BinA, m.BinB, m.BinC, m.BinA };
            for (int i = 0; i < tops.Length; i++)
            {
                Primitive(parent, "Shelf_" + i, PrimitiveType.Cube, m.Wood, new Vector3(x, tops[i] - 0.015f, 0.20f), new Vector3(1.46f, 0.03f, 0.38f));
            }
            Primitive(clutter, "StorageBin_A", PrimitiveType.Cube, bins[0], new Vector3(4.20f, 0.15f + 0.08f, 0.20f), new Vector3(0.28f, 0.16f, 0.24f));
            Primitive(clutter, "StorageBin_B", PrimitiveType.Cube, bins[1], new Vector3(4.70f, 0.65f + 0.08f, 0.20f), new Vector3(0.28f, 0.16f, 0.24f));
            Primitive(clutter, "StorageBin_C", PrimitiveType.Cube, bins[2], new Vector3(5.10f, 1.15f + 0.08f, 0.20f), new Vector3(0.28f, 0.16f, 0.24f));
        }

        static void Lamp(Transform parent, Vector3 authorBase, Material metal, Material bulb)
        {
            var root = new GameObject("DeskLamp");
            root.transform.SetParent(parent, true);
            root.transform.position = FlipPoint(authorBase);
            root.transform.rotation = Quaternion.identity;
            LocalPrimitive(root.transform, "DeskLampBase", PrimitiveType.Cylinder, metal, new Vector3(0f, 0.015f, 0f), new Vector3(0.14f, 0.03f, 0.14f));
            LocalPrimitive(root.transform, "DeskLampArm", PrimitiveType.Cylinder, metal, new Vector3(0f, 0.16f, 0f), new Vector3(0.025f, 0.14f, 0.025f));
            LocalPrimitive(root.transform, "DeskLampNeck", PrimitiveType.Cube, metal, new Vector3(0.06f, 0.30f, 0f), new Vector3(0.10f, 0.02f, 0.02f));
            LocalPrimitive(root.transform, "DeskLampHead", PrimitiveType.Cube, metal, new Vector3(0.12f, 0.30f, 0f), new Vector3(0.10f, 0.06f, 0.10f));
            LocalPrimitive(root.transform, "DeskLampBulb", PrimitiveType.Sphere, bulb, new Vector3(0.12f, 0.27f, 0f), new Vector3(0.04f, 0.03f, 0.04f));
            var spotGo = new GameObject("DeskLampSpot");
            spotGo.transform.SetParent(root.transform, false);
            spotGo.transform.localPosition = new Vector3(0.12f, 0.28f, 0f);
            spotGo.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
            var light = spotGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = Hex("FFB45C");
            light.intensity = 3f;
            light.range = 2.5f;
            light.spotAngle = 80f;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Baked;
        }

        static void Monitor(Transform parent, Mats m)
        {
            Primitive(parent, "Monitor", PrimitiveType.Cube, m.Dark, new Vector3(5.42f, 1.40f, 3.15f), new Vector3(0.06f, 0.32f, 0.52f));
            var screen = Primitive(parent, "MonitorScreen", PrimitiveType.Cube, m.Screen, new Vector3(5.38f, 1.40f, 3.15f), new Vector3(0.01f, 0.26f, 0.44f));
            Ignore(screen);
        }

        static void Posters(Transform parent, Mats m)
        {
            Primitive(parent, "Poster_A", PrimitiveType.Quad, m.Accent, new Vector3(1.4f, 1.7f, 0.03f), new Vector3(0.42f, 0.55f, 1f));
            Primitive(parent, "Poster_B", PrimitiveType.Quad, m.ToolYellow, new Vector3(4.2f, 1.85f, 0.03f), new Vector3(0.36f, 0.48f, 1f));
        }

        static void LocalPrimitive(Transform parent, string name, PrimitiveType type, Material mat, Vector3 localPos, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && mat != null)
                renderer.sharedMaterial = mat;
        }

        static void PlayArea(Transform parent, Material decal, Material mat, Vector2 min, Vector2 max, Vector3 footprints)
        {
            if (mat != null)
            {
                var center = new Vector3((min.x + max.x) * 0.5f, 0.005f, (min.y + max.y) * 0.5f);
                var size = new Vector3(max.x - min.x, 0.01f, max.y - min.y);
                var slab = Primitive(parent, "PlayMat", PrimitiveType.Cube, mat, center, size);
                var col = slab.GetComponent<Collider>();
                if (col != null)
                    UnityEngine.Object.DestroyImmediate(col);
            }
            var minX = FlipX(max.x);
            var maxX = FlipX(min.x);
            var a = Mathf.Min(minX, maxX);
            var b = Mathf.Max(minX, maxX);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "PlayAreaDecal";
            quad.transform.SetParent(parent, true);
            quad.transform.position = new Vector3((a + b) * 0.5f, 0.02f, (min.y + max.y) * 0.5f);
            quad.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            quad.transform.localScale = new Vector3(b - a, max.y - min.y, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = decal;
            UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
            Primitive(parent, "Footprint_L", PrimitiveType.Cube, decal, footprints + new Vector3(-0.1f, 0f, 0.02f), new Vector3(0.1f, 0.005f, 0.22f));
            Primitive(parent, "Footprint_R", PrimitiveType.Cube, decal, footprints + new Vector3(0.1f, 0f, -0.02f), new Vector3(0.1f, 0.005f, 0.22f));
        }

        static void ScalePole(Transform parent, Vector3 author)
        {
            var root = new GameObject("ScaleReference");
            root.transform.SetParent(parent, false);
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pole.name = "Pole_1_75";
            pole.transform.SetParent(root.transform, false);
            pole.transform.position = FlipPoint(author) + Vector3.up * 0.875f;
            pole.transform.localScale = new Vector3(0.04f, 1.75f, 0.04f);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Cube_0_5";
            cube.transform.SetParent(root.transform, false);
            cube.transform.position = FlipPoint(author) + new Vector3(0.35f, 0.25f, 0f);
            cube.transform.localScale = Vector3.one * 0.5f;
            root.SetActive(false);
        }

        static void Shot(string name, Vector3 authorPos, float eye, Vector3 authorLook, float lookY)
        {
            var go = new GameObject("Shot_" + name);
            var p = FlipPoint(authorPos);
            var l = FlipPoint(authorLook);
            go.transform.position = new Vector3(p.x, eye, p.z);
            go.transform.LookAt(new Vector3(l.x, lookY, l.z));
        }

        static Light FinishRoom(Mats m, bool kitchen, Color sunColor, float intensity, float sunYaw, Vector3 player, Vector3 lookAt, Vector3 avatarPos, Vector3 avatarLook, string ambName)
        {
            RenderSettings.skybox = m.Sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            if (kitchen)
            {
                RenderSettings.ambientSkyColor = Hex("FFF1DA");
                RenderSettings.ambientEquatorColor = Hex("CDB896");
                RenderSettings.ambientGroundColor = Hex("6F5B45");
            }
            else
            {
                RenderSettings.ambientSkyColor = Hex("3A5586");
                RenderSettings.ambientEquatorColor = Hex("2A3C60");
                RenderSettings.ambientGroundColor = Hex("1A2338");
            }
            RenderSettings.fog = false;
            DynamicGI.UpdateEnvironment();

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = sunColor;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.65f;
            light.lightmapBakeType = LightmapBakeType.Mixed;
            lightGo.transform.rotation = Quaternion.Euler(48f, sunYaw, 0f);

            var probeGo = new GameObject("Reflection Probe");
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = 128;
            probe.hdr = true;
            probe.size = new Vector3(RoomSpec.Width, RoomSpec.Height, RoomSpec.Depth);
            probe.center = Vector3.zero;
            probe.boxProjection = true;
            probeGo.transform.position = new Vector3(RoomSpec.Width * 0.5f, 1.4f, RoomSpec.Depth * 0.5f);

            var amb = new GameObject(ambName);
            var source = amb.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0.2f;

            player = FlipPoint(player);
            lookAt = FlipPoint(lookAt);
            var start = new GameObject("PlayerStart");
            start.transform.position = player;
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.fieldOfView = 95f;
            if (camGo.GetComponent<UniversalAdditionalCameraData>() == null)
                camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.AddComponent<AudioListener>();
            camGo.transform.SetParent(start.transform, false);
            camGo.transform.position = player + Vector3.up * RoomSpec.Eye;
            camGo.transform.LookAt(lookAt);

            PlaceAvatar(avatarPos, avatarLook);
            return light;
        }

        static void PlaceAvatar(Vector3 authorPos, Vector3 authorLook)
        {
            var avatarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AvatarPath);
            if (avatarPrefab == null)
            {
                Debug.LogError("Avatar prefab missing at " + AvatarPath);
                return;
            }
            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(avatarPrefab);
            var pos = FlipPoint(authorPos);
            var look = FlipPoint(authorLook);
            avatar.transform.position = pos;
            look.y = pos.y;
            if ((look - pos).sqrMagnitude > 0.01f)
                avatar.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            var body = BodyBounds(avatar);
            if (body.size.y > 0.2f)
                avatar.transform.position += Vector3.up * (0f - body.min.y);
            body = BodyBounds(avatar);
            if (body.min.x < 0.2f)
                avatar.transform.position += Vector3.right * (0.2f - body.min.x);
            if (body.max.x > RoomSpec.Width - 0.2f)
                avatar.transform.position += Vector3.left * (body.max.x - (RoomSpec.Width - 0.2f));
            if (body.min.z < 0.2f)
                avatar.transform.position += Vector3.forward * (0.2f - body.min.z);
            if (body.max.z > RoomSpec.Depth - 0.2f)
                avatar.transform.position += Vector3.back * (body.max.z - (RoomSpec.Depth - 0.2f));
            body = BodyBounds(avatar);
            var halo = FindDeep(avatar.transform, "StatusHaloRing");
            if (halo != null)
                halo.position = new Vector3(body.center.x, body.max.y - 0.04f, body.center.z);
            var card = FindDeep(avatar.transform, "WorldGuidanceCard");
            if (card != null)
                card.gameObject.SetActive(false);
            var controller = avatar.GetComponent<global::HorizonVR.HorizonAvatarController>();
            if (controller != null)
            {
                controller.ShowFloatingCard = false;
                if (controller.SpeechCardRoot != null)
                    controller.SpeechCardRoot.gameObject.SetActive(false);
            }
        }

        static void BakedPoint(string name, Color color, float intensity, float range, Vector3 author)
        {
            var go = new GameObject(name);
            go.transform.position = FlipPoint(author);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Baked;
        }

        static void BakedSpot(string name, Color color, float intensity, float range, float angle, Vector3 author, Vector3 look)
        {
            var go = new GameObject(name);
            go.transform.position = FlipPoint(author);
            go.transform.LookAt(FlipPoint(look));
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Baked;
        }

        static void Probes(Vector3[] authoring)
        {
            var probes = new GameObject("Light Probe Group");
            var group = probes.AddComponent<LightProbeGroup>();
            var positions = new Vector3[authoring.Length];
            for (int i = 0; i < authoring.Length; i++)
                positions[i] = FlipPoint(authoring[i]);
            group.probePositions = positions;
        }

        static void ApplyLightingAsset()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingPath);
            if (settings == null)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, LightingPath);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapper = LightingSettings.Lightmapper.UnityComputeGPU;
            settings.lightmapResolution = 16f;
            settings.lightmapMaxSize = 1024;
            settings.lightmapPadding = 2;
            EditorUtility.SetDirty(settings);
            Lightmapping.lightingSettings = settings;
        }

        static int WriteScaleAudit()
        {
            var sb = new StringBuilder();
            int fails = 0;
            fails += AuditScene("Assets/Scenes/CookingGuidance.unity", true, sb);
            fails += AuditScene("Assets/Scenes/PCAssembly.unity", false, sb);
            sb.Insert(0, "fails=" + fails + "\n");
            File.WriteAllText("Docs/SCALE_AUDIT.txt", sb.ToString());
            return fails;
        }

        static int AuditScene(string path, bool kitchen, StringBuilder sb)
        {
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int fails = 0;
            sb.AppendLine("== " + path);
            var ceiling = GameObject.Find("Ceiling");
            fails += Expect("ceiling", ceiling != null ? BoundsOf(ceiling).min.y : -1f, RoomSpec.Height, 0.05f, sb);
            fails += AuditAvatar(sb);
            if (kitchen)
            {
                var fridge = GameObject.Find("KR01_Fridge");
                if (fridge == null) { sb.AppendLine("FAIL fridge missing"); fails++; }
                else
                {
                    var b = BoundsOf(fridge);
                    fails += Expect("fridge.height", b.size.y, RoomSpec.FridgeH, 0.05f, sb);
                    fails += ExpectUniform(fridge, sb);
                    var e = fridge.transform.eulerAngles;
                    if (Mathf.Abs(Mathf.DeltaAngle(e.x, 0f)) > 2f || Mathf.Abs(Mathf.DeltaAngle(e.z, 0f)) > 2f)
                    {
                        sb.AppendLine("FAIL fridge tilted " + e);
                        fails++;
                    }
                    else sb.AppendLine("PASS fridge upright");
                    sb.AppendLine("INFO fridge footprint " + b.size.x.ToString("F3") + " x " + b.size.z.ToString("F3"));
                }
                foreach (var counterName in new[] { "KitchenCounter_0", "KitchenCounter_1", "KW01_Sink", "KA01_Appliance_Stove" })
                {
                    var go = GameObject.Find(counterName);
                    if (go == null) { sb.AppendLine("FAIL missing " + counterName); fails++; continue; }
                    float y = SurfaceSnapper.DominantUpWorldY(go);
                    fails += Expect(counterName + ".worktop", y, RoomSpec.Worktop, 0.05f, sb);
                    fails += ExpectUniform(go, sb);
                }
                var top = GameObject.Find("PrepTable_Top");
                if (top == null) { sb.AppendLine("FAIL island missing"); fails++; }
                else
                {
                    var b = BoundsOf(top);
                    fails += Expect("island.width", Mathf.Max(b.size.x, b.size.z), 1.50f, 0.05f, sb);
                    fails += Expect("island.depth", Mathf.Min(b.size.x, b.size.z), 0.80f, 0.05f, sb);
                    fails += Expect("island.top", b.max.y, RoomSpec.Worktop, 0.05f, sb);
                }
                var sill = GameObject.Find("WindowSill");
                if (sill == null) { sb.AppendLine("FAIL sill missing"); fails++; }
                else fails += Expect("window.sill", BoundsOf(sill).max.y, 1.00f, 0.08f, sb);
            }
            else
            {
                var bench = GameObject.Find("PW01_Workbench");
                if (bench == null) { sb.AppendLine("FAIL bench missing"); fails++; }
                else
                {
                    var b = BoundsOf(bench);
                    fails += Expect("bench.width", Mathf.Max(b.size.x, b.size.z), 2.0f, 0.05f, sb);
                    fails += Expect("bench.worktop", SurfaceSnapper.DominantUpWorldY(bench), RoomSpec.BenchTop, 0.05f, sb);
                    var s = bench.transform.localScale;
                    if (Mathf.Abs(s.y - s.z) > 0.03f)
                    {
                        sb.AppendLine("FAIL bench Y/Z scale " + s);
                        fails++;
                    }
                }
                var pc = GameObject.Find("PK01_PCCase");
                if (pc == null) { sb.AppendLine("FAIL case missing"); fails++; }
                else
                {
                    var b = BoundsOf(pc);
                    fails += ExpectRange("case.height", b.size.y, 0.45f, 0.47f, sb);
                    fails += ExpectUniform(pc, sb);
                }
                var station = GameObject.Find("PartsStation_Top");
                if (station == null) { sb.AppendLine("FAIL station missing"); fails++; }
                else
                {
                    var b = BoundsOf(station);
                    fails += Expect("station.top", b.max.y, RoomSpec.StationTop, 0.05f, sb);
                    fails += Expect("station.width", Mathf.Max(b.size.x, b.size.z), 0.90f, 0.05f, sb);
                    fails += Expect("station.depth", Mathf.Min(b.size.x, b.size.z), 0.60f, 0.05f, sb);
                }
            }
            return fails;
        }

        static int AuditAvatar(StringBuilder sb)
        {
            var avatar = GameObject.Find("HorizonAvatar");
            if (avatar == null)
            {
                sb.AppendLine("FAIL avatar missing");
                return 1;
            }
            int fails = 0;
            var s = avatar.transform.localScale;
            if (Mathf.Abs(s.x - 1f) > 0.02f || Mathf.Abs(s.y - 1f) > 0.02f || Mathf.Abs(s.z - 1f) > 0.02f)
            {
                sb.AppendLine("FAIL avatar scale " + s);
                fails++;
            }
            var body = BodyBounds(avatar);
            fails += ExpectRange("avatar.height", body.size.y, 1.70f, 1.80f, sb);
            var card = FindDeep(avatar.transform, "WorldGuidanceCard");
            if (card != null && card.gameObject.activeInHierarchy)
            {
                sb.AppendLine("FAIL cyan card active");
                fails++;
            }
            else sb.AppendLine("PASS cyan card hidden");
            var halo = FindDeep(avatar.transform, "StatusHaloRing");
            if (halo == null)
            {
                sb.AppendLine("FAIL halo missing");
                fails++;
            }
            else
            {
                float dxz = Vector2.Distance(new Vector2(halo.position.x, halo.position.z), new Vector2(body.center.x, body.center.z));
                if (dxz > 0.15f || halo.position.y < body.max.y - 0.25f || halo.position.y > body.max.y + 0.08f)
                {
                    sb.AppendLine("FAIL halo offset dxz=" + dxz.ToString("F3") + " y=" + halo.position.y.ToString("F3") + " head=" + body.max.y.ToString("F3"));
                    fails++;
                }
                else sb.AppendLine("PASS halo on head");
            }
            return fails;
        }

        static int Expect(string label, float actual, float target, float fraction, StringBuilder sb)
        {
            float lim = Mathf.Abs(target) * fraction;
            bool ok = Mathf.Abs(actual - target) <= lim;
            sb.AppendLine((ok ? "PASS " : "FAIL ") + label + " actual=" + actual.ToString("F3", CultureInfo.InvariantCulture) + " target=" + target.ToString("F3", CultureInfo.InvariantCulture));
            return ok ? 0 : 1;
        }

        static int ExpectRange(string label, float actual, float min, float max, StringBuilder sb)
        {
            bool ok = actual >= min && actual <= max;
            sb.AppendLine((ok ? "PASS " : "FAIL ") + label + " actual=" + actual.ToString("F3", CultureInfo.InvariantCulture) + " range=" + min.ToString("F2") + "-" + max.ToString("F2"));
            return ok ? 0 : 1;
        }

        static int ExpectUniform(GameObject go, StringBuilder sb)
        {
            var s = go.transform.localScale;
            bool ok = Mathf.Abs(s.x - s.y) < 0.02f && Mathf.Abs(s.y - s.z) < 0.02f;
            sb.AppendLine((ok ? "PASS " : "FAIL ") + go.name + " uniform " + s);
            return ok ? 0 : 1;
        }

        static Bounds BodyBounds(GameObject avatar)
        {
            Bounds bounds = default;
            bool any = false;
            foreach (var renderer in avatar.GetComponentsInChildren<Renderer>(true))
            {
                if (!CountsAsBody(renderer.transform))
                    continue;
                if (!renderer.enabled)
                    continue;
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return any ? bounds : new Bounds(avatar.transform.position, Vector3.zero);
        }

        static bool CountsAsBody(Transform t)
        {
            while (t != null)
            {
                var n = t.name;
                if (n.Contains("StatusHalo") || n.Contains("ThinkingOrbit") || n.Contains("WorldGuidance") || n.Contains("Speech"))
                    return false;
                t = t.parent;
            }
            return true;
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name)
                    return t;
            return null;
        }

        static void HideNamed(GameObject root, string token)
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (transform.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    transform.gameObject.SetActive(false);
            }
        }

        static Bounds BoundsOf(GameObject go) => SurfaceSnapper.WorldBounds(go);

        static void SetStatic(GameObject go)
        {
            var lightmapped = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic;
            var probed = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (var transform in go.GetComponentsInChildren<Transform>(true))
            {
                if (transform.name == "ScaleReference" || transform.name.StartsWith("Shot_"))
                    continue;
                bool imported = UsesImportedMesh(transform.gameObject);
                GameObjectUtility.SetStaticEditorFlags(transform.gameObject, imported ? probed : lightmapped);
                var renderer = transform.GetComponent<MeshRenderer>();
                if (renderer == null || !imported)
                    continue;
                renderer.receiveGI = ReceiveGI.LightProbes;
                renderer.lightmapIndex = -1;
                renderer.scaleInLightmap = 0f;
            }
        }

        static bool UsesImportedMesh(GameObject go)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(go))
                return true;
            var filter = go.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                return false;
            var path = AssetDatabase.GetAssetPath(filter.sharedMesh);
            return !string.IsNullOrEmpty(path) && path.StartsWith("Assets/");
        }

        static GameObject Folder(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            return go;
        }

        static void Ignore(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
                UnityEngine.Object.DestroyImmediate(col);
        }

        static GameObject Primitive(Transform parent, string name, PrimitiveType type, Material mat, Vector3 center, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            center = FlipPoint(center);
            go.transform.SetParent(parent, true);
            go.transform.position = center;
            go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && mat != null)
                renderer.sharedMaterial = mat;
            return go;
        }

        public static void EnsureFurnitureLayer()
        {
            int layer = LayerMask.NameToLayer("Furniture");
            if (layer < 0)
            {
                var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
                var tagManager = new SerializedObject(assets[0]);
                var layers = tagManager.FindProperty("layers");
                for (int i = 8; i < layers.arraySize; i++)
                {
                    var sp = layers.GetArrayElementAtIndex(i);
                    if (!string.IsNullOrEmpty(sp.stringValue))
                        continue;
                    sp.stringValue = "Furniture";
                    tagManager.ApplyModifiedProperties();
                    layer = i;
                    break;
                }
            }
            FurnitureLayer = layer < 0 ? 0 : layer;
        }

        public static void SetFurnitureLayer(GameObject go)
        {
            if (FurnitureLayer <= 0)
                EnsureFurnitureLayer();
            go.layer = FurnitureLayer;
        }

        static Mats MakeMaterials(bool kitchen)
        {
            var floorTex = kitchen
                ? PlankTexture(TexDir + "/KitchenFloor.png", Hex("B88555"), Hex("9C6B3F"))
                : TileTexture(TexDir + "/WorkshopFloor.png", Hex("6C7480"), Hex("4A515C"), 96);
            var splashTex = TileTexture(TexDir + "/Backsplash.png", Hex("F6F1E6"), Hex("CFC6B4"), 48);
            var pegTex = PegTexture(TexDir + "/Pegboard.png");
            var decalTex = DashedTexture(TexDir + "/PlayAreaDashed.png");
            return new Mats
            {
                Wall = Lit(MatDir + "/" + (kitchen ? "Kitchen" : "Workshop") + "Wall.mat", kitchen ? Hex("F2E2C4") : Hex("2C3E5E"), kitchen ? 0.25f : 0.2f, 0f),
                WallBand = kitchen ? null : Lit(MatDir + "/WorkshopBand.mat", Hex("233049"), 0.2f, 0f),
                Ceiling = Lit(MatDir + "/" + (kitchen ? "Kitchen" : "Workshop") + "Ceiling.mat", kitchen ? Hex("F7F0E4") : Hex("3A5586"), 0.3f, 0f),
                Floor = Lit(MatDir + "/" + (kitchen ? "Kitchen" : "Workshop") + "Floor.mat", Color.white, kitchen ? 0.35f : 0.6f, 0f, floorTex, kitchen ? new Vector2(4f, 6f) : new Vector2(4f, 4f)),
                Tile = Lit(MatDir + "/KitchenTile.mat", Color.white, 0.45f, 0f, splashTex, new Vector2(6f, 2f)),
                Cabinet = Lit(MatDir + "/KitchenCabinet.mat", Hex("5E8C7A"), 0.4f, 0f),
                Upper = Lit(MatDir + "/UpperCabinet.mat", Hex("F1ECE0"), 0.4f, 0f),
                Wood = Lit(MatDir + "/WoodTrim.mat", Hex("6B4A2E"), 0.35f, 0f),
                Worktop = Lit(MatDir + "/Worktop.mat", kitchen ? Hex("B98A5B") : Hex("C9A26A"), 0.4f, 0f),
                Metal = Lit(MatDir + "/Metal.mat", Hex("C7CBD0"), 0.55f, 0.65f),
                Dark = Lit(MatDir + "/Dark.mat", Hex("1A2338"), 0.4f, 0.15f),
                Plant = Lit(MatDir + "/Plant.mat", Hex("4F8A4B"), 0.2f, 0f),
                Accent = Lit(MatDir + "/" + (kitchen ? "Kitchen" : "Workshop") + "Accent.mat", kitchen ? Hex("C8442F") : Hex("1F6F73"), 0.35f, 0f),
                Decal = Transparent(MatDir + "/PlayAreaDecal.mat", new Color(1f, 1f, 1f, 0.85f), decalTex),
                Glass = Transparent(MatDir + "/WindowGlass.mat", new Color(0.75f, 0.88f, 0.95f, 0.18f)),
                Exterior = Lit(MatDir + "/Exterior.mat", Hex("6FA35B"), 0.15f, 0f),
                Lawn = Lit(MatDir + "/" + (kitchen ? "Kitchen" : "Workshop") + "Lawn.mat", kitchen ? Hex("6FA35B") : Hex("3E5A40"), 0.15f, 0f),
                Canopy = Lit(MatDir + "/Canopy.mat", Hex("4F8A4B"), 0.2f, 0f),
                Trunk = Lit(MatDir + "/Trunk.mat", Hex("6B4A2E"), 0.3f, 0f),
                Horizon = Lit(MatDir + "/" + (kitchen ? "Kitchen" : "Workshop") + "Horizon.mat", kitchen ? Hex("F3E4C8") : Hex("E7A97B"), 0.2f, 0f),
                Sky = Sky(MatDir + "/" + (kitchen ? "Kitchen" : "Workshop") + "Sky.mat", kitchen ? Hex("8FC3EA") : Hex("5C7DB8"), kitchen ? Hex("F3E4C8") : Hex("E7A97B")),
                Bulb = Emissive(MatDir + "/LampBulb.mat", Hex("FFC477"), 2.2f),
                Peg = Lit(MatDir + "/Pegboard.mat", Color.white, 0.3f, 0f, pegTex, Vector2.one),
                ToolRed = Lit(MatDir + "/ToolRed.mat", Hex("D6402B"), 0.35f, 0.1f),
                ToolYellow = Lit(MatDir + "/ToolYellow.mat", Hex("F2C230"), 0.35f, 0.05f),
                Steel = Lit(MatDir + "/Steel.mat", Hex("8D96A3"), 0.5f, 0.7f),
                BinA = Lit(MatDir + "/BinTeal.mat", Hex("2F9E8F"), 0.35f, 0.05f),
                BinB = Lit(MatDir + "/BinOrange.mat", Hex("E8743B"), 0.35f, 0.05f),
                BinC = Lit(MatDir + "/BinBlue.mat", Hex("4C7CF0"), 0.35f, 0.05f),
                EmissiveCyan = Emissive(MatDir + "/EmissiveCyan.mat", Hex("19E6FF"), 2.5f),
                EmissiveMagenta = Emissive(MatDir + "/EmissiveMagenta.mat", Hex("B44BFF"), 2f),
                Screen = Emissive(MatDir + "/MonitorScreen.mat", Hex("4FD8FF"), 1.8f),
                PlayMat = Lit(MatDir + "/PlayMat.mat", Hex("1F6F73"), 0.25f, 0f),
            };
        }

        static Material LoadMat(string key)
        {
            if (key == "Metal") return AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Metal.mat");
            if (key == "Dark") return AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Dark.mat");
            return AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/WorkshopAccent.mat");
        }

        static Color Hex(string html)
        {
            if (!html.StartsWith("#"))
                html = "#" + html;
            return ColorUtility.TryParseHtmlString(html, out var color) ? color : Color.magenta;
        }

        static Material Lit(string path, Color color, float smoothness, float metallic, Texture2D tex = null, Vector2? scale = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", scale ?? Vector2.one);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Transparent(string path, Color color, Texture2D tex = null)
        {
            var mat = Lit(path, color, 0.1f, 0f, tex, Vector2.one);
            mat.SetFloat("_Surface", 1f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Emissive(string path, Color color, float multiplier)
        {
            var mat = Lit(path, color, 0.6f, 0f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * multiplier);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Sky(string path, Color tint, Color ground)
        {
            var shader = Shader.Find("Skybox/Procedural");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_SkyTint", tint);
            mat.SetColor("_GroundColor", ground);
            mat.SetFloat("_AtmosphereThickness", 0.8f);
            mat.SetFloat("_Exposure", 1.05f);
            mat.SetFloat("_SunSize", 0.04f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D TileTexture(string path, Color tile, Color grout, int cell)
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool line = (x % cell) < 3 || (y % cell) < 3;
                pixels[y * size + x] = line ? grout : tile;
            }
            return SaveTex(path, tex, pixels, true, false);
        }

        static Texture2D PlankTexture(string path, Color plank, Color seam)
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            int plankH = 48;
            for (int y = 0; y < size; y++)
            {
                int row = y / plankH;
                float shift = ((row * 37) % 10) / 80f;
                var tone = Color.Lerp(plank, Color.white, shift * 0.15f);
                if ((row % 2) == 0)
                    tone = Color.Lerp(tone, seam, 0.08f);
                for (int x = 0; x < size; x++)
                {
                    bool line = (y % plankH) < 2 || ((x + row * 20) % 170) < 2;
                    pixels[y * size + x] = line ? seam : tone;
                }
            }
            return SaveTex(path, tex, pixels, true, false);
        }

        static Texture2D PegTexture(string path)
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var wood = Hex("E0C79B");
            var hole = Hex("6B4A2E");
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int cx = (x % 32) - 16;
                int cy = (y % 32) - 16;
                pixels[y * size + x] = (cx * cx + cy * cy) < 18 ? hole : wood;
            }
            return SaveTex(path, tex, pixels, true, false);
        }

        static Texture2D DashedTexture(string path)
        {
            const int w = 512;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            var clear = new Color(0f, 0f, 0f, 0f);
            var dash = new Color(0.15f, 0.75f, 0.78f, 0.9f);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = clear;
            int border = 6;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool edge = x < border || y < border || x >= w - border || y >= h - border;
                int along = (x < border || x >= w - border) ? y : x;
                if (edge && (along / 14) % 2 == 0)
                    pixels[y * w + x] = dash;
            }
            return SaveTex(path, tex, pixels, false, true);
        }

        static Texture2D SaveTex(string path, Texture2D tex, Color[] pixels, bool repeat, bool alpha)
        {
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.alphaIsTransparency = alpha;
            importer.maxTextureSize = 512;
            importer.mipmapEnabled = !alpha;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
