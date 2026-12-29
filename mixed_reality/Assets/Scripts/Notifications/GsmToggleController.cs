using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace VRSchool.Notifications
{
    /// <summary>
    /// Toggelt de 3D-gsm met de X-knop van de linker controller (primaryButton links; in de Editor de F-toets: X opent daar het menu "Controller Actions" van de XR-simulator).
    /// De gsm zweeft boven je linkerhand (valt terug op <see cref="LazyFollowHUD"/> als de hand niet gevonden wordt).
    /// Alle berichten staan in één chat, in de volgorde waarin ze gebeuren; elke bubbel toont de naam van de afzender.
    /// Berichten van anderen staan links, die van de jongen (Noah) rechts; nieuwe bubbels zijn gemarkeerd tot je ze gezien hebt.
    /// Typt de jongen, dan gaat de gsm vanzelf open en blijft hij open tot het typen (en eventueel versturen) klaar is.
    /// Kijk je weg, dan dimt het scherm; kijk je lang weg, dan klapt de gsm zichzelf weg.
    /// </summary>
    public class GsmToggleController : MonoBehaviour
    {
        [Header("Gsm")]
        [Tooltip("Visuele wortel van de gsm: wordt geschaald bij tonen/verbergen (niet het LazyFollow-object zelf).")]
        [SerializeField] private Transform phoneVisual;
        [SerializeField] private LazyFollowHUD lazyFollow;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioSource clickAudio;
        [SerializeField] private AudioClip toggleSound;
        [SerializeField] private float toggleClickDuration = 0.25f;

        [Header("Scherm")]
        [SerializeField] private TextMeshProUGUI clockText;
        [SerializeField] private RectTransform bubbleContainer;
        [SerializeField] private GameObject bubbleTemplate;
        [SerializeField] private GameObject emptyState;
        [Tooltip("Zwarte laag boven het scherm; wordt transparant als je naar de gsm kijkt en dimt als je wegkijkt.")]
        [SerializeField] private Image dimOverlay;
        [SerializeField] private Light screenGlow;
        [Tooltip("Leeg = emoji worden als teksttekens getoond.")]
        [SerializeField] private TMP_SpriteAsset emojiSprites;

        [Header("Typen en versturen")]
        [SerializeField] private TextMeshProUGUI inputText;
        [SerializeField] private GameObject inputPlaceholder;
        [SerializeField] private GsmSendButton sendButton;
        [Tooltip("Rij met drie puntjes: de ander typt.")]
        [SerializeField] private GameObject typingIndicator;
        [SerializeField] private RectTransform[] typingDots;
        [Tooltip("Naam boven de puntjes: wie er typt.")]
        [SerializeField] private TextMeshProUGUI typingName;
        [Tooltip("Eigen AudioSource voor het (lus)geluid van typen en wissen.")]
        [SerializeField] private AudioSource typingAudio;
        [SerializeField] private AudioClip typingSound;
        [SerializeField] private AudioClip typingSoundAlt;
        [SerializeField] private AudioClip deleteSound;
        [SerializeField] private AudioClip sentSound;
        [SerializeField] private Color ownBubbleColor = new Color(0.12f, 0.40f, 0.72f, 0.97f);
        [Tooltip("Inspringing (px) die bubbels links of rechts zet.")]
        [SerializeField] private int bubbleIndent = 60;

        [Header("Nieuw bericht")]
        [Tooltip("Zoemgeluid van de gsm bij een nieuw bericht (komt uit de gsm zelf).")]
        [SerializeField] private AudioSource buzzAudio;
        [SerializeField] private AudioClip buzzSound;
        [Tooltip("Maximale duur (s) van het zoemgeluid per melding (ui_phone_vibrate.wav duurt 16 s).")]
        [SerializeField, Min(0.05f)] private float buzzDuration = 0.35f;
        [Range(0f, 1f)] [SerializeField] private float buzzVolume = 0.22f;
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
        [Tooltip("Zoveel meter schuift de gsm vanaf de hand naar je ogen toe, zodat de hand van het personage er nooit door of voor zit.")]
        [SerializeField] private float handTowardCamera = 0.1f;
        [Tooltip("De gsm komt nooit dichter bij de camera dan dit (anders valt hij weg achter het near clip plane).")]
        [SerializeField] private float minCameraDistance = 0.25f;
        [SerializeField] private float handFollowSpeed = 18f;

        [Header("Instellingen")]
        [SerializeField] private bool startVisible = false;
        [SerializeField] private float animDuration = 0.28f;
        [Tooltip("Maximum aantal bubbels in de chat. Op het scherm passen er hooguit 7: oudere schuiven bovenaan uit beeld.")]
        [SerializeField] private int maxBubbles = 8;

        private class BubbleState
        {
            public Image image;
            public Color baseColor;
            public float seenTime;
        }

        private InputAction toggleAction;
        private readonly Queue<GameObject> bubbles = new Queue<GameObject>();
        private bool composing;   // de jongen typt: de gsm blijft open
        private readonly List<BubbleState> unreadBubbles = new List<BubbleState>();
        private Coroutine animRoutine;
        private Coroutine wiggleRoutine;
        private Coroutine buzzRoutine;
        private Coroutine clickRoutine;
        private readonly Dictionary<AudioSource, float> baseVolumes = new Dictionary<AudioSource, float>();
        private bool useAltTyping;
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
            toggleAction.AddBinding("<Keyboard>/f");                          // editor-test (X is van de XR-simulator)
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
            if (typingIndicator != null) typingIndicator.SetActive(false);
            SetInput(null);
            if (phoneVisual != null) visualBasePos = phoneVisual.localPosition;
            if (screenGlow != null) glowBase = screenGlow.intensity;
            if (unreadBadge != null) badgeBaseScale = unreadBadge.transform.localScale;
            isVisible = startVisible;
            ApplyScale(isVisible ? 1f : 0f);
            UpdateClock();
            RefreshEmptyState();
            UpdateBadge();
        }

        /// <summary>Waar terwijl de jongen typt of de speler nog op Send moet drukken.</summary>
        public bool IsComposing => composing;
        /// <summary>De gsm staat open (zichtbaar in de hand).</summary>
        public bool IsVisible => isVisible;

        /// <summary>Schakelt naar het zwaardere/andere typgeluid (scène 4 en 5).</summary>
        public void SetUseAltTyping(bool useAlt) => useAltTyping = useAlt;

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

        // Positie van de gsm in de ruimte van de rig (ouder van de camera), zoals hij vorig frame stond.
        // Zo neemt lopen met de joystick de gsm meteen mee en wordt alleen de handbeweging gedempt;
        // in wereldruimte dempen liet de gsm tijdens het lopen achterblijven en trillen.
        private Transform handSpace;
        private Vector3 handLocalPos;
        private bool handHasLocal;

        private void LateUpdate()
        {
            if (lazyFollow == null) return;
            Transform hand = holdInLeftHand && isVisible ? GetHand() : null;
            if (hand == null)
            {
                lazyFollow.enabled = true;
                handHasLocal = false;
                return;
            }

            // Boven de linkerhand zweven, scherm naar de speler gericht.
            lazyFollow.enabled = false;
            Transform t = lazyFollow.transform;
            Transform c = GetCam();
            Transform space = c != null ? c.parent : null;
            if (space != handSpace) { handSpace = space; handHasLocal = false; }
            Vector3 current = handHasLocal && space != null ? space.TransformPoint(handLocalPos) : t.position;
            Vector3 target = HandTarget(hand, c);
            t.position = Vector3.Lerp(current, target, 1f - Mathf.Exp(-handFollowSpeed * Time.unscaledDeltaTime));
            if (space != null)
            {
                handLocalPos = space.InverseTransformPoint(t.position);
                handHasLocal = true;
            }
            if (c != null)
            {
                Vector3 dir = t.position - c.position;
                if (dir.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(dir, c.up);
            }
        }

        // Boven de hand, maar een stukje naar de ogen toe: zo staat de gsm tussen de speler en de hand van het
        // personage (PlayerBody) en kunnen de vingers of de pols er niet door steken of hem afdekken.
        private Vector3 HandTarget(Transform hand, Transform c)
        {
            Vector3 target = hand.position + handWorldOffset;
            if (c == null) return target;

            Vector3 toCam = c.position - target;
            float dist = toCam.magnitude;
            if (dist < 0.0001f) return target;
            Vector3 dir = toCam / dist;

            float shift = Mathf.Min(handTowardCamera, Mathf.Max(0f, dist - minCameraDistance));
            return target + dir * shift;
        }

        // ------------------------------------------------------------------ aandacht (kijken, dimmen, auto-verbergen, gelezen)

        private void UpdateAttention()
        {
            bool looked = IsLookedAt();
            float dt = Time.unscaledDeltaTime;
            if (looked || composing) lastLookTime = Time.unscaledTime;

            dim = Mathf.MoveTowards(dim, looked || composing ? 0f : dimmedAlpha, dt * 2.5f);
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
            if (!visible && composing) return;   // blijft open tot het typen klaar is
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
            PlayClipCapped(clickAudio, toggleSound, toggleClickDuration, ref clickRoutine);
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
            PlayClipCapped(buzzAudio, buzzSound, buzzDuration, ref buzzRoutine, buzzVolume);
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

            var img = AddBubble(data.sender, data.senderColor, data.message, false);

            // Nieuwe bubbel lichter gekleurd tot je er even naar gekeken hebt.
            if (img != null)
            {
                unreadBubbles.Add(new BubbleState { image = img, baseColor = img.color });
                img.color = newBubbleColor;
            }
        }

        // ------------------------------------------------------------------ chat

        private Image AddBubble(string sender, Color senderColor, string message, bool own)
        {
            if (bubbleContainer == null || bubbleTemplate == null) return null;

            GameObject row = Instantiate(bubbleTemplate, bubbleContainer);
            row.name = own ? "Bubble_Own" : "Bubble";
            row.SetActive(true);
            foreach (var tmp in row.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp.name == "Sender")
                {
                    tmp.text = sender;
                    tmp.color = senderColor;
                }
                else if (tmp.name == "Message")
                {
                    tmp.spriteAsset = emojiSprites;
                    tmp.text = EmojiText.Format(message, emojiSprites);
                }
                else if (tmp.name == "Time") tmp.text = DateTime.Now.ToString("HH:mm");
            }

            var layout = row.GetComponent<HorizontalLayoutGroup>();
            if (layout != null)
                layout.padding = own ? new RectOffset(bubbleIndent, 0, 0, 0) : new RectOffset(0, bubbleIndent, 0, 0);

            var img = row.GetComponentInChildren<Image>(true);   // de achtergrond van de bubbel
            if (img != null && own) img.color = ownBubbleColor;

            bubbles.Enqueue(row);
            while (bubbles.Count > maxBubbles) Destroy(bubbles.Dequeue());

            RefreshEmptyState();
            RebuildBubbles();
            return img;
        }

        private void RebuildBubbles()
        {
            if (bubbleContainer != null) LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleContainer);
        }

        /// <summary>Drie bewegende puntjes met de naam erboven: de ander typt.</summary>
        public IEnumerator TypingDotsRoutine(string sender, Color senderColor, float seconds)
        {
            if (typingIndicator == null)
            {
                yield return new WaitForSeconds(seconds);
                yield break;
            }

            if (typingName != null)
            {
                typingName.text = sender;
                typingName.color = senderColor;
            }
            typingIndicator.transform.SetAsLastSibling();
            typingIndicator.SetActive(true);
            RefreshEmptyState();
            RebuildBubbles();

            var basePositions = new Vector2[typingDots != null ? typingDots.Length : 0];
            for (int i = 0; i < basePositions.Length; i++)
                basePositions[i] = typingDots[i].anchoredPosition;

            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                for (int i = 0; i < basePositions.Length; i++)
                {
                    float jump = Mathf.Max(0f, Mathf.Sin(t * 6f - i * 0.9f));
                    typingDots[i].anchoredPosition = basePositions[i] + new Vector2(0f, jump * 7f);
                }
                yield return null;
            }

            for (int i = 0; i < basePositions.Length; i++)
                typingDots[i].anchoredPosition = basePositions[i];
            typingIndicator.SetActive(false);
            RefreshEmptyState();
            RebuildBubbles();
        }

        // ------------------------------------------------------------------ typen, wissen, versturen

        /// <summary>
        /// De jongen typt letter voor letter. Daarna wist hij het (Deleted) of verstuurt hij het (Reply);
        /// bij waitForSend drukt de speler zelf op Send.
        /// </summary>
        public IEnumerator ComposeRoutine(NotificationData data, ConversationTiming timing, Action onCommitted = null)
        {
            if (!isVisible) SetVisible(true);
            composing = true;

            yield return new WaitForSeconds(timing.pauseBeforeTyping);

            // per teken zoals je het ziet: een emoji (twee chars) verschijnt en verdwijnt in één keer
            var letters = new List<string>();
            var elements = StringInfo.GetTextElementEnumerator(data.message);
            while (elements.MoveNext()) letters.Add(elements.GetTextElement());

            var typed = string.Empty;
            var activeTypingClip = useAltTyping && typingSoundAlt != null ? typingSoundAlt : typingSound;
            StartTypingSound(activeTypingClip);
            foreach (var letter in letters)
            {
                typed += letter;
                SetInput(typed);
                float delay = timing.typeSecondsPerChar * UnityEngine.Random.Range(0.6f, 1.5f);
                if (letter == "." || letter == "?" || letter == ",") delay += timing.typeSecondsPerChar * 3f;
                yield return new WaitForSeconds(delay);
            }
            StopTypingSound();

            if (data.kind == MessageKind.Deleted)
            {
                yield return new WaitForSeconds(timing.doubtBeforeDelete);
                StartTypingSound(deleteSound);
                for (int count = letters.Count - 1; count >= 0; count--)
                {
                    SetInput(string.Concat(letters.GetRange(0, count)));
                    yield return new WaitForSeconds(timing.deleteSecondsPerChar);
                }
                StopTypingSound();
                SetInput(null);
                onCommitted?.Invoke();
            }
            else
            {
                if (data.waitForSend && sendButton != null)
                {
                    yield return sendButton.WaitForPressRoutine();
                    PlayClipCapped(clickAudio, toggleSound, toggleClickDuration, ref clickRoutine);
                }
                else
                {
                    yield return new WaitForSeconds(timing.pauseBeforeSend);
                    if (sendButton != null) yield return sendButton.FlashRoutine();
                }
                SetInput(null);
                AddBubble(data.sender, data.senderColor, data.message, true);
                if (audioSource != null && sentSound != null) audioSource.PlayOneShot(sentSound);
                onCommitted?.Invoke();
            }

            yield return new WaitForSeconds(timing.pauseAfterTyping);
            composing = false;
            lastLookTime = Time.unscaledTime;   // daarna begint de auto-verberg-timer opnieuw
        }

        private void SetInput(string typed)
        {
            bool empty = string.IsNullOrEmpty(typed);
            if (inputPlaceholder != null) inputPlaceholder.SetActive(empty);
            if (inputText == null) return;
            inputText.spriteAsset = emojiSprites;
            inputText.text = empty ? string.Empty : EmojiText.Format(typed, emojiSprites) + "<color=#7FB4FF>|</color>";
        }

        private void StartTypingSound(AudioClip clip)
        {
            if (typingAudio == null || clip == null) return;
            typingAudio.clip = clip;
            typingAudio.loop = true;
            typingAudio.time = clip.length > 0.6f ? UnityEngine.Random.Range(0f, clip.length - 0.5f) : 0f;
            typingAudio.Play();
        }

        private void StopTypingSound()
        {
            if (typingAudio != null) typingAudio.Stop();
        }

        private void PlayClipCapped(AudioSource dedicated, AudioClip clip, float maxDuration, ref Coroutine routine, float volumeScale = 1f)
        {
            if (clip == null) return;
            var target = dedicated != null ? dedicated : audioSource;
            if (target == null) return;

            if (!baseVolumes.TryGetValue(target, out float baseVol))
            {
                baseVol = target.volume > 0.001f ? target.volume : 1f;
                baseVolumes[target] = baseVol;
            }

            if (dedicated == null && clip.length <= 0.6f)
            {
                target.PlayOneShot(clip, volumeScale);
                return;
            }

            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(PlayBurst(target, clip, maxDuration, baseVol, volumeScale));
        }

        private static IEnumerator PlayBurst(AudioSource src, AudioClip clip, float maxDuration, float baseVol, float volumeScale)
        {
            src.Stop();
            src.clip = clip;
            src.loop = false;
            src.time = 0f;
            float peakVol = baseVol * volumeScale;
            src.volume = 0f;
            src.Play();

            float dur = Mathf.Min(maxDuration, clip.length);
            const float fadeIn = 0.02f;
            float fadeOut = Mathf.Min(0.12f, dur * 0.45f);
            float elapsed = 0f;

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float inFactor = Mathf.Clamp01(elapsed / fadeIn);
                float outFactor = fadeOut > 0f ? Mathf.Clamp01((dur - elapsed) / fadeOut) : 1f;
                src.volume = peakVol * Mathf.Min(inFactor, outFactor);
                yield return null;
            }
            src.Stop();
            src.volume = baseVol;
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
            if (emptyState == null) return;
            bool dots = typingIndicator != null && typingIndicator.activeSelf;
            emptyState.SetActive(bubbles.Count == 0 && !dots);
        }
    }
}
