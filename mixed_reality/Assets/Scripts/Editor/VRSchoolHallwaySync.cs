using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VRSchool.Gameplay;
using VRSchool.Interaction;
using VRSchool.Visual;

namespace VRSchool.Editor
{
    /// <summary>
    /// Synchroniseert wijzigingen vanuit Hallway_01.unity automatisch naar de gangen in Main.unity
    /// (verlichting, vloer/plafond, mood volume, ambientColor, ReflectionProbe, props/materialen en
    /// alle custom objecten onder Hallway_01/SharedWithMain -> MainCorridor/SyncedFromHallway).
    /// Draait automatisch bij het opslaan van Hallway_01.unity en vanuit de scene-builders.
    /// </summary>
    public static class VRSchoolHallwaySync
    {
        public const string HallwayScenePath = VRSchoolRoomSync.HallwayScenePath;
        public const string MainScenePath = VRSchoolRoomSync.MainScenePath;
        const string MenuSyncNow = "VR School/Sync Hallway -> Main nu";

        public static bool SuppressAutoSync
        {
            get => VRSchoolRoomSync.SuppressAutoSync;
            set => VRSchoolRoomSync.SuppressAutoSync = value;
        }

        public static bool AutoSyncEnabled
        {
            get => VRSchoolRoomSync.AutoSyncEnabled;
            set => VRSchoolRoomSync.AutoSyncEnabled = value;
        }

        static bool isSyncing;

        [MenuItem(MenuSyncNow)]
        static void SyncNowMenu() => Debug.Log(SyncFromHallwayToMain());

        // ------------------------------------------------------------------ public entrypoints

