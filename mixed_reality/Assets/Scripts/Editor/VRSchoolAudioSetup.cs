using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using VRSchool.Audio;
using VRSchool.Gameplay;
using VRSchool.Interaction;
using VRSchool.Notifications;
using VRSchool.Visual;
using Object = UnityEngine.Object;

namespace VRSchool.Editor
{
    /// <summary>
    /// Stelt alle audio volgens docs/verhaal/verhaal_en_berichten.md in:
    ///   - Streaming importinstellingen op grote WAV-bestanden; de andere clips worden vooraf geladen (Quest)
    ///   - Voice-overs op de bestaande SchoolDay NotificationData-assets (zonder teksten te overschrijven)
    ///   - AudioMixer-koppelingen (World / Inner / Drone / Master) op GSM_HUD, refter- en toilet-prefabs
    ///   - 3D gang-audio (klok, TL-zoem + FlickeringTL.hum) en Systems/SchoolAudio (SchoolAudioDirector + PlayerFootstepAudio)
    /// </summary>
    public static class VRSchoolAudioSetup
    {
        const string MainScenePath = "Assets/Scenes/Main.unity";
        const string MixerPath = "Assets/Audio/NewAudioMixer.mixer";
        const string AudioRoot = "Assets/Audio/edit";
        const string SchoolDayDir = "Assets/_Project/Data/SchoolDay";

        const string ClipOutdoorAmb = AudioRoot + "/amb/amb_auditorium_walking.wav";
        const string ClipHallwayAmb = AudioRoot + "/amb/s01_s03_amb_school_hallway.wav";
        const string ClipCafeteriaMurmur = AudioRoot + "/amb/s03_amb_cafeteria_murmur.wav";

        const string ClipFabricRustle = AudioRoot + "/sfx/s01_2d_fabric_rustle.wav";
        const string ClipBreathingTired = AudioRoot + "/sfx/s01_s02_2d_breathing_tired.wav";
        const string ClipBreathingTiredB = AudioRoot + "/sfx/s01_s02_2d_breathing_tired_b.wav";
        const string ClipBreathingTiredC = AudioRoot + "/sfx/s01_s02_2d_breathing_tired_c.wav";
        const string ClipLampBuzz = AudioRoot + "/sfx/s01_s04_3d_lamp_buzz.wav";
        const string ClipFootsteps = AudioRoot + "/sfx/s01_s05_2d_footsteps_hallway.wav";
        const string ClipBookPages = AudioRoot + "/sfx/s02_2d_book_pages.wav";
        const string ClipTinnitus = AudioRoot + "/sfx/s02_2d_tinnitus_tone.wav";
        const string ClipChalk = AudioRoot + "/sfx/s02_3d_chalk_blackboard.wav";
        const string ClipClockTick = AudioRoot + "/sfx/s02_3d_clock_ticking.wav";
        const string ClipHeartbeat = AudioRoot + "/sfx/s03_2d_heartbeat.wav";
        const string ClipSubDrone = AudioRoot + "/sfx/s03_s04_sub_drone_40_60hz.wav";
        const string ClipBreathingHeavy = AudioRoot + "/sfx/s04_2d_breathing_heavy.wav";
        const string ClipBreathingHeavyB = AudioRoot + "/sfx/s04_2d_breathing_heavy_b.wav";
        const string ClipBreathingHeavyC = AudioRoot + "/sfx/s04_2d_breathing_heavy_c.wav";
        const string ClipSitImpact = AudioRoot + "/sfx/s04_2d_sit_clothes_impact.wav";
        const string ClipDoorLock = AudioRoot + "/sfx/s04_3d_toilet_door_lock.wav";
        const string ClipDoorSlam = AudioRoot + "/sfx/s04_3d_toilet_door_slam.wav";
        const string ClipWaterDrips = AudioRoot + "/sfx/s04_3d_water_drips.wav";

        const string ClipUiClicks = AudioRoot + "/sfx/ui_iphone_clicks.wav";
        const string ClipUiTypingAlt = AudioRoot + "/sfx/s04_ui_typing_alt.wav";
        const string ClipUiNotification = AudioRoot + "/sfx/ui_notification_clean.wav";
        const string ClipUiVibrate = AudioRoot + "/sfx/ui_phone_vibrate.wav";
        const string ClipUiTyping = AudioRoot + "/sfx/ui_keyboard_typing.wav";
        const string ClipUiDelete = AudioRoot + "/sfx/s04_ui_delete_key_loop.wav";
        const string ClipUiSent = AudioRoot + "/sfx/ui_message_sent.wav";

