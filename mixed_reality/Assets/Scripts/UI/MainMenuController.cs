using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.UI;
using VRSchool.Interaction;
using VRSchool.Visual;

namespace VRSchool.UI
{
    /// <summary>
    /// World Space Main Menu aan het begin van Main.unity:
    /// - Blokkeert spelerbeweging (LocomotionProviders behalve zwaartekracht) zolang het menu open staat.
    /// - Pauzeert WakeUpIntro (en daarmee SchoolDay) tot de speler op Start klikt.
    /// - Fadet netjes weg na de klik, herstelt de spelerbeweging en start WakeUpIntro.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("UI-elementen")]
        [SerializeField] Canvas targetCanvas;
        [SerializeField] CanvasGroup canvasGroup;
        [SerializeField] Button startButton;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text introText;
        [SerializeField] TMP_Text startButtonLabel;

        [Header("Koppelingen")]
        [SerializeField] WakeUpIntro wakeUpIntro;
        [SerializeField] AudioSource clickAudio;
        [SerializeField] AudioClip clickClip;

        [Header("Gedrag & Positie")]
        [SerializeField] bool blockLocomotionWhileOpen = true;
        [SerializeField] bool suppressDepthOfFieldWhileOpen = true;
        [SerializeField] bool alignToCameraOnStart = true;
        [SerializeField] float distanceFromCamera = 1.9f;
        [SerializeField] float verticalOffset = 0.04f;
        [SerializeField] float fadeOutSeconds = 0.45f;

        readonly List<LocomotionProvider> lockedProviders = new();
        readonly List<(XRRayInteractor ray, InteractionLayerMask layers)> lockedTeleportRays = new();
        UnityEngine.Rendering.Volume suppressedFocusVolume;
        bool focusVolumeWasEnabled;
        InputAction enterAction;
        bool starting;
        bool locomotionLocked;

        /// <summary>Waar zodra het menu gesloten is en WakeUpIntro mag starten.</summary>
        public bool IsDismissed { get; private set; }

        public event Action Started;

        public Button StartButton => startButton;
        public TMP_Text TitleText => titleText;
        public TMP_Text IntroText => introText;

        void Awake()
        {
            if (targetCanvas == null)
                targetCanvas = GetComponentInChildren<Canvas>(true);
            if (canvasGroup == null)
                canvasGroup = GetComponentInChildren<CanvasGroup>(true);
            if (startButton == null)
                startButton = GetComponentInChildren<Button>(true);

            EnsureCameraAndEventSystem();
            AddMenuButtonHint();

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            if (startButton != null)
                startButton.onClick.AddListener(TriggerStart);

            enterAction = new InputAction("MainMenuStart", InputActionType.Button);
            enterAction.AddBinding("<Keyboard>/enter");
            enterAction.AddBinding("<Keyboard>/numpadEnter");
            enterAction.performed += _ => TriggerStart();

            if (blockLocomotionWhileOpen)
                LockLocomotion();
            if (suppressDepthOfFieldWhileOpen)
                SuppressFocusVolume();
        }

        void OnEnable() => enterAction?.Enable();

        void OnDisable() => enterAction?.Disable();

        IEnumerator Start()
        {
            // Wacht één frame tot de XR-camera en eventuele tracking-pose actief zijn.
            yield return null;
            EnsureCameraAndEventSystem();

            if (alignToCameraOnStart && !starting && !IsDismissed)
                AlignInFrontOfCamera();
        }

        void OnDestroy()
        {
            if (startButton != null)
                startButton.onClick.RemoveListener(TriggerStart);
            enterAction?.Dispose();
            RestoreLocomotion();
            RestoreFocusVolume();
        }

        /// <summary>Start de overgang naar WakeUpIntro (ook aanroepbaar vanuit UI Button OnClick).</summary>
        public void TriggerStart()
        {
            if (starting || IsDismissed)
                return;
            starting = true;

            if (startButton != null)
                startButton.interactable = false;
            if (canvasGroup != null)
            {
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }

            PlayClickFeedback();
            StartCoroutine(DismissAndBeginRoutine());
        }

        IEnumerator DismissAndBeginRoutine()
        {
            if (canvasGroup != null && fadeOutSeconds > 0f)
            {
                for (var t = 0f; t < fadeOutSeconds; t += Time.unscaledDeltaTime)
                {
                    canvasGroup.alpha = Mathf.SmoothStep(1f, 0f, t / fadeOutSeconds);
                    yield return null;
                }
                canvasGroup.alpha = 0f;
            }

            RestoreFocusVolume();
            IsDismissed = true;
            Started?.Invoke();
            StartWakeUpIntro();
            if (targetCanvas != null)
                targetCanvas.enabled = false;

            // Lopen en draaien pas als het intro (zwart beeld, quotes, wekker) weg is: in het donker rondlopen
            // is verwarrend en kan misselijk maken.
            // WakeUpIntro ruimt zichzelf op als het klaar is; veiligheidsgrens voor als er iets misloopt.
            for (var waited = 0f; wakeUpIntro != null && waited < 30f; waited += Time.unscaledDeltaTime)
                yield return null;
            RestoreLocomotion();
            gameObject.SetActive(false);
        }

