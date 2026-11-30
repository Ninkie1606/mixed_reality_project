using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Projectiescherm: het doek (child "_Cloth", pivot bovenaan) rolt op of af door de lokale Y-schaal te veranderen.
    /// Elke XR-interactable in het scherm schakelt tussen op en af.
    /// </summary>
    public class ProjectorScreenPull : MonoBehaviour
    {
        [SerializeField] float rolledScale = 0.04f;
        [SerializeField] float speed = 1.2f;
        [SerializeField] bool startRolled;

        Transform cloth;
        Vector3 fullScale;
        float current;      // 1 = volledig uitgerold
        float target;
        XRBaseInteractable[] interactables;

        void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>())
                if (t.name.EndsWith("_Cloth"))
                    cloth = t;
            if (cloth == null)
            {
                enabled = false;
                return;
            }
            fullScale = cloth.localScale;
            current = target = startRolled ? 0f : 1f;
            Apply();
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
            target = Mathf.Approximately(target, 1f) ? 0f : 1f;
            InteractionFeedback.Feedback(args, transform.position);
        }

        void Update()
        {
            if (Mathf.Approximately(current, target))
                return;
            current = Mathf.MoveTowards(current, target, speed * Time.deltaTime);
            Apply();
        }

        void Apply()
        {
            var s = fullScale;
            s.y = Mathf.Lerp(fullScale.y * rolledScale, fullScale.y, current);
            cloth.localScale = s;
        }
    }
}
