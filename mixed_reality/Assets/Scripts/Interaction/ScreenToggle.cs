using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Zet een scherm (monitor, smartboard, infoscherm) aan of uit door de emissie van de M_Screen-materialen te
    /// schakelen. Gebruikt materiaalinstanties, dus het prefab zelf blijft ongewijzigd.
    /// </summary>
    public class ScreenToggle : MonoBehaviour
    {
        [SerializeField] Color onColor = new Color(0.35f, 0.55f, 0.9f);
        [SerializeField] float onIntensity = 1.2f;
        [SerializeField] bool startOn;

        readonly List<Material> screens = new();
        XRBaseInteractable[] interactables;
        bool on;

        void Awake()
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
                foreach (var m in r.materials)       // instanties
                    if (m.name.StartsWith("M_Screen"))
                        screens.Add(m);
            Apply(startOn);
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
            Apply(!on);
            InteractionFeedback.Feedback(args, transform.position);
        }

        public void Apply(bool value)
        {
            on = value;
            foreach (var m in screens)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", on ? onColor * onIntensity : Color.black);
            }
        }
    }
}
