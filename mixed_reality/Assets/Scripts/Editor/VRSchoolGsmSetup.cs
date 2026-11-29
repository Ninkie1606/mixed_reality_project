using System.IO;
using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRSchool.Notifications;

namespace VRSchool.Editor
{
    /// <summary>
    /// Zet het GSM-notificatiesysteem in de geopende scene:
    ///  - 3D-gsm (SM_Prop_Gsm uit Blender) met chat-UI op het scherm, lazy follow, toggle met X
    ///  - World Space Canvas (Event Camera = VR-camera) voor de notificatiebanner
    ///  - NotificationManager + GsmToggleController
    ///  - test-triggers waar de speler overheen loopt (+ trigger-collider op de VR-camera)
    /// Opnieuw uitvoeren bouwt GSM_HUD opnieuw op (het is volledig gegenereerd); de test-triggers blijven staan.
    /// </summary>
    public static class VRSchoolGsmSetup
    {
        const string DataFolder = "Assets/_Project/Data/Notifications";
        const string UiFolder = "Assets/_Project/UI";
        const string ModelPath = "Assets/Art/Props/SM_Prop_Gsm.fbx";
        const string BuzzClipPath = "Assets/Audio/edit/sfx/ui_phone_vibrate.wav";
        const string HudName = "GSM_HUD";
        const string TriggersName = "GSM_TestTriggers";

        // Schermgebied van het model (m, onder schaal 1) en bijbehorende canvas in pixels.
        const float ScreenWidthM = 0.0625f;
        const float CanvasW = 360f, CanvasH = 810f;
        const float PhoneScale = 1.6f; // iets groter dan levensgroot, zodat tekst leesbaar is in VR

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
        /// Bouwt gsm, test-triggers en camera-collider in de gegeven scene, zonder op te slaan (ook voor VRSchoolMainSceneBuilder).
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
            BuildTriggers(scene, rig, log);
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

            // ---------------- notificatiebanner (World Space Canvas, Event Camera = VR-camera)
            var bannerCanvasGo = new GameObject("GSM_Canvas", typeof(RectTransform), typeof(Canvas));
            bannerCanvasGo.transform.SetParent(root.transform, false);
            var bannerCanvas = bannerCanvasGo.GetComponent<Canvas>();
            bannerCanvas.renderMode = RenderMode.WorldSpace;
            bannerCanvas.worldCamera = cam;
            var bannerRect = (RectTransform)bannerCanvasGo.transform;
            bannerRect.sizeDelta = new Vector2(600f, 400f);
            bannerRect.localScale = Vector3.one * 0.001f;
            var bannerLazy = bannerCanvasGo.AddComponent<LazyFollowHUD>();

