using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Deksel/klep dat om zijn lokale X-as open- of dichtklapt (toiletdeksel, uitgifteklep, laptopdeksel).
    /// Zit op het bewegende child zelf; een XR-interactable op dat child schakelt open/dicht.
    /// </summary>
    public class HingeLid : MonoBehaviour
    {
        [SerializeField] float openAngle = 100f;
        [SerializeField] float speed = 240f;
        [SerializeField] bool startOpen;
        [Tooltip("Optioneel: schakel via de activate (trigger) van deze interactable i.p.v. via select van het deksel zelf.")]
        [SerializeField] XRBaseInteractable activateSource;

        Quaternion closedRotation;
        float current;
        float target;
        XRBaseInteractable[] interactables;

        public bool IsOpen => !Mathf.Approximately(target, 0f);

        public void SetOpenAngle(float angle) => openAngle = angle;

        /// <summary>Het deksel reageert op de trigger van een vastgehouden object (bv. laptop) en kan open starten.</summary>
        public void UseActivate(XRBaseInteractable source, bool open)
        {
            activateSource = source;
            startOpen = open;
        }

        void Awake()
        {
            closedRotation = transform.localRotation;
            if (startOpen)
            {
                current = target = openAngle;
                transform.localRotation = closedRotation * Quaternion.AngleAxis(current, Vector3.right);
            }
        }

        void OnEnable()
        {
            if (activateSource != null)
            {
                activateSource.activated.AddListener(OnActivated);
                return;
            }
            interactables = GetComponentsInChildren<XRBaseInteractable>();
            foreach (var i in interactables)
                i.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            if (activateSource != null)
                activateSource.activated.RemoveListener(OnActivated);
            if (interactables == null)
                return;
            foreach (var i in interactables)
                i.selectEntered.RemoveListener(OnSelectEntered);
        }

        void OnActivated(ActivateEventArgs args)
        {
            Toggle();
            InteractionFeedback.Haptic(args.interactorObject as Component, 0.2f, 0.06f);
            InteractionFeedback.Click(transform.position, 0.3f);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            Toggle();
            InteractionFeedback.Feedback(args, transform.position);
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open) => target = open ? openAngle : 0f;

        void Update()
        {
            if (Mathf.Approximately(current, target))
                return;
            current = Mathf.MoveTowards(current, target, speed * Time.deltaTime);
            transform.localRotation = closedRotation * Quaternion.AngleAxis(current, Vector3.right);
        }
    }
}
