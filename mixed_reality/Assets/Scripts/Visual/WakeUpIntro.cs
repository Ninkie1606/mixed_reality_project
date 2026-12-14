using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace VRSchool.Visual
{
    /// <summary>
    /// Ontwaak-intro bij de start van de Main-scene: het beeld is zwart, een titel met drie herkenbare quotes
    /// komt naar voren terwijl een wekker in de oren rinkelt (die zakt tijdens het lezen naar een zacht niveau).
    /// Daarna sterft de wekker uit en klaart het beeld tegelijk op tot normaal licht.
    ///
    /// De blackout is een world-space canvas vlak voor de camera (screen-space overlay bestaat niet in VR)
    /// en tekent bovenop alles (ZTest Always), dus ook over handen en controllers.
    /// Staat er geen WakeUpIntro in de Main-scene, dan maakt de bootstrap er zelf een met de standaardwaarden;
    /// de scene wordt immers door VRSchoolMainSceneBuilder opnieuw gegenereerd.
    /// Zonder alarmClip wordt een digitale wekker (4 korte piepjes per seconde) gesynthetiseerd.
    /// </summary>
    public class WakeUpIntro : MonoBehaviour
    {
        const string MainSceneName = "Main";

        [Header("Tekst")]
        [SerializeField, TextArea(3, 8)] string message =
            "<size=75%><alpha=#B0>Some quotes that could feel familiar when arriving at this place</size><alpha=#FF>\n\n" +
            "<i>\"My body made it to school. The rest of me stayed in bed.\"</i>\n\n" +
            "<i>\"Everyone sees me walk in. No one sees what it took.\"</i>\n\n" +
            "<i>\"Another day of pretending I'm fine.\"</i>";
        [SerializeField] float fontSize = 28f;
        [SerializeField] Color textColor = new Color(0.92f, 0.92f, 0.92f, 1f);

        [Header("Wekker")]
        [Tooltip("Leeg = er wordt een digitale wekker gesynthetiseerd.")]
        [SerializeField] AudioClip alarmClip;
        [SerializeField, Range(0f, 1f)] float alarmVolume = 0.8f;
        [Tooltip("Volume (fractie van alarmVolume) waarnaar de wekker zakt terwijl de tekst gelezen wordt.")]
        [SerializeField, Range(0f, 1f)] float alarmDuckedLevel = 0.35f;
        [SerializeField] AudioMixerGroup outputGroup;

        [Header("Timing (s)")]
        [Tooltip("Volledig zwart en stil-in-beeld voor de tekst verschijnt (de wekker rinkelt al).")]
        [SerializeField] float blackBeforeText = 0.6f;
        [Tooltip("Tekst komt naar voren (fade + schaal).")]
        [SerializeField] float textIn = 1.2f;
        [Tooltip("Tekst staat stil, wekker op vol volume.")]
        [SerializeField] float textHold = 10f;
        [Tooltip("Tekst verdwijnt.")]
        [SerializeField] float textOut = 0.8f;
        [Tooltip("Wekker sterft uit terwijl het beeld opklaart tot normaal licht.")]
        [SerializeField] float wakeFade = 3.5f;

        [Header("Weergave")]
        [Tooltip("Afstand van het blackout-vlak tot de camera (m); wordt minstens near clip + 0,05.")]
        [SerializeField] float planeDistance = 0.5f;

        [Header("Startflow")]
        [Tooltip("Wacht tot Begin() wordt aangeroepen (bijv. door het Main Menu) voordat de zwarte overlay en wekker starten.")]
        [SerializeField] bool waitForStartSignal;

        Camera cam;
        CanvasGroup blackGroup;
        CanvasGroup textGroup;
        RectTransform textRect;
        AudioSource alarm;
        Material blackMaterial;
        Material textMaterial;
        bool externalStartTriggered;

        public bool IsPlaying { get; private set; }
        public bool IsWaitingForStart => waitForStartSignal && !externalStartTriggered;

        /// <summary>Start de ontwaak-intro wanneer deze op het Main Menu wacht.</summary>
        public void Begin() => externalStartTriggered = true;

        /// <summary>Waar zolang het beeld volledig zwart is.</summary>
        public bool Covering => blackGroup != null && blackGroup.alpha >= 0.99f;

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
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<WakeUpIntro>(true) != null)
                    return;
            var go = new GameObject("WakeUpIntro");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<WakeUpIntro>();
        }

        void Start() => StartCoroutine(Play());

        IEnumerator Play()
        {
            while (ShouldWaitForStart())
                yield return null;

            IsPlaying = true;

            // De XR-camera kan een frame later actief worden.
            while ((cam = FindCamera()) == null)
                yield return null;

            // Eerst het hoofdmenu (StoryFlow); de intro begint pas na Start.
            while (VRSchool.Gameplay.StoryFlow.MenuOpen)
                yield return null;

            BuildOverlay();
            SetBlack(1f);
            SetText(0f, 0.85f);
            StartAlarm();

            yield return Wait(blackBeforeText);

            // Tekst komt naar voren
            yield return Animate(textIn, t =>
            {
                var e = EaseOut(t);
                SetText(e, Mathf.Lerp(0.85f, 1f, e));
            });

            // Leestijd: de wekker zakt naar een zacht niveau zodat hij niet de hele tijd vol in de oren schettert
            yield return Animate(textHold, t => SetAlarm(Mathf.Lerp(1f, alarmDuckedLevel, EaseInOut(Mathf.Clamp01(t * 2f)))));

            // Tekst weg, wekker blijft nog even rinkelen
            yield return Animate(textOut, t => SetText(1f - t, 1f + 0.03f * t));

            // Wekker sterft uit terwijl het beeld opklaart
            yield return Animate(wakeFade, t =>
            {
                SetBlack(1f - EaseInOut(t));
                SetAlarm(alarmDuckedLevel * (1f - t) * (1f - t));
            });

            if (alarm != null)
                alarm.Stop();
            IsPlaying = false;
            Destroy(gameObject);
        }

        bool ShouldWaitForStart()
        {
            if (waitForStartSignal && !externalStartTriggered)
                return true;
            var menu = FindAnyObjectByType<VRSchool.UI.MainMenuController>(FindObjectsInactive.Exclude);
            return menu != null && !menu.IsDismissed;
        }

        // ------------------------------------------------------------------ opbouw

        static Camera FindCamera()
        {
            var main = Camera.main;
            if (main != null && main.isActiveAndEnabled)
                return main;
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                if (c.isActiveAndEnabled && c.stereoTargetEye != StereoTargetEyeMask.None)
                    return c;
            return null;
        }

        void BuildOverlay()
        {
            // World-space canvas als kind van de camera: volgt het hoofd exact.
            var canvasGo = new GameObject("WakeUpOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            canvasGo.transform.SetParent(cam.transform, false);
            var distance = Mathf.Max(planeDistance, cam.nearClipPlane + 0.05f);
            canvasGo.transform.localPosition = new Vector3(0f, 0f, distance);
            canvasGo.transform.localRotation = Quaternion.identity;
            // 1 canvas-eenheid = 1 mm; 6 x 6 m op 0,5 m bedekt ruim elk VR-gezichtsveld, ook bij grotere afstand.
            const float unit = 0.001f;
            canvasGo.transform.localScale = Vector3.one * unit * (distance / 0.5f);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            canvas.sortingOrder = short.MaxValue;
            ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(6000f, 6000f);
            var rootGroup = canvasGo.GetComponent<CanvasGroup>();
            rootGroup.interactable = false;
            rootGroup.blocksRaycasts = false;

            // Zwart vlak
            var black = new GameObject("Black", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            black.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)black.transform);
            blackGroup = black.GetComponent<CanvasGroup>();
            var image = black.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            blackMaterial = new Material(Canvas.GetDefaultCanvasMaterial());
            OnTop(blackMaterial);
            image.material = blackMaterial;

            // Tekst
            var textGo = new GameObject("Message", typeof(RectTransform), typeof(CanvasGroup), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(canvasGo.transform, false);
            textRect = (RectTransform)textGo.transform;
            textRect.sizeDelta = new Vector2(480f, 420f);   // smaller dan 560 zodat de tekst niet tegen de rand zit; ~0,48 m op 0,5 m: past binnen het comfortabele leesveld
            textRect.anchoredPosition = Vector2.zero;
            textGroup = textGo.GetComponent<CanvasGroup>();
            var text = textGo.GetComponent<TextMeshProUGUI>();
            text.text = message;
            text.fontSize = fontSize;
            text.color = textColor;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            textMaterial = text.fontMaterial; // instantie, het font-asset blijft onaangeroerd
            OnTop(textMaterial);
        }

        /// <summary>Tekent bovenop alles in de wereld (geen dieptetest, overlay-queue).</summary>
        static void OnTop(Material m)
        {
            m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            m.renderQueue = (int)RenderQueue.Overlay;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        void StartAlarm()
        {
            if (outputGroup == null)
            {
                var director = FindAnyObjectByType<VRSchool.Audio.SchoolAudioDirector>();
                if (director != null)
                    outputGroup = director.InnerGroup;
            }
            alarm = gameObject.AddComponent<AudioSource>();
            alarm.clip = alarmClip != null ? alarmClip : SynthesizeAlarm();
            alarm.loop = true;
            alarm.spatialBlend = 0f;      // 2D: rechtstreeks in beide oren
            alarm.playOnAwake = false;
            alarm.volume = alarmVolume;
            alarm.outputAudioMixerGroup = outputGroup;
            alarm.Play();
        }

        /// <summary>Digitale wekker: elke seconde 4 korte piepjes van ~2 kHz, met zachte randen tegen klikjes.</summary>
        static AudioClip SynthesizeAlarm()
        {
            const int rate = 44100;
            const float period = 1f, beep = 0.075f, gap = 0.055f, freq = 2048f, ramp = 0.004f;
            var samples = new float[(int)(rate * period)];
            for (var i = 0; i < samples.Length; i++)
            {
                var time = (float)i / rate;
                var k = Mathf.FloorToInt(time / (beep + gap));
                if (k >= 4)
                    continue;
                var local = time - k * (beep + gap);
                if (local >= beep)
                    continue;
                var env = Mathf.Min(1f, local / ramp, (beep - local) / ramp);
                var phase = 2f * Mathf.PI * freq * time;
                // sinus met wat boventonen: klinkt als een piezo-zoemer, niet als een pure toon
                samples[i] = 0.5f * env * (Mathf.Sin(phase) + 0.3f * Mathf.Sin(3f * phase) + 0.15f * Mathf.Sin(5f * phase)) / 1.45f;
            }
            var clip = AudioClip.Create("AlarmClock_Synth", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // ------------------------------------------------------------------ animatie

        void SetAlarm(float level)
        {
            if (alarm != null)
                alarm.volume = alarmVolume * level;
        }

        void SetBlack(float alpha)
        {
            if (blackGroup != null)
                blackGroup.alpha = alpha;
        }

        void SetText(float alpha, float scale)
        {
            if (textGroup != null)
                textGroup.alpha = alpha;
            if (textRect != null)
                textRect.localScale = Vector3.one * scale;
        }

        static IEnumerator Wait(float seconds)
        {
            if (seconds > 0f)
                yield return new WaitForSeconds(seconds);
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

        static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
        static float EaseInOut(float t) => t * t * (3f - 2f * t);

        void OnDestroy()
        {
            if (blackGroup != null)
                Destroy(blackGroup.transform.parent.gameObject);
            if (blackMaterial != null)
                Destroy(blackMaterial);
            if (textMaterial != null)
                Destroy(textMaterial);
        }
    }
}
