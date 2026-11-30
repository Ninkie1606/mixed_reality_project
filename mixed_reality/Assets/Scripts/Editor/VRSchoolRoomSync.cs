using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// Synchroniseert alle losse ruimtescenes (Classroom_01, Cafeteria_01, Entrance_01, Toilets_01,
    /// en SharedWithMain in Hallway_01) naar Main.unity via gedeelde room-prefabs onder Assets/Prefabs/Rooms/.
    /// Bij het opslaan van een losse scene worden wijzigingen automatisch teruggeschreven naar de prefab,
    /// gevolgd door eventuele scene-specifieke post-sync (MirrorWorld, mist/lichten, gang-sync).
    /// </summary>
    [InitializeOnLoad]
    public static class VRSchoolRoomSync
    {
        public const string RoomPrefabDir = "Assets/Prefabs/Rooms";
        public const string MainScenePath = "Assets/Scenes/Main.unity";

        public const string ClassroomScenePath = "Assets/Scenes/Classroom_01.unity";
        public const string ClassroomPrefabPath = RoomPrefabDir + "/PF_Room_Classroom_01.prefab";

        public const string CafeteriaScenePath = "Assets/Scenes/Cafeteria_01.unity";
        public const string CafeteriaPrefabPath = RoomPrefabDir + "/PF_Room_Cafeteria_01.prefab";

        public const string EntranceScenePath = "Assets/Scenes/Entrance_01.unity";
        public const string EntrancePrefabPath = RoomPrefabDir + "/PF_Room_Entrance_01.prefab";

        public const string ToiletsScenePath = "Assets/Scenes/Toilets_01.unity";
        public const string BathroomPrefabPath = RoomPrefabDir + "/PF_Room_Bathroom.prefab";

        public const string HallwayScenePath = "Assets/Scenes/Hallway_01.unity";
        public const string HallwaySharedPrefabPath = RoomPrefabDir + "/PF_Room_Hallway_Shared.prefab";

        const string PrefKey = "VRSchool.AutoSyncRoomsToMain";
        const string MenuAutoSync = "VR School/Auto-Sync Room Prefabs -> Main";
        const string MenuSyncNow = "VR School/Sync Huidige Scene -> Main nu";
        const string MenuRebuildAll = "VR School/Rebuild Alle Room Prefabs + Main";

        struct RoomSpec
        {
            public string ScenePath;
            public string RootName;
            public string PrefabPath;

            public RoomSpec(string scenePath, string rootName, string prefabPath)
            {
                ScenePath = scenePath;
                RootName = rootName;
                PrefabPath = prefabPath;
            }
        }

        static readonly RoomSpec[] StandardRooms =
        {
            new(ClassroomScenePath, "Classroom_01", ClassroomPrefabPath),
            new(CafeteriaScenePath, "Cafeteria_01", CafeteriaPrefabPath),
            new(EntranceScenePath, "Entrance_01", EntrancePrefabPath),
            new(ToiletsScenePath, "Toilets_01", BathroomPrefabPath),
        };

        public static bool SuppressAutoSync { get; set; }

        public static bool AutoSyncEnabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        static bool isSyncing;

        static VRSchoolRoomSync()
        {
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorSceneManager.sceneSaved += OnSceneSaved;
            PrefabStage.prefabSaved += OnPrefabSaved;
        }

        // ------------------------------------------------------------------ menu

        [MenuItem(MenuAutoSync)]
        static void ToggleAutoSyncMenu()
        {
            AutoSyncEnabled = !AutoSyncEnabled;
            Debug.Log($"[RoomSync] Auto-Sync Room Prefabs -> Main: {(AutoSyncEnabled ? "AAN" : "UIT")}");
        }

        [MenuItem(MenuAutoSync, true)]
        static bool ValidateToggleAutoSyncMenu()
        {
            Menu.SetChecked(MenuAutoSync, AutoSyncEnabled);
            return true;
        }

        [MenuItem(MenuSyncNow)]
        static void SyncCurrentSceneMenu()
        {
            var active = SceneManager.GetActiveScene();
            if (active.path == MainScenePath)
            {
                Debug.Log("[RoomSync] Main.unity is actief. Ondersteunde bronscenes: " +
                          "Classroom_01, Cafeteria_01, Entrance_01, Toilets_01, Hallway_01.");
                return;
            }

            if (!IsSupportedSourceScene(active.path))
            {
                Debug.LogWarning($"[RoomSync] '{active.path}' heeft geen gekoppelde room-prefab. " +
                                 "Ondersteund: Classroom_01, Cafeteria_01, Entrance_01, Toilets_01, Hallway_01.");
                return;
            }

            if (isSyncing)
                return;

            isSyncing = true;
            var log = new StringBuilder();
            try
            {
                ApplyScenePrefabsBeforeSave(active, log);
                EditorSceneManager.SaveScene(active);
                RunMainPostSync(active, log);
            }
            finally
            {
                isSyncing = false;
            }

            if (log.Length > 0)
                Debug.Log(log.ToString().TrimEnd());
        }

        [MenuItem(MenuRebuildAll)]
        static void RebuildAllMenu() => Debug.Log(RebuildAllRoomsAndMain());

        public static string RebuildAllRoomsAndMain()
        {
            var log = new StringBuilder();
            var restorePath = SceneManager.GetActiveScene().path;
            SuppressAutoSync = true;
            try
            {
                // Zorg dat geen van de doelscenes actief is wanneer de builder NewScene(..., Additive) gebruikt.
                var neutralPath = new[] { "Assets/Scenes/BasicScene.unity", "Assets/Scenes/SampleScene.unity" }
                    .FirstOrDefault(p => AssetDatabase.LoadAssetAtPath<SceneAsset>(p) != null);

                if (!string.IsNullOrEmpty(neutralPath))
                {
                    EditorSceneManager.OpenScene(neutralPath, OpenSceneMode.Single);
                    log.AppendLine("=== Phase 2: Classroom ===");
                    log.AppendLine(VRSchoolClassroomBuilder.BuildAll());
                    log.AppendLine("=== Phase 3: Hallway ===");
                    log.AppendLine(VRSchoolHallwayBuilder.BuildAll());
                }
                else
                {
                    if (string.IsNullOrEmpty(restorePath) || restorePath == ClassroomScenePath || restorePath == MainScenePath)
                        EditorSceneManager.OpenScene(HallwayScenePath, OpenSceneMode.Single);

                    log.AppendLine("=== Phase 2: Classroom ===");
                    log.AppendLine(VRSchoolClassroomBuilder.BuildAll());

                    EditorSceneManager.OpenScene(ClassroomScenePath, OpenSceneMode.Single);
                    log.AppendLine("=== Phase 3: Hallway ===");
                    log.AppendLine(VRSchoolHallwayBuilder.BuildAll());
                }

                log.AppendLine("=== Phase 4: Cafeteria ===");
                log.AppendLine(VRSchoolCafeteriaBuilder.BuildAll());
                log.AppendLine("=== Phase 4: Toilets ===");
                log.AppendLine(VRSchoolToiletsBuilder.BuildAll());
                log.AppendLine("=== Phase 5: Entrance ===");
                log.AppendLine(VRSchoolEntranceBuilder.BuildAll());
                log.AppendLine("=== Main Scene ===");
                log.AppendLine(VRSchoolMainSceneBuilder.BuildAll());

                var targetPath = !string.IsNullOrEmpty(restorePath) && AssetDatabase.LoadAssetAtPath<SceneAsset>(restorePath) != null
                    ? restorePath
                    : HallwayScenePath;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(targetPath) != null)
                    EditorSceneManager.OpenScene(targetPath, OpenSceneMode.Single);
            }
            finally
            {
                SuppressAutoSync = false;
            }
            return log.ToString();
        }

        // ------------------------------------------------------------------ builder helpers

        public static GameObject SaveRoomPrefabAndConnect(GameObject roomGo, string prefabPath, StringBuilder log)
        {
            EnsureFolder(RoomPrefabDir);
            var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(
                roomGo, prefabPath, InteractionMode.AutomatedAction, out bool success);
            if (!success || prefab == null)
                log?.AppendLine($"[RoomSync] !! Kon room-prefab niet opslaan: {prefabPath}");
            else
                log?.AppendLine($"Room-prefab opgeslagen en gekoppeld: {prefabPath}");
            return prefab;
        }

        public static GameObject InstantiateRoomPrefab(
            string prefabPath, Transform parent, string instanceName, Vector3 position, Quaternion rotation)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                throw new InvalidOperationException($"Room-prefab ontbreekt: {prefabPath}");

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = instanceName;
            instance.transform.SetPositionAndRotation(position, rotation);
            return instance;
        }

        // ------------------------------------------------------------------ save hooks

        static bool IsSupportedSourceScene(string scenePath) =>
            scenePath == HallwayScenePath || StandardRooms.Any(r => r.ScenePath == scenePath);

        static void OnSceneSaving(Scene scene, string path)
        {
            if (!AutoSyncEnabled || SuppressAutoSync || isSyncing)
                return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!IsSupportedSourceScene(scene.path))
                return;

            isSyncing = true;
            var log = new StringBuilder();
            try
            {
                ApplyScenePrefabsBeforeSave(scene, log);
            }
            finally
            {
                isSyncing = false;
            }

            if (log.Length > 0)
                Debug.Log(log.ToString().TrimEnd());
        }

        static void OnSceneSaved(Scene scene)
        {
            if (!AutoSyncEnabled || SuppressAutoSync || isSyncing)
                return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!IsSupportedSourceScene(scene.path))
                return;

            isSyncing = true;
            var log = new StringBuilder();
            try
            {
                RunMainPostSync(scene, log);
            }
            finally
            {
                isSyncing = false;
            }

            if (log.Length > 0)
                Debug.Log(log.ToString().TrimEnd());
        }

        static void OnPrefabSaved(GameObject prefabRoot)
        {
            if (!AutoSyncEnabled || SuppressAutoSync || isSyncing)
                return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            var path = stage != null ? stage.assetPath : null;
            if (string.IsNullOrEmpty(path))
                return;

            if (path != ClassroomPrefabPath && path != CafeteriaPrefabPath &&
                path != EntrancePrefabPath && path != BathroomPrefabPath &&
                path != HallwaySharedPrefabPath)
            {
                return;
            }

            isSyncing = true;
            var log = new StringBuilder();
            try
            {
                log.AppendLine($"[RoomSync] Prefab opgeslagen: {path}");
                if (path == BathroomPrefabPath)
                    RebuildToiletsAndMainMirrorWorld(log);
                else if (path == EntrancePrefabPath)
                    SyncEntrancePostApply(default, copyFog: false, log);
            }
            finally
            {
                isSyncing = false;
            }

            Debug.Log(log.ToString().TrimEnd());
        }

        // ------------------------------------------------------------------ sync pipeline

        static void ApplyScenePrefabsBeforeSave(Scene scene, StringBuilder log)
        {
            if (scene.path == HallwayScenePath)
            {
                var hallwayRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Hallway_01")?.transform;
                var shared = hallwayRoot != null ? hallwayRoot.Find("SharedWithMain")?.gameObject : null;
                if (shared != null &&
                    PrefabUtility.IsPartOfPrefabInstance(shared) &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(shared) == HallwaySharedPrefabPath &&
                    PrefabUtility.HasPrefabInstanceAnyOverrides(shared, false))
                {
                    PrefabUtility.ApplyPrefabInstance(shared, InteractionMode.AutomatedAction);
                    AssetDatabase.SaveAssets();
                    log.AppendLine("[RoomSync] Hallway_01/SharedWithMain -> PF_Room_Hallway_Shared.prefab bijgewerkt.");
                }
                return;
            }

            var spec = StandardRooms.FirstOrDefault(r => r.ScenePath == scene.path);
            if (string.IsNullOrEmpty(spec.ScenePath))
                return;

            var rootGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == spec.RootName);
            if (rootGo == null)
            {
                log.AppendLine($"[RoomSync] !! Root '{spec.RootName}' niet gevonden in {scene.path}.");
                return;
            }

            if (!PrefabUtility.IsPartOfPrefabInstance(rootGo) ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(rootGo) != spec.PrefabPath)
            {
                log.AppendLine($"[RoomSync] !! '{spec.RootName}' is niet gekoppeld aan {spec.PrefabPath}.");
                return;
            }

            if (PrefabUtility.HasPrefabInstanceAnyOverrides(rootGo, false))
            {
                PrefabUtility.ApplyPrefabInstance(rootGo, InteractionMode.AutomatedAction);
                AssetDatabase.SaveAssets();
            }

            if (spec.ScenePath == ToiletsScenePath)
                RebuildStandaloneMirrorWorld(scene, rootGo.transform, log);
        }

        static void RunMainPostSync(Scene scene, StringBuilder log)
        {
            if (scene.path == HallwayScenePath)
            {
                VRSchoolHallwaySync.SyncFromHallwayToMain(log);
                return;
            }

            var spec = StandardRooms.FirstOrDefault(r => r.ScenePath == scene.path);
            if (string.IsNullOrEmpty(spec.ScenePath))
                return;

            var prefabName = System.IO.Path.GetFileName(spec.PrefabPath);
            if (spec.ScenePath == ClassroomScenePath || spec.ScenePath == CafeteriaScenePath)
            {
                log.AppendLine($"[RoomSync] {scene.name} -> {prefabName} bijgewerkt (Main.unity volgt automatisch via prefab).");
            }
            else if (spec.ScenePath == EntranceScenePath)
            {
                SyncEntrancePostApply(scene, copyFog: true, log);
                log.AppendLine($"[RoomSync] {scene.name} -> {prefabName} + Main.unity bijgewerkt.");
            }
            else if (spec.ScenePath == ToiletsScenePath)
            {
                RebuildMainMirrorWorld(log);
                log.AppendLine($"[RoomSync] {scene.name} -> {prefabName} + MirrorWorld in Main.unity bijgewerkt.");
            }
        }

        // ------------------------------------------------------------------ Entrance post-sync

        static void SyncEntrancePostApply(Scene entranceScene, bool copyFog, StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath) == null)
                return;

            var previousActive = SceneManager.GetActiveScene();
            bool fog = false;
            FogMode fogMode = FogMode.Linear;
            Color fogColor = Color.gray;
            float fogStart = 0f, fogEnd = 0f;

            if (copyFog && entranceScene.IsValid() && entranceScene.isLoaded)
            {
                SceneManager.SetActiveScene(entranceScene);
                fog = RenderSettings.fog;
                fogMode = RenderSettings.fogMode;
                fogColor = RenderSettings.fogColor;
                fogStart = RenderSettings.fogStartDistance;
                fogEnd = RenderSettings.fogEndDistance;
            }

            Scene mainScene = SceneManager.GetSceneByPath(MainScenePath);
            bool openedMain = false;
            if (!mainScene.IsValid() || !mainScene.isLoaded)
            {
                mainScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
                openedMain = true;
            }

            try
            {
                SceneManager.SetActiveScene(mainScene);
                if (copyFog)
                {
                    RenderSettings.fog = fog;
                    RenderSettings.fogMode = fogMode;
                    RenderSettings.fogColor = fogColor;
                    RenderSettings.fogStartDistance = fogStart;
                    RenderSettings.fogEndDistance = fogEnd;
                }

                var env = mainScene.GetRootGameObjects().FirstOrDefault(g => g.name == "Environment")?.transform;
                var entranceRoot = env != null ? env.Find("Entrance_01") : null;
                if (entranceRoot != null)
                {
                    var building = entranceRoot.Find("Building");
                    if (building != null)
                    {
                        foreach (Transform piece in building)
                        {
                            if (piece.name == "SM_Out_Facade_4m" && piece.gameObject.activeSelf)
                            {
                                piece.gameObject.SetActive(false);
                                EditorUtility.SetDirty(piece.gameObject);
                            }
                        }
                    }

                    var ground = entranceRoot.Find("Ground");
                    if (ground != null)
                    {
                        foreach (Transform g in ground)
                        {
                            if (g.name == "SM_Out_Ground_Grass_20x20" && Mathf.Abs(g.position.y + 0.02f) > 0.001f)
                            {
                                g.position = new Vector3(g.position.x, -0.02f, g.position.z);
                                EditorUtility.SetDirty(g);
                            }
                        }
                    }
                }

                VRSchoolMainSceneBuilder.RefreshPhase2OutdoorLights(mainScene);
                EditorSceneManager.MarkSceneDirty(mainScene);
                EditorSceneManager.SaveScene(mainScene);
            }
            finally
            {
                if (previousActive.IsValid() && previousActive.isLoaded)
                    SceneManager.SetActiveScene(previousActive);
                if (openedMain && mainScene.IsValid() && mainScene.isLoaded)
                    EditorSceneManager.CloseScene(mainScene, true);
            }
        }

        // ------------------------------------------------------------------ Toilets MirrorWorld post-sync

        static void RebuildStandaloneMirrorWorld(Scene toiletsScene, Transform room, StringBuilder log)
        {
            var mirrorGo = toiletsScene.GetRootGameObjects().FirstOrDefault(g => g.name == "MirrorWorld");
            if (mirrorGo == null)
                mirrorGo = new GameObject("MirrorWorld");

            mirrorGo.SetActive(true);
            mirrorGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mirrorGo.transform.localScale = Vector3.one;
            ClearChildren(mirrorGo.transform);

            var prevActive = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(toiletsScene);
            try
            {
                VRSchoolMirrors.BuildReflections(room, mirrorGo.transform, 4, log);
            }
            finally
            {
                if (prevActive.IsValid() && prevActive.isLoaded)
                    SceneManager.SetActiveScene(prevActive);
            }
            EditorUtility.SetDirty(mirrorGo);
        }

        public static void RebuildMainMirrorWorld(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath) == null)
                return;

            var previousActive = SceneManager.GetActiveScene();
            var mainScene = SceneManager.GetSceneByPath(MainScenePath);
            bool openedMain = false;
            if (!mainScene.IsValid() || !mainScene.isLoaded)
            {
                mainScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
                openedMain = true;
            }

            try
            {
                SceneManager.SetActiveScene(mainScene);
                var school = mainScene.GetRootGameObjects().FirstOrDefault(g => g.name == "SchoolBuilding")?.transform;
                var bathroom = school != null ? school.Find("Rooms/Bathroom") : null;
                var mirrorWorld = school != null ? school.Find("MirrorWorld") : null;
                if (bathroom == null || mirrorWorld == null)
                {
                    log?.AppendLine("[RoomSync] !! Bathroom of MirrorWorld niet gevonden in Main.unity.");
                    return;
                }

                mirrorWorld.gameObject.SetActive(true);
                ClearChildren(mirrorWorld);
                VRSchoolMirrors.BuildReflections(bathroom, mirrorWorld, 4, log);
                mirrorWorld.gameObject.SetActive(false);

                EditorUtility.SetDirty(mirrorWorld.gameObject);
                EditorSceneManager.MarkSceneDirty(mainScene);
                EditorSceneManager.SaveScene(mainScene);
            }
            finally
            {
                if (previousActive.IsValid() && previousActive.isLoaded)
                    SceneManager.SetActiveScene(previousActive);
                if (openedMain && mainScene.IsValid() && mainScene.isLoaded)
                    EditorSceneManager.CloseScene(mainScene, true);
            }
        }

        static void RebuildToiletsAndMainMirrorWorld(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ToiletsScenePath) != null)
            {
                var previousActive = SceneManager.GetActiveScene();
                var toiletsScene = SceneManager.GetSceneByPath(ToiletsScenePath);
                bool openedToilets = false;
                if (!toiletsScene.IsValid() || !toiletsScene.isLoaded)
                {
                    toiletsScene = EditorSceneManager.OpenScene(ToiletsScenePath, OpenSceneMode.Additive);
                    openedToilets = true;
                }

                try
                {
                    var room = toiletsScene.GetRootGameObjects().FirstOrDefault(g => g.name == "Toilets_01")?.transform;
                    if (room != null)
                    {
                        RebuildStandaloneMirrorWorld(toiletsScene, room, log);
                        EditorSceneManager.MarkSceneDirty(toiletsScene);
                        EditorSceneManager.SaveScene(toiletsScene);
                    }
                }
                finally
                {
                    if (previousActive.IsValid() && previousActive.isLoaded)
                        SceneManager.SetActiveScene(previousActive);
                    if (openedToilets && toiletsScene.IsValid() && toiletsScene.isLoaded)
                        EditorSceneManager.CloseScene(toiletsScene, true);
                }
            }

            RebuildMainMirrorWorld(log);
        }

        static void ClearChildren(Transform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }
    }
}
