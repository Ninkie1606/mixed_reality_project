using UnityEngine;

namespace VRSchool.Notifications
{
    /// <summary>
    /// Zorgt dat het notificatie-canvas zachtjes (lazy follow) meebeweegt
    /// met het blikveld van de speler in VR. Voorkomt motion sickness door
    /// niet stijf vast te pinnen aan de camera, maar zacht te dempen (lerp/slerp).
    /// Het dempen gebeurt in de ruimte van de XR-rig (de ouder van de camera): lopen, draaien en teleporteren
    /// nemen het HUD dus meteen mee, alleen hoofdbewegingen worden zacht gevolgd. Wie in wereldruimte dempt,
    /// ziet het HUD tijdens het lopen voortdurend achterblijven en bij elke schommeling in de framerate
    /// heen en weer trillen.
    /// </summary>
    public class LazyFollowHUD : MonoBehaviour
    {
        [Header("Camera Referentie")]
        [Tooltip("Indien leeg wordt Camera.main automatisch gebruikt.")]
        [SerializeField] private Transform targetCamera;

        [Header("Positie in VR")]
        [Tooltip("Afstand in meters voor de camera (aanbevolen: 1.1m tot 1.4m)")]
        [SerializeField] private float distance = 1.25f;

        [Tooltip("Verticale verschuiving (negatief = iets onder de horizon, comfortabel in VR)")]
        [SerializeField] private float heightOffset = -0.22f;

        [Tooltip("Horizontale verschuiving (positief = subtiel rechts in het perifere zicht)")]
        [SerializeField] private float lateralOffset = 0.15f;

        [Header("Vloeiendheid")]
        [Tooltip("Volgsnelheid voor positie (hoger = responsiever)")]
        [SerializeField] private float followSpeed = 6f;

        [Tooltip("Draaisnelheid voor rotatie")]
        [SerializeField] private float rotationSpeed = 6f;

        // Pose van het HUD in de ruimte van de rig, zoals hij vorig frame stond.
        private Transform space;
        private Vector3 localPos;
        private Quaternion localRot;
        private bool hasLocal;

        private void Start()
        {
            ApplyReadingDistance();
            FindCameraIfNull();
            SnapToTarget();
        }

        // Zwevende tekst (de gedachte-ondertitel, de meldingen) op een rustige leesafstand: verder weg en evenredig
        // groter, zodat hij even groot in beeld blijft. De gsm (dicht bij de hand, < 0,8 m) blijft waar hij is.
        private void ApplyReadingDistance()
        {
            if (distance < 0.8f || distance >= VRSchool.UI.ReadingComfort.TextDistance)
                return;
            var factor = VRSchool.UI.ReadingComfort.TextDistance / distance;
            transform.localScale *= factor;
            heightOffset *= factor;
            lateralOffset *= factor;
            distance = VRSchool.UI.ReadingComfort.TextDistance;
        }

        // Iemand anders (bv. de gsm in de hand) kan het HUD verplaatst hebben terwijl dit script uit stond.
        private void OnEnable() => hasLocal = false;

        private void LateUpdate()
        {
            FindCameraIfNull();
            if (targetCamera == null) return;

            Transform rig = targetCamera.parent;
            if (rig != space) { space = rig; hasLocal = false; }
            if (!hasLocal) StoreLocal();

            // Waar het HUD vorig frame stond, maar meegenomen met de beweging van de rig.
            Vector3 pos = space != null ? space.TransformPoint(localPos) : localPos;
            Quaternion rot = space != null ? space.rotation * localRot : localRot;

            Vector3 targetPos = targetCamera.position
                              + (targetCamera.forward * distance)
                              + (targetCamera.up * heightOffset)
                              + (targetCamera.right * lateralOffset);

            // framerate-onafhankelijk dempen
            pos = Vector3.Lerp(pos, targetPos, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));

            Vector3 lookDir = pos - targetCamera.position;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(lookDir, targetCamera.up);
                rot = Quaternion.Slerp(rot, targetRot, 1f - Mathf.Exp(-rotationSpeed * Time.deltaTime));
            }

            transform.SetPositionAndRotation(pos, rot);
            StoreLocal();
        }

        private void StoreLocal()
        {
            localPos = space != null ? space.InverseTransformPoint(transform.position) : transform.position;
            localRot = space != null ? Quaternion.Inverse(space.rotation) * transform.rotation : transform.rotation;
            hasLocal = true;
        }

        /// <summary>
        /// Plaatst het HUD-element direct op de doelpositie voor de speler (zonder vlieganimatie).
        /// </summary>
        public void SnapToTarget()
        {
            FindCameraIfNull();
            if (targetCamera == null) return;

            transform.position = targetCamera.position
                               + (targetCamera.forward * distance)
                               + (targetCamera.up * heightOffset)
                               + (targetCamera.right * lateralOffset);

            Vector3 lookDir = transform.position - targetCamera.position;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir, targetCamera.up);
            }
            hasLocal = false;
        }

        private void FindCameraIfNull()
        {
            if (targetCamera == null && Camera.main != null)
            {
                targetCamera = Camera.main.transform;
            }
        }
    }
}