        /// <summary>Onder de besturingsregel: hoe je tijdens het spelen pauzeert, opnieuw start of stopt (PauseMenu).</summary>
        void AddMenuButtonHint()
        {
            const string Line = "Left <b>MENU</b> button: pause, restart or quit";
            foreach (var text in GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.name != "ControlsHint" || text.text.Contains("MENU"))
                    continue;
                text.text += "\n<size=85%>" + Line + "</size>";
                return;
            }
        }

        void StartWakeUpIntro()
        {
            if (wakeUpIntro == null)
                wakeUpIntro = FindAnyObjectByType<WakeUpIntro>(FindObjectsInactive.Include);

            if (wakeUpIntro == null)
            {
                var go = new GameObject("WakeUpIntro");
                wakeUpIntro = go.AddComponent<WakeUpIntro>();
            }
            else if (!wakeUpIntro.gameObject.activeSelf)
            {
                wakeUpIntro.gameObject.SetActive(true);
            }

            wakeUpIntro.Begin();
        }

        void PlayClickFeedback()
        {
            if (clickAudio != null && clickClip != null)
            {
                clickAudio.PlayOneShot(clickClip, 0.55f);
                return;
            }
            InteractionFeedback.Click(transform.position, 0.45f);
        }

        void AlignInFrontOfCamera()
        {
            var cam = FindCamera();
            if (cam == null)
                return;

            var flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f)
                flatForward = Vector3.forward;
            flatForward.Normalize();

            var pos = cam.transform.position + flatForward * distanceFromCamera;
            pos.y = Mathf.Max(0.95f, cam.transform.position.y + verticalOffset);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
        }

        void EnsureCameraAndEventSystem()
        {
            var cam = FindCamera();
            if (targetCanvas != null && targetCanvas.worldCamera == null && cam != null)
                targetCanvas.worldCamera = cam;

            if (EventSystem.current == null && FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
            {
                var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
                var module = esGo.GetComponent<XRUIInputModule>();
                module.enableXRInput = true;
                module.enableMouseInput = true;
                module.enableBuiltinActionsAsFallback = true;
            }
        }

        static Camera FindCamera()
        {
            var main = Camera.main;
            if (main != null && main.isActiveAndEnabled)
                return main;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                if (c.isActiveAndEnabled)
                    return c;
            return null;
        }

        void LockLocomotion()
        {
            if (locomotionLocked)
                return;
            var origin = FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);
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

            // Een uitgeschakelde TeleportationProvider onthoudt een aanvraag en voert die uit zodra hij weer aangaat:
            // daarom mag de teleportstraal in het menu niets kunnen selecteren.
            lockedTeleportRays.Clear();
            var teleportLayer = InteractionLayerMask.GetMask("Teleport");
            foreach (var ray in origin.GetComponentsInChildren<XRRayInteractor>(true))
            {
                if (ray.interactionLayers.value != teleportLayer)
                    continue;
                lockedTeleportRays.Add((ray, ray.interactionLayers));
                ray.interactionLayers = 0;
            }
            locomotionLocked = true;
        }

        void RestoreLocomotion()
        {
            if (!locomotionLocked)
                return;
            foreach (var provider in lockedProviders)
                if (provider != null)
                    provider.enabled = true;
            lockedProviders.Clear();
            foreach (var (ray, layers) in lockedTeleportRays)
                if (ray != null)
                    ray.interactionLayers = layers;
            lockedTeleportRays.Clear();
            locomotionLocked = false;
        }

        // Transparente World Space UI schrijft geen diepte; URP Gaussian Depth of Field leest daardoor de
        // verre achtergrond achter het paneel en maakt het menu onscherp zolang het buiten-volume actief is.
        void SuppressFocusVolume()
        {
            var focus = FindAnyObjectByType<FocusOnTarget>(FindObjectsInactive.Exclude);
            var vol = focus != null ? focus.GetComponent<UnityEngine.Rendering.Volume>() : null;
            if (vol == null || !vol.enabled)
                return;
            suppressedFocusVolume = vol;
            focusVolumeWasEnabled = true;
            vol.enabled = false;
        }

        void RestoreFocusVolume()
        {
            if (suppressedFocusVolume != null && focusVolumeWasEnabled)
                suppressedFocusVolume.enabled = true;
            suppressedFocusVolume = null;
            focusVolumeWasEnabled = false;
        }
    }
}
