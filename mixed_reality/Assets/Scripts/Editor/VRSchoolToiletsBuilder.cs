using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VRSchool.Interaction;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// Fase 4 (toiletten): prefabs voor cabine, toilet, lavabo, spiegel, handendroger en zeepdispenser,
    /// en de scene Toilets_01 + room-prefab PF_Room_Bathroom (5,6 x 12 m, 1-op-1 gelijk aan Main.unity).
    /// FBX'en komen uit blender/tools/build_toilets_kit.py.
    /// Vereist Fase 1 (gebouwkit) en Fase 2 (vuilbak). Opnieuw uitvoeren is veilig.
    /// </summary>
    public static class VRSchoolToiletsBuilder
    {
        const string ScenePath = "Assets/Scenes/Toilets_01.unity";
        const string PaintWhitePath = "Assets/Art/Materials/M_Wall_Paint_White.mat";
        const string CeramicPath = "Assets/Art/Materials/M_Ceramic_White.mat";
        const string ChromePath = "Assets/Art/Materials/M_Metal_Chrome.mat";
        const string MixerPath = "Assets/Audio/NewAudioMixer.mixer";
        const string LampBuzzClipPath = "Assets/Audio/edit/sfx/s01_s04_3d_lamp_buzz.wav";
        const string WaterDripsClipPath = "Assets/Audio/edit/sfx/s04_3d_water_drips.wav";
        const string DoorSlamClipPath = "Assets/Audio/edit/sfx/s04_3d_toilet_door_slam.wav";
        const string DoorLockClipPath = "Assets/Audio/edit/sfx/s04_3d_toilet_door_lock.wav";
        const string IndicatorRedPath = "Assets/Art/Materials/M_Plastic_Red.mat";

        public static readonly AssetDef[] Assets =
        {
            new("SM_WC_Stall", "Toilets", Kind.HingedCabinet),
            new("SM_WC_Toilet", "Toilets", Kind.Fixture),
            new("SM_WC_Sink", "Toilets", Kind.Fixture),
            new("SM_WC_Mirror", "Toilets", Kind.Static),
            new("SM_WC_HandDryer", "Toilets", Kind.Fixture),
            new("SM_WC_SoapDispenser", "Toilets", Kind.Fixture),
            new("SM_WC_PaperHolder", "Toilets", Kind.Static),
            new("SM_WC_WetFloorSign", "Toilets", Kind.Grab),
        };

        [MenuItem("VR School/Build Phase 4 - Toilets")]
        public static void BuildAllMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            var log = new StringBuilder();
            VRSchoolMirrors.EnsureRendering(log);
            EnsureFolder("Assets/Scenes");
            AssetDatabase.Refresh();
            BuildMaterials(log);
            VRSchoolTiles.EnsureAssets(log);
            RemapModelMaterials(Assets, log);

            var previousActive = SceneManager.GetActiveScene();
            VRSchoolRoomSync.SuppressAutoSync = true;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                DetectAxes(log);
                BuildPrefabs(Assets, log);
                BuildScene(scene, log);
                EditorSceneManager.SaveScene(scene, ScenePath);
                log.AppendLine($"Scene opgeslagen: {ScenePath}");
            }
            finally
            {
                if (previousActive.IsValid())
                    SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
                VRSchoolRoomSync.SuppressAutoSync = false;
            }
            AssetDatabase.SaveAssets();
            if (VRSchoolRoomSync.AutoSyncEnabled &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(VRSchoolRoomSync.MainScenePath) != null)
            {
                VRSchoolRoomSync.RebuildMainMirrorWorld(log);
            }
            return log.ToString();
        }

        // ------------------------------------------------------------------ scene (exact 5,6 x 12 m Bathroom uit Main)

        const float W = 5.6f, D = 12.0f, Face = 0.1f, Ceiling = 3f, TileGap = 0.002f;
        const float MirrorZ0 = 0.9f, MirrorZ1 = 4.5f, MirrorY0 = 1.25f, MirrorY1 = 2.05f;
        const float FacadeInnerZ = D - 0.15f;
        const float WinX0 = 1.06f, WinX1 = 4.54f, WinY0 = 0.9f, WinY1 = 2.4f;

        static void BuildScene(Scene scene, StringBuilder log)
        {
            var room = new GameObject("Toilets_01").transform;
            Transform Group(string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(room, false);
                return t;
            }

            var walls = Group("Walls");
            var furniture = Group("Furniture");
            var props = Group("Props");
            VRSchoolMainSceneBuilder.FloorCeiling(room, 0f, 0f, W, D);
            var ceiling = room.Find("Ceiling");
            var tiles = Group("Tiles");

            var paint = VRSchoolTiles.PaintColdPath;
            float x0 = Face, x1 = W - Face, zS = Face, zN = FacadeInnerZ - 0.1f;
            const float doorX = 2.8f;

            // --- Zuidmuur met deur naar de hoofdgang
            VRSchoolMainSceneBuilder.WallWithDoor(walls, props, new Vector3(0f, 0f, 0f), new Vector3(W, 0f, 0f), Vector3.forward, doorX);

            // --- TL's in een raster van 2 x 3 + rookmelder
            var nx = Mathf.Max(1, Mathf.RoundToInt(W / 3f));
            var nz = Mathf.Max(1, Mathf.RoundToInt(D / 3.5f));
            for (var i = 0; i < nx; i++)
            for (var j = 0; j < nz; j++)
                Spawn("SM_Build_Light_TL", ceiling,
                    new Vector3(Mathf.Lerp(0f, W, (i + 0.5f) / nx), Ceiling, Mathf.Lerp(0f, D, (j + 0.5f) / nz)), Quaternion.identity);
            Spawn("SM_Build_SmokeDetector", ceiling, new Vector3(W / 2f + 0.6f, Ceiling, D / 2f), Quaternion.identity);

            // --- Zij-muren met spiegelgat (+ hoekstukje achter de zuidmuur) en een loze collider in het gat
            foreach (var (name, xa, xb, cornerA, cornerB) in new[]
            {
                ("Wall_W", -Face, Face, -Face, 0f),
                ("Wall_E", W - Face, W + Face, W, W + Face),
            })
            {
                VRSchoolMainSceneBuilder.Box(walls, name + "_Under", new Vector3(xa, 0f, zS), new Vector3(xb, MirrorY0, zN + 0.1f), paint, true);
                VRSchoolMainSceneBuilder.Box(walls, name + "_Over", new Vector3(xa, MirrorY1, zS), new Vector3(xb, Ceiling, zN + 0.1f), paint, true);
                VRSchoolMainSceneBuilder.Box(walls, name + "_Front", new Vector3(xa, MirrorY0, zS), new Vector3(xb, MirrorY1, MirrorZ0), paint, true);
                VRSchoolMainSceneBuilder.Box(walls, name + "_Back", new Vector3(xa, MirrorY0, MirrorZ1), new Vector3(xb, MirrorY1, zN + 0.1f), paint, true);
                VRSchoolMainSceneBuilder.Box(walls, name + "_Corner", new Vector3(cornerA, 0f, -Face), new Vector3(cornerB, Ceiling, zS), PaintWhitePath, false);
                var hole = new GameObject(name + "_MirrorHole");
                hole.transform.SetParent(walls, false);
                hole.transform.position = new Vector3((xa + xb) / 2f, (MirrorY0 + MirrorY1) / 2f, (MirrorZ0 + MirrorZ1) / 2f);
                hole.AddComponent<BoxCollider>().size = new Vector3(xb - xa, MirrorY1 - MirrorY0, MirrorZ1 - MirrorZ0);
            }

            // Noord: muur van 10 cm voor de gevel met een opening voor het gevelraam
            VRSchoolMainSceneBuilder.Box(walls, "Wall_N_West", new Vector3(x0, 0f, zN), new Vector3(WinX0, Ceiling, FacadeInnerZ), paint, true);
            VRSchoolMainSceneBuilder.Box(walls, "Wall_N_East", new Vector3(WinX1, 0f, zN), new Vector3(x1, Ceiling, FacadeInnerZ), paint, true);
            VRSchoolMainSceneBuilder.Box(walls, "Wall_N_Under", new Vector3(WinX0, 0f, zN), new Vector3(WinX1, WinY0, FacadeInnerZ), paint, true);
            VRSchoolMainSceneBuilder.Box(walls, "Wall_N_Over", new Vector3(WinX0, WinY1, zN), new Vector3(WinX1, Ceiling, FacadeInnerZ), paint, true);
            VRSchoolMainSceneBuilder.Box(walls, "Window_Sill", new Vector3(WinX0 - 0.03f, WinY0 - 0.03f, zN - 0.05f), new Vector3(WinX1 + 0.03f, WinY0, FacadeInnerZ), CeramicPath, false);
            VRSchoolTiles.ReplaceMaterial(walls, "M_Wall_Paint_White", AssetDatabase.LoadAssetAtPath<Material>(paint));

            // --- Tegels tot 2 m
            var wallTile = AssetDatabase.LoadAssetAtPath<Material>(VRSchoolTiles.WallTilePath);
            const float top = VRSchoolTiles.TileTop;
            VRSchoolTiles.TiledWall(tiles, "Tiles_S", new Vector3(x1, 0f, zS + TileGap), Vector3.left, x1 - x0, top, wallTile,
                (x1 - (doorX + 1f), x1 - (doorX - 1f), 0f, top));
            VRSchoolTiles.TiledWall(tiles, "Tiles_N", new Vector3(x0, 0f, zN - TileGap), Vector3.right, x1 - x0, top, wallTile,
                (WinX0 - x0, WinX1 - x0, WinY0, WinY1));
            VRSchoolTiles.TiledWall(tiles, "Tiles_W", new Vector3(x0 + TileGap, 0f, zS), Vector3.forward, zN - zS, top, wallTile,
                (MirrorZ0 - zS, MirrorZ1 - zS, MirrorY0, MirrorY1));
            VRSchoolTiles.TiledWall(tiles, "Tiles_E", new Vector3(x1 - TileGap, 0f, zN), Vector3.back, zN - zS, top, wallTile,
                (zN - MirrorZ1, zN - MirrorZ0, MirrorY0, MirrorY1));

            void Cap(string name, float xa, float xb, float za, float zb) =>
                VRSchoolMainSceneBuilder.Box(tiles, name, new Vector3(xa, top, za), new Vector3(xb, top + 0.02f, zb), CeramicPath, false);
            const float capDepth = 0.012f, frame = 0.02f;
            Cap("Cap_S_a", x0, doorX - 1f, zS, zS + capDepth);
            Cap("Cap_S_b", doorX + 1f, x1, zS, zS + capDepth);
            Cap("Cap_N_a", x0, WinX0, zN - capDepth, zN);
            Cap("Cap_N_b", WinX1, x1, zN - capDepth, zN);
            foreach (var (name, xa, xb) in new[] { ("W", x0, x0 + capDepth), ("E", x1 - capDepth, x1) })
            {
                Cap($"Cap_{name}_a", xa, xb, zS, MirrorZ0 - frame);
                Cap($"Cap_{name}_b", xa, xb, MirrorZ1 + frame, zN);
            }

            // --- Vloer
            var floorTop = VRSchoolTiles.HideKitFloor(room.Find("Floor"));
            VRSchoolTiles.TiledFloor(tiles, "TiledFloor", 0f, 0f, W, D, floorTop + 0.001f,
                AssetDatabase.LoadAssetAtPath<Material>(VRSchoolTiles.FloorTilePath));

            // --- Spiegels tegenover elkaar met chromen kader
            foreach (var (face, dir) in new[] { (x0, 1f), (x1, -1f) })
            {
                float xa = Mathf.Min(face, face + dir * capDepth), xb = Mathf.Max(face, face + dir * capDepth);
                VRSchoolMainSceneBuilder.Box(props, "MirrorFrame_Bottom", new Vector3(xa, MirrorY0 - frame, MirrorZ0 - frame), new Vector3(xb, MirrorY0, MirrorZ1 + frame), ChromePath, false);
                VRSchoolMainSceneBuilder.Box(props, "MirrorFrame_Top", new Vector3(xa, MirrorY1, MirrorZ0 - frame), new Vector3(xb, MirrorY1 + frame, MirrorZ1 + frame), ChromePath, false);
                VRSchoolMainSceneBuilder.Box(props, "MirrorFrame_Front", new Vector3(xa, MirrorY0, MirrorZ0 - frame), new Vector3(xb, MirrorY1, MirrorZ0), ChromePath, false);
                VRSchoolMainSceneBuilder.Box(props, "MirrorFrame_Back", new Vector3(xa, MirrorY0, MirrorZ1), new Vector3(xb, MirrorY1, MirrorZ1 + frame), ChromePath, false);
                VRSchoolMirrors.AddMirror(props, new Vector3(face + dir * 0.005f, (MirrorY0 + MirrorY1) / 2f, (MirrorZ0 + MirrorZ1) / 2f),
                    new Vector3(dir, 0f, 0f), new Vector2(MirrorZ1 - MirrorZ0, MirrorY1 - MirrorY0));
            }

            // --- Inrichting: cabines langs beide zijmuren, lavabo's tegenover de deur
            // Bezet (rood, op slot) of vrij (groen): de cabine met de vraag op de deur is altijd vrij, zodat de speler
            // daar vanzelf uitkomt. De andere bezette cabines: er is wel volk, maar niemand die je ziet.
            var rng = new System.Random(4);
            for (var i = 0; i < 6; i++)
                BuildStall(furniture, new Vector3(x0, 0f, 5.9f + i * 0.9f), Vector3.right, rng, i == 1, i is 0 or 3, log);
            for (var i = 0; i < 4; i++)
                BuildStall(furniture, new Vector3(x1, 0f, 7.8f + i * 0.9f), Vector3.left, rng, false, i is 1 or 2, log);
            foreach (var z in new[] { 1.3f, 2.2f, 3.1f, 4.0f })
            {
                Spawn("SM_WC_Sink", furniture, new Vector3(x1, 0f, z), Facing(Vector3.left));
                Spawn("SM_WC_SoapDispenser", props, new Vector3(x1, 1.1f, z + 0.45f), Facing(Vector3.left));
            }
            Spawn("SM_WC_HandDryer", props, new Vector3(x1, 1.2f, 5.1f), Facing(Vector3.left));
            Spawn("SM_Class_TrashBin", props, new Vector3(x1 - 0.3f, 0f, 5.7f), Quaternion.identity);
            Spawn("SM_WC_WetFloorSign", props, new Vector3(4.5f, 0f, 0.8f), Facing(new Vector3(-1.5f, 0f, -1f).normalized));
            // poster 4 (you are not what you feel) op de zuidmuur, links van de deur: je ziet hem bij het buitengaan
            VRSchoolPosters.Place(props, new Vector3(0.85f, 1.45f, zS + 0.012f), Vector3.forward, 4);

            // --- Koud licht + reflection probe
            VRSchoolTiles.CoolLights(ceiling);
            BuildAudio(Group("Ambience"), x1);

            var probe = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(room, false);
            probe.transform.localPosition = new Vector3(W / 2f, 1.5f, D / 2f);
            probe.mode = ReflectionProbeMode.Baked;
            probe.size = new Vector3(W, Ceiling, D);
            probe.boxProjection = true;
            probe.cullingMask &= ~VRSchoolMirrors.MirrorLayersMask();

            VRSchoolRoomSync.SaveRoomPrefabAndConnect(room.gameObject, VRSchoolRoomSync.BathroomPrefabPath, log);

            // Spiegelwereld buiten de room-prefab op wereldidentiteit (4 niveaus diep)
            VRSchoolMirrors.BuildReflections(room, new GameObject("MirrorWorld").transform, 4, log);

            BuildShowcase(new Vector3(0f, 0f, -3f), Assets.Select(a => a.Prefab));
            PlaceXROrigin(scene, new Vector3(2.8f, 0f, 1.8f), Quaternion.identity, log);
            log.AppendLine($"Toilets_01: 10 cabines, 4 lavabo's, {room.GetComponentsInChildren<Transform>().Length} transforms");
        }

        // Krabbels op de cabinedeuren (gewone schoolkrabbels, niet eng).
        static readonly string[] Scribbles = { "J + E", "if u read this ur cool", "IIII IIII II", "4B was here", "2026", ":)", "pls flush" };
        // Lichte stift (correctiepen) op het donkere teal laminaat: zwart viel weg in het koude licht.
        static readonly Color MarkerColor = new Color(0.90f, 0.91f, 0.92f, 0.85f);
        public const string Question = "how are you really doing?";
        // Antwoorden onder de vraag, elk in een ander handschrift: je bent niet de enige, en praten helpt (zie poster 4 en 7).
        static readonly (string text, Color color, TMPro.FontStyles style)[] Replies =
        {
            ("honestly? not great", new Color(0.72f, 0.84f, 0.98f, 0.85f), TMPro.FontStyles.Italic),
            ("same. talk to someone, it helps <3", new Color(0.98f, 0.90f, 0.62f, 0.85f), TMPro.FontStyles.Normal),
        };
        static readonly Color VacantColor = new Color32(30, 122, 60, 235);
        static readonly Color OccupiedColor = new Color32(168, 32, 32, 235);

        static void BuildStall(Transform parent, Vector3 pivot, Vector3 dir, System.Random rng, bool withQuestion, bool occupied, StringBuilder log)
        {
            var stall = Spawn("SM_WC_Stall", parent, pivot, Facing(dir));
            Spawn("SM_WC_Toilet", parent, pivot, Facing(dir));
            VRSchoolTiles.AddPaperHolder(parent, pivot, dir);

            var slamClip = AssetDatabase.LoadAssetAtPath<AudioClip>(DoorSlamClipPath);
            var lockClip = AssetDatabase.LoadAssetAtPath<AudioClip>(DoorLockClipPath);
            var masterGroup = LoadMasterGroup();
            foreach (var door in stall.GetComponentsInChildren<SwingDoor>(true))
            {
                var so = new SerializedObject(door);
                so.FindProperty("closeClip").objectReferenceValue = slamClip;
                so.FindProperty("lockClip").objectReferenceValue = lockClip;
                so.FindProperty("closeVolume").floatValue = 0.55f;
                so.FindProperty("outputGroup").objectReferenceValue = masterGroup;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var leaf = stall.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("_Door"));
            if (leaf == null)
            {
                log.AppendLine("!! Cabine zonder deurblad: geen krabbels");
                return;
            }
            if (Vector3.Dot(leaf.TransformDirection(B2U(0f, 1f, 0f)), -dir) < 0.9f)
                log.AppendLine($"!! Deurblad van {stall.name} staat anders dan verwacht: krabbels kunnen aan de verkeerde kant zitten");

            var inside = Enumerable.Range(0, withQuestion ? 1 : 1 + rng.Next(2)).Select(_ => Scribbles[rng.Next(Scribbles.Length)]).ToList();
            if (withQuestion)
                inside.Add(Question);
            for (var i = 0; i < inside.Count; i++)
            {
                var scribble = AddScribble(leaf, inside[i], true, 1.5f - i * 0.35f - (float)rng.NextDouble() * 0.1f, rng);
                if (inside[i] == Question)
                    AddReplies(leaf, scribble.transform.localPosition.y);
            }
            if (rng.Next(2) == 0)
                AddScribble(leaf, Scribbles[rng.Next(Scribbles.Length)], false, 1.45f + (float)rng.NextDouble() * 0.2f, rng);
            AddOccupancy(stall, leaf, occupied);
        }

        // Het slotje op de deur (het kleine groene blokje uit het model) plus een leesbaar bordje erboven.
        // Bezet = rood en de deur gaat niet open.
        static void AddOccupancy(GameObject stall, Transform leaf, bool occupied)
        {
            const float doorWidth = 0.644f, panel = 0.025f;   // zie build_toilets_kit.py: dw en PT
            var go = new GameObject(occupied ? "Indicator_Occupied" : "Indicator_Vacant");
            go.transform.SetParent(leaf, false);
            go.transform.localPosition = B2U(doorWidth - 0.06f, -panel - 0.006f, 1.27f);
            go.transform.localRotation = Quaternion.LookRotation(B2U(0f, 1f, 0f), Vector3.up);
            var tmp = go.AddComponent<TMPro.TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(0.2f, 0.05f);
            var mark = ColorUtility.ToHtmlStringRGBA(occupied ? OccupiedColor : VacantColor);
            tmp.text = $"<mark=#{mark} padding=\"10,10,4,4\"><b>{(occupied ? "OCCUPIED" : "VACANT")}</b></mark>";
            tmp.color = new Color(0.95f, 0.95f, 0.95f);
            tmp.fontSize = 0.22f;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;

            if (!occupied)
                return;
            var red = EnsureIndicatorRed();
            foreach (var r in leaf.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                var changed = false;
                for (var i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name == "M_Plastic_Green")
                    {
                        mats[i] = red;
                        changed = true;
                    }
                if (changed)
                    r.sharedMaterials = mats;
            }
            foreach (var interactable in stall.GetComponentsInChildren<XRBaseInteractable>(true))
                interactable.enabled = false;
        }

        static Material EnsureIndicatorRed()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(IndicatorRedPath);
            if (mat != null)
                return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Plastic_Red" };
            mat.SetColor("_BaseColor", new Color(0.72f, 0.08f, 0.07f));
            mat.SetFloat("_Smoothness", 0.55f);
            AssetDatabase.CreateAsset(mat, IndicatorRedPath);
            return mat;
        }

        /// <summary>De antwoorden onder de vraag; een eigen random zodat de krabbels op de andere deuren niet verschuiven.</summary>
        public static void AddReplies(Transform leaf, float questionHeight)
        {
            var rng = new System.Random(7);
            for (var i = 0; i < Replies.Length; i++)
            {
                var tmp = AddScribble(leaf, Replies[i].text, true, questionHeight - 0.2f * (i + 1), rng);
                tmp.color = Replies[i].color;
                tmp.fontStyle = Replies[i].style;
                tmp.fontSize = 0.36f;
            }
        }

        static TMPro.TextMeshPro AddScribble(Transform leaf, string text, bool inside, float height, System.Random rng)
        {
            var go = new GameObject("Scribble");
            go.transform.SetParent(leaf, false);
            go.transform.localPosition = B2U(0.28f + (float)rng.NextDouble() * 0.06f, inside ? 0.002f : -0.027f, height);
            go.transform.localRotation = Quaternion.LookRotation(B2U(0f, inside ? -1f : 1f, 0f), Vector3.up)
                                         * Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() - 0.5f) * 16f);
            var tmp = go.AddComponent<TMPro.TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(0.5f, 0.12f);
            tmp.text = text;
            tmp.color = MarkerColor;
            tmp.fontSize = text.Length > 12 ? 0.4f : 0.4f + (float)rng.NextDouble() * 0.3f;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            return tmp;
        }

        static void BuildAudio(Transform parent, float eastWallX)
        {
            var masterGroup = LoadMasterGroup();
            AddLoop3D(parent, "TL_Hum", new Vector3(W / 2f, Ceiling - 0.15f, D / 2f), LampBuzzClipPath, 0.20f, 1.5f, 7.5f, masterGroup);
            AddLoop3D(parent, "Water_Drips", new Vector3(eastWallX - 0.3f, 0.9f, 2.65f), WaterDripsClipPath, 0.24f, 0.8f, 7.0f, masterGroup);
        }

        static void AddLoop3D(Transform parent, string name, Vector3 pos, string clipPath, float volume, float minDist, float maxDist, AudioMixerGroup group)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (clip == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = true;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            src.outputAudioMixerGroup = group;
        }

        static AudioMixerGroup LoadMasterGroup()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null) return null;
            var groups = mixer.FindMatchingGroups("Master");
            return groups != null && groups.Length > 0 ? groups[0] : null;
        }
    }
}