            var popup = MakeImage("NotificationPopup", bannerRect, rounded, new Color(0.07f, 0.08f, 0.11f, 0.94f), 2.5f);
            popup.anchorMin = popup.anchorMax = popup.pivot = new Vector2(0.5f, 1f);
            popup.sizeDelta = new Vector2(560f, 130f);
            popup.anchoredPosition = new Vector2(0f, -10f);
            var popupGroup = popup.gameObject.AddComponent<CanvasGroup>();
            var audio = popup.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var accent = MakeImage("Accent", popup, rounded, new Color(1f, 1f, 1f, 0.9f), 6f);
            accent.anchorMin = new Vector2(0f, 0.5f); accent.anchorMax = new Vector2(0f, 0.5f); accent.pivot = new Vector2(0f, 0.5f);
            accent.sizeDelta = new Vector2(8f, 84f); accent.anchoredPosition = new Vector2(18f, 0f);
            var sender = MakeText("Sender", popup, new Vector2(18f, 34f), new Vector2(500f, 40f), 30, FontStyles.Bold, TextAlignmentOptions.Left);
            var message = MakeText("Message", popup, new Vector2(18f, -18f), new Vector2(500f, 70f), 23, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            message.color = new Color(0.9f, 0.92f, 0.96f);
            var view = popup.gameObject.AddComponent<NotificationHUDView>();
            SetRefs(view, ("canvasGroup", popupGroup), ("panelTransform", popup), ("senderText", sender), ("messageText", message), ("audioSource", audio));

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

            // Ongelezen-badge: blijft zichtbaar als de gsm verborgen is (hangt dus naast PhoneVisual, niet eronder)
            var badgeCanvasGo = new GameObject("UnreadBadge", typeof(RectTransform), typeof(Canvas));
            badgeCanvasGo.transform.SetParent(phoneFollow.transform, false);
            var badgeCanvas = badgeCanvasGo.GetComponent<Canvas>();
            badgeCanvas.renderMode = RenderMode.WorldSpace;
            badgeCanvas.worldCamera = cam;
            var badgeRect = (RectTransform)badgeCanvasGo.transform;
            badgeRect.sizeDelta = new Vector2(100f, 100f);
            badgeRect.localScale = Vector3.one * 0.0004f; // 4 cm
            badgeRect.localPosition = new Vector3(0f, 0f, 0f);
            var badgeDot = MakeImage("Dot", badgeRect, rounded, new Color(0.95f, 0.22f, 0.25f, 1f), 1f);
            Stretch(badgeDot);
            var badgeText = MakeText("Count", badgeRect, Vector2.zero, new Vector2(100f, 100f), 56, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(badgeText.rectTransform);
            badgeText.text = "1";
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
            lightGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            var glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.65f, 0.78f, 1f);
            glow.intensity = 0.6f;
            glow.range = 1.2f;
            glow.shadows = LightShadows.None;

            // Canvas op het schermoppervlak
            var screenCanvasGo = new GameObject("ScreenCanvas", typeof(RectTransform), typeof(Canvas));
            screenCanvasGo.transform.SetParent(anchor, false);
            var screenCanvas = screenCanvasGo.GetComponent<Canvas>();
            screenCanvas.renderMode = RenderMode.WorldSpace;
            screenCanvas.worldCamera = cam;
            var scr = (RectTransform)screenCanvasGo.transform;
            scr.sizeDelta = new Vector2(CanvasW, CanvasH);
            scr.localScale = Vector3.one * (ScreenWidthM / CanvasW);
            scr.localPosition = new Vector3(0f, 0.0002f, 0f);
            scr.localRotation = Quaternion.Euler(90f, 0f, 0f);

            BuildScreenUi(scr, rounded, wallpaper, out var clock, out var bubbleContainer, out var bubbleTemplate, out var emptyState);

            // Dim-laag bovenop alles (binnen het masker): regelt oplichten/dimmen van het scherm
            var dimParent = scr.Find("Screen");
            var dimRect = MakeImage("Dim", dimParent != null ? dimParent : scr, rounded, new Color(0f, 0f, 0f, 0.9f), 1.3f);
            Stretch(dimRect);
            dimRect.SetAsLastSibling();

            // ---------------- systemen
            var manager = root.AddComponent<NotificationManager>();
            SetRefs(manager, ("hudView", view));
            var toggle = root.AddComponent<GsmToggleController>();
            SetRefs(toggle, ("phoneVisual", visual), ("lazyFollow", phoneLazy), ("clockText", clock),
                    ("bubbleContainer", bubbleContainer), ("bubbleTemplate", bubbleTemplate), ("emptyState", emptyState),
                    ("audioSource", phoneAudio), ("buzzSound", AssetDatabase.LoadAssetAtPath<AudioClip>(BuzzClipPath)),
                    ("unreadBadge", badgeCanvasGo), ("unreadText", badgeText),
                    ("dimOverlay", dimRect.GetComponent<Image>()), ("screenGlow", glow));

            log.AppendLine($"{HudName}: 3D-gsm met chat-UI (X togglet), banner-canvas (Event Camera = {cam.name}), NotificationManager.");
        }

