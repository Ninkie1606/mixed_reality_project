using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Lichtschakelaar: schakelt alle LightFixtures in de buurt (zelfde ruimte) aan of uit.
    /// Zoekt vanaf de ouder omhoog tot er lampen binnen 'radius' meter gevonden worden, zodat de builders geen
    /// koppeling hoeven te leggen.
    /// </summary>
    public class LightSwitch : MonoBehaviour
    {
        [Tooltip("Maximale afstand (m) tussen schakelaar en lamp.")]
        [SerializeField] float radius = 12f;

        readonly List<LightFixture> fixtures = new();
        XRBaseInteractable[] interactables;
        bool on = true;

        void Start()
        {
            for (var root = transform.parent; root != null && fixtures.Count == 0; root = root.parent)
            {
                foreach (var f in root.GetComponentsInChildren<LightFixture>())
                    if (Vector3.Distance(f.transform.position, transform.position) <= radius)
                        fixtures.Add(f);
            }
            if (fixtures.Count > 0)
                on = fixtures[0].IsOn;
        }

        void OnEnable()
        {
            interactables = GetComponentsInChildren<XRBaseInteractable>();
            foreach (var i in interactables)
                i.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            foreach (var i in interactables)
                i.selectEntered.RemoveListener(OnSelectEntered);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            Toggle();
            InteractionFeedback.Feedback(args, transform.position);
        }

        public void Toggle() => SetOn(!on);

        public void SetOn(bool value)
        {
            on = value;
            foreach (var f in fixtures)
                if (f != null)
                    f.SetOn(on);
        }
    }
}
