using System.IO;
using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VRSchool.Notifications;

namespace VRSchool.Editor
{
    /// <summary>
    /// Zet het GSM-notificatiesysteem in de geopende scene:
    ///  - 3D-gsm (SM_Prop_Gsm uit Blender) met chat-UI op het scherm, lazy follow, toggle met X
    ///  - World Space Canvas (Event Camera = VR-camera) voor de notificatiebanner
    ///  - zwevende ondertitel voor de gedachten (los van de gsm)
    ///  - één chat met namen, invoerveld, drie puntjes en een Send-knop (3D-collider + XRSimpleInteractable)
    ///  - NotificationManager + GsmToggleController
    ///  - trigger-collider op de VR-camera (voor NotificationTrigger)
    /// Het menu "GSM_HUD opnieuw opbouwen" vervangt GSM_HUD volledig (het is gegenereerd).
    /// </summary>
    public static class VRSchoolGsmSetup
    {
        const string UiFolder = "Assets/_Project/UI";
        const string ModelPath = "Assets/Art/Props/SM_Prop_Gsm.fbx";
        const string BuzzClipPath = "Assets/Audio/edit/sfx/ui_phone_vibrate.wav";
        const string NotificationClipPath = "Assets/Audio/edit/sfx/ui_notification_clean.wav";
        const string TypingClipPath = "Assets/Audio/edit/sfx/ui_keyboard_typing.wav";
        const string TypingAltClipPath = "Assets/Audio/edit/sfx/s04_ui_typing_alt.wav";
        const string DeleteClipPath = "Assets/Audio/edit/sfx/s04_ui_delete_key_loop.wav";
        const string SentClipPath = "Assets/Audio/edit/sfx/ui_message_sent.wav";
        const string ClickClipPath = "Assets/Audio/edit/sfx/ui_iphone_clicks.wav";
        const string MixerPath = "Assets/Audio/NewAudioMixer.mixer";
        /// <summary>Optioneel: TMP sprite-asset met de emoji (sprites "2764", "1f602", "1f605").</summary>
        const string EmojiPath = VRSchoolEmojiSetup.AssetPath;
        const float TypingVolume = 0.3f;   // zachte tikgeluiden
        const string HudName = "GSM_HUD";

        // Schermgebied van het model (m, onder schaal 1) en bijbehorende canvas in pixels.
        const float ScreenWidthM = 0.0625f;
        const float CanvasW = 360f, CanvasH = 810f;
        const float PhoneScale = 1.7f; // iets groter dan levensgroot, zodat tekst leesbaar is in VR
        const int UiLayer = 5;

        // Bewust twee menu's: het gewone menu laat een bestaande GSM_HUD ongemoeid (handmatige aanpassingen blijven),
        // het tweede bouwt alles opnieuw op en overschrijft dus wat je zelf in de scene veranderd hebt.
        static bool rebuildHud;

        [MenuItem("VR School/GSM Notificaties in scene zetten")]
        public static void SetupMenu() { rebuildHud = false; Debug.Log(Setup()); }

        [MenuItem("VR School/GSM_HUD opnieuw opbouwen (overschrijft)")]
        public static void RebuildMenu() { rebuildHud = true; Debug.Log(Setup()); }

        /// <summary>Batchmode-ingang: -executeMethod VRSchool.Editor.VRSchoolGsmSetup.SetupBatch</summary>
        public static void SetupBatch()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            Debug.Log(Setup());
            EditorApplication.Exit(0);
        }

        public static string Setup()
        {
            var log = new System.Text.StringBuilder();
            var rig = AddToScene(SceneManager.GetActiveScene(), log);
            if (rig == null) return log.ToString();

            EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
            EditorSceneManager.SaveScene(rig.gameObject.scene);
            log.AppendLine($"Scene opgeslagen: {rig.gameObject.scene.path}");
            return log.ToString();
        }

        /// <summary>
        /// Bouwt gsm en camera-collider in de gegeven scene, zonder op te slaan (ook voor VRSchoolMainSceneBuilder).
        /// De scene moet de actieve scene zijn. Geeft de XR Origin terug, of null als die ontbreekt.
        /// </summary>
        public static XROrigin AddToScene(Scene scene, System.Text.StringBuilder log)
        {
            var rig = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<XROrigin>()).FirstOrDefault(r => r != null);
            if (rig == null || rig.Camera == null)
            {
                log.AppendLine("!! Geen XR Origin met camera in de actieve scene.");
                return null;
            }

