using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using VRSchool.Visual;

namespace VRSchool.Gameplay
{
    /// <summary>
    /// De verhaalflow rond de schooldag: hoofdmenu → wake-up intro → schooldag (SchoolDay) → eindscherm.
    ///
    /// Menu en eindscherm staan in een zwarte leegte: de XR-rig gaat tijdelijk ver onder de school staan, de camera
    /// wist naar zwart en lopen staat uit. Zo blijven handen, stralen en knoppen zichtbaar maar is de school weg.
    /// Na Start gaat de rig terug naar zijn beginplek zodra de intro het beeld zwart heeft.
    /// Na de dag: een rustige pauze, beeld en geluid faden weg, daarna de eindtekst met Play again en Quit.
    /// Play again laadt Main opnieuw en slaat het menu dan over.
    ///
    /// Staat er geen StoryFlow in de Main-scene, dan maakt de bootstrap er zelf een met de standaardwaarden
    /// (zoals bij WakeUpIntro: Main wordt door VRSchoolMainSceneBuilder opnieuw gegenereerd).
    /// </summary>
    public class StoryFlow : MonoBehaviour
    {
        const string MainSceneName = "Main";
        static readonly Vector3 VoidOffset = new(0f, -500f, 0f);

        [Header("Menu")]
        [SerializeField] bool showMenu = true;
        [SerializeField] string title = "One School Day";
        [SerializeField, TextArea(2, 6)] string menuText =
            "A VR experience about depression, seen through the eyes of Noah.\n\n" +
            "<size=80%><alpha=#B0>This experience deals with depression and low mood. " +
            "You can stop at any time by taking off the headset.</size>";

        [Header("Einde")]
        [Tooltip("Na het laatste bericht, voor het beeld wegfadet: tijd om het te lezen.")]
        [SerializeField, Min(0f)] float endDelay = 8f;
        [Tooltip("Beeld en geluid faden weg.")]
        [SerializeField, Min(0.1f)] float endFade = 4f;
        [Tooltip("Eindtekst staat er al, voor de knoppen verschijnen.")]
        [SerializeField, Min(0f)] float buttonsDelay = 6f;
        [SerializeField, TextArea(4, 12)] string endText =
            "<size=125%>Noah's day didn't end with an answer.\nIt ended with one honest message.</size>\n\n" +
            "Depression is often invisible: tired, quiet, \"just fine\".\n" +
            "Look beyond what you see. Asking for help is a sign of strength.\n\n" +
            "<size=80%><alpha=#B0>Need someone to talk to? (Belgium)\n" +
            "Awel 102  ·  Tele-Onthaal 106  ·  Zelfmoordlijn 1813</size>";

        /// <summary>Waar zolang het menu open is; de WakeUpIntro wacht hierop.</summary>
        public static bool MenuOpen { get; private set; }

        static bool skipMenuOnce;

        Camera cam;
        XROrigin origin;
        bool inVoid;
        CameraClearFlags savedClear;
        Color savedBackground;
        float savedFar;
        readonly List<LocomotionProvider> frozen = new();
        GameObject panel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded += (scene, _) => EnsureIn(scene);
            EnsureIn(SceneManager.GetActiveScene());
        }

        static void EnsureIn(Scene scene)
        {
            if (scene.name != MainSceneName)
                return;
            StoryFlow flow = null;
            foreach (var root in scene.GetRootGameObjects())
                if ((flow = root.GetComponentInChildren<StoryFlow>(true)) != null)
                    break;
            if (flow == null)
            {
                var go = new GameObject("StoryFlow");
                SceneManager.MoveGameObjectToScene(go, scene);
                flow = go.AddComponent<StoryFlow>();
            }
            // Meteen zetten, voor enige Start: de intro mag niet beginnen terwijl het menu nog moet komen.
            MenuOpen = flow.showMenu && !skipMenuOnce;
            skipMenuOnce = false;
            if (MenuOpen)
                AudioListener.volume = 0f;   // al voor het eerste frame: de ambience mag niet even te horen zijn
        }

        void Start() => StartCoroutine(Run());

