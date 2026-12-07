using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Draait een deur rond zijn pivot (het scharnier) open of dicht.
    /// Elke XR-interactable in de deur (klink, paniekbalk, het blad zelf) schakelt de deur bij select.
    /// </summary>
    public class SwingDoor : MonoBehaviour
    {
        [Tooltip("Openingshoek in graden rond de lokale Y-as. Negatief = andere kant op.")]
        [SerializeField] float openAngle = 95f;
        [Tooltip("Draaisnelheid in graden per seconde.")]
        [SerializeField] float speed = 160f;
        [SerializeField] bool startOpen;

        [Header("Audio")]
        [SerializeField] AudioClip closeClip;
        [SerializeField] AudioClip lockClip;
        [SerializeField, Range(0f, 1f)] float closeVolume = 0.6f;
        [SerializeField] float closePitch = 1f;
        [SerializeField, Min(0f)] float lockDelay = 0.25f;
        [SerializeField] AudioMixerGroup outputGroup;

        public event System.Action<SwingDoor> Closed;

        Quaternion closedRotation;
        float current;
        float target;
        XRBaseInteractable[] interactables;
        AudioSource doorAudio;

        public bool IsOpen => !Mathf.Approximately(target, 0f);

        void Awake()
        {
            closedRotation = transform.localRotation;
            current = target = startOpen ? openAngle : 0f;
            Apply();
        }

        void OnEnable()
        {
            interactables = GetComponentsInChildren<XRBaseInteractable>();
            foreach (var interactable in interactables)
                interactable.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            foreach (var interactable in interactables)
                interactable.selectEntered.RemoveListener(OnSelectEntered);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            Toggle();
            InteractionFeedback.Haptic(args);
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open) => target = open ? openAngle : 0f;

        public void PlaySlamAndLock(AudioClip slam, AudioClip lockSfx, float volume = 0.75f, float pitch = 1f, AudioMixerGroup group = null)
        {
            var src = EnsureAudioSource(group != null ? group : outputGroup);
            if (slam != null)
            {
                src.pitch = pitch;
                src.PlayOneShot(slam, volume);
            }
            if (lockSfx != null)
                StartCoroutine(PlayDelayedLock(src, lockSfx, lockDelay, volume * 0.8f));
        }

        void Update()
        {
            if (Mathf.Approximately(current, target))
                return;
            bool wasOpen = Mathf.Abs(current) > 0.5f;
            current = Mathf.MoveTowards(current, target, speed * Time.deltaTime);
            Apply();

            if (wasOpen && Mathf.Approximately(current, 0f) && Mathf.Approximately(target, 0f))
            {
                if (closeClip != null || lockClip != null)
                {
                    var src = EnsureAudioSource(outputGroup);
                    if (closeClip != null)
                    {
                        src.pitch = closePitch;
                        src.PlayOneShot(closeClip, closeVolume);
                    }
                    if (lockClip != null)
                        StartCoroutine(PlayDelayedLock(src, lockClip, lockDelay, closeVolume * 0.8f));
                }
                Closed?.Invoke(this);
            }
        }

        AudioSource EnsureAudioSource(AudioMixerGroup group)
        {
            if (doorAudio == null)
            {
                doorAudio = GetComponent<AudioSource>();
                if (doorAudio == null)
                    doorAudio = gameObject.AddComponent<AudioSource>();
                doorAudio.playOnAwake = false;
                doorAudio.loop = false;
                doorAudio.spatialBlend = 1f;
                doorAudio.rolloffMode = AudioRolloffMode.Linear;
                doorAudio.minDistance = 1f;
                doorAudio.maxDistance = 10f;
                doorAudio.dopplerLevel = 0f;
            }
            if (group != null)
                doorAudio.outputAudioMixerGroup = group;
            return doorAudio;
        }

        static IEnumerator PlayDelayedLock(AudioSource src, AudioClip lockSfx, float delay, float volume)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);
            if (src != null && lockSfx != null)
                src.PlayOneShot(lockSfx, volume);
        }

        void Apply() => transform.localRotation = closedRotation * Quaternion.Euler(0f, current, 0f);
    }
}
