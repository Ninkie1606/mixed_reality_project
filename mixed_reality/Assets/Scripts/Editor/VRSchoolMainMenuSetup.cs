using System.Linq;
using System.Text;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Presets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using VRSchool.UI;
using VRSchool.Visual;

namespace VRSchool.Editor
{
    /// <summary>
    /// Zet het World Space Main Menu + EventSystem (XRUIInputModule) + gekoppelde WakeUpIntro
    /// in Main.unity. Opnieuw uitvoeren is veilig (vervangt een bestaand MainMenu netjes).
    /// </summary>
    public static class VRSchoolMainMenuSetup
    {
        const string MainScenePath = "Assets/Scenes/Main.unity";
        const string RoundedSpritePath = "Assets/_Project/UI/UI_Rounded.png";
        const string MixerPath = "Assets/Audio/NewAudioMixer.mixer";
        const string UiInputPresetPath = "Assets/Samples/XR Interaction Toolkit/3.4.1/Starter Assets/Presets/XRI Default XR UI Input Module.preset";

        const string MenuObjectName = "MainMenu";
        static readonly Vector3 DefaultMenuPosition = new(0f, 1.40f, 13.9f);
        static readonly Vector2 CanvasSize = new(1060f, 680f);
        const float CanvasScale = 0.001f;

        [MenuItem("VR School/Main Menu in scene zetten")]
        public static void SetupMenu() => Debug.Log(Setup());

        /// <summary>Batchmode-ingang: -executeMethod VRSchool.Editor.VRSchoolMainMenuSetup.SetupBatch</summary>
        public static void SetupBatch()
        {
            EditorSceneManager.OpenScene(MainScenePath);
            Debug.Log(Setup());
            EditorApplication.Exit(0);
        }

        public static string Setup()
        {
            var scene = SceneManager.GetActiveScene();
            var log = new StringBuilder();
            AddToScene(scene, log);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine($"Scene opgeslagen: {scene.path}");
            return log.ToString();
        }

        /// <summary>
        /// Voegt EventSystem (XRUIInputModule), WakeUpIntro (wachtend op Start) en het World Space Main Menu
        /// toe aan de gegeven scene (moet de actieve scene zijn).
        /// </summary>
        public static void AddToScene(Scene scene, StringBuilder log)
        {
            var rig = scene.GetRootGameObjects()
                .Select(g => g.GetComponentInChildren<XROrigin>(true))
                .FirstOrDefault(r => r != null);
            var cam = rig != null ? rig.Camera : Camera.main;

            var systems = EnsureSystemsRoot(scene);
            EnsureEventSystem(scene, log);
            var wakeUpIntro = EnsureWakeUpIntro(scene, systems, log);

            var existing = FindInScene(scene, MenuObjectName);
            if (existing != null)
                Object.DestroyImmediate(existing);

            var rounded = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);

            var menuGo = new GameObject(
                MenuObjectName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CanvasGroup),
                typeof(GraphicRaycaster),
                typeof(TrackedDeviceGraphicRaycaster),
                typeof(MainMenuController));
            menuGo.transform.SetParent(systems, false);
            menuGo.transform.position = DefaultMenuPosition;
            menuGo.transform.rotation = Quaternion.identity;

            var rect = (RectTransform)menuGo.transform;
            rect.sizeDelta = CanvasSize;
            rect.localScale = Vector3.one * CanvasScale;

            var canvas = menuGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            canvas.sortingOrder = 50;

            var scaler = menuGo.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;

            var trackedRaycaster = menuGo.GetComponent<TrackedDeviceGraphicRaycaster>();
            trackedRaycaster.ignoreReversedGraphics = false;
            trackedRaycaster.checkFor3DOcclusion = false;

            var canvasGroup = menuGo.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            // Achtergrondpaneel
            var panel = MakeImage("Panel", rect, rounded, new Color(0.05f, 0.07f, 0.11f, 0.94f), 2f, raycastTarget: true);
            Stretch(panel);

            // Subtiele bovenrand-accentlijn
            var accent = MakeImage("AccentBar", panel, rounded, new Color(0.24f, 0.56f, 0.95f, 0.90f), 4f, raycastTarget: false);
            accent.anchorMin = new Vector2(0.08f, 1f);
            accent.anchorMax = new Vector2(0.92f, 1f);
            accent.pivot = new Vector2(0.5f, 1f);
            accent.sizeDelta = new Vector2(0f, 6f);
            accent.anchoredPosition = new Vector2(0f, -24f);

