using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Drukknop/kraan/dispenser: bij select beweegt de knop even in, klinkt een klik met haptiek en speelt een
    /// ParticleSystem (water, lucht, zeep). Met effectSeconds = 0 schakelt de interactie het effect aan/uit (kraan).
    /// </summary>
    public class ButtonFx : MonoBehaviour
    {
        [Tooltip("Het bewegende onderdeel (child); leeg = alleen effect.")]
        [SerializeField] Transform button;
        [Tooltip("Verplaatsing in lokale ruimte van de knop bij indrukken.")]
        [SerializeField] Vector3 pressOffset = new Vector3(0f, 0f, -0.008f);
        [SerializeField] ParticleSystem effect;
        [Tooltip("Hoelang het effect speelt (s). 0 = aan/uit schakelen.")]
        [SerializeField] float effectSeconds = 1f;
        [SerializeField] float cooldown = 0.3f;
        [SerializeField] UnityEvent pressed;

        public UnityEvent Pressed => pressed;

        XRBaseInteractable[] interactables;
        Vector3 restPosition;
        float readyAt;
        Coroutine stopRoutine;

        public void Setup(Transform button, Vector3 pressOffset, ParticleSystem effect, float effectSeconds)
        {
            this.button = button;
            this.pressOffset = pressOffset;
            this.effect = effect;
            this.effectSeconds = effectSeconds;
        }

        void Awake()
        {
            if (button != null)
                restPosition = button.localPosition;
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
            if (Time.time < readyAt)
                return;
            readyAt = Time.time + cooldown;
            InteractionFeedback.Feedback(args, transform.position);
            if (button != null)
                StartCoroutine(Press());
            PlayEffect();
            pressed.Invoke();
        }

        IEnumerator Press()
        {
            button.localPosition = restPosition + pressOffset;
            yield return new WaitForSeconds(0.15f);
            button.localPosition = restPosition;
        }

        void PlayEffect()
        {
            if (effect == null)
                return;
            if (effectSeconds <= 0f)
            {
                if (effect.isPlaying) effect.Stop(); else effect.Play();
                return;
            }
            effect.Play();
            if (stopRoutine != null)
                StopCoroutine(stopRoutine);
            stopRoutine = StartCoroutine(StopAfter(effectSeconds));
        }

        IEnumerator StopAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            effect.Stop();
        }
    }
}
