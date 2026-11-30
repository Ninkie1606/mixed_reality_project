using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace VRSchool.Notifications
{
    /// <summary>
    /// Centrale beheerder voor de berichten en gedachten.
    /// Beheert een wachtrij zodat alles rustig achter elkaar gebeurt: berichten van anderen (banner + bubbel,
    /// met drie puntjes als de ander binnen een gesprek verder typt), antwoorden en gewiste teksten van de jongen
    /// (zichtbaar typen op de gsm) en gedachten (zwevende ondertitel).
    /// Biedt tevens een statische hulpmethode: NotificationManager.Show(data).
    /// </summary>
    public class NotificationManager : MonoBehaviour
    {
        public static NotificationManager Instance { get; private set; }

        [Header("Weergave Component")]
        [Tooltip("Referentie naar de NotificationHUDView.")]
        [SerializeField] private NotificationHUDView hudView;
        [Tooltip("Voor de chat, het typen en de drie puntjes.")]
        [SerializeField] private GsmToggleController gsm;
        [Tooltip("Voor de gedachten.")]
        [SerializeField] private ThoughtSubtitleView subtitle;

        [Header("Tempo")]
        [SerializeField] private ConversationTiming timing = new ConversationTiming();

        [Header("Editor Testen")]
        [Tooltip("Optionele test-notificatie voor snelle controle in de Editor via de Inspector context menu.")]
        [SerializeField] private NotificationData testNotification;

        /// <summary>Wordt afgevuurd zodra een bericht van iemand anders binnenkomt (o.a. voor het GSM-logboek).</summary>
        public static event System.Action<NotificationData> NotificationShown;

        private readonly Queue<NotificationData> queue = new Queue<NotificationData>();
        private bool isDisplaying = false;
        private string lastContact;   // met wie het laatste gsm-bericht was

        public ConversationTiming Timing => timing;

        /// <summary>Waar zolang er nog iets in de wachtrij staat of getoond wordt.</summary>
        public bool IsBusy => isDisplaying || queue.Count > 0;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (hudView == null) hudView = GetComponentInChildren<NotificationHUDView>(true);
            if (gsm == null) gsm = GetComponentInChildren<GsmToggleController>(true);
            if (subtitle == null) subtitle = GetComponentInChildren<ThoughtSubtitleView>(true);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Statische hulpmethode om overal vanuit code of triggers een notificatie te tonen.
        /// Voorbeeld: NotificationManager.Show(mijnSmsData);
        /// </summary>
        public static void Show(NotificationData data)
        {
            if (Instance != null)
            {
                Instance.EnqueueNotification(data);
            }
            else
            {
                Debug.LogWarning("[NotificationManager] Geen actieve NotificationManager in de scene gevonden!");
            }
        }

        /// <summary>
        /// Plaatst een notificatie in de wachtrij.
        /// </summary>
        public void EnqueueNotification(NotificationData data)
        {
            if (data == null) return;

            queue.Enqueue(data);

            if (!isDisplaying)
            {
                StartCoroutine(ProcessQueueRoutine());
            }
        }

        private IEnumerator ProcessQueueRoutine()
        {
            isDisplaying = true;

            while (queue.Count > 0)
            {
                NotificationData current = queue.Dequeue();

                if (current.pauseBefore > 0f)
                {
                    yield return new WaitForSeconds(current.pauseBefore);
                }

                switch (current.kind)
                {
                    case MessageKind.Thought:
                        yield return ThoughtRoutine(current);
                        break;
                    case MessageKind.Reply:
                    case MessageKind.Deleted:
                        yield return ComposeRoutine(current);
                        break;
                    default:
                        yield return IncomingRoutine(current);
                        break;
                }

                // Rustpauze tussen twee teksten
                if (queue.Count > 0)
                {
                    yield return new WaitForSeconds(timing.gapBetweenMessages);
                }
            }

            isDisplaying = false;
        }

        private IEnumerator IncomingRoutine(NotificationData data)
        {
            // Loopt het gesprek met deze persoon al, dan zie je eerst dat de ander typt.
            if (gsm != null && lastContact == data.Contact)
            {
                yield return gsm.TypingDotsRoutine(data.sender, data.senderColor, timing.DotsSeconds(data.message));
            }

            lastContact = data.Contact;
            NotificationShown?.Invoke(data);

            float hold = Mathf.Max(data.displayDuration, timing.ReadSeconds(data.message));
            if (hudView != null)
            {
                yield return hudView.DisplayNotificationRoutine(data, hold);
            }
            else
            {
                Debug.Log($"[Notification SMS] {data.sender}: {data.message}");
                yield return new WaitForSeconds(hold);
            }
        }

        private IEnumerator ComposeRoutine(NotificationData data)
        {
            lastContact = data.Contact;
            if (gsm != null)
            {
                yield return gsm.ComposeRoutine(data, timing);
            }
            else
            {
                Debug.Log($"[Notification SMS] ({data.kind} aan {data.Contact}) {data.message}");
                yield return new WaitForSeconds(timing.ReadSeconds(data.message));
            }
        }

        private IEnumerator ThoughtRoutine(NotificationData data)
        {
            if (subtitle != null)
            {
                yield return subtitle.ShowRoutine(data.message, timing.ReadSeconds(data.message));
            }
            else
            {
                Debug.Log($"[Gedachte] {data.message}");
                yield return new WaitForSeconds(timing.ReadSeconds(data.message));
            }
        }

        [ContextMenu("Test Notificatie Afspelen")]
        public void TestNotificationInEditor()
        {
            if (testNotification != null)
            {
                EnqueueNotification(testNotification);
            }
            else
            {
                var dummy = ScriptableObject.CreateInstance<NotificationData>();
                dummy.sender = "Mom";
                dummy.message = "Don't forget your lunch! Good luck today.";
                dummy.displayDuration = 3.5f;
                EnqueueNotification(dummy);
            }
        }
    }
}
