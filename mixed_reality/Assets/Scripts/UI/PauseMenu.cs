using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using VRSchool.Gameplay;

namespace VRSchool.UI
{
    /// <summary>
    /// Pauzemenu, op elk moment te openen met de MENU-knop van de linkercontroller (in de Editor: Escape).
    /// Voor het toonmoment: is een speler nog bezig en wil iemand nieuw beginnen, dan brengt Restart je terug naar
    /// het startscherm (alles weer op nul). Resume speelt verder, Quit sluit de experience af.
    /// Zolang het menu open is, staat alles stil: de tijd (gesprekken, intro), het geluid en lopen/teleporteren.
    /// Niet tijdens het eindscherm (dat heeft zelf Play again en Quit). Installeert zichzelf in Main.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        const string MainSceneName = "Main";
        const string Title = "Paused";
        const string Body = "Restart takes you back to the start screen, ready for a new player.";

        static readonly Color PanelColor = new(0.03f, 0.04f, 0.07f, 0.94f);

        InputAction toggleAction;
        GameObject panel;
        Camera cam;
        float previousTimeScale = 1f;
        readonly List<LocomotionProvider> lockedProviders = new();
        readonly List<(XRRayInteractor ray, InteractionLayerMask layers)> lockedRays = new();
        readonly List<Canvas> hiddenCanvases = new();

        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureIn(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureIn(scene);

        static void EnsureIn(Scene scene)
        {
            IsOpen = false;
            if (scene.name != MainSceneName || FindAnyObjectByType<PauseMenu>() != null)
                return;
            var go = new GameObject("PauseMenu");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<PauseMenu>();
        }

        void Awake()
        {
            toggleAction = new InputAction("PauseMenu", InputActionType.Button);
            toggleAction.AddBinding("<XRController>{LeftHand}/menuButton");
            toggleAction.AddBinding("<XRController>{LeftHand}/menu");
            toggleAction.AddBinding("<Keyboard>/escape");
            toggleAction.performed += _ => Toggle();
        }

        void OnEnable() => toggleAction?.Enable();

        void OnDisable() => toggleAction?.Disable();

        void OnDestroy()
        {
            if (IsOpen)
                Close();
            toggleAction?.Dispose();
        }

        public void Toggle()
        {
            if (IsOpen)
                Close();
            else if (!EndScreenShown)
                Open();
        }

        static bool EndScreenShown => StoryFlow.Ended || GameObject.Find("StoryPanel") != null;

        void Open()
        {
            cam = Camera.main;
            if (cam == null)
                return;
            IsOpen = true;
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            LockLocomotion();
            HideHud(true);
            BuildPanel();
        }

        /// <summary>De gedachte-ondertitel en de gsm-meldingen tekenen bovenop alles: weg zolang het menu open is.</summary>
        void HideHud(bool hide)
        {
            if (hide)
            {
                hiddenCanvases.Clear();
                foreach (var view in FindObjectsByType<VRSchool.Notifications.ThoughtSubtitleView>(FindObjectsSortMode.None))
                    HideCanvas(view.GetComponentInParent<Canvas>());
                foreach (var view in FindObjectsByType<VRSchool.Notifications.NotificationHUDView>(FindObjectsSortMode.None))
                    HideCanvas(view.GetComponentInParent<Canvas>());
                return;
            }
            foreach (var canvas in hiddenCanvases)
                if (canvas != null)
                    canvas.enabled = true;
            hiddenCanvases.Clear();
        }

        void HideCanvas(Canvas canvas)
        {
            if (canvas == null || !canvas.enabled || hiddenCanvases.Contains(canvas))
                return;
            canvas.enabled = false;
            hiddenCanvases.Add(canvas);
        }

        void Close()
        {
            IsOpen = false;
            if (panel != null)
                Destroy(panel);
            Time.timeScale = previousTimeScale;
            AudioListener.pause = false;
            RestoreLocomotion();
            HideHud(false);
        }

        // ------------------------------------------------------------------ paneel

        void BuildPanel()
        {
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.forward;
            forward.Normalize();
            var distance = ReadingComfort.TextDistance;
            // 1 canvas-eenheid = 1 mm op 1,5 m; verder weg evenredig groter (even groot in beeld)
            panel = new GameObject("PauseMenuPanel", typeof(RectTransform), typeof(Canvas), typeof(Image));
            panel.transform.SetPositionAndRotation(cam.transform.position + forward * distance, Quaternion.LookRotation(forward));
            panel.transform.localScale = Vector3.one * 0.001f * (distance / 1.5f);
            var canvas = panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            canvas.sortingOrder = 200;
            ((RectTransform)panel.transform).sizeDelta = new Vector2(1000f, 520f);
            var background = panel.GetComponent<Image>();
            background.color = PanelColor;
            background.raycastTarget = false;

            AddText(panel.transform, Title, 64f, new Vector2(0f, 175f), new Vector2(940f, 90f));
            AddText(panel.transform, Body, 32f, new Vector2(0f, 70f), new Vector2(900f, 100f));
            AddButton(panel.transform, "Resume", new Vector2(-330f, -120f), Key.R, Close);
            AddButton(panel.transform, "Restart", new Vector2(0f, -120f), Key.N, ExperienceControl.Restart);
            AddButton(panel.transform, "Quit", new Vector2(330f, -120f), Key.Q, ExperienceControl.Quit);
        }

        static void AddButton(Transform parent, string label, Vector2 position, Key key, System.Action action)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(BoxCollider));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(280f, 100f);
            rect.anchoredPosition = position;
            AddText(go.transform, label, 40f, Vector2.zero, rect.sizeDelta);
            var button = go.AddComponent<StoryButton>();
            button.Setup(go.GetComponent<Image>(), key);
            button.Pressed += action;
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
            text.color = new Color(0.92f, 0.94f, 0.97f, 1f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
        }

        // ------------------------------------------------------------------ beweging stilzetten

        void LockLocomotion()
        {
            var origin = FindAnyObjectByType<XROrigin>();
            if (origin == null)
                return;
            lockedProviders.Clear();
            foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
            {
                if (!provider.enabled || provider.GetType().Name == "GravityProvider")
                    continue;
                provider.enabled = false;
                lockedProviders.Add(provider);
            }
            // de teleportstraal mag in het menu niets kiezen (een uitgeschakelde provider voert het later alsnog uit)
            lockedRays.Clear();
            var teleportLayer = InteractionLayerMask.GetMask("Teleport");
            foreach (var ray in origin.GetComponentsInChildren<XRRayInteractor>(true))
            {
                if (ray.interactionLayers.value != teleportLayer)
                    continue;
                lockedRays.Add((ray, ray.interactionLayers));
                ray.interactionLayers = 0;
            }
        }

        void RestoreLocomotion()
        {
            foreach (var provider in lockedProviders)
                if (provider != null)
                    provider.enabled = true;
            lockedProviders.Clear();
            foreach (var (ray, layers) in lockedRays)
                if (ray != null)
                    ray.interactionLayers = layers;
            lockedRays.Clear();
        }
    }
}
