using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRSchool.Notifications
{
    /// <summary>
    /// De Send-knop op het gsm-scherm, voor het bericht dat de speler zelf verstuurt.
    /// 3D-collider + XRSimpleInteractable (geen UI-invoer nodig). Indrukken kan met de rechterhand:
    /// aanraken, of aanwijzen en trigger of grip. In de Editor ook met de Enter-toets.
    /// De knop is alleen actief terwijl er op de speler gewacht wordt; dat wachten heeft geen tijdslimiet.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class GsmSendButton : MonoBehaviour
    {
        [SerializeField] private Image background;
        [Tooltip("Uitleg die alleen zichtbaar is terwijl de knop op de speler wacht.")]
        [SerializeField] private GameObject hint;
        [SerializeField] private Color idleColor = new Color(0.25f, 0.29f, 0.36f, 1f);
        [SerializeField] private Color activeColor = new Color(0.16f, 0.55f, 0.98f, 1f);
        [Tooltip("Zo lang na het verschijnen telt een druk nog niet (tegen per ongeluk versturen).")]
        [SerializeField] private float armSeconds = 0.8f;
        [Tooltip("Aanraken: binnen deze afstand (m) tot de knop telt als drukken.")]
        [SerializeField] private float touchDistance = 0.012f;

        private XRSimpleInteractable interactable;
        private BoxCollider box;
        private InputAction triggerAction;
        private InputAction editorAction;
        private Transform rightHand;
        private Vector3 baseScale;
        private bool waiting;
        private bool pressed;
        private bool wasTouching;
        private float armedAt;

        /// <summary>Waar terwijl de speler op Send moet drukken.</summary>
        public bool IsWaiting => waiting;

        private void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            box = GetComponent<BoxCollider>();
            baseScale = transform.localScale;

            triggerAction = new InputAction("GsmSendTrigger", InputActionType.Button);
            triggerAction.AddBinding("<XRController>{RightHand}/triggerPressed");
            triggerAction.performed += _ => { if (IsPointedAt()) Press(); };

            editorAction = new InputAction("GsmSendEditor", InputActionType.Button);
            editorAction.AddBinding("<Keyboard>/enter");
            editorAction.performed += _ => Press();

            SetActiveState(false);
        }

        private void OnEnable()
        {
            interactable.selectEntered.AddListener(OnSelected);
        }

        private void OnDisable()
        {
            interactable.selectEntered.RemoveListener(OnSelected);
        }

        private void OnDestroy()
        {
            triggerAction?.Dispose();
            editorAction?.Dispose();
        }

        /// <summary>Activeert de knop en wacht tot de speler drukt.</summary>
        public IEnumerator WaitForPressRoutine()
        {
            pressed = false;
            waiting = true;
            wasTouching = true;   // een hand die er al is, moet eerst weg
            armedAt = Time.unscaledTime + armSeconds;
            SetActiveState(true);
            while (!pressed)
                yield return null;
            waiting = false;
            SetActiveState(false);
        }

        /// <summary>Korte oplichting als de jongen zelf verstuurt.</summary>
        public IEnumerator FlashRoutine()
        {
            if (background != null) background.color = activeColor;
            yield return new WaitForSeconds(0.3f);
            if (background != null && !waiting) background.color = idleColor;
        }

        /// <summary>Drukt op de knop; telt alleen terwijl er op de speler gewacht wordt.</summary>
        public void Press()
        {
            if (waiting && Time.unscaledTime >= armedAt)
                pressed = true;
        }

        private void Update()
        {
            if (!waiting) return;

            transform.localScale = baseScale * (1f + 0.07f * Mathf.Sin(Time.unscaledTime * 4f));

            Transform hand = GetRightHand();
            if (hand == null) return;
            bool touching = Vector3.Distance(box.ClosestPoint(hand.position), hand.position) <= touchDistance;
            if (touching && !wasTouching)
                Press();
            wasTouching = touching;
        }

        private void OnSelected(SelectEnterEventArgs args)
        {
            if (args.interactorObject.handedness != InteractorHandedness.Left)
                Press();
        }

        private bool IsPointedAt()
        {
            foreach (var interactor in interactable.interactorsHovering)
                if (interactor.handedness != InteractorHandedness.Left)
                    return true;
            return false;
        }

        // Raakpunt van de rechterhand: de poke-interactor, anders de rechter controller.
        private Transform GetRightHand()
        {
            if (rightHand != null && rightHand.gameObject.activeInHierarchy) return rightHand;
            Camera cam = Camera.main;
            if (cam == null) return null;
            Transform rig = cam.transform.root;
            foreach (var poke in rig.GetComponentsInChildren<XRPokeInteractor>())
            {
                if (poke.handedness != InteractorHandedness.Right) continue;
                rightHand = poke.attachTransform != null ? poke.attachTransform : poke.transform;
                return rightHand;
            }
            foreach (var t in rig.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (!n.Contains("right") || !n.Contains("controller")) continue;
                if (n.Contains("model") || n.Contains("visual") || n.Contains("teleport")) continue;
                rightHand = t;
                return t;
            }
            return null;
        }

        private void SetActiveState(bool active)
        {
            if (interactable != null) interactable.enabled = active;
            if (box != null) box.enabled = active;
            if (background != null) background.color = active ? activeColor : idleColor;
            if (hint != null)
            {
                hint.SetActive(active);
                if (active) hint.transform.SetAsLastSibling();   // onder het nieuwste bericht
            }
            if (!active) transform.localScale = baseScale;

            if (active)
            {
                triggerAction.Enable();
                if (Application.isEditor) editorAction.Enable();
            }
            else
            {
                triggerAction?.Disable();
                editorAction?.Disable();
            }
        }
    }
}