            // Eyebrow
            var eyebrow = MakeText("Eyebrow", panel, new Vector2(0f, 232f), new Vector2(880f, 36f),
                20f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.55f, 0.72f, 0.95f, 0.95f));
            eyebrow.characterSpacing = 6f;
            eyebrow.text = "MORNING · 08:15";

            // Titel (placeholder, af te stemmen met Robbe)
            var title = MakeText("Title", panel, new Vector2(0f, 160f), new Vector2(920f, 92f),
                62f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.95f, 0.97f, 1f, 1f));
            title.text = "Another School Day";

            // Scheidingslijn
            var divider = MakeImage("Divider", panel, rounded, new Color(1f, 1f, 1f, 0.14f), 4f, raycastTarget: false);
            divider.anchorMin = divider.anchorMax = divider.pivot = new Vector2(0.5f, 0.5f);
            divider.sizeDelta = new Vector2(460f, 2f);
            divider.anchoredPosition = new Vector2(0f, 96f);

            // Intro-placeholder (af te stemmen met Robbe)
            var intro = MakeText("Intro", panel, new Vector2(0f, 4f), new Vector2(860f, 150f),
                26f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.84f, 0.88f, 0.94f, 1f));
            intro.textWrappingMode = TextWrappingModes.Normal;
            intro.lineSpacing = 8f;
            intro.text = "Step into an ordinary morning at school — where everything looks fine on the outside, " +
                         "even when it feels heavy inside.\n\nPut on your headphones and press Start when you're ready.";

            // Start-knop (compatibel met XR Ray Interactor, Poke Interactor & muis)
            var buttonRect = MakeImage("StartButton", panel, rounded, Color.white, 2.5f, raycastTarget: true);
            buttonRect.anchorMin = buttonRect.anchorMax = buttonRect.pivot = new Vector2(0.5f, 0.5f);
            buttonRect.sizeDelta = new Vector2(320f, 88f);
            buttonRect.anchoredPosition = new Vector2(0f, -158f);

            var buttonImage = buttonRect.GetComponent<Image>();
            var button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            var colors = button.colors;
            colors.normalColor = new Color(0.16f, 0.52f, 0.94f, 1f);
            colors.highlightedColor = new Color(0.28f, 0.64f, 1.00f, 1f);
            colors.pressedColor = new Color(0.10f, 0.38f, 0.74f, 1f);
            colors.selectedColor = new Color(0.24f, 0.60f, 0.98f, 1f);
            colors.disabledColor = new Color(0.20f, 0.25f, 0.32f, 0.60f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.12f;
            button.colors = colors;

            var startLabel = MakeText("Label", buttonRect, Vector2.zero, Vector2.zero,
                34f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            Stretch(startLabel.rectTransform);
            startLabel.text = "Start";

            // Subtiele bedieningshint
            var hint = MakeText("ControlsHint", panel, new Vector2(0f, -250f), new Vector2(880f, 38f),
                19f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.60f, 0.66f, 0.74f, 1f));
            hint.text = "Point and press Trigger (or click Start) to begin";

            // Koppelingen op MainMenuController zetten
            var controller = menuGo.GetComponent<MainMenuController>();
            var so = new SerializedObject(controller);
            so.FindProperty("targetCanvas").objectReferenceValue = canvas;
            so.FindProperty("canvasGroup").objectReferenceValue = canvasGroup;
            so.FindProperty("startButton").objectReferenceValue = button;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("introText").objectReferenceValue = intro;
            so.FindProperty("startButtonLabel").objectReferenceValue = startLabel;
            so.FindProperty("wakeUpIntro").objectReferenceValue = wakeUpIntro;
            so.ApplyModifiedPropertiesWithoutUndo();

            SetLayerRecursively(menuGo, 5); // UI-laag: blijft scherp na URP Post-Processing (Depth of Field)

            log.AppendLine($"MainMenu geplaatst voor StartPosition (Event Camera = {(cam != null ? cam.name : "geen")}, WakeUpIntro wacht op Start).");
        }

        static Transform EnsureSystemsRoot(Scene scene)
        {
            var systems = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Systems");
            if (systems == null)
            {
                systems = new GameObject("Systems");
                SceneManager.MoveGameObjectToScene(systems, scene);
            }
            return systems.transform;
        }

        static void EnsureEventSystem(Scene scene, StringBuilder log)
        {
            var existing = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<EventSystem>(true))
                .FirstOrDefault();

            GameObject esGo;
            if (existing != null)
            {
                esGo = existing.gameObject;
            }
            else
            {
                esGo = new GameObject("EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(esGo, scene);
            }

            var uiModule = esGo.GetComponent<XRUIInputModule>();
            if (uiModule == null)
            {
                uiModule = esGo.AddComponent<XRUIInputModule>();
                var preset = AssetDatabase.LoadAssetAtPath<Preset>(UiInputPresetPath);
                if (preset != null)
                    preset.ApplyTo(uiModule);
            }
            uiModule.enableXRInput = true;
            uiModule.enableMouseInput = true;
            uiModule.enableBuiltinActionsAsFallback = true;

            log.AppendLine("EventSystem met XRUIInputModule actief in scene.");
        }

        static WakeUpIntro EnsureWakeUpIntro(Scene scene, Transform systems, StringBuilder log)
        {
            var intro = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<WakeUpIntro>(true))
                .FirstOrDefault();

            if (intro == null)
            {
                var go = new GameObject("WakeUpIntro");
                go.transform.SetParent(systems, false);
                intro = go.AddComponent<WakeUpIntro>();
            }
            else if (!intro.gameObject.activeSelf)
            {
                intro.gameObject.SetActive(true);
            }

            var so = new SerializedObject(intro);
            so.FindProperty("waitForStartSignal").boolValue = true;

            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            var innerGroups = mixer != null ? mixer.FindMatchingGroups("Inner") : null;
            if (innerGroups != null && innerGroups.Length > 0 && so.FindProperty("outputGroup").objectReferenceValue == null)
                so.FindProperty("outputGroup").objectReferenceValue = innerGroups[0];

            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("WakeUpIntro ingesteld met waitForStartSignal = true.");
            return intro;
        }

        static GameObject FindInScene(Scene scene, string name) =>
            scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => t.name == name)?.gameObject;

        static RectTransform MakeImage(string name, Transform parent, Sprite sprite, Color color, float pixelsPerUnitMultiplier, bool raycastTarget)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            img.color = color;
            img.raycastTarget = raycastTarget;
            return (RectTransform)go.transform;
        }

        static TextMeshProUGUI MakeText(string name, Transform parent, Vector2 pos, Vector2 size,
            float fontSize, FontStyles style, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.extraPadding = true;
            return tmp;
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }
    }
}