        const string ClipTeacherLecture = AudioRoot + "/vo/s02_teacher_lecture.wav";
        const string ClipFriendsHey = AudioRoot + "/vo/s03_friends_01_hey.wav";
        const string ClipFriendsComing = AudioRoot + "/vo/s03_friends_02_coming.wav";
        const string ClipFriendsLeaveHim = AudioRoot + "/vo/s03_friends_03_leave_him.wav";
        const string ClipVoDisappear = AudioRoot + "/vo/s01_vo_02_disappear.wav";
        const string ClipVoFallingBehind = AudioRoot + "/vo/s02_vo_02_falling_behind.wav";

        static readonly (string assetName, string clipPath)[] SchoolDayVoiceOvers =
        {
            ("1_Gedachte_Moe", AudioRoot + "/vo/s01_vo_01_already_tired.wav"),
            ("2_Gedachte_Uitleg", AudioRoot + "/vo/s02_vo_01_cant_focus.wav"),
            ("3_Antwoord_Moe", AudioRoot + "/vo/s03_vo_01_no_energy.wav"),
            ("3_Gedachte_Alleen", AudioRoot + "/vo/s03_vo_02_alone_in_crowd.wav"),
            ("4_Gewist_NietWeten", AudioRoot + "/vo/s04_vo_01_whats_wrong.wav"),
            ("4_Gedachte_Aanstellen", AudioRoot + "/vo/s04_vo_02_making_it_up.wav"),
            ("5_Antwoord_GeenZin", AudioRoot + "/vo/s05_vo_01_used_to_look_forward.wav"),
            ("5_Gedachte_NietAlleen", AudioRoot + "/vo/s05_vo_03_not_alone.wav"),
            ("5_Antwoord_Eerlijk", AudioRoot + "/vo/s05_vo_02_honest_text.wav"),
        };

        static readonly string[] StreamingClips =
        {
            ClipOutdoorAmb,
            ClipHallwayAmb,
            ClipCafeteriaMurmur,
            ClipFabricRustle,
            ClipBookPages,
            ClipSubDrone,
            ClipWaterDrips,
            ClipTeacherLecture,
        };

        [MenuItem("VR School/Audio volledig instellen (Main + Prefabs)")]
        public static void SetupAllMenu() => Debug.Log(SetupAll());

        /// <summary>Batchmode-ingang: -executeMethod VRSchool.Editor.VRSchoolAudioSetup.SetupAllBatch</summary>
        public static void SetupAllBatch()
        {
            try
            {
                Debug.Log(SetupAll());
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        public static string SetupAll()
        {
            var log = new StringBuilder();
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
                throw new InvalidOperationException($"AudioMixer ontbreekt op {MixerPath}");

            EnsureStreamingImports(log);
            AssignSchoolDayVoiceOvers(log);
            UpdateCafeteriaPrefab(mixer, log);
            UpdateBathroomPrefabAndMirrors(mixer, log);

            var prevActive = SceneManager.GetActiveScene();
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
                UpgradeExistingGsmHud(mainScene, mixer, log);
                AddToMainScene(mainScene, log);
                EditorSceneManager.MarkSceneDirty(mainScene);
                EditorSceneManager.SaveScene(mainScene);
                log.AppendLine($"Main scene opgeslagen: {MainScenePath}");
            }
            finally
            {
                if (prevActive.IsValid() && prevActive.isLoaded)
                    SceneManager.SetActiveScene(prevActive);
                if (openedMain && mainScene.IsValid() && mainScene.isLoaded)
                    EditorSceneManager.CloseScene(mainScene, true);
            }

            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        /// <summary>
        /// Voegt alle scene-audio (gang + Systems/SchoolAudio) toe aan de gegeven Main-scene.
        /// Veilig opnieuw uit te voeren (vervangt alleen gegenereerde audio-objecten).
        /// </summary>
        public static void AddToMainScene(Scene mainScene, StringBuilder log)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                log.AppendLine($"!! AudioMixer ontbreekt op {MixerPath}");
                return;
            }

            UpgradeExistingGsmHud(mainScene, mixer, log);
            SetupHallwayCorridorAudio(mainScene, mixer, log);
            SetupSchoolAudioDirector(mainScene, mixer, log);
        }

        // ------------------------------------------------------------------ 1. Streaming imports

