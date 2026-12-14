using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSchool.Gameplay
{
    /// <summary>
    /// Knop op het menu- en eindscherm (StoryFlow). Een BoxCollider + XRSimpleInteractable, geen UI-invoermodule nodig.
    /// Indrukken: aanwijzen en grip (select) of trigger, met elke hand. In de Editor ook met een toets.
    /// De eerste armSeconds na het verschijnen telt een druk niet (tegen per ongeluk drukken).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class StoryButton : MonoBehaviour
    {
        static readonly Color Idle = new(0.2f, 0.22f, 0.26f, 1f);
        static readonly Color Hover = new(0.16f, 0.55f, 0.98f, 1f);

        const float ArmSeconds = 1f;

        Image background;
        XRSimpleInteractable interactable;
        InputAction triggerAction;
        InputAction editorAction;
        float armedAt;

        public event Action Pressed;

        /// <summary>Zet de knop op: achtergrond, collider zo groot als de rect, interactable en invoer.</summary>
        public void Setup(Image image, Key editorKey)
        {
            background = image;
            var size = ((RectTransform)transform).sizeDelta;
            var box = GetComponent<BoxCollider>();
            box.size = new Vector3(size.x, size.y, 20f);
            // Na de collider: de interactable zoekt zijn colliders in Awake.
            interactable = gameObject.AddComponent<XRSimpleInteractable>();
            interactable.selectEntered.AddListener(_ => Press());

            triggerAction = new InputAction("StoryButtonTrigger", InputActionType.Button);
            triggerAction.AddBinding("<XRController>/triggerPressed");
            triggerAction.performed += _ => { if (interactable.isHovered) Press(); };
            triggerAction.Enable();

            if (Application.isEditor && editorKey != Key.None)
            {
                editorAction = new InputAction("StoryButtonEditor", InputActionType.Button);
                editorAction.AddBinding("<Keyboard>/" + editorKey.ToString().ToLowerInvariant());
                editorAction.performed += _ => Press();
                editorAction.Enable();
            }

            armedAt = Time.unscaledTime + ArmSeconds;
        }

        void Press()
        {
            if (Time.unscaledTime < armedAt || !isActiveAndEnabled)
                return;
            armedAt = float.MaxValue;   // één keer
            Pressed?.Invoke();
        }

        void Update()
        {
            if (background != null)
                background.color = interactable != null && interactable.isHovered ? Hover : Idle;
        }

        void OnDestroy()
        {
            triggerAction?.Dispose();
            editorAction?.Dispose();
        }
    }
}
