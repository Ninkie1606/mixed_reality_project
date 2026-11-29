using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace VRSchool.Notifications
{
    /// <summary>
    /// Toggelt de 3D-gsm met de X-knop van de linker controller (primaryButton links; in de Editor ook de X-toets).
    /// De gsm zweeft boven je linkerhand (valt terug op <see cref="LazyFollowHUD"/> als de hand niet gevonden wordt).
    /// Ontvangen berichten verschijnen als chatbubbels op het scherm; nieuwe bubbels zijn gemarkeerd tot je ze gezien hebt.
    /// Kijk je weg, dan dimt het scherm; kijk je lang weg, dan klapt de gsm zichzelf weg.
    /// </summary>
    public class GsmToggleController : MonoBehaviour
    {
        [Header("Gsm")]
        [Tooltip("Visuele wortel van de gsm: wordt geschaald bij tonen/verbergen (niet het LazyFollow-object zelf).")]
        [SerializeField] private Transform phoneVisual;
        [SerializeField] private LazyFollowHUD lazyFollow;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip toggleSound;

        [Header("Scherm")]
        [SerializeField] private TextMeshProUGUI clockText;
        [SerializeField] private RectTransform bubbleContainer;
        [SerializeField] private GameObject bubbleTemplate;
        [SerializeField] private GameObject emptyState;
        [Tooltip("Zwarte laag boven het scherm; wordt transparant als je naar de gsm kijkt en dimt als je wegkijkt.")]
        [SerializeField] private Image dimOverlay;
        [SerializeField] private Light screenGlow;

        [Header("Nieuw bericht")]
        [Tooltip("Zoemgeluid van de gsm bij een nieuw bericht (komt uit de gsm zelf).")]
        [SerializeField] private AudioClip buzzSound;
        [Tooltip("Rood bolletje dat zichtbaar is zolang de gsm verborgen is en er ongelezen berichten zijn.")]
        [SerializeField] private GameObject unreadBadge;
        [SerializeField] private TextMeshProUGUI unreadText;
        [SerializeField] private float wiggleDuration = 0.4f;
        [SerializeField] private float wiggleAmount = 0.008f;
        [SerializeField] private Color newBubbleColor = new Color(0.22f, 0.32f, 0.50f, 0.97f);
        [Tooltip("Seconden dat je naar de gsm moet kijken voordat een bubbel als gelezen telt.")]
        [SerializeField] private float readAfterSeconds = 2.5f;

        [Header("Aandacht")]
        [Tooltip("Binnen deze hoek (graden) t.o.v. je blikrichting telt de gsm als bekeken.")]
        [SerializeField] private float lookAngle = 40f;
        [Range(0f, 1f)] [SerializeField] private float dimmedAlpha = 0.65f;
        [Tooltip("Na zoveel seconden niet kijken klapt de gsm weg. 0 = nooit.")]
        [SerializeField] private float autoHideSeconds = 15f;

        [Header("Hand")]
        [Tooltip("Gsm boven de linkerhand laten zweven in plaats van los voor je gezicht.")]
        [SerializeField] private bool holdInLeftHand = true;
        [Tooltip("Optioneel: de linker controller. Leeg = wordt gezocht op naam (Left + Controller/Hand).")]
        [SerializeField] private Transform handAnchor;
        [SerializeField] private Vector3 handWorldOffset = new Vector3(0f, 0.11f, 0f);
        [SerializeField] private float handFollowSpeed = 18f;

        [Header("Instellingen")]
        [SerializeField] private bool startVisible = false;
        [SerializeField] private float animDuration = 0.28f;
        [SerializeField] private int maxBubbles = 6;

        private class BubbleState
        {
            public Image image;
            public Color baseColor;
            public float seenTime;
        }

        private InputAction toggleAction;
        private readonly Queue<GameObject> bubbles = new Queue<GameObject>();
        private readonly List<BubbleState> unreadBubbles = new List<BubbleState>();
        private Coroutine animRoutine;
        private Coroutine wiggleRoutine;
        private Vector3 visualBasePos;
        private Vector3 badgeBaseScale = Vector3.one;
        private Transform cam;
        private float glowBase = 0.6f;
        private float dim;
        private float lastLookTime;
        private bool handSearchDone;
        private int unreadCount;
        private bool isVisible;
        private float nextClockUpdate;

        private void Awake()
        {
            if (lazyFollow == null) lazyFollow = GetComponentInChildren<LazyFollowHUD>(true);

            toggleAction = new InputAction("ToggleGSM", InputActionType.Button);
            toggleAction.AddBinding("<XRController>{LeftHand}/primaryButton"); // X op Quest/Touch
            toggleAction.AddBinding("<Keyboard>/x");                          // editor-test
            toggleAction.performed += OnTogglePerformed;
        }

        private void OnEnable()
        {
            toggleAction.Enable();
            NotificationManager.NotificationShown += OnNotificationShown;
        }

        private void OnDisable()
        {
            toggleAction.Disable();
            NotificationManager.NotificationShown -= OnNotificationShown;
        }

        private void OnDestroy()
        {
            if (toggleAction == null) return;
            toggleAction.performed -= OnTogglePerformed;
            toggleAction.Dispose();
        }

        private void Start()
        {
            if (bubbleTemplate != null) bubbleTemplate.SetActive(false);
            if (phoneVisual != null) visualBasePos = phoneVisual.localPosition;
            if (screenGlow != null) glowBase = screenGlow.intensity;
            if (unreadBadge != null) badgeBaseScale = unreadBadge.transform.localScale;
            isVisible = startVisible;
            ApplyScale(isVisible ? 1f : 0f);
            UpdateClock();
            RefreshEmptyState();
            UpdateBadge();
        }

        private void Update()
        {
            if (unreadBadge != null && unreadBadge.activeSelf)
            {
                // zachte puls zodat het bolletje opvalt in je ooghoek
                float s = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 5f);
                unreadBadge.transform.localScale = badgeBaseScale * s;
            }

            if (!isVisible) return;

            UpdateAttention();

            if (Time.unscaledTime < nextClockUpdate) return;
            nextClockUpdate = Time.unscaledTime + 1f;
            UpdateClock();
        }

        private void LateUpdate()
        {
            if (lazyFollow == null) return;
            Transform hand = holdInLeftHand && isVisible ? GetHand() : null;
            if (hand == null)
            {
                lazyFollow.enabled = true;
                return;
            }

            // Boven de linkerhand zweven, scherm naar de speler gericht.
            lazyFollow.enabled = false;
            Transform t = lazyFollow.transform;
            Vector3 target = hand.position + handWorldOffset;
            t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-handFollowSpeed * Time.unscaledDeltaTime));
            Transform c = GetCam();
            if (c != null)
            {
                Vector3 dir = t.position - c.position;
                if (dir.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(dir, c.up);
            }
        }

        // ------------------------------------------------------------------ aandacht (kijken, dimmen, auto-verbergen, gelezen)

        private void UpdateAttention()
        {
            bool looked = IsLookedAt();
            float dt = Time.unscaledDeltaTime;
            if (looked) lastLookTime = Time.unscaledTime;

            dim = Mathf.MoveTowards(dim, looked ? 0f : dimmedAlpha, dt * 2.5f);
            if (dimOverlay != null) dimOverlay.color = new Color(0f, 0f, 0f, dim);
            if (screenGlow != null) screenGlow.intensity = glowBase * (1f - dim);

            if (looked) MarkBubblesSeen(dt);

            if (autoHideSeconds > 0f && Time.unscaledTime - lastLookTime > autoHideSeconds)
                SetVisible(false);
        }

        private bool IsLookedAt()
        {
            Transform c = GetCam();
            if (c == null || lazyFollow == null) return true;
            Vector3 to = lazyFollow.transform.position - c.position;
            return Vector3.Angle(c.forward, to) <= lookAngle;
        }

        private void MarkBubblesSeen(float dt)
        {
            for (int i = unreadBubbles.Count - 1; i >= 0; i--)
            {
                var b = unreadBubbles[i];
                if (b.image == null) { unreadBubbles.RemoveAt(i); continue; }
                b.seenTime += dt;
                // markering vervaagt tijdens de laatste seconde richting de gewone kleur
                float t = Mathf.Clamp01((b.seenTime - readAfterSeconds) / 1f);
                b.image.color = Color.Lerp(newBubbleColor, b.baseColor, t);
                if (t >= 1f) unreadBubbles.RemoveAt(i);
            }
        }

        private Transform GetCam()
        {
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            return cam;
        }

        // Zoekt de linker controller onder de XR-rig op naam; resultaat wordt maar één keer berekend.
        private Transform GetHand()
        {
            if (handAnchor != null) return handAnchor.gameObject.activeInHierarchy ? handAnchor : null;
            if (handSearchDone) return null;
            Transform c = GetCam();
            if (c == null) return null;
            handSearchDone = true;
            Transform rig = c.root;
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (!n.Contains("left")) continue;
                if (!(n.Contains("controller") || n.Contains("hand"))) continue;
                if (n.Contains("model") || n.Contains("visual") || n.Contains("interactor") || n.Contains("teleport")) continue;
                handAnchor = t;
                return t;
            }
            Debug.LogWarning("[GSM] Linker controller niet gevonden; gsm blijft vrij zweven. Sleep hem anders in 'Hand Anchor'.");
            return null;
        }

        // ------------------------------------------------------------------ tonen / verbergen

        private void OnTogglePerformed(InputAction.CallbackContext ctx) => Toggle();

        public void Toggle() => SetVisible(!isVisible);

        public void SetVisible(bool visible)
        {
            if (phoneVisual == null) return;
            isVisible = visible;
            if (visible)
            {
                if (lazyFollow != null) lazyFollow.SnapToTarget();
                UpdateClock();
                unreadCount = 0;
                UpdateBadge();
                dim = 0.9f;                      // scherm licht op bij openen
                lastLookTime = Time.unscaledTime;
            }
            else
            {
                // wat je niet gezien hebt blijft als ongelezen tellen
                if (lazyFollow != null) lazyFollow.enabled = true;
            }
            if (audioSource != null && toggleSound != null) audioSource.PlayOneShot(toggleSound);
            if (animRoutine != null) StopCoroutine(animRoutine);
            animRoutine = StartCoroutine(ScaleRoutine(visible ? 1f : 0f));
        }

        private IEnumerator ScaleRoutine(float target)
        {
            if (target > 0f) phoneVisual.gameObject.SetActive(true);
            float start = phoneVisual.localScale.x;
            float elapsed = 0f;
            while (elapsed < animDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / animDuration));
                ApplyScale(Mathf.Lerp(start, target, t));
                yield return null;
            }
            ApplyScale(target);
            animRoutine = null;
        }

        private void ApplyScale(float s)
        {
            if (phoneVisual == null) return;
            phoneVisual.localScale = Vector3.one * Mathf.Max(s, 0.0001f);
            phoneVisual.gameObject.SetActive(s > 0.001f);
        }

        private void UpdateClock()
        {
            if (clockText != null) clockText.text = DateTime.Now.ToString("HH:mm");
        }

        // ------------------------------------------------------------------ nieuw bericht

        private void OnNotificationShown(NotificationData data)
        {
            if (data == null) return;

            // Zoemen komt uit de gsm zelf; de banner speelt zijn eigen geluid en trilt de controllers.
            if (audioSource != null && buzzSound != null) audioSource.PlayOneShot(buzzSound);
            if (isVisible)
            {
                dim = 0f;                        // scherm licht op bij een bericht en de auto-verberg-timer begint opnieuw
                lastLookTime = Time.unscaledTime;
                if (wiggleRoutine != null) StopCoroutine(wiggleRoutine);
                wiggleRoutine = StartCoroutine(WiggleRoutine());
            }
            else
            {
                unreadCount++;
                UpdateBadge();
            }

            if (bubbleContainer == null || bubbleTemplate == null) return;

            GameObject bubble = Instantiate(bubbleTemplate, bubbleContainer);
            bubble.name = "Bubble";
            bubble.SetActive(true);
            foreach (var tmp in bubble.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp.name == "Sender") { tmp.text = data.sender; tmp.color = data.senderColor; }
                else if (tmp.name == "Message") tmp.text = data.message;
                else if (tmp.name == "Time") tmp.text = DateTime.Now.ToString("HH:mm");
            }

            // Nieuwe bubbel lichter gekleurd tot je er even naar gekeken hebt.
            var img = bubble.GetComponent<Image>();
            if (img != null)
            {
                unreadBubbles.Add(new BubbleState { image = img, baseColor = img.color });
                img.color = newBubbleColor;
            }

            bubbles.Enqueue(bubble);
            while (bubbles.Count > maxBubbles) Destroy(bubbles.Dequeue());
            RefreshEmptyState();
            LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleContainer);
        }

        private IEnumerator WiggleRoutine()
        {
            float elapsed = 0f;
            while (elapsed < wiggleDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float fade = 1f - Mathf.Clamp01(elapsed / wiggleDuration);
                float offset = Mathf.Sin(elapsed * 90f) * wiggleAmount * fade;
                phoneVisual.localPosition = visualBasePos + new Vector3(offset, 0f, 0f);
                yield return null;
            }
            phoneVisual.localPosition = visualBasePos;
            wiggleRoutine = null;
        }

        private void UpdateBadge()
        {
            if (unreadBadge == null) return;
            bool show = !isVisible && unreadCount > 0;
            unreadBadge.SetActive(show);
            if (show && unreadText != null) unreadText.text = unreadCount > 9 ? "9+" : unreadCount.ToString();
        }

        private void RefreshEmptyState()
        {
            if (emptyState != null) emptyState.SetActive(bubbles.Count == 0);
        }
    }
}
