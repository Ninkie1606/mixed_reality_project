using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VRSchool.Notifications;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Boek in de bibliotheek: bij de eerste keer oppakken hoor je een bladzijde omslaan en verschijnt een
    /// gedachte van de jongen (via de bestaande NotificationManager, soort Thought). Eenmalig per boek, met een
    /// korte cooldown voor alle boeken samen zodat meerdere boeken niet na elkaar spammen.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class LibraryBookThought : MonoBehaviour
    {
        const float PageVolume = 0.6f;

        // Gedeeld over alle boeken
        static float nextAllowedTime;

        [TextArea(2, 4)]
        [SerializeField] string thought = "";
        [SerializeField] AudioClip pageClip;
        [SerializeField] AudioMixerGroup outputGroup;
        [SerializeField] bool oneShot = true;
        [SerializeField] float cooldownSeconds = 6f;

        XRGrabInteractable grab;
        AudioSource source;
        NotificationData data;   // één runtime-instantie per boek, hergebruikt (staat mogelijk nog in de wachtrij van de manager)
        bool done;

        // Statics blijven bestaan bij uitgeschakelde domain reload
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => nextAllowedTime = 0f;

        /// <summary>Instellen vanuit een editor-builder, zonder SerializedObject.</summary>
        public void Configure(string thought, AudioClip pageClip, AudioMixerGroup group)
        {
            this.thought = thought;
            this.pageClip = pageClip;
            outputGroup = group;
        }

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
        }

        void OnEnable()
        {
            grab.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            grab.selectEntered.RemoveListener(OnSelectEntered);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (oneShot && done) return;
            if (Time.time < nextAllowedTime) return;

            done = true;
            nextAllowedTime = Time.time + cooldownSeconds;

            PlayPage();
            ShowThought();
        }

        void PlayPage()
        {
            if (pageClip == null) return;

            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;   // 3D bij het boek
                source.volume = PageVolume;
            }
            source.outputAudioMixerGroup = outputGroup;   // null = standaard uitvoer
            source.PlayOneShot(pageClip);
        }

        void ShowThought()
        {
            if (string.IsNullOrWhiteSpace(thought)) return;

            if (data == null)
            {
                data = ScriptableObject.CreateInstance<NotificationData>();
                data.name = $"LibraryThought_{name}";
                data.kind = MessageKind.Thought;
            }
            data.message = thought;
            NotificationManager.Show(data);
        }
    }
}
