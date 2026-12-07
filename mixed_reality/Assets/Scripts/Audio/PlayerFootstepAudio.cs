using UnityEngine;
using VRSchool.Visual;

namespace VRSchool.Audio
{
    /// <summary>
    /// Stuurt 2D voetstappen en subtiel stofgeritsel op basis van de horizontale beweging en hoofddraaiing
    /// van de VR-camera. Negeert teleports en de zwarte intro.
    /// </summary>
    public class PlayerFootstepAudio : MonoBehaviour
    {
        [Header("AudioSources (2D, Inner)")]
        [SerializeField] private AudioSource footstepsSource;
        [SerializeField] private AudioSource fabricRustleSource;

        [Header("Drempels en volumes")]
        [SerializeField] private float moveSpeedThreshold = 0.15f;
        [SerializeField] private float headTurnThresholdDegPerSec = 35f;
        [SerializeField] private float teleportDistanceThreshold = 1.5f;
        [SerializeField, Range(0f, 1f)] private float footstepBaseVolume = 0.40f;
        [SerializeField, Range(0f, 1f)] private float rustleBaseVolume = 0.14f;
        [SerializeField] private float fadeSpeed = 6f;

        private Camera cam;
        private Vector3 lastPosition;
        private Quaternion lastRotation;
        private bool hasPose;
        private bool introActive = true;
        private float sceneFootstepMultiplier = 0.5f;

        public void SetSceneFootstepMultiplier(float multiplier)
        {
            sceneFootstepMultiplier = Mathf.Max(0f, multiplier);
        }

        private void Awake()
        {
            PrepareLoopSource(footstepsSource);
            PrepareLoopSource(fabricRustleSource);
        }

        private void Update()
        {
            if (cam == null || !cam.isActiveAndEnabled)
            {
                cam = Camera.main;
                hasPose = false;
            }
            if (cam == null) return;

            if (introActive)
            {
                if (FindAnyObjectByType<WakeUpIntro>() != null)
                {
                    SyncPose();
                    FadeSource(footstepsSource, 0f);
                    FadeSource(fabricRustleSource, 0f);
                    return;
                }
                introActive = false;
            }

            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            if (!hasPose)
            {
                SyncPose();
                return;
            }

            Vector3 currentPos = cam.transform.position;
            Quaternion currentRot = cam.transform.rotation;

            Vector3 delta = currentPos - lastPosition;
            delta.y = 0f;
            float distXZ = delta.magnitude;

            if (distXZ > teleportDistanceThreshold)
            {
                SyncPose();
                FadeSource(footstepsSource, 0f);
                FadeSource(fabricRustleSource, 0f);
                return;
            }

            float speedXZ = distXZ / dt;
            float angularSpeed = Quaternion.Angle(lastRotation, currentRot) / dt;
            bool isWalking = speedXZ > moveSpeedThreshold;
            bool isMovingOrTurning = isWalking || angularSpeed > headTurnThresholdDegPerSec;

            lastPosition = currentPos;
            lastRotation = currentRot;

            float stepTarget = isWalking ? footstepBaseVolume * sceneFootstepMultiplier : 0f;
            float rustleTarget = isMovingOrTurning ? rustleBaseVolume : 0f;

            FadeSource(footstepsSource, stepTarget);
            FadeSource(fabricRustleSource, rustleTarget);
        }

        private void SyncPose()
        {
            if (cam == null) return;
            lastPosition = cam.transform.position;
            lastRotation = cam.transform.rotation;
            hasPose = true;
        }

        private void FadeSource(AudioSource src, float targetVolume)
        {
            if (src == null || src.clip == null) return;

            if (targetVolume > 0.001f && !src.isPlaying)
            {
                if (src.clip.length > 0.5f)
                    src.time = Random.Range(0f, src.clip.length - 0.4f);
                src.Play();
            }

            src.volume = Mathf.MoveTowards(src.volume, targetVolume, fadeSpeed * Time.deltaTime);

            if (targetVolume <= 0.0001f && src.volume <= 0.0005f && src.isPlaying)
                src.Pause();
        }

        private static void PrepareLoopSource(AudioSource src)
        {
            if (src == null) return;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
        }
    }
}