        IEnumerator Run()
        {
            while ((cam = FindCamera()) == null)
                yield return null;
            origin = FindAnyObjectByType<XROrigin>();

            if (MenuOpen)
                yield return Menu();

            var day = FindAnyObjectByType<SchoolDay>();
            if (day != null)
                day.DayCompleted += () => StartCoroutine(Ending());
            else
                Debug.LogWarning("StoryFlow: geen SchoolDay in de scene, er komt geen eindscherm.");
        }

        // ------------------------------------------------------------------ menu

        IEnumerator Menu()
        {
            EnterVoid();
            AudioListener.volume = 0f;   // de school (ambience) is nog niet te horen

            // Het paneel komt op ooghoogte: wacht tot het hoofd getrackt wordt (de eerste frames staat de camera
            // nog op de vloer van de rig), maximaal 2 s.
            for (var t = 0f; t < 2f && cam.transform.localPosition.sqrMagnitude < 0.0001f; t += Time.unscaledDeltaTime)
                yield return null;

            var start = false;
            BuildPanel(title, menuText, ("Start", Key.Enter, () => start = true), ("Quit", Key.None, Quit));
            while (!start)
                yield return null;

            Destroy(panel);
            MenuOpen = false;

            // Pas terug naar de school als de intro het beeld zwart heeft, anders flitst de school even in beeld.
            var waited = 0f;
            while (waited < 2f)
            {
                var intro = FindAnyObjectByType<WakeUpIntro>();
                if (intro == null || intro.Covering)
                    break;
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            ExitVoid();
            AudioListener.volume = 1f;
        }

        // ------------------------------------------------------------------ einde

        IEnumerator Ending()
        {
            yield return new WaitForSeconds(endDelay);

            // Beeld en geluid weg
            var overlay = BuildFade(out var fade, out var fadeMaterial);
            var startVolume = AudioListener.volume;
            yield return Animate(endFade, t =>
            {
                fade.alpha = Smooth(t);
                AudioListener.volume = startVolume * (1f - t);
            });

            // Het volume blijft op 0 tot Play again (of OnDestroy): SchoolAudioDirector start gestopte bronnen
            // in zijn Update gewoon opnieuw, dan zou de ambience terugkomen in het eindscherm.
            EnterVoid();

            // De gsm bleef open na het laatste gesprek en zou voor de eindtekst hangen.
            foreach (var gsm in FindObjectsByType<VRSchool.Notifications.GsmToggleController>(FindObjectsInactive.Exclude))
                gsm.SetVisible(false);

            BuildPanel(null, endText);
            var group = panel.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            yield return Animate(1.5f, t => fade.alpha = 1f - Smooth(t));
            Destroy(overlay);
            Destroy(fadeMaterial);
            yield return Animate(2f, t => group.alpha = Smooth(t));

            yield return new WaitForSeconds(buttonsDelay);
            AddButtons(panel.transform, ("Play again", Key.Enter, PlayAgain), ("Quit", Key.None, Quit));
        }

        static void PlayAgain()
        {
            skipMenuOnce = true;
            AudioListener.volume = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ zwarte leegte

        void EnterVoid()
        {
            if (inVoid)
                return;
            inVoid = true;

            savedClear = cam.clearFlags;
            savedBackground = cam.backgroundColor;
            savedFar = cam.farClipPlane;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            // De school ligt 500 m hoger en de far clip is 1000 m: wie omhoog kijkt zag de school (grijs door de mist).
            cam.farClipPlane = Mathf.Min(savedFar, 50f);

            frozen.Clear();
            foreach (var provider in FindObjectsByType<LocomotionProvider>(FindObjectsInactive.Exclude))
            {
                if (!provider.enabled)
                    continue;
                provider.enabled = false;
                frozen.Add(provider);
            }
            MoveRig(VoidOffset);
        }

        void ExitVoid()
        {
            if (!inVoid)
                return;
            inVoid = false;

            MoveRig(-VoidOffset);
            cam.clearFlags = savedClear;
            cam.backgroundColor = savedBackground;
            cam.farClipPlane = savedFar;
            foreach (var provider in frozen)
                if (provider != null)
                    provider.enabled = true;
            frozen.Clear();
        }

        void MoveRig(Vector3 offset)
        {
            var rig = origin != null ? origin.transform : cam.transform.root;
            var controller = rig.GetComponent<CharacterController>();
            if (controller != null)
                controller.enabled = false;
            rig.position += offset;
            if (controller != null)
                controller.enabled = true;
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------ opbouw

        /// <summary>Wereldvast paneel voor de speler, op ooghoogte; vervangt een vorig paneel.</summary>
        void BuildPanel(string heading, string body, params (string label, Key key, System.Action action)[] buttons)
        {
            if (panel != null)
                Destroy(panel);

            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            forward.Normalize();

            // 1 canvas-eenheid = 1 mm, 1,5 m voor de speler.
            panel = new GameObject("StoryPanel", typeof(RectTransform), typeof(Canvas));
            panel.transform.SetPositionAndRotation(cam.transform.position + forward * 1.5f, Quaternion.LookRotation(forward));
            panel.transform.localScale = Vector3.one * 0.001f;
            var canvas = panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            ((RectTransform)panel.transform).sizeDelta = new Vector2(1000f, 760f);

            var y = 330f;
            if (!string.IsNullOrEmpty(heading))
            {
                AddText(panel.transform, heading, 72f, new Vector2(0f, y - 50f), new Vector2(960f, 110f));
                y -= 130f;
            }
            AddText(panel.transform, body, 34f, new Vector2(0f, y - 190f), new Vector2(960f, 380f));
            AddButtons(panel.transform, buttons);
        }

        void AddButtons(Transform parent, params (string label, Key key, System.Action action)[] buttons)
        {
            const float width = 300f, gap = 60f;
            var x = -(buttons.Length - 1) * (width + gap) * 0.5f;
            foreach (var (label, key, action) in buttons)
            {
                var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(BoxCollider));
                go.transform.SetParent(parent, false);
                var rect = (RectTransform)go.transform;
                rect.sizeDelta = new Vector2(width, 100f);
                rect.anchoredPosition = new Vector2(x, -300f);
                x += width + gap;

                AddText(go.transform, label, 40f, Vector2.zero, rect.sizeDelta);
                var button = go.AddComponent<StoryButton>();
                button.Setup(go.GetComponent<Image>(), key);
                button.Pressed += action;
            }
        }

        static void AddText(Transform parent, string content, float size, Vector2 position, Vector2 area)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = area;
            rect.anchoredPosition = position;
            var text = go.GetComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = size;
            text.color = new Color(0.92f, 0.92f, 0.92f, 1f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
        }

        /// <summary>Zwart vlak vlak voor de camera dat bovenop alles tekent (zoals de WakeUpIntro).</summary>
        GameObject BuildFade(out CanvasGroup group, out Material material)
        {
            var go = new GameObject("StoryFade", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(Image));
            go.transform.SetParent(cam.transform, false);
            var distance = Mathf.Max(0.5f, cam.nearClipPlane + 0.05f);
            go.transform.localPosition = new Vector3(0f, 0f, distance);
            go.transform.localScale = Vector3.one * 0.001f * (distance / 0.5f);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            canvas.sortingOrder = short.MaxValue;
            ((RectTransform)go.transform).sizeDelta = new Vector2(6000f, 6000f);
            var image = go.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            material = new Material(Canvas.GetDefaultCanvasMaterial());
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            material.renderQueue = (int)RenderQueue.Overlay;
            image.material = material;
            group = go.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            return go;
        }

        static Camera FindCamera()
        {
            var main = Camera.main;
            if (main != null && main.isActiveAndEnabled)
                return main;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                if (c.isActiveAndEnabled && c.stereoTargetEye != StereoTargetEyeMask.None)
                    return c;
            return null;
        }

        static IEnumerator Animate(float duration, System.Action<float> step)
        {
            for (var t = 0f; t < duration; t += Time.deltaTime)
            {
                step(t / duration);
                yield return null;
            }
            step(1f);
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        void OnDestroy()
        {
            // AudioListener.volume is statisch en overleeft de scene: altijd terugzetten.
            AudioListener.volume = 1f;
            if (MenuOpen)
                MenuOpen = false;
        }
    }
}