            AddCameraProbe(rig.Camera, log);
            BuildHud(scene, rig.Camera, log);
            return rig;
        }

        // Zoekt alleen in deze scene: tijdens een rebuild staan er meerdere scenes tegelijk open.
        static GameObject FindInScene(Scene scene, string name) =>
            scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Transform>())
                .FirstOrDefault(t => t.name == name)?.gameObject;

        // Triggers reageren alleen als een collider + rigidbody de trigger raakt; de XR Origin heeft die niet.
        static void AddCameraProbe(Camera cam, System.Text.StringBuilder log)
        {
            if (cam.GetComponent<Rigidbody>() == null)
            {
                var rb = cam.gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
            }
            var sphere = cam.GetComponent<SphereCollider>();
            if (sphere == null) sphere = cam.gameObject.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.25f;
            log.AppendLine("Trigger-collider (SphereCollider + kinematische Rigidbody) op de VR-camera.");
        }

        // ------------------------------------------------------------------ HUD + gsm

        static void BuildHud(Scene scene, Camera cam, System.Text.StringBuilder log)
        {
            var old = FindInScene(scene, HudName);
            if (old != null)
            {
                // Een oude eenvoudige versie (zonder GSM_Phone) wordt altijd vervangen.
                bool isNewVersion = old.transform.Find("GSM_Phone") != null;
                if (!rebuildHud && isNewVersion)
                {
                    log.AppendLine($"{HudName} bestaat al en is niet aangepast. Kies 'GSM_HUD opnieuw opbouwen' om hem te vervangen.");
                    return;
                }
                Object.DestroyImmediate(old);
            }

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null) { log.AppendLine($"!! {ModelPath} ontbreekt (bouw hem met blender/tools/build_gsm.py)."); return; }

            Sprite rounded = EnsureRoundedSprite();
            Sprite wallpaper = EnsureWallpaperSprite();

            var root = new GameObject(HudName);
            var systems = FindInScene(scene, "Systems");
            if (systems != null) root.transform.SetParent(systems.transform, false);

            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            var innerGroups = mixer != null ? mixer.FindMatchingGroups("Inner") : null;
            var innerGroup = innerGroups != null && innerGroups.Length > 0 ? innerGroups[0] : null;

            var voiceOverAudio = root.AddComponent<AudioSource>();
            voiceOverAudio.playOnAwake = false;
            voiceOverAudio.loop = false;
            voiceOverAudio.spatialBlend = 0f;
            voiceOverAudio.volume = 0.9f;
            voiceOverAudio.outputAudioMixerGroup = innerGroup;

            // ---------------- notificatiebanner (World Space Canvas, Event Camera = VR-camera)
            var bannerCanvasGo = new GameObject("GSM_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            bannerCanvasGo.transform.SetParent(root.transform, false);
            var bannerCanvas = bannerCanvasGo.GetComponent<Canvas>();
            bannerCanvas.renderMode = RenderMode.WorldSpace;
            bannerCanvas.worldCamera = cam;
            bannerCanvasGo.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            var bannerRect = (RectTransform)bannerCanvasGo.transform;
            bannerRect.sizeDelta = new Vector2(660f, 400f);
            bannerRect.localScale = Vector3.one * 0.001f;
            var bannerLazy = bannerCanvasGo.AddComponent<LazyFollowHUD>();

            var popup = MakeImage("NotificationPopup", bannerRect, rounded, new Color(0.06f, 0.08f, 0.12f, 0.96f), 2.5f);
            popup.anchorMin = popup.anchorMax = popup.pivot = new Vector2(0.5f, 1f);
            popup.sizeDelta = new Vector2(620f, 154f);
            popup.anchoredPosition = new Vector2(0f, -10f);
            var popupGroup = popup.gameObject.AddComponent<CanvasGroup>();
            var audio = popup.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            audio.outputAudioMixerGroup = innerGroup;
            var accent = MakeImage("Accent", popup, rounded, new Color(1f, 1f, 1f, 0.92f), 6f);
            accent.anchorMin = new Vector2(0f, 0.5f); accent.anchorMax = new Vector2(0f, 0.5f); accent.pivot = new Vector2(0f, 0.5f);
            accent.sizeDelta = new Vector2(8f, 104f); accent.anchoredPosition = new Vector2(18f, 0f);
            var sender = MakeText("Sender", popup, new Vector2(20f, 44f), new Vector2(548f, 42f), 32, FontStyles.Bold, TextAlignmentOptions.Left);
            var message = MakeText("Message", popup, new Vector2(20f, -20f), new Vector2(548f, 84f), 27, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            message.color = new Color(0.95f, 0.96f, 0.99f);
            message.lineSpacing = 5f;
            var view = popup.gameObject.AddComponent<NotificationHUDView>();
            var emoji = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(EmojiPath);
            SetRefs(view, ("canvasGroup", popupGroup), ("panelTransform", popup), ("senderText", sender), ("messageText", message),
                    ("audioSource", audio), ("defaultSound", AssetDatabase.LoadAssetAtPath<AudioClip>(NotificationClipPath)), ("emojiSprites", emoji));
            SetLayerRecursively(bannerCanvasGo, UiLayer);

            var subtitle = BuildSubtitle(root.transform, cam, rounded);

            // ---------------- gsm: volgt zacht je blikveld, scherm kijkt naar de speler
            var phoneFollow = new GameObject("GSM_Phone");
            phoneFollow.transform.SetParent(root.transform, false);
            var phoneLazy = phoneFollow.AddComponent<LazyFollowHUD>();
            SetFloats(phoneLazy, ("distance", 0.45f), ("heightOffset", -0.2f), ("lateralOffset", 0.12f), ("followSpeed", 5f), ("rotationSpeed", 5f));

            // Geluid komt uit de gsm zelf (3D), ook als het model verborgen is
            var phoneAudio = phoneFollow.AddComponent<AudioSource>();
            phoneAudio.playOnAwake = false;
            phoneAudio.spatialBlend = 1f;
            phoneAudio.minDistance = 0.3f;
            phoneAudio.maxDistance = 5f;
            phoneAudio.outputAudioMixerGroup = innerGroup;

            // Tweede bron: het lusgeluid van typen en wissen, zacht en ook vanuit de gsm
            var typingAudio = phoneFollow.AddComponent<AudioSource>();
            typingAudio.playOnAwake = false;
            typingAudio.spatialBlend = 1f;
            typingAudio.minDistance = 0.3f;
            typingAudio.maxDistance = 5f;
            typingAudio.volume = TypingVolume;
            typingAudio.outputAudioMixerGroup = innerGroup;

            // Derde bron: korte zoem-burst bij een nieuw bericht (ui_phone_vibrate.wav is 16s)
            var buzzAudio = phoneFollow.AddComponent<AudioSource>();
            buzzAudio.playOnAwake = false;
            buzzAudio.spatialBlend = 1f;
            buzzAudio.minDistance = 0.3f;
            buzzAudio.maxDistance = 5f;
            buzzAudio.volume = 1f;
            buzzAudio.outputAudioMixerGroup = innerGroup;

            // Vierde bron: korte tik bij openen/sluiten/Send (ui_iphone_clicks.wav is 11.8s)
            var clickAudio = phoneFollow.AddComponent<AudioSource>();
            clickAudio.playOnAwake = false;
            clickAudio.spatialBlend = 1f;
            clickAudio.minDistance = 0.3f;
            clickAudio.maxDistance = 5f;
            clickAudio.volume = 0.45f;
            clickAudio.outputAudioMixerGroup = innerGroup;

            // Ongelezen-badge: blijft zichtbaar als de gsm verborgen is (hangt dus naast PhoneVisual, niet eronder)
            var badgeCanvasGo = new GameObject("UnreadBadge", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            badgeCanvasGo.transform.SetParent(phoneFollow.transform, false);
            var badgeCanvas = badgeCanvasGo.GetComponent<Canvas>();
            badgeCanvas.renderMode = RenderMode.WorldSpace;
            badgeCanvas.worldCamera = cam;
            badgeCanvasGo.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            var badgeRect = (RectTransform)badgeCanvasGo.transform;
            badgeRect.sizeDelta = new Vector2(100f, 100f);
            badgeRect.localScale = Vector3.one * 0.0004f; // 4 cm
            badgeRect.localPosition = new Vector3(0f, 0f, 0f);
            var badgeDot = MakeImage("Dot", badgeRect, rounded, new Color(0.95f, 0.22f, 0.25f, 1f), 1f);
            Stretch(badgeDot);
            var badgeText = MakeText("Count", badgeRect, Vector2.zero, new Vector2(100f, 100f), 56, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(badgeText.rectTransform);
            badgeText.text = "1";
            SetLayerRecursively(badgeCanvasGo, UiLayer);
            badgeCanvasGo.SetActive(false);

            var visual = new GameObject("PhoneVisual").transform;
            visual.SetParent(phoneFollow.transform, false);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, visual);
            model.name = "SM_Prop_Gsm";
            // Model ligt plat (scherm +Y, bovenkant +Z); draai zodat het scherm naar de speler wijst (-Z) en de bovenkant omhoog.
            model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            model.transform.localScale = Vector3.one * PhoneScale;
            ApplyPhoneMaterials(model);

            var anchor = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ScreenAnchor");
            if (anchor == null) { anchor = new GameObject("ScreenAnchor").transform; anchor.SetParent(model.transform, false); anchor.localPosition = new Vector3(0f, 0.0039f, 0f); }

            // Schermlicht: de gsm licht je gezicht/handen subtiel bij
            var lightGo = new GameObject("ScreenGlow");
            lightGo.transform.SetParent(anchor, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);   // niet vlak op het scherm: anders brandt alles dichtbij uit
            var glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.65f, 0.78f, 1f);
            glow.intensity = 0.025f;
            glow.range = 0.7f;
            glow.shadows = LightShadows.None;

            // Canvas op het schermoppervlak
            var screenCanvasGo = new GameObject("ScreenCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            screenCanvasGo.transform.SetParent(anchor, false);
            var screenCanvas = screenCanvasGo.GetComponent<Canvas>();
            screenCanvas.renderMode = RenderMode.WorldSpace;
            screenCanvas.worldCamera = cam;
            screenCanvasGo.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            var scr = (RectTransform)screenCanvasGo.transform;
            scr.sizeDelta = new Vector2(CanvasW, CanvasH);
            scr.localScale = Vector3.one * (ScreenWidthM / CanvasW);
            scr.localPosition = new Vector3(0f, 0.0002f, 0f);
            scr.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var ui = BuildScreenUi(scr, rounded, wallpaper);

            // Dim-laag bovenop alles (binnen het masker): regelt oplichten/dimmen van het scherm
            var dimParent = scr.Find("Screen");
            var dimRect = MakeImage("Dim", dimParent != null ? dimParent : scr, rounded, new Color(0f, 0f, 0f, 0.9f), 1.3f);
            Stretch(dimRect);
            dimRect.SetAsLastSibling();

            // ---------------- systemen
            var manager = root.AddComponent<NotificationManager>();
            var toggle = root.AddComponent<GsmToggleController>();
            SetRefs(manager, ("hudView", view), ("gsm", toggle), ("subtitle", subtitle), ("voiceOverAudio", voiceOverAudio));
            SetRefs(toggle, ("phoneVisual", visual), ("lazyFollow", phoneLazy), ("clockText", ui.clock),
                    ("bubbleContainer", ui.bubbleContainer), ("bubbleTemplate", ui.bubbleTemplate), ("emptyState", ui.emptyState),
                    ("audioSource", phoneAudio), ("clickAudio", clickAudio),
                    ("toggleSound", AssetDatabase.LoadAssetAtPath<AudioClip>(ClickClipPath)),
                    ("buzzAudio", buzzAudio),
                    ("buzzSound", AssetDatabase.LoadAssetAtPath<AudioClip>(BuzzClipPath)),
                    ("unreadBadge", badgeCanvasGo), ("unreadText", badgeText),
                    ("dimOverlay", dimRect.GetComponent<Image>()), ("screenGlow", glow),
                    ("emojiSprites", emoji),
                    ("inputText", ui.inputText), ("inputPlaceholder", ui.inputPlaceholder), ("sendButton", ui.sendButton),
                    ("typingIndicator", ui.typingIndicator), ("typingName", ui.typingName), ("typingAudio", typingAudio),
                    ("typingSound", AssetDatabase.LoadAssetAtPath<AudioClip>(TypingClipPath)),
                    ("typingSoundAlt", AssetDatabase.LoadAssetAtPath<AudioClip>(TypingAltClipPath)),
                    ("deleteSound", AssetDatabase.LoadAssetAtPath<AudioClip>(DeleteClipPath)),
                    ("sentSound", AssetDatabase.LoadAssetAtPath<AudioClip>(SentClipPath)));
            SetObjects(toggle, "typingDots", ui.typingDots);

            log.AppendLine($"{HudName}: 3D-gsm met één chat, typen en Send-knop (X togglet), ondertitel voor gedachten, " +
                           $"banner-canvas (Event Camera = {cam.name}), NotificationManager. Emoji: {(emoji != null ? "sprite-asset" : "als teksttekens (geen " + EmojiPath + ")")}.");
        }

        // Gedachten: eigen world-space canvas, iets onder het midden van het zicht, los van de gsm.
        static ThoughtSubtitleView BuildSubtitle(Transform root, Camera cam, Sprite rounded)
        {
            var go = new GameObject("ThoughtSubtitle", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            go.transform.SetParent(root, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            canvas.sortingOrder = 100;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(840f, 190f);
            rect.localScale = Vector3.one * 0.001f;
            var lazy = go.AddComponent<LazyFollowHUD>();
            SetFloats(lazy, ("distance", 1.1f), ("heightOffset", -0.3f), ("lateralOffset", 0f), ("followSpeed", 4f), ("rotationSpeed", 4f));
            var group = go.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var background = MakeImage("Background", rect, rounded, new Color(0.03f, 0.04f, 0.07f, 0.86f), 2.5f);
            Stretch(background);
            var text = MakeText("Text", rect, Vector2.zero, Vector2.zero, 42, FontStyles.Normal, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(32f, 18f);
            text.rectTransform.offsetMax = new Vector2(-32f, -18f);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = 32f;
            text.fontSizeMax = 42f;
            text.lineSpacing = 6f;
            text.color = new Color(0.95f, 0.97f, 1f);
            text.text = string.Empty;

            var view = go.AddComponent<ThoughtSubtitleView>();
            SetRefs(view, ("canvasGroup", group), ("text", text), ("background", background.GetComponent<Image>()), ("lazyFollow", lazy));
            SetLayerRecursively(go, UiLayer);
            return view;
        }

        class ScreenUi
        {
            public TextMeshProUGUI clock, inputText, typingName;
            public RectTransform bubbleContainer;
            public GameObject bubbleTemplate, emptyState, inputPlaceholder, typingIndicator;
            public RectTransform[] typingDots;
            public GsmSendButton sendButton;
        }

        const float TypingHeight = 62f;   // bubbel met naam en drie puntjes (px)
        const float InputBottom = 30f, InputHeight = 128f;   // invoerveld onderaan het scherm (px)

        static ScreenUi BuildScreenUi(RectTransform scr, Sprite rounded, Sprite wallpaper)
        {
            var ui = new ScreenUi();

            // Scherm met afgeronde hoeken: masker voor alles erbinnen.
            var screen = MakeImage("Screen", scr, rounded, Color.white, 1.3f);
            Stretch(screen);
            var mask = screen.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var wp = MakeImage("Wallpaper", screen, wallpaper, Color.white, 1f);
            wp.GetComponent<Image>().type = Image.Type.Simple;
            Stretch(wp);

            // Statusbalk
            ui.clock = MakeText("Clock", screen, Vector2.zero, new Vector2(120f, 30f), 22, FontStyles.Bold, TextAlignmentOptions.Left);
            AnchorTop(ui.clock.rectTransform, new Vector2(34f, -30f), new Vector2(0f, 1f));
            ui.clock.text = "09:41";

            var island = MakeImage("Island", screen, rounded, Color.black, 1.3f);
            AnchorTop(island, new Vector2(0f, -30f), new Vector2(0.5f, 1f));
            island.sizeDelta = new Vector2(96f, 28f);

            var net = MakeText("Net", screen, Vector2.zero, new Vector2(60f, 30f), 17, FontStyles.Bold, TextAlignmentOptions.Right);
            AnchorTop(net.rectTransform, new Vector2(-92f, -30f), new Vector2(1f, 1f));
            net.text = "5G";
            var batteryOutline = MakeImage("Battery", screen, rounded, new Color(1f, 1f, 1f, 0.85f), 4f);
            AnchorTop(batteryOutline, new Vector2(-30f, -30f), new Vector2(1f, 1f));
            batteryOutline.sizeDelta = new Vector2(30f, 15f);
            var batteryInner = MakeImage("Fill", batteryOutline, rounded, new Color(0.35f, 0.85f, 0.45f), 4f);
            Stretch(batteryInner);
            batteryInner.offsetMin = new Vector2(2f, 2f);
            batteryInner.offsetMax = new Vector2(-9f, -2f);

            // Titel
            var title = MakeText("Title", screen, Vector2.zero, new Vector2(300f, 46f), 36, FontStyles.Bold, TextAlignmentOptions.Left);
            AnchorTop(title.rectTransform, new Vector2(26f, -92f), new Vector2(0f, 1f));
            title.text = "Messages";
            var rule = MakeImage("Rule", screen, rounded, new Color(1f, 1f, 1f, 0.12f), 4f);
            AnchorTop(rule, new Vector2(0f, -128f), new Vector2(0.5f, 1f));
            rule.sizeDelta = new Vector2(CanvasW - 40f, 2f);

            // Berichtenlijst: uitsnede met daarin een kolom die onderaan vastzit; oude bubbels schuiven bovenaan weg
            var viewport = new GameObject("Messages", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(screen, false);
            var viewportRect = (RectTransform)viewport.transform;
            viewportRect.anchorMin = Vector2.zero; viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = new Vector2(0f, InputBottom + InputHeight + 8f);
            viewportRect.offsetMax = new Vector2(0f, -134f);

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewportRect, false);
            ui.bubbleContainer = (RectTransform)content.transform;
            ui.bubbleContainer.anchorMin = Vector2.zero; ui.bubbleContainer.anchorMax = new Vector2(1f, 0f);
            ui.bubbleContainer.pivot = new Vector2(0.5f, 0f);
            ui.bubbleContainer.sizeDelta = Vector2.zero;
            ui.bubbleContainer.anchoredPosition = Vector2.zero;
            var vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.LowerCenter;
            vlg.padding = new RectOffset(14, 14, 8, 8);
            vlg.spacing = 10f;
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Bubbel-sjabloon: een rij waarvan de inspringing de bubbel links (ander) of rechts (jongen) zet
            var row = MakeRow("BubbleTemplate", ui.bubbleContainer);
            // De achtergrond telt niet mee in de lay-out: een 9-slice Image eist anders minstens zijn randhoogte (88 px).
            var bubble = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>();
            bubble.SetParent(row, false);
            var backing = MakeImage("Background", bubble, rounded, new Color(0.14f, 0.17f, 0.24f, 0.94f), 3f);
            backing.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Stretch(backing);
            var bvlg = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
            bvlg.padding = new RectOffset(14, 14, 10, 12);
            bvlg.spacing = 3f;
            bvlg.childControlWidth = true; bvlg.childControlHeight = true;
            bvlg.childForceExpandWidth = true; bvlg.childForceExpandHeight = false;
            var bs = MakeText("Sender", bubble, Vector2.zero, new Vector2(100f, 24f), 18, FontStyles.Bold, TextAlignmentOptions.Left);
            var bm = MakeText("Message", bubble, Vector2.zero, new Vector2(100f, 44f), 22, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            bm.color = new Color(0.95f, 0.97f, 1f);
            bm.lineSpacing = 4f;
            bm.textWrappingMode = TextWrappingModes.Normal;
            bs.text = "Sender"; bm.text = "Message";
            ui.bubbleTemplate = row.gameObject;

            BuildTypingDots(ui, rounded);

            // Lege staat
            var empty = MakeText("EmptyState", screen, Vector2.zero, new Vector2(300f, 60f), 20, FontStyles.Italic, TextAlignmentOptions.Center);
            empty.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            empty.color = new Color(1f, 1f, 1f, 0.45f);
            empty.text = "No new messages";
            ui.emptyState = empty.gameObject;

            BuildInputBar(ui, screen, rounded);
            BuildSendHint(ui, rounded);

            // Home-indicator
            var home = MakeImage("HomeIndicator", screen, rounded, new Color(1f, 1f, 1f, 0.8f), 4f);
            home.anchorMin = home.anchorMax = new Vector2(0.5f, 0f);
            home.pivot = new Vector2(0.5f, 0f);
            home.sizeDelta = new Vector2(120f, 5f);
            home.anchoredPosition = new Vector2(0f, 12f);
            return ui;
        }

        static RectTransform MakeRow(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(parent, false);
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = false;
            return (RectTransform)go.transform;
        }

        // Kleine bubbel links met de naam van wie typt en drie puntjes eronder.
        static void BuildTypingDots(ScreenUi ui, Sprite rounded)
        {
            var row = MakeRow("TypingIndicator", ui.bubbleContainer);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = TypingHeight;
            var hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = false; hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            var body = MakeImage("Body", row, rounded, new Color(0.14f, 0.17f, 0.24f, 0.94f), 3f);
            body.sizeDelta = new Vector2(150f, TypingHeight);
            ui.typingName = MakeText("Sender", body, Vector2.zero, new Vector2(124f, 24f), 18, FontStyles.Bold, TextAlignmentOptions.Left);
            var nameRect = ui.typingName.rectTransform;
            nameRect.anchorMin = nameRect.anchorMax = nameRect.pivot = new Vector2(0f, 1f);
            nameRect.anchoredPosition = new Vector2(14f, -9f);
            ui.typingDots = new RectTransform[3];
            for (var i = 0; i < 3; i++)
            {
                var dot = MakeImage($"Dot_{i}", body, rounded, new Color(0.82f, 0.86f, 0.94f, 1f), 1f);
                dot.GetComponent<Image>().type = Image.Type.Simple;
                dot.sizeDelta = new Vector2(12f, 12f);
                dot.anchorMin = dot.anchorMax = new Vector2(0f, 0f);
                dot.anchoredPosition = new Vector2(22f + i * 20f, 18f);
                ui.typingDots[i] = dot;
            }
            ui.typingIndicator = row.gameObject;
            row.gameObject.SetActive(false);
        }

        // Invoerveld met daarnaast de Send-knop; erboven de uitleg die alleen bij het wachten op de speler verschijnt.
        static void BuildInputBar(ScreenUi ui, RectTransform screen, Sprite rounded)
        {
            var field = MakeImage("InputField", screen, rounded, new Color(0.05f, 0.07f, 0.11f, 0.96f), 3f);
            AnchorBottom(field, new Vector2(14f, InputBottom), new Vector2(0f, 0f), new Vector2(244f, InputHeight));

            var typed = MakeText("InputText", field, Vector2.zero, Vector2.zero, 20, FontStyles.Normal, TextAlignmentOptions.BottomLeft);
            Stretch(typed.rectTransform);
            typed.rectTransform.offsetMin = new Vector2(12f, 10f);
            typed.rectTransform.offsetMax = new Vector2(-10f, -8f);
            typed.textWrappingMode = TextWrappingModes.Normal;
            typed.enableAutoSizing = true;
            typed.fontSizeMin = 15f;
            typed.fontSizeMax = 21f;
            typed.text = string.Empty;
            ui.inputText = typed;

            var placeholder = MakeText("Placeholder", field, Vector2.zero, Vector2.zero, 20, FontStyles.Italic, TextAlignmentOptions.BottomLeft);
            Stretch(placeholder.rectTransform);
            placeholder.rectTransform.offsetMin = new Vector2(12f, 10f);
            placeholder.rectTransform.offsetMax = new Vector2(-10f, -8f);
            placeholder.color = new Color(1f, 1f, 1f, 0.42f);
            placeholder.text = "Message...";
            ui.inputPlaceholder = placeholder.gameObject;

            var button = MakeImage("SendButton", screen, rounded, new Color(0.25f, 0.29f, 0.36f, 1f), 2.5f);
            AnchorBottom(button, new Vector2(-12f - 41f, InputBottom + 29f), new Vector2(1f, 0f), new Vector2(82f, 58f));
            button.pivot = new Vector2(0.5f, 0.5f);   // pulseert vanuit het midden
            var label = MakeText("Label", button, Vector2.zero, Vector2.zero, 23, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            label.text = "Send";

            // 3D-collider ruimer dan de getekende knop (ca. 4 x 3 cm), zodat aanwijzen en aanraken goed lukt
            var box = button.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(140f, 110f, 50f);
            var interactable = button.gameObject.AddComponent<XRSimpleInteractable>();
            interactable.colliders.Clear();
            interactable.colliders.Add(box);
            ui.sendButton = button.gameObject.AddComponent<GsmSendButton>();
            SetRefs(ui.sendButton, ("background", button.GetComponent<Image>()));
        }

        // Uitleg bij het wachten op de speler: een rij onder de berichten, zodat ze niets bedekt.
        static void BuildSendHint(ScreenUi ui, Sprite rounded)
        {
            var row = MakeRow("SendHint", ui.bubbleContainer);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;
            var back = MakeImage("Background", row, rounded, new Color(0.16f, 0.55f, 0.98f, 0.96f), 3f);
            var hintText = MakeText("Text", back, Vector2.zero, Vector2.zero, 21, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(hintText.rectTransform);
            hintText.text = "Your turn: press Send\nwith your right hand";
            row.gameObject.SetActive(false);
            SetRefs(ui.sendButton, ("hint", row.gameObject));
        }

        // Materialen van de FBX worden herschreven naar URP/Lit met de Blender-waarden, zodat het model niet afhangt van de importer.
        static void ApplyPhoneMaterials(GameObject model)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            (string name, Color color, float metal, float smooth)[] defs =
            {
                ("M_Gsm_Metal", new Color(0.62f, 0.61f, 0.60f), 1f, 0.72f),
                ("M_Gsm_Back", new Color(0.10f, 0.14f, 0.18f), 0f, 0.80f),
                ("M_Gsm_Screen", new Color(0.01f, 0.01f, 0.015f), 0f, 0.95f),
                ("M_Gsm_Lens", new Color(0.01f, 0.01f, 0.02f), 0.3f, 0.97f),
            };
            Directory.CreateDirectory("Assets/_Project/UI/Materials");
            var created = defs.ToDictionary(d => d.name, d =>
            {
                string path = $"Assets/_Project/UI/Materials/{d.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
                mat.shader = shader;
                mat.SetColor("_BaseColor", d.color);
                mat.SetFloat("_Metallic", d.metal);
                mat.SetFloat("_Smoothness", d.smooth);
                EditorUtility.SetDirty(mat);
                return mat;
            });
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                    if (shared[i] != null && created.TryGetValue(shared[i].name, out var m)) shared[i] = m;
                r.sharedMaterials = shared;
            }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ sprites

        static Sprite EnsureRoundedSprite()
        {
            const int size = 128; const float radius = 44f;
            return EnsureSprite($"{UiFolder}/UI_Rounded.png", size, size, (x, y) =>
            {
                float px = x + 0.5f - size / 2f, py = y + 0.5f - size / 2f;
                float qx = Mathf.Abs(px) - (size / 2f - radius), qy = Mathf.Abs(py) - (size / 2f - radius);
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                return new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }, new Vector4(44, 44, 44, 44));
        }

        static Sprite EnsureWallpaperSprite()
        {
            // Diep blauwgroen naar donker marineblauw, met zachte lichtvlek linksboven.
            return EnsureSprite($"{UiFolder}/UI_Wallpaper.png", 64, 256, (x, y) =>
            {
                float t = y / 255f; // 0 = onder
                var top = new Color(0.10f, 0.18f, 0.28f);
                var bottom = new Color(0.03f, 0.05f, 0.10f);
                var c = Color.Lerp(bottom, top, t);
                float glow = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x / 63f, t), new Vector2(0.25f, 0.85f)) * 1.6f);
                c += new Color(0.10f, 0.14f, 0.18f) * glow * glow;
                c.a = 1f;
                return c;
            }, Vector4.zero);
        }

        static Sprite EnsureSprite(string path, int w, int h, System.Func<int, int, Color> pixel, Vector4 border)
        {
            Directory.CreateDirectory(UiFolder);
            if (!File.Exists(path))
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var pixels = new Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        pixels[y * w + x] = pixel(x, y);
                tex.SetPixels(pixels);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------ UI helpers

        static RectTransform MakeImage(string name, Transform parent, Sprite sprite, Color color, float pixelsPerUnitMultiplier)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            img.color = color;
            img.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        static TextMeshProUGUI MakeText(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, FontStyles style, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = Color.white;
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
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        // Anker aan de bovenrand: x-anker (0/0.5/1) en pivot; pos is de offset t.o.v. dat anker.
        static void AnchorTop(RectTransform r, Vector2 pos, Vector2 anchorAndPivot)
        {
            r.anchorMin = r.anchorMax = anchorAndPivot;
            r.pivot = new Vector2(anchorAndPivot.x, 0.5f);
            r.anchoredPosition = pos;
        }

        // Anker aan de onderrand; pos is de offset t.o.v. dat anker.
        static void AnchorBottom(RectTransform r, Vector2 pos, Vector2 anchorAndPivot, Vector2 size)
        {
            r.anchorMin = r.anchorMax = r.pivot = anchorAndPivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        static void SetObjects(Object target, string field, Object[] items)
        {
            var so = new SerializedObject(target);
            var array = so.FindProperty(field);
            array.arraySize = items.Length;
            for (var i = 0; i < items.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Zet [SerializeField] private objectreferenties; null-waarden worden overgeslagen.
        static void SetRefs(Object target, params (string field, object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                if (value == null) continue;
                var prop = so.FindProperty(field);
                if (prop == null) { Debug.LogWarning($"Veld {field} niet gevonden op {target.GetType().Name}"); continue; }
                prop.objectReferenceValue = (Object)value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetFloats(Object target, params (string field, float value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in values)
            {
                var prop = so.FindProperty(field);
                if (prop != null) prop.floatValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
