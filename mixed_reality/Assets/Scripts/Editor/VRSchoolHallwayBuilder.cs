using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// Fase 3 (gang): prefabs voor lockers, bank, infoscherm, trofeeënkast, fotokader, plantenbak, fontein,
    /// drankautomaat en trofeeën, en de scene Hallway_01 (16 x 4 m). FBX'en komen uit blender/tools/build_hallway_kit.py.
    /// Vereist dat Fase 1 (gebouwkit) gebouwd is. Opnieuw uitvoeren is veilig.
    /// </summary>
    public static class VRSchoolHallwayBuilder
    {
        const string ScenePath = "Assets/Scenes/Hallway_01.unity";

        public static readonly AssetDef[] Assets =
        {
            new("SM_Hall_Locker_Single", "Hallway", Kind.HingedCabinet),
            new("SM_Hall_Locker_Row_5", "Hallway", Kind.HingedCabinet),
            new("SM_Hall_Bench", "Hallway", Kind.Static),
            new("SM_Hall_InfoScreen", "Hallway", Kind.ToggleScreen),
            new("SM_Hall_TrophyCase", "Hallway", Kind.HingedCabinet),
            new("SM_Hall_PictureFrame", "Hallway", Kind.Static),
            new("SM_Hall_Planter", "Hallway", Kind.Static),
            new("SM_Hall_Plant", "Hallway", Kind.Static),
            new("SM_Hall_WaterFountain", "Hallway", Kind.Fixture),
            new("SM_Hall_VendingMachine", "Hallway", Kind.Fixture),

            new("SM_Prop_Trophy_A", "Props", Kind.Grab),
            new("SM_Prop_Trophy_B", "Props", Kind.Grab),
        };

        [MenuItem("VR School/Build Phase 3 - Hallway")]
        public static void BuildAllMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            var log = new StringBuilder();
            EnsureFolder("Assets/Scenes");
            AssetDatabase.Refresh();
            BuildMaterials(log);
            RemapModelMaterials(Assets, log);
            VRSchoolHallwayAssets.BuildAll(log);

            var previousActive = SceneManager.GetActiveScene();
            VRSchoolHallwaySync.SuppressAutoSync = true;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                DetectAxes(log);
                BuildPrefabs(Assets, log);
                BuildScene(scene, log);
                PreserveSharedWithMain(scene, log);
                var hallwayRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Hallway_01")?.transform;
                var sharedRoot = hallwayRoot != null ? hallwayRoot.Find("SharedWithMain")?.gameObject : null;
                if (sharedRoot != null)
                    VRSchoolRoomSync.SaveRoomPrefabAndConnect(sharedRoot, VRSchoolRoomSync.HallwaySharedPrefabPath, log);
                EditorSceneManager.SaveScene(scene, ScenePath);
                log.AppendLine($"Scene opgeslagen: {ScenePath}");
            }
            finally
            {
                if (previousActive.IsValid())
                    SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
                VRSchoolHallwaySync.SuppressAutoSync = false;
            }
            AssetDatabase.SaveAssets();
            if (VRSchoolHallwaySync.AutoSyncEnabled &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(VRSchoolHallwaySync.MainScenePath) != null)
            {
                VRSchoolHallwaySync.SyncFromHallwayToMain(log);
            }
            return log.ToString();
        }

        static void PreserveSharedWithMain(Scene newScene, StringBuilder log)
        {
            var newHall = newScene.GetRootGameObjects().FirstOrDefault(g => g.name == "Hallway_01")?.transform;
            var newShared = newHall != null ? newHall.Find("SharedWithMain") : null;
            if (newShared == null || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                return;

            var oldScene = SceneManager.GetSceneByPath(ScenePath);
            bool openedOld = false;
            if (!oldScene.IsValid() || !oldScene.isLoaded)
            {
                oldScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                openedOld = true;
            }

            try
            {
                var oldHall = oldScene.GetRootGameObjects().FirstOrDefault(g => g.name == "Hallway_01")?.transform;
                var oldShared = oldHall != null ? oldHall.Find("SharedWithMain") : null;
                if (oldShared == null || oldShared.childCount == 0)
                    return;

                foreach (Transform child in oldShared)
                {
                    var clone = Object.Instantiate(child.gameObject, newShared, false);
                    clone.name = child.name;
                    clone.transform.localPosition = child.localPosition;
                    clone.transform.localRotation = child.localRotation;
                    clone.transform.localScale = child.localScale;
                }
                log.AppendLine($"SharedWithMain behouden: {oldShared.childCount} object(en).");
            }
            finally
            {
                if (openedOld && oldScene.IsValid() && oldScene.isLoaded)
                    EditorSceneManager.CloseScene(oldScene, true);
                SceneManager.SetActiveScene(newScene);
            }
        }

        // ------------------------------------------------------------------ scene

        // Gang 16 (x) x 4 (z) m. Noord = klasdeuren + lockers, zuid = ramen + vitrine/automaat,
        // west = dubbele deur, oost = nooddeur.
        const float L = 16f, D = 4f, Face = 0.1f;

        static void BuildScene(Scene scene, StringBuilder log)
        {
            var hall = new GameObject("Hallway_01").transform;
            Transform Group(string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(hall, false);
                return t;
            }
            var walls = Group("Walls");
            var floor = Group("Floor");
            var ceiling = Group("Ceiling");
            var lockers = Group("Lockers");
            var furniture = Group("Furniture");
            var props = Group("Props");
            var shared = Group("SharedWithMain");
            shared.localPosition = new Vector3(L / 2f, 0f, D / 2f);

            // --- Ruwbouw uit de Fase 1-kit
            VRSchoolKitBuilder.FloorAndCeiling(floor, ceiling, 8, 2);
            VRSchoolHallwayAssets.ApplyHallwayFloor(floor);
            VRSchoolHallwayAssets.ApplyHallwayCeiling(ceiling);
            var north = Run(walls, new Vector3(0, 0, D), Vector3.right, Vector3.back,
                "SM_Build_Wall_2m", "SM_Build_Wall_Door", "SM_Build_Wall_4m", "SM_Build_Wall_4m", "SM_Build_Wall_Door", "SM_Build_Wall_2m");
            var south = Run(walls, new Vector3(0, 0, 0), Vector3.right, Vector3.forward,
                "SM_Build_Wall_Window", "SM_Build_Wall_Window", "SM_Build_Wall_4m", "SM_Build_Wall_Window", "SM_Build_Wall_Window", "SM_Build_Wall_4m");
            var west = Run(walls, new Vector3(0, 0, 0), Vector3.forward, Vector3.right, "SM_Build_Wall_Door_Double");
            var east = Run(walls, new Vector3(L, 0, 0), Vector3.forward, Vector3.left, "SM_Build_Wall_2m", "SM_Build_Wall_Door");
            VRSchoolKitBuilder.Corners(walls, L, D);
            VRSchoolKitBuilder.WindowsWithRadiators(south, walls, props);

            foreach (var door in north.Where(w => w.name == "SM_Build_Wall_Door"))
            {
                SpawnLocal("SM_Build_Door_Classroom", walls, door, 0.555f, 0f, 0f);
                SpawnLocal("SM_Build_LightSwitch", props, door, 1.75f, -0.1f, 1.1f);
            }
            // Dubbele deur: root op het linkerscharnier = muurpivot + 1,15 m (zie Open punten Fase 1)
            var entrance = west[0];
            SpawnLocal("SM_Build_Door_Double", walls, entrance, 1.15f, 0f, 0f);
            VRSchoolHallwayAssets.ApplyExitSign(SpawnLocal("SM_Build_ExitSign", props, entrance, 2.0f, -0.1f, 2.35f));
            var emergency = east.First(w => w.name == "SM_Build_Wall_Door");
            SpawnLocal("SM_Build_Door_Emergency", walls, emergency, 0.555f, 0f, 0f);
            VRSchoolHallwayAssets.ApplyExitSign(SpawnLocal("SM_Build_ExitSign", props, emergency, 1.0f, -0.1f, 2.35f));

            foreach (var x in new[] { 2f, 6f, 10f, 14f })
            {
                var tl = Spawn("SM_Build_Light_TL", ceiling, new Vector3(x, 3f, D / 2), Quaternion.identity);
                VRSchoolHallwayAssets.ApplyColdTL(tl, keepLight: true, flicker: Mathf.Approximately(x, 14f), flickerSeed: 14);
            }
            foreach (var x in new[] { 4f, 12f })
                Spawn("SM_Build_SmokeDetector", ceiling, new Vector3(x, 3f, D / 2), Quaternion.identity);
            Spawn("SM_Build_Speaker", props, new Vector3(7.85f, 2.5f, D - Face), Facing(Vector3.back));
            Spawn("SM_Build_FireExtinguisher", props, new Vector3(L - 0.25f, 0f, 1.4f), Quaternion.identity);
            Spawn("SM_Build_Socket", props, new Vector3(7.8f, 0.3f, Face), Facing(Vector3.forward));

            // --- Noordwand: twee lockerblokken (2 x 5 + 1) tussen de klasdeuren
            var toHall = Facing(Vector3.back);
            var lockerZ = D - Face;
            var lockerRows = new List<GameObject>();
            foreach (var x in new[] { 4.95f, 6.45f, 8.95f, 10.45f })
                lockerRows.Add(Spawn("SM_Hall_Locker_Row_5", lockers, new Vector3(x, 0f, lockerZ), toHall));
            VRSchoolHallwayAssets.SetLockerDoorPartiallyOpen(lockerRows[0], 2, 40f);
            VRSchoolHallwayAssets.SetLockerDoorPartiallyOpen(lockerRows[2], 4, 55f);
            Spawn("SM_Hall_Locker_Single", lockers, new Vector3(7.35f, 0f, lockerZ), toHall);
            Spawn("SM_Hall_Locker_Single", lockers, new Vector3(11.35f, 0f, lockerZ), toHall);
            VRSchoolHallwayAssets.ApplyPictureMaterial(
                Spawn("SM_Hall_PictureFrame", furniture, new Vector3(1.3f, 1.6f, lockerZ), toHall),
                VRSchoolHallwayAssets.MatAffiche1);
            VRSchoolHallwayAssets.ApplyPictureMaterial(
                Spawn("SM_Hall_PictureFrame", furniture, new Vector3(15f, 1.6f, lockerZ), toHall),
                VRSchoolHallwayAssets.MatAffiche5);
            VRSchoolHallwayAssets.SetWallClockFixedTime(
                Spawn("SM_Class_WallClock", props, new Vector3(8.0f, 2.45f, lockerZ), toHall), "08:25");

            // --- Zuidwand: banken voor de ramen, vitrine + infoscherm, drankautomaat + fontein
            var toNorth = Facing(Vector3.forward);
            foreach (var x in new[] { 2f, 10f })
                Spawn("SM_Hall_Bench", furniture, new Vector3(x, 0f, 0.6f), toNorth);
            var trophyCase = Spawn("SM_Hall_TrophyCase", furniture, new Vector3(5.2f, 0f, Face), toNorth).transform;
            VRSchoolHallwayAssets.ApplyInfoScreen(
                Spawn("SM_Hall_InfoScreen", furniture, new Vector3(7f, 1.7f, Face), toNorth));
            Spawn("SM_Hall_VendingMachine", furniture, new Vector3(13f, 0f, Face), toNorth);
            Spawn("SM_Hall_WaterFountain", furniture, new Vector3(14.3f, 0f, Face), toNorth);
            Spawn("SM_Class_TrashBin", props, new Vector3(12.1f, 0f, 0.45f), Quaternion.identity);
            Spawn("SM_Prop_Backpack_A", props, new Vector3(1.0f, 0f, 0.55f), Quaternion.Euler(0f, 25f, 0f));
            Spawn("SM_Prop_Notebook", props, new Vector3(9.7f, 0.46f, 0.6f), Quaternion.Euler(0f, 18f, 0f));

            // trofeeën op de onderkast en de twee glasplaten (bovenkant op 0,80 / 1,155 / 1,505 m)
            VRSchoolHallwayAssets.SpawnTrophiesInCase(trophyCase, props, 7);

            // --- Planten in de hoeken (plant op de aarde van de bak)
            var rng = new System.Random(7);
            foreach (var p in new[] { new Vector3(0.45f, 0f, D - 0.55f), new Vector3(0.45f, 0f, 0.55f), new Vector3(L - 0.6f, 0f, 0.45f) })
            {
                Spawn("SM_Hall_Planter", furniture, p, Quaternion.identity);
                Spawn("SM_Hall_Plant", furniture, p + Vector3.up * 0.40f, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            }

            // --- Sfeer: gedempt koel licht, mist, cold volume en reflection probe
            var sun = scene.GetRootGameObjects().Select(g => g.GetComponent<Light>()).FirstOrDefault(l => l != null && l.type == LightType.Directional);
            if (sun != null)
            {
                sun.intensity = 0.12f;
                sun.color = new Color(0.68f, 0.78f, 0.90f);
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.18f, 0.20f, 0.24f);
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.10f, 0.12f, 0.15f);
            RenderSettings.fogStartDistance = 10f;
            RenderSettings.fogEndDistance = 32f;

            var volumeGo = new GameObject("HallwayMoodVolume");
            volumeGo.transform.SetParent(hall, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VRSchoolHallwayAssets.ColdVolumePath);

            VRSchoolHallwayAssets.AddReflectionProbe(hall, "HallwayReflectionProbe", new Vector3(L / 2f, 1.5f, D / 2f), new Vector3(L, 3f, D));

            BuildShowcase(new Vector3(0f, 0f, -3f), Assets.Select(a => a.Prefab));
            PlaceXROrigin(scene, new Vector3(1.6f, 0f, D / 2), Quaternion.Euler(0f, 90f, 0f), log);
            foreach (var cam in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }
            log.AppendLine($"Hallway_01: {lockers.childCount} lockerblokken, {props.childCount} props, " +
                           $"{hall.GetComponentsInChildren<Transform>().Length} transforms");
        }
    }
}