        public static string SyncFromHallwayToMain(StringBuilder externalLog = null)
        {
            var log = externalLog ?? new StringBuilder();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HallwayScenePath) == null)
            {
                log.AppendLine($"[HallwaySync] !! {HallwayScenePath} ontbreekt.");
                return log.ToString();
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath) == null)
            {
                log.AppendLine($"[HallwaySync] !! {MainScenePath} ontbreekt.");
                return log.ToString();
            }
            if (isSyncing)
                return log.ToString();

            isSyncing = true;
            var previousActive = SceneManager.GetActiveScene();
            Scene hallwayScene = default;
            Scene mainScene = default;
            bool openedHallway = false;
            bool openedMain = false;

            try
            {
                hallwayScene = SceneManager.GetSceneByPath(HallwayScenePath);
                if (!hallwayScene.IsValid() || !hallwayScene.isLoaded)
                {
                    hallwayScene = EditorSceneManager.OpenScene(HallwayScenePath, OpenSceneMode.Additive);
                    openedHallway = true;
                }

                SceneManager.SetActiveScene(hallwayScene);
                var snapshot = CaptureSnapshot(hallwayScene, log);
                if (snapshot == null)
                    return log.ToString();

                mainScene = SceneManager.GetSceneByPath(MainScenePath);
                if (!mainScene.IsValid() || !mainScene.isLoaded)
                {
                    mainScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
                    openedMain = true;
                }

                ApplySnapshot(mainScene, snapshot, log);
                EditorSceneManager.MarkSceneDirty(mainScene);
                EditorSceneManager.SaveScene(mainScene);
                log.AppendLine($"[HallwaySync] Main.unity bijgewerkt vanuit Hallway_01 ({snapshot.Summary}).");
            }
            finally
            {
                if (previousActive.IsValid() && previousActive.isLoaded)
                    SceneManager.SetActiveScene(previousActive);
                if (openedMain && mainScene.IsValid() && mainScene.isLoaded)
                    EditorSceneManager.CloseScene(mainScene, true);
                if (openedHallway && hallwayScene.IsValid() && hallwayScene.isLoaded)
                    EditorSceneManager.CloseScene(hallwayScene, true);
                isSyncing = false;
            }

            return log.ToString();
        }

        /// <summary>
        /// Voor aanroep vanuit VRSchoolMainSceneBuilder terwijl targetMain al open en actief is.
        /// </summary>
        public static void SyncFromHallwayAssetInto(Scene targetMain, StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HallwayScenePath) == null)
                return;
            if (isSyncing)
                return;

            isSyncing = true;
            var previousActive = SceneManager.GetActiveScene();
            Scene hallwayScene = default;
            bool openedHallway = false;

            try
            {
                hallwayScene = SceneManager.GetSceneByPath(HallwayScenePath);
                if (!hallwayScene.IsValid() || !hallwayScene.isLoaded)
                {
                    hallwayScene = EditorSceneManager.OpenScene(HallwayScenePath, OpenSceneMode.Additive);
                    openedHallway = true;
                }

                SceneManager.SetActiveScene(hallwayScene);
                var snapshot = CaptureSnapshot(hallwayScene, log);
                if (targetMain.IsValid() && targetMain.isLoaded)
                    SceneManager.SetActiveScene(targetMain);
                if (snapshot != null)
                {
                    ApplySnapshot(targetMain, snapshot, log);
                    log.AppendLine($"[HallwaySync] Ingebouwd in Main.unity vanuit Hallway_01 ({snapshot.Summary}).");
                }
            }
            finally
            {
                if (previousActive.IsValid() && previousActive.isLoaded)
                    SceneManager.SetActiveScene(previousActive);
                if (openedHallway && hallwayScene.IsValid() && hallwayScene.isLoaded)
                    EditorSceneManager.CloseScene(hallwayScene, true);
                isSyncing = false;
            }
        }

        // ------------------------------------------------------------------ snapshot capture

        class HallwaySnapshot
        {
            public Transform hallwayRoot;
            public Transform sharedWithMain;

            // TL
            public bool hasTlLight;
            public LightType tlType;
            public Color tlColor;
            public float tlIntensity;
            public float tlRange;
            public float tlSpotAngle;
            public float tlInnerSpotAngle;
            public LightShadows tlShadows;
            public LightmapBakeType tlBakeType;
            public Vector3 tlLightLocalPos;
            public Quaternion tlLightLocalRot;
            public Material tlEmissiveMat;

            public bool hasFlicker;
            public Color flickerBaseEmission;
            public float flickerMinInterval;
            public float flickerMaxInterval;

            // Floor & Ceiling
            public Material floorMat;
            public bool hasCeilingTemplate;
            public ShadowCastingMode ceilingShadowMode;
            public Material[] ceilingMats;

            // Mood & Ambient
            public bool hasVolume;
            public VolumeProfile volumeProfile;
            public float volumePriority;
            public Color ambientLight;

            // ReflectionProbe
            public bool hasProbe;
            public float probeIntensity;
            public bool probeBoxProjection;
            public int probeResolution;
            public ReflectionProbeMode probeMode;
            public ReflectionProbeClearFlags probeClearFlags;
            public Color probeBgColor;

            // Props
            public Material infoScreenMat;
            public bool hasScreenToggle;
            public Color screenOnColor;
            public float screenOnIntensity;
            public bool screenStartOn;

            public List<Material> pictureMats = new();
            public Material exitSignFaceMat;

            public bool hasClock;
            public string clockFixedTime;
            public bool clockSmoothSeconds;

            public string Summary =>
                $"shared={(sharedWithMain != null ? sharedWithMain.childCount : 0)}, " +
                $"TL={(hasTlLight ? $"{tlIntensity:0.##}" : "none")}, " +
                $"pictures={pictureMats.Count}";
        }

        static HallwaySnapshot CaptureSnapshot(Scene hallwayScene, StringBuilder log)
        {
            var rootGo = hallwayScene.GetRootGameObjects().FirstOrDefault(g => g.name == "Hallway_01");
            if (rootGo == null)
            {
                log.AppendLine("[HallwaySync] !! Root 'Hallway_01' niet gevonden in Hallway_01.unity.");
                return null;
            }

            var root = rootGo.transform;
            var snap = new HallwaySnapshot
            {
                hallwayRoot = root,
                sharedWithMain = root.Find("SharedWithMain"),
                ambientLight = RenderSettings.ambientLight,
            };

            // TL's
            var ceiling = root.Find("Ceiling");
            if (ceiling != null)
            {
                foreach (Transform child in ceiling)
                {
                    if (!child.name.StartsWith("SM_Build_Light_TL"))
                        continue;

                    if (snap.tlEmissiveMat == null)
                        snap.tlEmissiveMat = FindEmissiveMaterial(child.gameObject);

                    if (!snap.hasTlLight)
                    {
                        var l = child.GetComponentInChildren<Light>(true);
                        if (l != null)
                        {
                            snap.hasTlLight = true;
                            snap.tlType = l.type;
                            snap.tlColor = l.color;
                            snap.tlIntensity = l.intensity;
                            snap.tlRange = l.range;
                            snap.tlSpotAngle = l.spotAngle;
                            snap.tlInnerSpotAngle = l.innerSpotAngle;
                            snap.tlShadows = l.shadows;
                            snap.tlBakeType = l.lightmapBakeType;
                            snap.tlLightLocalPos = l.transform.localPosition;
                            snap.tlLightLocalRot = l.transform.localRotation;
                        }
                    }

                    if (!snap.hasFlicker)
                    {
                        var fl = child.GetComponent<FlickeringTL>();
                        if (fl != null)
                        {
                            var so = new SerializedObject(fl);
                            snap.hasFlicker = true;
                            snap.flickerBaseEmission = so.FindProperty("baseEmission").colorValue;
                            snap.flickerMinInterval = so.FindProperty("minInterval").floatValue;
                            snap.flickerMaxInterval = so.FindProperty("maxInterval").floatValue;
                        }
                    }
                }

                // Ceiling material + shadow mode
                var ceilRenderer = ceiling.GetComponentsInChildren<MeshRenderer>(true)
                    .FirstOrDefault(r => r.gameObject.name.Contains("Ceiling"));
                if (ceilRenderer != null)
                {
                    snap.hasCeilingTemplate = true;
                    snap.ceilingShadowMode = ceilRenderer.shadowCastingMode;
                    snap.ceilingMats = ceilRenderer.sharedMaterials;
                }
            }

            // Floor material
            var floor = root.Find("Floor");
            if (floor != null)
            {
                var floorRenderer = floor.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault();
                if (floorRenderer != null)
                    snap.floorMat = floorRenderer.sharedMaterial;
            }

            // Mood Volume
            var moodVolTf = root.Find("HallwayMoodVolume");
            var moodVol = moodVolTf != null ? moodVolTf.GetComponent<Volume>() : null;
            if (moodVol != null)
            {
                snap.hasVolume = true;
                snap.volumeProfile = moodVol.sharedProfile;
                snap.volumePriority = moodVol.priority;
            }

            // ReflectionProbe
            var probeTf = root.Find("HallwayReflectionProbe");
            var probe = probeTf != null ? probeTf.GetComponent<ReflectionProbe>() : null;
            if (probe != null)
            {
                snap.hasProbe = true;
                snap.probeIntensity = probe.intensity;
                snap.probeBoxProjection = probe.boxProjection;
                snap.probeResolution = probe.resolution;
                snap.probeMode = probe.mode;
                snap.probeClearFlags = probe.clearFlags;
                snap.probeBgColor = probe.backgroundColor;
            }

            // InfoScreen
            var infoScreen = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.StartsWith("SM_Hall_InfoScreen") && !t.name.EndsWith("_Screen"));
            if (infoScreen != null)
            {
                var screenMr = infoScreen.GetComponentsInChildren<MeshRenderer>(true)
                    .FirstOrDefault(r => r.gameObject.name.EndsWith("_Screen"));
                if (screenMr != null)
                    snap.infoScreenMat = screenMr.sharedMaterial;
                var toggle = infoScreen.GetComponent<ScreenToggle>();
                if (toggle != null)
                {
                    var so = new SerializedObject(toggle);
                    snap.hasScreenToggle = true;
                    snap.screenOnColor = so.FindProperty("onColor").colorValue;
                    snap.screenOnIntensity = so.FindProperty("onIntensity").floatValue;
                    snap.screenStartOn = so.FindProperty("startOn").boolValue;
                }
            }

            // PictureFrames sorted by X
            var frames = root.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("SM_Hall_PictureFrame") && !t.name.EndsWith("_Picture"))
                .OrderBy(t => t.position.x)
                .ToList();
            foreach (var frame in frames)
            {
                var picMr = frame.GetComponentsInChildren<MeshRenderer>(true)
                    .FirstOrDefault(r => r.gameObject.name.EndsWith("_Picture"));
                if (picMr != null && picMr.sharedMaterial != null)
                    snap.pictureMats.Add(picMr.sharedMaterial);
            }

            // ExitSign
            var exitSign = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.StartsWith("SM_Build_ExitSign") && !t.name.EndsWith("_Face"));
            if (exitSign != null)
            {
                var faceMr = exitSign.GetComponentsInChildren<MeshRenderer>(true)
                    .FirstOrDefault(r => r.gameObject.name.EndsWith("_Face"));
                if (faceMr != null)
                    snap.exitSignFaceMat = faceMr.sharedMaterial;
            }

            // WallClock
            var clock = root.GetComponentInChildren<WallClock>(true);
            if (clock != null)
            {
                var so = new SerializedObject(clock);
                snap.hasClock = true;
                snap.clockFixedTime = so.FindProperty("fixedTime").stringValue;
                snap.clockSmoothSeconds = so.FindProperty("smoothSeconds").boolValue;
            }

            return snap;
        }

        // ------------------------------------------------------------------ apply snapshot to Main

        static void ApplySnapshot(Scene mainScene, HallwaySnapshot snap, StringBuilder log)
        {
            var roots = mainScene.GetRootGameObjects();
            var school = roots.FirstOrDefault(g => g.name == "SchoolBuilding")?.transform;
            var corridors = school != null ? school.Find("Corridors") : null;
            var entry = corridors != null ? corridors.Find("EntryCorridor") : null;
            var mainCorridor = corridors != null ? corridors.Find("MainCorridor") : null;
            var endless = corridors != null ? corridors.Find("EndlessCorridor") : null;
            var systems = roots.FirstOrDefault(g => g.name == "Systems")?.transform;

            foreach (var corr in new[] { entry, mainCorridor })
            {
                if (corr == null) continue;
                ApplyCorridorFloorAndCeiling(corr, snap);
                ApplyCorridorTLs(corr.Find("Ceiling"), snap, intensityScale: 1f, rangeScale: 1f);
            }
            if (endless != null)
            {
                ApplyCorridorFloorAndCeiling(endless, snap);
                ApplyCorridorTLs(endless.Find("Ceiling"), snap, intensityScale: 0.73f, rangeScale: 1.25f);
            }

            // InteriorMoodVolume
            if (snap.hasVolume && systems != null)
            {
                var interiorVolTf = systems.Find("InteriorZone/InteriorMoodVolume");
                var vol = interiorVolTf != null ? interiorVolTf.GetComponent<Volume>() : null;
                if (vol != null)
                {
                    vol.sharedProfile = snap.volumeProfile;
                    vol.priority = snap.volumePriority;
                    EditorUtility.SetDirty(vol);
                }
            }

            // Phase2Transition ambientColor
            if (systems != null)
            {
                var phase2 = systems.GetComponentInChildren<Phase2Transition>(true);
                if (phase2 != null)
                {
                    var so = new SerializedObject(phase2);
                    so.FindProperty("ambientColor").colorValue = snap.ambientLight;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(phase2);
                }
            }

            // ReflectionProbe in MainCorridor
            if (snap.hasProbe && mainCorridor != null)
            {
                var probeTf = mainCorridor.Find("HallwayReflectionProbe");
                var probe = probeTf != null ? probeTf.GetComponent<ReflectionProbe>() : null;
                if (probe != null)
                {
                    probe.intensity = snap.probeIntensity;
                    probe.boxProjection = snap.probeBoxProjection;
                    probe.resolution = snap.probeResolution;
                    probe.mode = snap.probeMode;
                    probe.clearFlags = snap.probeClearFlags;
                    probe.backgroundColor = snap.probeBgColor;
                    EditorUtility.SetDirty(probe);
                }
            }

            // InfoScreen in EntryCorridor
            if (entry != null)
            {
                var infoScreen = entry.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name.StartsWith("SM_Hall_InfoScreen") && !t.name.EndsWith("_Screen"));
                if (infoScreen != null)
                {
                    if (snap.infoScreenMat != null)
                    {
                        var screenMr = infoScreen.GetComponentsInChildren<MeshRenderer>(true)
                            .FirstOrDefault(r => r.gameObject.name.EndsWith("_Screen"));
                        if (screenMr != null)
                        {
                            screenMr.sharedMaterial = snap.infoScreenMat;
                            EditorUtility.SetDirty(screenMr);
                        }
                    }
                    if (snap.hasScreenToggle)
                    {
                        var toggle = infoScreen.GetComponent<ScreenToggle>();
                        if (toggle != null)
                        {
                            var so = new SerializedObject(toggle);
                            so.FindProperty("onColor").colorValue = snap.screenOnColor;
                            so.FindProperty("onIntensity").floatValue = snap.screenOnIntensity;
                            so.FindProperty("startOn").boolValue = snap.screenStartOn;
                            so.ApplyModifiedPropertiesWithoutUndo();
                            EditorUtility.SetDirty(toggle);
                        }
                    }
                }

                // ExitSign in EntryCorridor
                if (snap.exitSignFaceMat != null)
                {
                    var exitSign = entry.GetComponentsInChildren<Transform>(true)
                        .FirstOrDefault(t => t.name.StartsWith("SM_Build_ExitSign") && !t.name.EndsWith("_Face"));
                    if (exitSign != null)
                    {
                        var faceMr = exitSign.GetComponentsInChildren<MeshRenderer>(true)
                            .FirstOrDefault(r => r.gameObject.name.EndsWith("_Face"));
                        if (faceMr != null)
                        {
                            faceMr.sharedMaterial = snap.exitSignFaceMat;
                            EditorUtility.SetDirty(faceMr);
                        }
                    }
                }

                // EntryCorridor PictureFrame -> 1e uit Hallway_01
                if (snap.pictureMats.Count > 0)
                {
                    var entryFrame = entry.GetComponentsInChildren<Transform>(true)
                        .FirstOrDefault(t => t.name.StartsWith("SM_Hall_PictureFrame") && !t.name.EndsWith("_Picture"));
                    ApplyPictureToFrame(entryFrame, snap.pictureMats[0]);
                }
            }

            // MainCorridor PictureFrames -> 1e en 2e op X-volgorde
            if (mainCorridor != null)
            {
                if (snap.pictureMats.Count > 0)
                {
                    var mainFrames = mainCorridor.GetComponentsInChildren<Transform>(true)
                        .Where(t => t.name.StartsWith("SM_Hall_PictureFrame") && !t.name.EndsWith("_Picture"))
                        .OrderBy(t => t.position.x)
                        .ToList();
                    for (var i = 0; i < mainFrames.Count && i < snap.pictureMats.Count; i++)
                        ApplyPictureToFrame(mainFrames[i], snap.pictureMats[i]);
                }

                // WallClock in MainCorridor
                if (snap.hasClock)
                {
                    var clock = mainCorridor.GetComponentInChildren<WallClock>(true);
                    if (clock != null)
                    {
                        var so = new SerializedObject(clock);
                        so.FindProperty("fixedTime").stringValue = snap.clockFixedTime;
                        so.FindProperty("smoothSeconds").boolValue = snap.clockSmoothSeconds;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(clock);
                    }
                }

                // Custom objecten uit SharedWithMain -> MainCorridor/SyncedFromHallway
                SyncSharedObjects(snap.sharedWithMain, mainCorridor, log);
            }
        }

        static void ApplyCorridorFloorAndCeiling(Transform corridor, HallwaySnapshot snap)
        {
            var floor = corridor.Find("Floor");
            if (floor != null && snap.floorMat != null)
            {
                foreach (var r in floor.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.sharedMaterial = snap.floorMat;
                    EditorUtility.SetDirty(r);
                }
            }

            var ceiling = corridor.Find("Ceiling");
            if (ceiling != null && snap.hasCeilingTemplate)
            {
                foreach (var r in ceiling.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.gameObject.name.Contains("Ceiling"))
                        continue;
                    r.shadowCastingMode = snap.ceilingShadowMode;
                    if (snap.ceilingMats != null && r.sharedMaterials.Length == snap.ceilingMats.Length)
                        r.sharedMaterials = snap.ceilingMats;
                    EditorUtility.SetDirty(r);
                }
            }
        }

        static void ApplyCorridorTLs(Transform ceiling, HallwaySnapshot snap, float intensityScale, float rangeScale)
        {
            if (ceiling == null)
                return;

            foreach (Transform child in ceiling)
            {
                if (!child.name.StartsWith("SM_Build_Light_TL"))
                    continue;

                if (snap.tlEmissiveMat != null)
                {
                    foreach (var r in child.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        var changed = false;
                        for (var i = 0; i < mats.Length; i++)
                        {
                            if (mats[i] != null && (mats[i].IsKeywordEnabled("_EMISSION") || mats[i].name.Contains("Emissive") || mats[i].name.Contains("TL")))
                            {
                                mats[i] = snap.tlEmissiveMat;
                                changed = true;
                            }
                        }
                        if (changed)
                        {
                            r.sharedMaterials = mats;
                            EditorUtility.SetDirty(r);
                        }
                    }
                }

                if (snap.hasTlLight)
                {
                    var light = child.GetComponentInChildren<Light>(true);
                    if (light != null)
                    {
                        light.type = snap.tlType;
                        light.color = snap.tlColor;
                        light.intensity = snap.tlIntensity * intensityScale;
                        light.range = snap.tlRange * rangeScale;
                        light.spotAngle = snap.tlSpotAngle;
                        light.innerSpotAngle = snap.tlInnerSpotAngle;
                        light.shadows = snap.tlShadows;
                        light.lightmapBakeType = snap.tlBakeType;
                        light.transform.localPosition = snap.tlLightLocalPos;
                        light.transform.localRotation = snap.tlLightLocalRot;
                        EditorUtility.SetDirty(light);
                        EditorUtility.SetDirty(light.transform);
                    }
                }

                if (snap.hasFlicker)
                {
                    var fl = child.GetComponent<FlickeringTL>();
                    if (fl != null)
                    {
                        var so = new SerializedObject(fl);
                        so.FindProperty("baseEmission").colorValue = snap.flickerBaseEmission;
                        so.FindProperty("minInterval").floatValue = snap.flickerMinInterval;
                        so.FindProperty("maxInterval").floatValue = snap.flickerMaxInterval;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(fl);
                    }
                }
            }
        }

        static void ApplyPictureToFrame(Transform frame, Material mat)
        {
            if (frame == null || mat == null)
                return;
            var picMr = frame.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(r => r.gameObject.name.EndsWith("_Picture"));
            if (picMr != null)
            {
                picMr.sharedMaterial = mat;
                EditorUtility.SetDirty(picMr);
            }
        }

        static void SyncSharedObjects(Transform sharedWithMain, Transform mainCorridor, StringBuilder log)
        {
            var synced = mainCorridor.Find("SyncedFromHallway");
            if (synced != null && PrefabUtility.IsPartOfPrefabInstance(synced.gameObject))
                return;

            if (synced == null)
            {
                var go = new GameObject("SyncedFromHallway");
                synced = go.transform;
                synced.SetParent(mainCorridor, false);
                synced.localPosition = new Vector3(0f, 0f, 28.1f);
            }

            for (var i = synced.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(synced.GetChild(i).gameObject);

            if (sharedWithMain == null)
                return;

            foreach (Transform child in sharedWithMain)
            {
                var clone = Object.Instantiate(child.gameObject, synced, false);
                clone.name = child.name;
                clone.transform.localPosition = child.localPosition;
                clone.transform.localRotation = child.localRotation;
                clone.transform.localScale = child.localScale;
            }
        }

        static Material FindEmissiveMaterial(GameObject tlGo)
        {
            foreach (var r in tlGo.GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m != null && (m.IsKeywordEnabled("_EMISSION") || m.name.Contains("Emissive") || m.name.Contains("TL")))
                        return m;
                }
            }
            return null;
        }
    }
}