        static void BuildScreenUi(RectTransform scr, Sprite rounded, Sprite wallpaper,
            out TextMeshProUGUI clock, out RectTransform bubbleContainer, out GameObject bubbleTemplate, out GameObject emptyState)
        {
            // Scherm met afgeronde hoeken: masker voor alles erbinnen.
            var screen = MakeImage("Screen", scr, rounded, Color.white, 1.3f);
            Stretch(screen);
            var mask = screen.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var wp = MakeImage("Wallpaper", screen, wallpaper, Color.white, 1f);
            wp.GetComponent<Image>().type = Image.Type.Simple;
            Stretch(wp);

            // Statusbalk
            clock = MakeText("Clock", screen, Vector2.zero, new Vector2(120f, 30f), 20, FontStyles.Bold, TextAlignmentOptions.Left);
            AnchorTop(clock.rectTransform, new Vector2(34f, -30f), new Vector2(0f, 1f));
            clock.text = "09:41";

            var island = MakeImage("Island", screen, rounded, Color.black, 1.3f);
            AnchorTop(island, new Vector2(0f, -30f), new Vector2(0.5f, 1f));
            island.sizeDelta = new Vector2(96f, 28f);

            var net = MakeText("Net", screen, Vector2.zero, new Vector2(60f, 30f), 16, FontStyles.Bold, TextAlignmentOptions.Right);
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
            var title = MakeText("Title", screen, Vector2.zero, new Vector2(300f, 44f), 34, FontStyles.Bold, TextAlignmentOptions.Left);
            AnchorTop(title.rectTransform, new Vector2(26f, -92f), new Vector2(0f, 1f));
            title.text = "Berichten";
            var rule = MakeImage("Rule", screen, rounded, new Color(1f, 1f, 1f, 0.12f), 4f);
            AnchorTop(rule, new Vector2(0f, -128f), new Vector2(0.5f, 1f));
            rule.sizeDelta = new Vector2(CanvasW - 40f, 2f);

            // Berichtenlijst (onderaan uitgelijnd, nieuwste onderaan)
            var area = new GameObject("Messages", typeof(RectTransform), typeof(VerticalLayoutGroup));
            area.transform.SetParent(screen, false);
            bubbleContainer = (RectTransform)area.transform;
            bubbleContainer.anchorMin = Vector2.zero; bubbleContainer.anchorMax = Vector2.one;
            bubbleContainer.offsetMin = new Vector2(0f, 44f);
            bubbleContainer.offsetMax = new Vector2(0f, -140f);
            var vlg = area.GetComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.LowerCenter;
            vlg.padding = new RectOffset(16, 16, 8, 8);
            vlg.spacing = 12f;
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;

            // Bubbel-sjabloon
            var bubble = MakeImage("BubbleTemplate", bubbleContainer, rounded, new Color(0.14f, 0.17f, 0.24f, 0.94f), 3f);
            var bvlg = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
            bvlg.padding = new RectOffset(16, 16, 12, 14);
            bvlg.spacing = 4f;
            bvlg.childControlWidth = true; bvlg.childControlHeight = true;
            bvlg.childForceExpandWidth = true; bvlg.childForceExpandHeight = false;
            var bs = MakeText("Sender", bubble, Vector2.zero, new Vector2(100f, 22f), 16, FontStyles.Bold, TextAlignmentOptions.Left);
            var bm = MakeText("Message", bubble, Vector2.zero, new Vector2(100f, 40f), 18, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            bm.color = new Color(0.92f, 0.94f, 0.98f);
            bm.textWrappingMode = TextWrappingModes.Normal;
            bs.text = "Afzender"; bm.text = "Bericht";
            bubbleTemplate = bubble.gameObject;

            // Lege staat
            var empty = MakeText("EmptyState", screen, Vector2.zero, new Vector2(300f, 60f), 20, FontStyles.Italic, TextAlignmentOptions.Center);
            empty.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            empty.color = new Color(1f, 1f, 1f, 0.45f);
            empty.text = "Geen nieuwe berichten";
            emptyState = empty.gameObject;

            // Home-indicator
            var home = MakeImage("HomeIndicator", screen, rounded, new Color(1f, 1f, 1f, 0.8f), 4f);
            home.anchorMin = home.anchorMax = new Vector2(0.5f, 0f);
            home.pivot = new Vector2(0.5f, 0f);
            home.sizeDelta = new Vector2(120f, 5f);
            home.anchoredPosition = new Vector2(0f, 12f);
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

        // ------------------------------------------------------------------ triggers

        static void BuildTriggers(Scene scene, XROrigin rig, System.Text.StringBuilder log)
        {
            if (FindInScene(scene, TriggersName) != null) { log.AppendLine($"{TriggersName} bestaat al, overgeslagen."); return; }

            var assets = new[] { "SMS_Fase1_Mama_Ochtend", "SMS_Fase2_Lucas_Gang", "SMS_Fase3_Groepswerk_Stress", "SMS_Fase3_Mama_Zorgen" }
                .Select(n => AssetDatabase.LoadAssetAtPath<NotificationData>($"{DataFolder}/{n}.asset")).ToArray();
            if (assets.Any(a => a == null))
                log.AppendLine("!! Niet alle NotificationData-assets gevonden: voer 'Tools/VRSchool/Maak Voorbeeld SMS Notificaties Aan' uit.");

            var root = new GameObject(TriggersName);
            Vector3 origin = rig.transform.position;
            for (int i = 0; i < assets.Length; i++)
            {
                var go = new GameObject($"TestTrigger_{i + 1}_{(assets[i] != null ? assets[i].sender : "leeg")}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = origin + new Vector3(0f, 1.25f, 1.5f * (i + 1));
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(4f, 2.5f, 0.5f);
                var trigger = go.AddComponent<NotificationTrigger>();
                SetRefs(trigger, ("notification", assets[i]));
            }
            log.AppendLine($"{TriggersName}: {assets.Length} test-triggers voor de speler (vanaf {origin}, +Z).");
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
            return tmp;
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
