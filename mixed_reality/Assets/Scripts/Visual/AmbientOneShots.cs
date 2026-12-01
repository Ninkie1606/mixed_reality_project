using UnityEngine;

namespace VRSchool.Visual
{
    /// <summary>
    /// Speelt met willekeurige tussenpozen een korte geluidsclip af op een willekeurige plek uit een lijst
    /// (bv. een stoel die over de vloer schraapt ergens in de refter). Eén 3D-AudioSource die telkens verhuist.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AmbientOneShots : MonoBehaviour
    {
        [SerializeField] AudioClip[] clips;
        [Tooltip("Mogelijke plekken; leeg = op dit object zelf.")]
        [SerializeField] Transform[] spots;
        [Tooltip("Seconden tussen twee geluiden (min, max).")]
        [SerializeField] Vector2 interval = new(6f, 18f);
        [SerializeField] Vector2 volume = new(0.25f, 0.55f);
        [SerializeField] Vector2 pitch = new(0.9f, 1.1f);

        AudioSource source;
        float next;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            next = Time.time + Random.Range(interval.x, interval.y);
        }

        void Update()
        {
            if (Time.time < next || clips == null || clips.Length == 0)
                return;
            next = Time.time + Random.Range(interval.x, interval.y);

            if (spots != null && spots.Length > 0)
            {
                var spot = spots[Random.Range(0, spots.Length)];
                if (spot != null)
                    transform.position = spot.position;
            }
            source.pitch = Random.Range(pitch.x, pitch.y);
            source.PlayOneShot(clips[Random.Range(0, clips.Length)], Random.Range(volume.x, volume.y));
        }
    }
}
