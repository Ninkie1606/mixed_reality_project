using System.Collections;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace VRSchool.Gameplay
{
    /// <summary>
    /// Het einde van de schooldag: na het laatste gesprek (SchoolDay.DayCompleted) een rustige pauze, dan faden beeld
    /// en geluid weg en volgt de eindtekst met Play again en Quit. Het hoofdmenu zelf is MainMenuController (Sam).
    ///
    /// Het eindscherm staat in een zwarte leegte: de XR-rig gaat ver onder de school staan, de camera wist naar zwart
    /// en lopen staat uit. Zo blijven handen, stralen en knoppen zichtbaar maar is de school weg.
    /// Play again laadt Main opnieuw (met het hoofdmenu).
    ///
    /// Staat er geen StoryFlow in de Main-scene, dan maakt de bootstrap er zelf een met de standaardwaarden
    /// (zoals bij WakeUpIntro: Main wordt door VRSchoolMainSceneBuilder opnieuw gegenereerd).
    /// </summary>
    public class StoryFlow : MonoBehaviour
    {
        const string MainSceneName = "Main";
        static readonly Vector3 VoidOffset = new(0f, -500f, 0f);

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
            "<size=80%><alpha=#B0>Need someone to talk to? In Belgium you can call, free and anonymous:\n" +
            "102 Awel (for young people)  ·  106 Tele-Onthaal  ·  1813 suicide prevention line</size>";

        Camera cam;
        XROrigin origin;
        bool inVoid;

        /// <summary>Het eindscherm staat: hints en het pauzemenu blijven weg.</summary>
        public static bool Ended { get; private set; }
        GameObject panel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded += (scene, _) => EnsureIn(scene);
            EnsureIn(SceneManager.GetActiveScene());
        }

        static void EnsureIn(Scene scene)
        {
            Ended = false;   // nieuwe run
            if (scene.name != MainSceneName)
                return;
            StoryFlow flow = null;
            foreach (var root in scene.GetRootGameObjects())
                if ((flow = root.GetComponentInChildren<StoryFlow>(true)) != null)
                    break;
            if (flow != null)
                return;
            var go = new GameObject("StoryFlow");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<StoryFlow>();
        }

        void Start() => StartCoroutine(Run());

        IEnumerator Run()
        {
            while ((cam = FindCamera()) == null)
                yield return null;
            origin = FindAnyObjectByType<XROrigin>();

            var day = FindAnyObjectByType<SchoolDay>();
            if (day != null)
                day.DayCompleted += () => StartCoroutine(Ending());
            else
                Debug.LogWarning("StoryFlow: geen SchoolDay in de scene, er komt geen eindscherm.");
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

            // De gsm bleef open na het laatste gesprek en zou voor de eindtekst hangen; ook de ondertitel en de
            // meldingen (die tekenen bovenop alles) horen niet in het eindscherm.
            foreach (var gsm in FindObjectsByType<VRSchool.Notifications.GsmToggleController>(FindObjectsInactive.Exclude))
                gsm.SetVisible(false);
            foreach (var view in FindObjectsByType<VRSchool.Notifications.ThoughtSubtitleView>(FindObjectsSortMode.None))
            {
                var canvas = view.GetComponentInParent<Canvas>();
                if (canvas != null)
                    canvas.enabled = false;
            }
            foreach (var view in FindObjectsByType<VRSchool.Notifications.NotificationHUDView>(FindObjectsSortMode.None))
            {
                var canvas = view.GetComponentInParent<Canvas>();
                if (canvas != null)
                    canvas.enabled = false;
            }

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

        // Zelfde als het pauzemenu: terug naar het startscherm voor een nieuwe speler, of afsluiten.
        static void PlayAgain() => VRSchool.UI.ExperienceControl.Restart();

        static void Quit() => VRSchool.UI.ExperienceControl.Quit();

        // ------------------------------------------------------------------ zwarte leegte

        void EnterVoid()
        {
            if (inVoid)
                return;
            inVoid = true;
            Ended = true;

            // Geen herstel nodig: na het eindscherm volgt alleen nog Play again (scene opnieuw) of Quit.
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            // De school ligt 500 m hoger en de far clip is 1000 m: wie omhoog kijkt zag de school (grijs door de mist).
            cam.farClipPlane = Mathf.Min(cam.farClipPlane, 50f);

            foreach (var provider in FindObjectsByType<LocomotionProvider>(FindObjectsInactive.Exclude))
                provider.enabled = false;
            MoveRig(VoidOffset);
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

            // Op een rustige leesafstand; 1 canvas-eenheid = 1 mm op 1,5 m, verder weg evenredig groter (even groot in beeld).
            var distance = VRSchool.UI.ReadingComfort.TextDistance;
            panel = new GameObject("StoryPanel", typeof(RectTransform), typeof(Canvas));
            panel.transform.SetPositionAndRotation(cam.transform.position + forward * distance, Quaternion.LookRotation(forward));
            panel.transform.localScale = Vector3.one * 0.001f * (distance / 1.5f);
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
        }
    }
}
