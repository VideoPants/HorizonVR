using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HorizonVR.EditorTools
{
    /// <summary>
    /// Builds the two standalone environment scenes from the measured wireframe layout.
    /// Run from the menu or via the Unity CLI. Does not modify HorizonVR_StaticEnvironment.
    /// </summary>
    public static class EnvironmentRoomBuilder
    {
        const string MatDir = "Assets/Materials/Rooms";
        const string TexDir = "Assets/Textures/Rooms";
        const string AvatarPath = "Assets/Prefabs/HorizonAvatar.prefab";

        static readonly Quaternion Yaw180 = Quaternion.identity;

        // Facing -Z, Unity puts +X on the left of the screen. The wireframe reads
        // fridge-left and avatar-right, so room X is mirrored about the 10 m width.
        static float FlipX(float x) => 10f - x;

        static void FlipBox(ref Vector3 min, ref Vector3 max)
        {
            float a = FlipX(max.x);
            float b = FlipX(min.x);
            min.x = Mathf.Min(a, b);
            max.x = Mathf.Max(a, b);
        }

        static Vector3 FlipPoint(Vector3 v) => new Vector3(FlipX(v.x), v.y, v.z);

        struct Mats
        {
            public Material Wall;
            public Material Floor;
            public Material Tile;
            public Material Cabinet;
            public Material Wood;
            public Material Metal;
            public Material Dark;
            public Material Plant;
            public Material Accent;
            public Material Decal;
            public Material Glass;
            public Material Exterior;
            public Material Sky;
            public Material Bulb;
        }

        [MenuItem("HorizonVR/Build Environment Rooms")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(TexDir);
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
            Debug.Log("Environment rooms built.");
        }

        public static void OpenBuiltScene(int index)
        {
            var path = index == 0
                ? "Assets/Scenes/CookingGuidance.unity"
                : "Assets/Scenes/PCAssembly.unity";
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        [MenuItem("HorizonVR/Capture Environment Rooms")]
        public static void CaptureAll()
        {
            Capture("Assets/Scenes/CookingGuidance.unity", "Screenshots/CookingGuidance-play.png");
            Capture("Assets/Scenes/PCAssembly.unity", "Screenshots/PCAssembly-play.png");
            Debug.Log("Environment room captures written.");
        }

        static void Capture(string scenePath, string pngPath)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var camGo = GameObject.Find("Main Camera");
            if (camGo == null)
            {
                Debug.LogError("No Main Camera in " + scenePath);
                return;
            }
            var cam = camGo.GetComponent<Camera>();
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = prevActive;
            var full = Path.GetFullPath(pngPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log("Captured " + full);
        }

        static void BuildKitchen(Mats m)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var env = Folder("Environment");
            var shell = Folder("Shell", env.transform);
            var furniture = Folder("Furniture", env.transform);
            var tasks = Folder("TaskObjects", env.transform);
            var clutter = Folder("Clutter", env.transform);
            var play = Folder("PlayArea", env.transform);

            BuildKitchenShell(shell.transform, m);
            var counterRuns = new List<GameObject>();
            counterRuns.AddRange(TileAlongX("Assets/Art/CC0/kitchen-counter/kitchen-counter.obj", furniture.transform, "KitchenCounter",
                Yaw180, new Vector3(1.8f, 0f, 0.05f), new Vector3(2.55f, 1.6f, 1.15f), true));
            counterRuns.AddRange(TileAlongX("Assets/Art/CC0/kitchen-counter/kitchen-counter.obj", furniture.transform, "KitchenCounter",
                Yaw180, new Vector3(3.85f, 0f, 0.05f), new Vector3(5.7f, 1.6f, 1.15f), true));
            var sink = PlaceInBox("Assets/Art/CC0/kitchen-sink/kitchen-sink.obj", furniture.transform, "KW01_Sink",
                Yaw180, new Vector3(0.97f, 0.97f, 0.97f), new Vector3(2.6f, 0f, 0.15f), new Vector3(3.8f, 1.6f, 1.15f));
            var stove = PlaceInBox("Assets/Art/CC0/oven/oven.obj", furniture.transform, "KA01_Appliance_Stove",
                Yaw180, Vector3.one, new Vector3(5.8f, 0f, 0.05f), new Vector3(7.2f, 1.6f, 1.25f));
            PlaceInBox("Assets/Art/CC0/refrigerator/refrigerator.obj", furniture.transform, "KR01_Fridge",
                Yaw180, new Vector3(1.03f, 1.03f, 1.03f), new Vector3(0.2f, 0f, 0.05f), new Vector3(1.8f, 3.6f, 1.2f), true);

            float cookTop = stove != null ? BoundsOf(stove).max.y : 1.6f;
            Primitive(tasks.transform, "Placeholder_Pot", PrimitiveType.Cylinder, m.Dark,
                new Vector3(6.1f, cookTop + 0.11f, 0.52f), new Vector3(0.26f, 0.11f, 0.26f));
            var potLid = Primitive(tasks.transform, "Placeholder_PotLid", PrimitiveType.Cylinder, m.Metal,
                new Vector3(6.1f, cookTop + 0.23f, 0.52f), new Vector3(0.18f, 0.02f, 0.18f));
            potLid.transform.SetParent(GameObject.Find("Placeholder_Pot").transform, true);
            Primitive(tasks.transform, "Placeholder_Pan", PrimitiveType.Cylinder, m.Metal,
                new Vector3(6.95f, cookTop + 0.025f, 0.65f), new Vector3(0.28f, 0.025f, 0.28f));

            Hood(furniture.transform, m.Metal);
            UpperCabinets(furniture.transform, m.Cabinet);
            Backsplash(shell.transform, m.Tile);

            var table = PlaceInBox("Assets/Art/CC0/dining-table/dining-table.obj", furniture.transform, "PrepTable",
                Yaw180, Vector3.one, new Vector3(3.0f, 0f, 3.0f), new Vector3(6.0f, 1.6f, 4.8f), true);
            float top = table != null ? BoundsOf(table).max.y : 1.6f;
            PlaceInBox("Assets/Art/CC0/mixing-bowl/mixing-bowl.obj", tasks.transform, "KB01_Bowl",
                Quaternion.identity, new Vector3(0.43f, 0.43f, 0.43f),
                new Vector3(3.5f, top, 3.4f), new Vector3(3.95f, top + 0.16f, 3.85f));
            PlaceInBox("Assets/Art/CC0/Kenney/tomato.fbx", tasks.transform, "KT01_Tomato",
                Quaternion.identity, new Vector3(0.41f, 0.41f, 0.41f),
                new Vector3(4.5f, top, 3.4f), new Vector3(4.72f, top + 0.1f, 3.62f));
            var spoonRot = new Quaternion(0.6130374f, 0.230354f, -0.19328995f, 0.73058957f);
            PlaceInBox("Assets/Art/CC0/Kenney/cooking-spoon.fbx", tasks.transform, "KS01_Spoon",
                spoonRot, new Vector3(0.24f, 0.24f, 0.24f),
                new Vector3(4.95f, top, 4.05f), new Vector3(5.15f, top + 0.06f, 4.4f));
            PlaceInBox("Assets/Art/CC0/Kenney/cooking-spoon.fbx", tasks.transform, "KS02_Spoon",
                spoonRot, new Vector3(0.24f, 0.24f, 0.24f),
                new Vector3(5.2f, top, 4.15f), new Vector3(5.4f, top + 0.06f, 4.5f));

            float counterTop = CounterTop(counterRuns.ToArray(), sink, 1.6f);
            PlaceInBox("Assets/Art/CC0/cutting-board/cutting-board.obj", clutter.transform, "CuttingBoard",
                Yaw180, Vector3.one, new Vector3(4.55f, counterTop, 0.35f), new Vector3(5.15f, counterTop + 0.04f, 0.85f));
            PlaceInBox("Assets/Art/CC0/cutlery-set/cutlery-set.obj", clutter.transform, "Cutlery",
                Yaw180, Vector3.one, new Vector3(5.2f, counterTop, 0.4f), new Vector3(5.55f, counterTop + 0.08f, 0.8f));
            Plant(clutter.transform, m.Plant, m.Dark, new Vector3(4.15f, counterTop, 0.55f));
            Primitive(clutter.transform, "Towel", PrimitiveType.Cube, m.Accent,
                new Vector3(2.15f, 2.05f, 0.22f), new Vector3(0.28f, 0.36f, 0.04f));

            PlayArea(play.transform, m.Decal, new Vector2(1.0f, 5.4f), new Vector2(6.8f, 7.7f), new Vector3(4.9f, 0.02f, 7.05f));
            var sun = FinishRoom(m, new Color(1f, 0.93f, 0.82f), 1.15f,
                new Vector3(2.9f, 0f, 6.5f), new Vector3(5.6f, 1.25f, 2.4f),
                new Vector3(8.6f, 0f, 4.8f), new Vector3(4.5f, 1.2f, 4.2f),
                "Placeholder_Amb_Kitchen");
            RenderSettings.sun = sun;
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/CookingGuidance.unity");
        }

        static void BuildWorkshop(Mats m)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var env = Folder("Environment");
            var shell = Folder("Shell", env.transform);
            var furniture = Folder("Furniture", env.transform);
            var tasks = Folder("TaskObjects", env.transform);
            var clutter = Folder("Clutter", env.transform);
            var play = Folder("PlayArea", env.transform);

            BuildWorkshopShell(shell.transform, m);
            var bench = PlaceInBox("Assets/Art/CC0/workbench/workbench.obj", furniture.transform, "PW01_Workbench",
                Yaw180, new Vector3(1.89f, 1.11f, 1.11f), new Vector3(2.4f, 0f, 1.0f), new Vector3(6.4f, 1.65f, 2.6f), true);
            float benchTop = bench != null ? BoundsOf(bench).max.y : 1.6f;

            var pcCase = PlaceInBox("Assets/Art/CC0/pc-case/pc-case.obj", tasks.transform, "PK01_PCCase",
                new Quaternion(0.4938114f, -0.5087715f, -0.49107206f, 0.5061129f),
                Vector3.one,
                new Vector3(3.0f, benchTop, 1.2f), new Vector3(4.2f, benchTop + 1.55f, 2.2f), false, true);
            if (pcCase != null)
                HideNamed(pcCase, "side_panel");

            var caseBounds = pcCase != null ? BoundsOf(pcCase) : new Bounds(new Vector3(3.6f, benchTop + 0.7f, 1.7f), new Vector3(1.1f, 1.4f, 0.8f));
            PlaceInBox("Assets/Art/CC0/motherboard/motherboard.obj", tasks.transform, "PM01_Motherboard",
                Quaternion.identity, Vector3.one,
                new Vector3(caseBounds.center.x - 0.28f, caseBounds.center.y - 0.15f, caseBounds.center.z - 0.05f),
                new Vector3(caseBounds.center.x + 0.05f, caseBounds.center.y + 0.45f, caseBounds.center.z + 0.28f), false, true);
            PlaceInBox("Assets/Art/CC0/power-supply-unit/power-supply-unit.obj", tasks.transform, "PS01_PowerSupply",
                new Quaternion(0f, -0.1736482f, 0f, 0.9848078f),
                new Vector3(0.93f, 0.93f, 0.93f),
                new Vector3(caseBounds.center.x - 0.12f, caseBounds.min.y + 0.02f, caseBounds.center.z - 0.08f),
                new Vector3(caseBounds.center.x + 0.16f, caseBounds.min.y + 0.22f, caseBounds.center.z + 0.16f));

            PlaceRow(tasks.transform, benchTop);
            var station = PlaceInBox("Assets/Art/CC0/dining-table/dining-table.obj", furniture.transform, "PartsStation",
                Yaw180, Vector3.one, new Vector3(0.3f, 0f, 3.2f), new Vector3(1.95f, 1.45f, 5.2f), true);
            float stationTop = station != null ? BoundsOf(station).max.y : 1.45f;
            PlaceStationParts(tasks.transform, stationTop);

            Pegboard(furniture.transform, m.Wood, m.Metal);
            Shelves(furniture.transform, m.Wood, m.Accent);
            Lamp(clutter.transform, m.Metal, m.Bulb, new Vector3(5.9f, benchTop, 1.35f));

            PlayArea(play.transform, m.Decal, new Vector2(2.0f, 4.4f), new Vector2(7.2f, 7.6f), new Vector3(5.4f, 0.02f, 6.9f));
            var sun = FinishRoom(m, new Color(0.82f, 0.88f, 1f), 1.05f,
                new Vector3(4.0f, 0f, 5.6f), new Vector3(5.4f, 1.2f, 2.4f),
                new Vector3(8.4f, 0f, 4.0f), new Vector3(4.4f, 1.2f, 2.2f),
                "Placeholder_Amb_Workshop");
            RenderSettings.sun = sun;
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/PCAssembly.unity");
        }

        static void PlaceRow(Transform parent, float surface)
        {
            float y = surface;
            PlaceInBox("Assets/Art/CC0/cpu-cooler/cpu-cooler.obj", parent, "CPUCooler_Bench",
                Quaternion.identity, Vector3.one, new Vector3(4.32f, y, 1.45f), new Vector3(4.58f, y + 0.22f, 1.75f), false, true);
            PlaceInBox("Assets/Art/CC0/cpu/cpu.obj", parent, "PU01_CPU_Bench",
                Quaternion.identity, Vector3.one, new Vector3(4.66f, y, 1.5f), new Vector3(4.84f, y + 0.05f, 1.7f), false, true);
            PlaceInBox("Assets/Art/CC0/ram-stick/ram-stick.obj", parent, "PR01_RAM_Stick",
                Quaternion.identity, Vector3.one, new Vector3(4.92f, y, 1.48f), new Vector3(5.12f, y + 0.14f, 1.78f), false, true);
            PlaceInBox("Assets/Art/CC0/ssd/ssd.obj", parent, "PD01_SSD",
                Quaternion.identity, Vector3.one, new Vector3(5.2f, y, 1.5f), new Vector3(5.42f, y + 0.04f, 1.75f), false, true);
            Primitive(parent, "Placeholder_HDD", PrimitiveType.Cube, LoadMat("Metal"),
                new Vector3(5.58f, y + 0.025f, 1.62f), new Vector3(0.16f, 0.04f, 0.11f));
            Primitive(parent, "Placeholder_Bracket_B1", PrimitiveType.Cube, LoadMat("Accent"),
                new Vector3(5.82f, y + 0.012f, 1.62f), new Vector3(0.12f, 0.015f, 0.1f));
            Primitive(parent, "Placeholder_Bracket_B2", PrimitiveType.Cube, LoadMat("Dark"),
                new Vector3(6.05f, y + 0.012f, 1.62f), new Vector3(0.12f, 0.015f, 0.1f));
        }

        static void PlaceStationParts(Transform parent, float surface)
        {
            float y = surface;
            PlaceInBox("Assets/Art/CC0/cpu/cpu.obj", parent, "PU01_CPU_Station",
                Quaternion.identity, Vector3.one, new Vector3(0.45f, y, 3.7f), new Vector3(0.62f, y + 0.04f, 3.95f), false, true);
            PlaceInBox("Assets/Art/CC0/cpu-cooler/cpu-cooler.obj", parent, "CPUCooler_Station",
                Quaternion.identity, Vector3.one, new Vector3(0.75f, y, 3.55f), new Vector3(1.05f, y + 0.16f, 3.95f), false, true);
            Primitive(parent, "Placeholder_Screws", PrimitiveType.Sphere, LoadMat("Metal"),
                new Vector3(1.25f, y + 0.015f, 3.7f), new Vector3(0.05f, 0.02f, 0.05f));
            Primitive(parent, "Placeholder_Bracket_B1_Station", PrimitiveType.Cube, LoadMat("Accent"),
                new Vector3(0.55f, y + 0.008f, 4.4f), new Vector3(0.12f, 0.008f, 0.12f));
            Primitive(parent, "Placeholder_Bracket_B2_Station", PrimitiveType.Cube, LoadMat("Metal"),
                new Vector3(0.85f, y + 0.008f, 4.4f), new Vector3(0.12f, 0.008f, 0.12f));
            Primitive(parent, "Placeholder_Backplate", PrimitiveType.Cube, LoadMat("Dark"),
                new Vector3(1.25f, y + 0.006f, 4.45f), new Vector3(0.16f, 0.006f, 0.16f));
        }

        static Light FinishRoom(Mats m, Color sunColor, float intensity, Vector3 player, Vector3 lookAt, Vector3 avatarPos, Vector3 avatarLook, string ambName)
        {
            RenderSettings.skybox = m.Sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(sunColor, Color.white, 0.35f);
            RenderSettings.ambientEquatorColor = sunColor * 0.55f;
            RenderSettings.ambientGroundColor = sunColor * 0.25f;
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
            lightGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            var probeGo = new GameObject("Reflection Probe");
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.resolution = 64;
            probe.hdr = false;
            probe.size = new Vector3(12f, 6f, 10f);
            probe.center = Vector3.zero;
            probeGo.transform.position = new Vector3(5f, 2.2f, 4f);
            probe.boxProjection = true;

            var probes = new GameObject("Light Probe Group");
            var group = probes.AddComponent<LightProbeGroup>();
            var positions = new List<Vector3>();
            for (float x = 1f; x <= 9f; x += 2f)
                for (float z = 1f; z <= 7f; z += 2f)
                    for (float y = 0.4f; y <= 3.2f; y += 1.4f)
                        positions.Add(new Vector3(x, y, z));
            group.probePositions = positions.ToArray();

            var amb = new GameObject(ambName);
            var source = amb.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0.2f;

            var start = new GameObject("PlayerStart");
            player = FlipPoint(player);
            lookAt = FlipPoint(lookAt);
            avatarPos = FlipPoint(avatarPos);
            avatarLook = FlipPoint(avatarLook);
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
            camGo.transform.position = player + Vector3.up * 1.6f;
            camGo.transform.LookAt(lookAt);

            var avatarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AvatarPath);
            if (avatarPrefab != null)
            {
                var avatar = (GameObject)PrefabUtility.InstantiatePrefab(avatarPrefab);
                avatar.transform.position = avatarPos;
                var look = avatarLook;
                look.y = avatarPos.y;
                if ((look - avatarPos).sqrMagnitude > 0.01f)
                    avatar.transform.rotation = Quaternion.LookRotation(look - avatarPos, Vector3.up);
                var bounds = BoundsOf(avatar);
                if (bounds.size.y > 0.2f)
                    avatar.transform.position += Vector3.up * (0f - bounds.min.y);
                var avatarController = avatar.GetComponent<global::HorizonVR.HorizonAvatarController>();
                if (avatarController != null)
                {
                    avatarController.ShowFloatingCard = false;
                    if (avatarController.SpeechCardRoot != null)
                        avatarController.SpeechCardRoot.gameObject.SetActive(false);
                }
            }
            else
            {
                Debug.LogError("Avatar prefab missing at " + AvatarPath);
            }

            return light;
        }

        static void BuildKitchenShell(Transform parent, Mats m)
        {
            Primitive(parent, "Floor", PrimitiveType.Cube, m.Floor, new Vector3(5f, -0.05f, 4f), new Vector3(10.2f, 0.1f, 8.2f));
            Primitive(parent, "Ceiling", PrimitiveType.Cube, m.Wall, new Vector3(5f, 5.05f, 4f), new Vector3(10.2f, 0.1f, 8.2f));
            Primitive(parent, "Wall_Left", PrimitiveType.Cube, m.Wall, new Vector3(-0.08f, 2.5f, 4f), new Vector3(0.16f, 5f, 8.16f));
            Primitive(parent, "Wall_Back", PrimitiveType.Cube, m.Wall, new Vector3(5f, 2.5f, -0.08f), new Vector3(10.16f, 5f, 0.16f));
            // Front wall with a door on the front-right, clear of the play area.
            Primitive(parent, "Wall_Front_Left", PrimitiveType.Cube, m.Wall, new Vector3(3.6f, 2.5f, 8.08f), new Vector3(7.2f, 5f, 0.16f));
            Primitive(parent, "Wall_Front_Header", PrimitiveType.Cube, m.Wall, new Vector3(8.2f, 3.7f, 8.08f), new Vector3(1.6f, 2.6f, 0.16f));
            Primitive(parent, "Wall_Front_Right", PrimitiveType.Cube, m.Wall, new Vector3(9.7f, 2.5f, 8.08f), new Vector3(0.6f, 5f, 0.16f));
            Primitive(parent, "DoorFrame", PrimitiveType.Cube, m.Wood, new Vector3(8.15f, 1.15f, 8.02f), new Vector3(0.08f, 2.3f, 0.08f));
            // Right wall with a mid-depth window.
            Primitive(parent, "Wall_Right_Low", PrimitiveType.Cube, m.Wall, new Vector3(10.08f, 0.9f, 4f), new Vector3(0.16f, 1.8f, 8.16f));
            Primitive(parent, "Wall_Right_High", PrimitiveType.Cube, m.Wall, new Vector3(10.08f, 4.3f, 4f), new Vector3(0.16f, 1.4f, 8.16f));
            Primitive(parent, "Wall_Right_Back", PrimitiveType.Cube, m.Wall, new Vector3(10.08f, 2.7f, 1.6f), new Vector3(0.16f, 1.8f, 3.2f));
            Primitive(parent, "Wall_Right_Front", PrimitiveType.Cube, m.Wall, new Vector3(10.08f, 2.7f, 6.6f), new Vector3(0.16f, 1.8f, 2.8f));
            Primitive(parent, "WindowMuntin_V", PrimitiveType.Cube, m.Wood, new Vector3(10.02f, 2.7f, 4.2f), new Vector3(0.04f, 1.7f, 0.04f));
            Primitive(parent, "WindowMuntin_H", PrimitiveType.Cube, m.Wood, new Vector3(10.02f, 2.7f, 4.2f), new Vector3(0.04f, 0.04f, 1.9f));
            var glass = Primitive(parent, "WindowGlass", PrimitiveType.Cube, m.Glass, new Vector3(10.08f, 2.7f, 4.2f), new Vector3(0.02f, 1.65f, 1.85f));
            UnityEngine.Object.DestroyImmediate(glass.GetComponent<Collider>());
            Primitive(parent, "ExteriorGround", PrimitiveType.Cube, m.Exterior, new Vector3(14f, -0.05f, 4f), new Vector3(6f, 0.1f, 10f));
            Primitive(parent, "ExteriorTree", PrimitiveType.Cylinder, m.Plant, new Vector3(13.2f, 1.6f, 3.4f), new Vector3(0.8f, 1.6f, 0.8f));
            Primitive(parent, "ExteriorTreeTrunk", PrimitiveType.Cylinder, m.Wood, new Vector3(13.2f, 0.5f, 3.4f), new Vector3(0.18f, 0.5f, 0.18f));
        }

        static void BuildWorkshopShell(Transform parent, Mats m)
        {
            Primitive(parent, "Floor", PrimitiveType.Cube, m.Floor, new Vector3(5f, -0.05f, 4f), new Vector3(10.2f, 0.1f, 8.2f));
            Primitive(parent, "Ceiling", PrimitiveType.Cube, m.Wall, new Vector3(5f, 5.05f, 4f), new Vector3(10.2f, 0.1f, 8.2f));
            Primitive(parent, "Wall_Back", PrimitiveType.Cube, m.Wall, new Vector3(5f, 2.5f, -0.08f), new Vector3(10.16f, 5f, 0.16f));
            Primitive(parent, "Wall_Right", PrimitiveType.Cube, m.Wall, new Vector3(10.08f, 2.5f, 4f), new Vector3(0.16f, 5f, 8.16f));
            // Left wall with a high sidelight toward the front.
            Primitive(parent, "Wall_Left_Main", PrimitiveType.Cube, m.Wall, new Vector3(-0.08f, 2.2f, 3.2f), new Vector3(0.16f, 4.4f, 6.4f));
            Primitive(parent, "Wall_Left_FrontLow", PrimitiveType.Cube, m.Wall, new Vector3(-0.08f, 1.5f, 6.9f), new Vector3(0.16f, 3f, 2.2f));
            Primitive(parent, "Wall_Left_FrontHigh", PrimitiveType.Cube, m.Wall, new Vector3(-0.08f, 4.55f, 6.9f), new Vector3(0.16f, 0.9f, 2.2f));
            Primitive(parent, "Wall_Left_SidelightFrame", PrimitiveType.Cube, m.Metal, new Vector3(-0.02f, 3.55f, 6.9f), new Vector3(0.04f, 1.15f, 0.06f));
            // Front door on the front-left, outside the play area.
            Primitive(parent, "Wall_Front_Right", PrimitiveType.Cube, m.Wall, new Vector3(5.8f, 2.5f, 8.08f), new Vector3(8.4f, 5f, 0.16f));
            Primitive(parent, "Wall_Front_Header", PrimitiveType.Cube, m.Wall, new Vector3(0.95f, 3.7f, 8.08f), new Vector3(1.5f, 2.6f, 0.16f));
            Primitive(parent, "Wall_Front_Jamb", PrimitiveType.Cube, m.Wall, new Vector3(0.15f, 2.5f, 8.08f), new Vector3(0.3f, 5f, 0.16f));
        }

        static void Hood(Transform parent, Material metal)
        {
            Primitive(parent, "RangeHood", PrimitiveType.Cube, metal, new Vector3(6.5f, 3.7f, 0.45f), new Vector3(1.2f, 0.55f, 0.85f));
            Primitive(parent, "RangeHoodDuct", PrimitiveType.Cube, metal, new Vector3(6.5f, 4.5f, 0.28f), new Vector3(0.4f, 1.05f, 0.4f));
        }

        static void UpperCabinets(Transform parent, Material cabinet)
        {
            Primitive(parent, "UpperCabinet_A", PrimitiveType.Cube, cabinet, new Vector3(2.2f, 2.85f, 0.28f), new Vector3(0.7f, 0.7f, 0.4f));
            Primitive(parent, "UpperCabinet_B", PrimitiveType.Cube, cabinet, new Vector3(3.2f, 2.85f, 0.28f), new Vector3(1.15f, 0.7f, 0.4f));
            Primitive(parent, "UpperCabinet_C", PrimitiveType.Cube, cabinet, new Vector3(4.7f, 2.85f, 0.28f), new Vector3(1.5f, 0.7f, 0.4f));
        }

        static void Backsplash(Transform parent, Material tile)
        {
            Primitive(parent, "Backsplash", PrimitiveType.Cube, tile, new Vector3(4.6f, 2.05f, 0.06f), new Vector3(5.4f, 0.85f, 0.04f));
        }

        static void Pegboard(Transform parent, Material board, Material metal)
        {
            Primitive(parent, "ToolRack", PrimitiveType.Cube, board, new Vector3(5.7f, 3.1f, 0.06f), new Vector3(1.8f, 1.6f, 0.06f));
            Primitive(parent, "Tool_1", PrimitiveType.Cylinder, metal, new Vector3(5.2f, 3.3f, 0.12f), new Vector3(0.04f, 0.28f, 0.04f));
            Primitive(parent, "Tool_2", PrimitiveType.Cube, metal, new Vector3(5.7f, 3.15f, 0.12f), new Vector3(0.22f, 0.06f, 0.04f));
            Primitive(parent, "Tool_3", PrimitiveType.Cylinder, metal, new Vector3(6.2f, 3.25f, 0.12f), new Vector3(0.05f, 0.22f, 0.05f));
        }

        static void Shelves(Transform parent, Material wood, Material binMat)
        {
            float[] heights = { 0.15f, 1.4f, 2.7f, 4.0f };
            for (int i = 0; i < heights.Length; i++)
            {
                Primitive(parent, "Shelf_" + i, PrimitiveType.Cube, wood,
                    new Vector3(8.3f, heights[i], 0.4f), new Vector3(2.5f, 0.06f, 0.7f));
            }
            Primitive(parent, "StorageBin_A", PrimitiveType.Cube, binMat, new Vector3(7.6f, 0.4f, 0.4f), new Vector3(0.4f, 0.28f, 0.35f));
            Primitive(parent, "StorageBin_B", PrimitiveType.Cube, binMat, new Vector3(8.3f, 0.4f, 0.4f), new Vector3(0.4f, 0.28f, 0.35f));
            Primitive(parent, "StorageBin_C", PrimitiveType.Cube, binMat, new Vector3(9.0f, 1.62f, 0.4f), new Vector3(0.45f, 0.3f, 0.35f));
            Primitive(parent, "ShelfUpright_L", PrimitiveType.Cube, wood, new Vector3(7.05f, 2.1f, 0.4f), new Vector3(0.06f, 4.1f, 0.7f));
            Primitive(parent, "ShelfUpright_R", PrimitiveType.Cube, wood, new Vector3(9.55f, 2.1f, 0.4f), new Vector3(0.06f, 4.1f, 0.7f));
        }

        static void Lamp(Transform parent, Material metal, Material bulb, Vector3 basePos)
        {
            Primitive(parent, "DeskLampBase", PrimitiveType.Cylinder, metal, basePos + new Vector3(0f, 0.02f, 0f), new Vector3(0.12f, 0.02f, 0.12f));
            Primitive(parent, "DeskLampArm", PrimitiveType.Cylinder, metal, basePos + new Vector3(0f, 0.22f, 0f), new Vector3(0.02f, 0.18f, 0.02f));
            Primitive(parent, "DeskLampHead", PrimitiveType.Cube, bulb, basePos + new Vector3(0.08f, 0.4f, 0f), new Vector3(0.12f, 0.04f, 0.08f));
        }

        static void Plant(Transform parent, Material leaf, Material pot, Vector3 basePos)
        {
            Primitive(parent, "PlantPot", PrimitiveType.Cylinder, pot, basePos + new Vector3(0f, 0.06f, 0f), new Vector3(0.14f, 0.06f, 0.14f));
            Primitive(parent, "Plant", PrimitiveType.Sphere, leaf, basePos + new Vector3(0f, 0.2f, 0f), new Vector3(0.18f, 0.16f, 0.18f));
        }

        static void PlayArea(Transform parent, Material decal, Vector2 min, Vector2 max, Vector3 footprints)
        {
            var minX = FlipX(max.x);
            var maxX = FlipX(min.x);
            min = new Vector2(Mathf.Min(minX, maxX), min.y);
            max = new Vector2(Mathf.Max(minX, maxX), max.y);
            var center = new Vector3((min.x + max.x) * 0.5f, 0.02f, (min.y + max.y) * 0.5f);
            var size = new Vector3(max.x - min.x, max.y - min.y, 1f);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "PlayAreaDecal";
            quad.transform.SetParent(parent, true);
            quad.transform.position = center;
            quad.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            quad.transform.localScale = size;
            quad.GetComponent<Renderer>().sharedMaterial = decal;
            UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());

            Primitive(parent, "Footprint_L", PrimitiveType.Cube, decal,
                footprints + new Vector3(-0.1f, 0f, 0.02f), new Vector3(0.1f, 0.005f, 0.24f));
            Primitive(parent, "Footprint_R", PrimitiveType.Cube, decal,
                footprints + new Vector3(0.1f, 0f, -0.02f), new Vector3(0.1f, 0.005f, 0.24f));
        }

        static GameObject PlaceInBox(string path, Transform parent, string name, Quaternion rotation, Vector3 baseScale, Vector3 min, Vector3 max, bool alignTop = false, bool searchOrientation = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError("Missing model " + path + " for " + name);
                return Primitive(parent, name, PrimitiveType.Cube, LoadMat("Accent"), (min + max) * 0.5f, max - min);
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            FlipBox(ref min, ref max);
            go.transform.SetParent(parent, true);
            go.transform.rotation = searchOrientation ? BestOrientation(go, baseScale, max - min) : rotation;
            go.transform.localScale = baseScale;
            go.transform.position = Vector3.zero;
            var bounds = BoundsOf(go);
            var target = max - min;
            if (bounds.size.x > 0.0001f && bounds.size.y > 0.0001f && bounds.size.z > 0.0001f)
            {
                float mul = Mathf.Min(target.x / bounds.size.x, target.y / bounds.size.y, target.z / bounds.size.z);
                go.transform.localScale = baseScale * mul;
                bounds = BoundsOf(go);
                go.transform.position += new Vector3(
                    (min.x + max.x) * 0.5f - bounds.center.x,
                    min.y - bounds.min.y,
                    (min.z + max.z) * 0.5f - bounds.center.z);
            }
            if (alignTop)
                StretchToHeight(go, min.y, max.y - min.y);
            SetStatic(go);
            var placed = BoundsOf(go);
            Debug.Log(name + " " + placed.min + " -> " + placed.max);
            return go;
        }

        static Quaternion BestOrientation(GameObject go, Vector3 baseScale, Vector3 target)
        {
            var best = go.transform.rotation;
            float bestScore = -1f;
            for (int pitch = -1; pitch <= 1; pitch++)
            {
                for (int yaw = 0; yaw < 4; yaw++)
                {
                    go.transform.rotation = Quaternion.Euler(pitch * 90f, yaw * 90f, 0f);
                    go.transform.localScale = baseScale;
                    go.transform.position = Vector3.zero;
                    var size = BoundsOf(go).size;
                    if (size.x < 0.0001f || size.y < 0.0001f || size.z < 0.0001f)
                        continue;
                    float mul = Mathf.Min(target.x / size.x, target.y / size.y, target.z / size.z);
                    float fill = (size.x * mul / target.x) * (size.y * mul / target.y) * (size.z * mul / target.z);
                    if (fill > bestScore)
                    {
                        bestScore = fill;
                        best = go.transform.rotation;
                    }
                }
            }
            return best;
        }

        static void StretchToHeight(GameObject go, float floorY, float targetHeight)
        {
            var bounds = BoundsOf(go);
            if (bounds.size.y < 0.001f || targetHeight <= bounds.size.y * 1.02f)
                return;
            var scale = go.transform.localScale;
            scale.y *= targetHeight / bounds.size.y;
            go.transform.localScale = scale;
            bounds = BoundsOf(go);
            go.transform.position += Vector3.up * (floorY - bounds.min.y);
        }

        static List<GameObject> TileAlongX(string path, Transform parent, string name, Quaternion rotation, Vector3 min, Vector3 max, bool alignTop)
        {
            var placed = new List<GameObject>();
            var probe = PlaceInBox(path, parent, name + "_Probe", rotation, Vector3.one, min, max);
            float naturalWidth = 0.8f;
            if (probe != null)
            {
                var sized = BoundsOf(probe);
                float applied = Mathf.Abs(probe.transform.localScale.x);
                naturalWidth = applied > 0.0001f ? sized.size.x / applied : sized.size.x;
                UnityEngine.Object.DestroyImmediate(probe);
            }
            float run = max.x - min.x;
            int count = naturalWidth > run * 0.65f ? 1 : Mathf.Max(1, Mathf.RoundToInt(run / Mathf.Max(naturalWidth, 0.45f)));
            float slice = run / count;
            for (int i = 0; i < count; i++)
            {
                var sliceMin = new Vector3(min.x + slice * i, min.y, min.z);
                var sliceMax = new Vector3(min.x + slice * (i + 1), max.y, max.z);
                placed.Add(PlaceInBox(path, parent, name + "_" + i, rotation, Vector3.one, sliceMin, sliceMax, alignTop));
            }
            return placed;
        }

        static float CounterTop(GameObject[] runs, GameObject sink, float fallback)
        {
            float top = fallback;
            if (runs != null)
            {
                foreach (var run in runs)
                {
                    if (run != null)
                        top = Mathf.Max(top, BoundsOf(run).max.y);
                }
            }
            if (sink != null)
                top = Mathf.Max(top, BoundsOf(sink).max.y);
            return top;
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
            SetStatic(go);
            return go;
        }

        static void HideNamed(GameObject root, string token)
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (transform.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    transform.gameObject.SetActive(false);
            }
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.zero);
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i].enabled)
                    bounds.Encapsulate(renderers[i].bounds);
            }
            return bounds;
        }

        static void SetStatic(GameObject go)
        {
            var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic;
            foreach (var transform in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(transform.gameObject, flags);
        }

        static GameObject Folder(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            return go;
        }

        static Mats MakeMaterials(bool kitchen)
        {
            var prefix = kitchen ? "Kitchen" : "Workshop";
            var floorTex = kitchen
                ? TileTexture(TexDir + "/KitchenFloor.png", new Color(0.86f, 0.78f, 0.66f), new Color(0.72f, 0.64f, 0.52f), 64)
                : TileTexture(TexDir + "/WorkshopFloor.png", new Color(0.45f, 0.47f, 0.5f), new Color(0.32f, 0.34f, 0.37f), 96);
            var splashTex = TileTexture(TexDir + "/Backsplash.png", new Color(0.93f, 0.9f, 0.84f), new Color(0.75f, 0.7f, 0.62f), 28);
            var decalTex = DashedTexture(TexDir + "/PlayAreaDashed.png");

            var mats = new Mats
            {
                Wall = Lit(MatDir + "/" + prefix + "Wall.mat", kitchen ? new Color(0.95f, 0.9f, 0.82f) : new Color(0.62f, 0.66f, 0.72f), 0.25f, 0f),
                Floor = Lit(MatDir + "/" + prefix + "Floor.mat", Color.white, 0.35f, 0f, floorTex, kitchen ? new Vector2(6f, 5f) : new Vector2(5f, 4f)),
                Tile = Lit(MatDir + "/KitchenTile.mat", Color.white, 0.45f, 0f, splashTex, new Vector2(4f, 2f)),
                Cabinet = Lit(MatDir + "/KitchenCabinet.mat", new Color(0.93f, 0.9f, 0.84f), 0.4f, 0f),
                Wood = Lit(MatDir + "/WoodTrim.mat", new Color(0.45f, 0.3f, 0.18f), 0.35f, 0f),
                Metal = Lit(MatDir + "/Metal.mat", new Color(0.55f, 0.58f, 0.62f), 0.55f, 0.7f),
                Dark = Lit(MatDir + "/Dark.mat", new Color(0.15f, 0.16f, 0.18f), 0.4f, 0.2f),
                Plant = Lit(MatDir + "/Plant.mat", new Color(0.25f, 0.48f, 0.28f), 0.2f, 0f),
                Accent = Lit(MatDir + "/" + prefix + "Accent.mat", kitchen ? new Color(0.7f, 0.32f, 0.24f) : new Color(0.25f, 0.4f, 0.62f), 0.35f, 0f),
                Exterior = Lit(MatDir + "/Exterior.mat", new Color(0.45f, 0.58f, 0.38f), 0.15f, 0f),
                Glass = Transparent(MatDir + "/WindowGlass.mat", new Color(0.7f, 0.85f, 0.95f, 0.18f)),
                Decal = Transparent(MatDir + "/PlayAreaDecal.mat", new Color(1f, 1f, 1f, 0.85f), decalTex),
                Sky = Sky(MatDir + "/" + prefix + "Sky.mat", kitchen ? new Color(0.55f, 0.68f, 0.85f) : new Color(0.45f, 0.55f, 0.7f),
                    kitchen ? new Color(0.85f, 0.75f, 0.6f) : new Color(0.35f, 0.38f, 0.42f)),
                Bulb = Emissive(MatDir + "/LampBulb.mat", new Color(1f, 0.9f, 0.7f)),
            };
            return mats;
        }

        static Material LoadMat(string key)
        {
            if (key == "Metal") return AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Metal.mat");
            if (key == "Dark") return AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Dark.mat");
            return AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/WorkshopAccent.mat");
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

        static Material Emissive(string path, Color color)
        {
            var mat = Lit(path, color, 0.6f, 0f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 2f);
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
            mat.SetFloat("_AtmosphereThickness", 1.05f);
            mat.SetFloat("_Exposure", 1.15f);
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
            {
                for (int x = 0; x < size; x++)
                {
                    bool line = (x % cell) < 3 || (y % cell) < 3;
                    pixels[y * size + x] = line ? grout : tile;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = 512;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D DashedTexture(string path)
        {
            const int w = 512;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            var clear = new Color(0f, 0f, 0f, 0f);
            var dash = new Color(0.25f, 0.45f, 0.75f, 0.9f);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = clear;
            int border = 6;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool edge = x < border || y < border || x >= w - border || y >= h - border;
                    int along = (x < border || x >= w - border) ? y : x;
                    bool on = (along / 14) % 2 == 0;
                    if (edge && on)
                        pixels[y * w + x] = dash;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 512;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