        static void EnsureStreamingImports(StringBuilder log)
        {
            int changed = 0;
            foreach (var path in StreamingClips)
            {
                if (AssetImporter.GetAtPath(path) is AudioImporter importer)
                {
                    var settings = importer.defaultSampleSettings;
                    if (settings.loadType != AudioClipLoadType.Streaming)
                    {
                        settings.loadType = AudioClipLoadType.Streaming;
                        importer.defaultSampleSettings = settings;
                        importer.SaveAndReimport();
                        changed++;
                    }
                }
            }
            log.AppendLine($"Streaming import gecontroleerd ({StreamingClips.Length} bestanden, {changed} aangepast).");
            EnsurePreloadedClips(log);
        }

        /// <summary>
        /// Korte clips (voice-overs, gsm-geluiden, deuren, ademhaling) vooraf laden. Zonder Preload Audio Data laadt Unity een
        /// clip pas bij de eerste Play: op de Quest gebeurt dat op de main thread, met een haperend frame en een geluid dat
        /// te laat komt (de voice-over loopt dan achter op de tekst). Streaming-clips laden zichzelf en blijven zo.
        /// </summary>
        public static void EnsurePreloadedClips(StringBuilder log)
        {
            var changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }))
            {
                if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is not AudioImporter importer)
                    continue;
                var settings = importer.defaultSampleSettings;
                if (settings.loadType == AudioClipLoadType.Streaming || settings.preloadAudioData)
                    continue;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
                changed++;
            }
            log.AppendLine($"Preload Audio Data aangezet op {changed} korte clips.");
        }

        // ------------------------------------------------------------------ 2. SchoolDay VO-assets

        static void AssignSchoolDayVoiceOvers(StringBuilder log)
        {
            int updated = 0;
            foreach (var (assetName, clipPath) in SchoolDayVoiceOvers)
            {
                var assetPath = $"{SchoolDayDir}/{assetName}.asset";
                var data = AssetDatabase.LoadAssetAtPath<NotificationData>(assetPath);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                if (data == null || clip == null)
                {
                    log.AppendLine($"!! VO-koppeling overgeslagen: {assetPath} ({data != null}) -> {clipPath} ({clip != null})");
                    continue;
                }
                if (data.voiceOver != clip)
                {
                    data.voiceOver = clip;
                    EditorUtility.SetDirty(data);
                    updated++;
                }
            }
            log.AppendLine($"SchoolDay voice-overs gekoppeld: {SchoolDayVoiceOvers.Length} doelen ({updated} gewijzigd).");
        }

        // ------------------------------------------------------------------ 3. Room prefabs

        static void UpdateCafeteriaPrefab(AudioMixer mixer, StringBuilder log)
        {
            var prefabPath = VRSchoolRoomSync.CafeteriaPrefabPath;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                log.AppendLine($"!! Prefab ontbreekt: {prefabPath}");
                return;
            }

            var worldGroup = FindGroup(mixer, "World");
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            int routed = 0;
            try
            {
                var ambience = root.transform.Find("Ambience");
                if (ambience != null)
                {
                    foreach (var src in ambience.GetComponentsInChildren<AudioSource>(true))
                    {
                        src.outputAudioMixerGroup = worldGroup;
                        routed++;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            log.AppendLine($"Cafeteria prefab bijgewerkt: {routed} AudioSources naar World.");
        }

        static void UpdateBathroomPrefabAndMirrors(AudioMixer mixer, StringBuilder log)
        {
            var prefabPath = VRSchoolRoomSync.BathroomPrefabPath;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                log.AppendLine($"!! Prefab ontbreekt: {prefabPath}");
                return;
            }

            var masterGroup = FindGroup(mixer, "Master");
            var slamClip = LoadClip(ClipDoorSlam);
            var lockClip = LoadClip(ClipDoorLock);
            var buzzClip = LoadClip(ClipLampBuzz);
            var dripsClip = LoadClip(ClipWaterDrips);

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            int doorCount = 0;
            try
            {
                var ambience = root.transform.Find("Ambience");
                if (ambience == null)
                {
                    var go = new GameObject("Ambience");
                    go.transform.SetParent(root.transform, false);
                    ambience = go.transform;
                }

                EnsurePrefabLoop3D(ambience, "TL_Hum", new Vector3(2.8f, 2.85f, 6.0f), buzzClip, 0.20f, 1.5f, 7.5f, masterGroup);
                EnsurePrefabLoop3D(ambience, "Water_Drips", new Vector3(5.2f, 0.9f, 2.65f), dripsClip, 0.24f, 0.8f, 7.0f, masterGroup);

                foreach (var door in root.GetComponentsInChildren<SwingDoor>(true))
                {
                    var so = new SerializedObject(door);
                    so.FindProperty("closeClip").objectReferenceValue = slamClip;
                    so.FindProperty("lockClip").objectReferenceValue = lockClip;
                    so.FindProperty("closeVolume").floatValue = 0.55f;
                    so.FindProperty("outputGroup").objectReferenceValue = masterGroup;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    doorCount++;
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            VRSchoolRoomSync.RebuildMainMirrorWorld(log);
            log.AppendLine($"Bathroom prefab bijgewerkt: Ambience (TL_Hum + Water_Drips) + {doorCount} SwingDoors, MirrorWorld opnieuw opgebouwd.");
        }

        static void EnsurePrefabLoop3D(Transform parent, string name, Vector3 pos, AudioClip clip, float volume, float minDist, float maxDist, AudioMixerGroup group)
        {
            if (clip == null) return;
            var existing = parent.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name);
            if (existing == null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var src = go.GetComponent<AudioSource>();
            if (src == null) src = go.AddComponent<AudioSource>();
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

        // ------------------------------------------------------------------ 4. GSM_HUD in Main

        static void UpgradeExistingGsmHud(Scene mainScene, AudioMixer mixer, StringBuilder log)
        {
            var hud = FindInScene(mainScene, "GSM_HUD");
            if (hud == null)
            {
                log.AppendLine("!! GSM_HUD niet gevonden in Main.");
                return;
            }

            var innerGroup = FindGroup(mixer, "Inner");
            var manager = hud.GetComponent<NotificationManager>();
            var gsm = hud.GetComponent<GsmToggleController>();
            var view = hud.GetComponentInChildren<NotificationHUDView>(true);

            // Voice-over AudioSource op GSM_HUD
            var voSource = hud.GetComponent<AudioSource>();
            if (voSource == null) voSource = hud.AddComponent<AudioSource>();
            voSource.playOnAwake = false;
            voSource.loop = false;
            voSource.spatialBlend = 0f;
            voSource.volume = 0.9f;
            voSource.outputAudioMixerGroup = innerGroup;

            if (manager != null)
            {
                var soMgr = new SerializedObject(manager);
                soMgr.FindProperty("voiceOverAudio").objectReferenceValue = voSource;
                soMgr.ApplyModifiedPropertiesWithoutUndo();
            }

            if (view != null)
            {
                var viewAudio = view.GetComponent<AudioSource>();
                if (viewAudio != null) viewAudio.outputAudioMixerGroup = innerGroup;
                var soView = new SerializedObject(view);
                soView.FindProperty("defaultSound").objectReferenceValue = LoadClip(ClipUiNotification);
                soView.ApplyModifiedPropertiesWithoutUndo();
            }

            var phoneFollow = hud.transform.Find("GSM_Phone");
            if (phoneFollow != null && gsm != null)
            {
                var sources = phoneFollow.GetComponents<AudioSource>().ToList();
                while (sources.Count < 4)
                    sources.Add(phoneFollow.gameObject.AddComponent<AudioSource>());

                var phoneAudio = sources[0];
                var typingAudio = sources[1];
                var buzzAudio = sources[2];
                var clickAudio = sources[3];

                ConfigurePhone3D(phoneAudio, 1f, innerGroup);
                ConfigurePhone3D(typingAudio, 0.3f, innerGroup);
                ConfigurePhone3D(buzzAudio, 0.85f, innerGroup);
                ConfigurePhone3D(clickAudio, 0.45f, innerGroup);

                var soGsm = new SerializedObject(gsm);
                soGsm.FindProperty("audioSource").objectReferenceValue = phoneAudio;
                soGsm.FindProperty("typingAudio").objectReferenceValue = typingAudio;
                soGsm.FindProperty("buzzAudio").objectReferenceValue = buzzAudio;
                soGsm.FindProperty("clickAudio").objectReferenceValue = clickAudio;
                soGsm.FindProperty("toggleSound").objectReferenceValue = LoadClip(ClipUiClicks);
                soGsm.FindProperty("buzzSound").objectReferenceValue = LoadClip(ClipUiVibrate);
                soGsm.FindProperty("typingSound").objectReferenceValue = LoadClip(ClipUiTyping);
                soGsm.FindProperty("typingSoundAlt").objectReferenceValue = LoadClip(ClipUiTypingAlt);
                soGsm.FindProperty("deleteSound").objectReferenceValue = LoadClip(ClipUiDelete);
                soGsm.FindProperty("sentSound").objectReferenceValue = LoadClip(ClipUiSent);
                soGsm.ApplyModifiedPropertiesWithoutUndo();
            }

            log.AppendLine("GSM_HUD bijgewerkt met Inner-mixergroep, buzz/click-bronnen, alt-typen en voiceOverAudio.");
        }

        static void ConfigurePhone3D(AudioSource src, float volume, AudioMixerGroup group)
        {
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            src.minDistance = 0.3f;
            src.maxDistance = 5f;
            src.volume = volume;
            src.outputAudioMixerGroup = group;
        }

        // ------------------------------------------------------------------ 5. Gang-audio (klok + TL-zoem)

        static void SetupHallwayCorridorAudio(Scene mainScene, AudioMixer mixer, StringBuilder log)
        {
            var school = mainScene.GetRootGameObjects().FirstOrDefault(g => g.name == "SchoolBuilding")?.transform;
            var corridors = school != null ? school.Find("Corridors") : null;
            if (corridors == null)
            {
                log.AppendLine("!! SchoolBuilding/Corridors niet gevonden in Main.");
                return;
            }

            var worldGroup = FindGroup(mixer, "World");
            var clockClip = LoadClip(ClipClockTick);
            var buzzClip = LoadClip(ClipLampBuzz);

            var mainCorridor = corridors.Find("MainCorridor");
            int tlCount = 0;
            if (mainCorridor != null)
            {
                var old = mainCorridor.Find("HallwayAudio");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var audioRoot = new GameObject("HallwayAudio").transform;
                audioRoot.SetParent(mainCorridor, false);

                var clock = mainCorridor.GetComponentsInChildren<WallClock>(true).FirstOrDefault();
                if (clock != null)
                    CreateLoop3D(audioRoot, "Hallway_Clock_Tick", clock.transform.position, clockClip, 0.22f, 0.5f, 4.5f, worldGroup);

                var tls = mainCorridor.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name == "SM_Build_Light_TL")
                    .OrderBy(t => t.position.x)
                    .ToList();
                foreach (var targetX in new[] { -6f, 6f })
                {
                    var tl = tls.OrderBy(t => Mathf.Abs(t.position.x - targetX)).FirstOrDefault();
                    if (tl != null)
                    {
                        CreateLoop3D(audioRoot, $"TL_Hum_{Mathf.RoundToInt(tl.position.x)}", tl.position + Vector3.down * 0.1f, buzzClip, 0.20f, 0.8f, 6.5f, worldGroup);
                        tlCount++;
                    }
                }
            }

            var endless = corridors.Find("EndlessCorridor");
            if (endless != null)
            {
                var old = endless.Find("EndlessAudio");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var audioRoot = new GameObject("EndlessAudio").transform;
                audioRoot.SetParent(endless, false);

                // Flikkerende TL's krijgen een gekoppelde zoem
                foreach (var fl in endless.GetComponentsInChildren<FlickeringTL>(true))
                {
                    var hum = CreateLoop3D(audioRoot, $"TL_Hum_Flicker_{Mathf.RoundToInt(fl.transform.position.x)}",
                        fl.transform.position + Vector3.down * 0.1f, buzzClip, 0.24f, 0.8f, 6.5f, worldGroup);
                    var so = new SerializedObject(fl);
                    so.FindProperty("hum").objectReferenceValue = hum;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    tlCount++;
                }

                // Extra gespreide TL-zoem langs de eerste 40 m van de eindeloze gang
                var tls = endless.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name == "SM_Build_Light_TL" && t.GetComponent<FlickeringTL>() == null)
                    .ToList();
                foreach (var targetX in new[] { 22f, 34f, 46f })
                {
                    var tl = tls.OrderBy(t => Mathf.Abs(t.position.x - targetX)).FirstOrDefault();
                    if (tl != null)
                    {
                        CreateLoop3D(audioRoot, $"TL_Hum_{Mathf.RoundToInt(tl.position.x)}",
                            tl.position + Vector3.down * 0.1f, buzzClip, 0.20f, 0.8f, 6.5f, worldGroup);
                        tlCount++;
                    }
                }
            }

            log.AppendLine($"Gang-audio opgebouwd: klok + {tlCount} TL-zoembronnen (World).");
        }

        // ------------------------------------------------------------------ 6. Systems/SchoolAudio

        static void SetupSchoolAudioDirector(Scene mainScene, AudioMixer mixer, StringBuilder log)
        {
            var systems = mainScene.GetRootGameObjects().FirstOrDefault(g => g.name == "Systems")?.transform;
            if (systems == null)
            {
                log.AppendLine("!! Systems niet gevonden in Main.");
                return;
            }

            var existing = systems.Find("SchoolAudio");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var root = new GameObject("SchoolAudio");
            root.transform.SetParent(systems, false);

            var masterGroup = FindGroup(mixer, "Master");
            var worldGroup = FindGroup(mixer, "World");
            var innerGroup = FindGroup(mixer, "Inner");
            var droneGroup = FindGroup(mixer, "Drone");

            var director = root.AddComponent<SchoolAudioDirector>();
            var footstep = root.AddComponent<PlayerFootstepAudio>();

            // Voetstappen + stofgeritsel (2D, Inner)
            var layers2D = new GameObject("Layers_2D").transform;
            layers2D.SetParent(root.transform, false);

            var footstepsSrc = CreateLoop2D(layers2D, "Footsteps", LoadClip(ClipFootsteps), innerGroup);
            var rustleSrc = CreateLoop2D(layers2D, "FabricRustle", LoadClip(ClipFabricRustle), innerGroup);
            var soFoot = new SerializedObject(footstep);
            soFoot.FindProperty("footstepsSource").objectReferenceValue = footstepsSrc;
            soFoot.FindProperty("fabricRustleSource").objectReferenceValue = rustleSrc;
            soFoot.ApplyModifiedPropertiesWithoutUndo();

            // 2D loops & one-shots voor SchoolAudioDirector
            var outdoorSrc = CreateLoop2D(layers2D, "Outdoor_Ambience", LoadClip(ClipOutdoorAmb), worldGroup);
            var hallwaySrc = CreateLoop2D(layers2D, "Hallway_Ambience", LoadClip(ClipHallwayAmb), worldGroup);
            var subDroneSrc = CreateLoop2D(layers2D, "Sub_Drone", LoadClip(ClipSubDrone), droneGroup);
            var tiredBreathSrc = CreateLoop2D(layers2D, "Breathing_Tired", LoadClip(ClipBreathingTired), innerGroup);
            tiredBreathSrc.loop = false;
            var heavyBreathSrc = CreateLoop2D(layers2D, "Breathing_Heavy", LoadClip(ClipBreathingHeavy), innerGroup);
            heavyBreathSrc.loop = false;
            var heartbeatSrc = CreateLoop2D(layers2D, "Heartbeat", LoadClip(ClipHeartbeat), innerGroup);
            var tinnitusSrc = CreateLoop2D(layers2D, "Tinnitus", LoadClip(ClipTinnitus), innerGroup);
            tinnitusSrc.loop = false;
            var bookPagesSrc = CreateLoop2D(layers2D, "Book_Pages", LoadClip(ClipBookPages), worldGroup);

            var oneShotGo = new GameObject("OneShot_2D");
            oneShotGo.transform.SetParent(layers2D, false);
            var oneShotSrc = oneShotGo.AddComponent<AudioSource>();
            oneShotSrc.playOnAwake = false;
            oneShotSrc.loop = false;
            oneShotSrc.spatialBlend = 0f;
            oneShotSrc.outputAudioMixerGroup = innerGroup;

            // 3D scene-geankerde bronnen
            var sources3D = new GameObject("Sources_3D").transform;
            sources3D.SetParent(root.transform, false);

            var school = mainScene.GetRootGameObjects().FirstOrDefault(g => g.name == "SchoolBuilding")?.transform;
            var rooms = school != null ? school.Find("Rooms") : null;
            var classA = rooms != null ? rooms.Find("Classroom_A") : null;
            var cafeteria = rooms != null ? rooms.Find("Cafeteria") : null;
            var bathroom = rooms != null ? rooms.Find("Bathroom") : null;

            Vector3 teacherPos = FindChildWorldPos(classA, "Teacher", new Vector3(-4.5f, 1.5f, 23.5f));
            Vector3 chalkPos = FindChildWorldPos(classA, "SM_Class_Chalkboard", new Vector3(-6.1f, 1.5f, 25.6f));
            Vector3 clockPos = FindChildWorldPos(classA, "SM_Class_WallClock", new Vector3(-6.1f, 2.5f, 25.6f));
            Vector3 friendsPos = FindCafeteriaFriendsPos(cafeteria);

            var bellSrc = CreateOneShot3D(sources3D, "SchoolBell_Entrance", new Vector3(0f, 4.5f, 16f), 12f, 45f, worldGroup);
            var frontDoorSrc = CreateOneShot3D(sources3D, "FrontDoor_Slam", new Vector3(0f, 1.5f, 16.2f), 3f, 25f, masterGroup);
            var teacherSrc = CreateLoop3D(sources3D, "Classroom_Teacher", teacherPos, LoadClip(ClipTeacherLecture), 0f, 3f, 16f, worldGroup, playOnAwake: false);
            var chalkSrc = CreateLoop3D(sources3D, "Classroom_Chalk", chalkPos, LoadClip(ClipChalk), 0f, 2f, 12f, worldGroup, playOnAwake: false);
            var classClockSrc = CreateLoop3D(sources3D, "Classroom_Clock", clockPos, LoadClip(ClipClockTick), 0f, 2f, 12f, innerGroup, playOnAwake: false);
            var friendsSrc = CreateOneShot3D(sources3D, "Cafeteria_Friends", friendsPos, 2.5f, 16f, worldGroup);
            var lockdownSrc = CreateOneShot3D(sources3D, "Hallway_Lockdown", new Vector3(16f, 1.5f, 28.1f), 4f, 35f, masterGroup);

            // Toilet cabinedeuren
            var stallDoors = bathroom != null
                ? bathroom.GetComponentsInChildren<SwingDoor>(true)
                    .Where(d => d.transform.parent != null && d.transform.parent.name.Contains("SM_WC_Stall"))
                    .ToArray()
                : Array.Empty<SwingDoor>();

            var so = new SerializedObject(director);
            so.FindProperty("mixer").objectReferenceValue = mixer;
            so.FindProperty("masterGroup").objectReferenceValue = masterGroup;
            so.FindProperty("worldGroup").objectReferenceValue = worldGroup;
            so.FindProperty("innerGroup").objectReferenceValue = innerGroup;
            so.FindProperty("droneGroup").objectReferenceValue = droneGroup;

            so.FindProperty("realitySnapshot").objectReferenceValue = mixer.FindSnapshot("Reality");
            so.FindProperty("dissociationSnapshot").objectReferenceValue = mixer.FindSnapshot("Dissociation");
            so.FindProperty("toiletIsolationSnapshot").objectReferenceValue = mixer.FindSnapshot("Toilet_isolation");
            so.FindProperty("reliefSnapshot").objectReferenceValue = mixer.FindSnapshot("Relief");

            so.FindProperty("schoolDay").objectReferenceValue = systems.GetComponentInChildren<SchoolDay>(true);
            so.FindProperty("phase2Transition").objectReferenceValue = systems.GetComponentInChildren<Phase2Transition>(true);
            so.FindProperty("hallwayEndSequence").objectReferenceValue = systems.GetComponentInChildren<HallwayEndSequence>(true);
            so.FindProperty("notificationManager").objectReferenceValue = systems.GetComponentInChildren<NotificationManager>(true);
            so.FindProperty("gsm").objectReferenceValue = systems.GetComponentInChildren<GsmToggleController>(true);
            so.FindProperty("footstepAudio").objectReferenceValue = footstep;

            var doorsProp = so.FindProperty("bathroomStallDoors");
            doorsProp.arraySize = stallDoors.Length;
            for (int i = 0; i < stallDoors.Length; i++)
                doorsProp.GetArrayElementAtIndex(i).objectReferenceValue = stallDoors[i];

            so.FindProperty("outdoorAmbienceSource").objectReferenceValue = outdoorSrc;
            so.FindProperty("hallwayAmbienceSource").objectReferenceValue = hallwaySrc;
            so.FindProperty("subDroneSource").objectReferenceValue = subDroneSrc;
            so.FindProperty("tiredBreathingSource").objectReferenceValue = tiredBreathSrc;
            so.FindProperty("heavyBreathingSource").objectReferenceValue = heavyBreathSrc;
            SetClipArray(so, "tiredBreathingClips",
                LoadClip(ClipBreathingTired), LoadClip(ClipBreathingTiredB), LoadClip(ClipBreathingTiredC));
            SetClipArray(so, "heavyBreathingClips",
                LoadClip(ClipBreathingHeavy), LoadClip(ClipBreathingHeavyB), LoadClip(ClipBreathingHeavyC));
            so.FindProperty("heartbeatSource").objectReferenceValue = heartbeatSrc;
            so.FindProperty("tinnitusSource").objectReferenceValue = tinnitusSrc;
            so.FindProperty("bookPagesSource").objectReferenceValue = bookPagesSrc;

            so.FindProperty("oneShot2DSource").objectReferenceValue = oneShotSrc;
            so.FindProperty("sitClothesImpactClip").objectReferenceValue = LoadClip(ClipSitImpact);
            so.FindProperty("scene1ClosingVoClip").objectReferenceValue = LoadClip(ClipVoDisappear);
            so.FindProperty("scene2ClosingVoClip").objectReferenceValue = LoadClip(ClipVoFallingBehind);

            so.FindProperty("schoolBellSource").objectReferenceValue = bellSrc;
            so.FindProperty("frontDoorSlamSource").objectReferenceValue = frontDoorSrc;
            so.FindProperty("doorSlamClip").objectReferenceValue = LoadClip(ClipDoorSlam);
            so.FindProperty("doorLockClip").objectReferenceValue = LoadClip(ClipDoorLock);
            so.FindProperty("classroomTeacherSource").objectReferenceValue = teacherSrc;
            so.FindProperty("classroomChalkSource").objectReferenceValue = chalkSrc;
            so.FindProperty("classroomClockSource").objectReferenceValue = classClockSrc;
            so.FindProperty("cafeteriaFriendsSource").objectReferenceValue = friendsSrc;
            so.FindProperty("friendsHeyClip").objectReferenceValue = LoadClip(ClipFriendsHey);
            so.FindProperty("friendsComingClip").objectReferenceValue = LoadClip(ClipFriendsComing);
            so.FindProperty("friendsLeaveHimClip").objectReferenceValue = LoadClip(ClipFriendsLeaveHim);
            so.FindProperty("hallwayLockdownSource").objectReferenceValue = lockdownSrc;

            so.ApplyModifiedPropertiesWithoutUndo();

            log.AppendLine($"Systems/SchoolAudio opgebouwd: 4 snapshots, 10 2D-lagen, 7 3D-bronnen, {stallDoors.Length} toilet-cabinedeuren gekoppeld.");
        }

        // ------------------------------------------------------------------ Hulpen

        static AudioSource CreateLoop2D(Transform parent, string name, AudioClip clip, AudioMixerGroup group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.outputAudioMixerGroup = group;
            return src;
        }

        static AudioSource CreateLoop3D(Transform parent, string name, Vector3 worldPos, AudioClip clip, float volume,
            float minDist, float maxDist, AudioMixerGroup group, bool playOnAwake = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = playOnAwake;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            src.outputAudioMixerGroup = group;
            return src;
        }

        static AudioSource CreateOneShot3D(Transform parent, string name, Vector3 worldPos, float minDist, float maxDist, AudioMixerGroup group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var src = go.AddComponent<AudioSource>();
            src.loop = false;
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            src.outputAudioMixerGroup = group;
            return src;
        }

        static Vector3 FindChildWorldPos(Transform parent, string nameContains, Vector3 fallback)
        {
            if (parent == null) return fallback;
            var match = parent.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.Contains(nameContains));
            return match != null ? match.position : fallback;
        }

        static Vector3 FindCafeteriaFriendsPos(Transform cafeteria)
        {
            if (cafeteria == null) return new Vector3(-11.5f, 1.3f, 36.2f);
            var students = cafeteria.Find("Students");
            if (students != null && students.childCount > 0)
            {
                Vector3 sum = Vector3.zero;
                int count = 0;
                foreach (Transform s in students)
                {
                    sum += s.position;
                    count++;
                }
                if (count > 0)
                    return sum / count + Vector3.up * 1.25f;
            }
            return cafeteria.TransformPoint(new Vector3(6.0f, 1.3f, 3.0f));
        }

        static AudioMixerGroup FindGroup(AudioMixer mixer, string name)
        {
            var groups = mixer.FindMatchingGroups(name);
            return groups != null && groups.Length > 0 ? groups[0] : null;
        }

        static AudioClip LoadClip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning($"[VRSchoolAudioSetup] AudioClip ontbreekt: {path}");
            return clip;
        }

        static void SetClipArray(SerializedObject so, string propName, params AudioClip[] clips)
        {
            var prop = so.FindProperty(propName);
            if (prop == null) return;
            var valid = clips.Where(c => c != null).ToArray();
            prop.arraySize = valid.Length;
            for (int i = 0; i < valid.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = valid[i];
        }

        static GameObject FindInScene(Scene scene, string name) =>
            scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => t.name == name)?.gameObject;
    }
}
