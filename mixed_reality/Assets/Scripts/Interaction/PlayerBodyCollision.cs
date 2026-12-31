using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Zorgt dat de speler niet door objecten kan lopen. De CharacterController van de XR Origin houdt alleen het
    /// lopen met de joystick tegen; echt rondstappen (of de XR Device Simulator) verplaatst enkel het hoofd en ging
    /// overal doorheen. Dit script veegt die hoofdbeweging na en schuift de XR Origin terug als er iets in de weg staat.
    /// Met de joystick klim je nergens op (geen trappen in de school: alleen drempels) en duw je losse voorwerpen
    /// (stoelen, vuilbakken) weg als je ertegen loopt, in plaats van erop te klimmen.
    /// Wordt vanzelf op elke XR Origin gezet, dus er is geen aanpassing in de scenes nodig.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class PlayerBodyCollision : MonoBehaviour
    {
        const float BodyRadius = 0.15f;       // iets smaller dan de CharacterController, zodat ze elkaar niet tegenwerken
        const float ControllerRadius = 0.2f;
        const float StepHeight = 0.1f;        // drempels wel; vuilbakken en banken niet (geen trappen in de school)
        const float SkinWidth = 0.03f;        // ~10 % van de straal (Unity-richtlijn); groter laat de capsule over randen rijden
        const float PushSpeed = 0.9f;         // m/s waarmee je een los voorwerp van 1 kg wegduwt (zwaarder = trager)
        const float KneeHeight = 0.35f;       // lagere dingen houden het lichaam niet tegen
        const float Margin = 0.01f;
        const float MaxStepPerFrame = 0.5f;   // groter is geen stap maar een sprong in de tracking (hercentreren)

        static readonly RaycastHit[] Hits = new RaycastHit[32];

        XROrigin rig;
        Vector3 lastHead;                     // hoofdpositie in de ruimte van de XR Origin
        bool tracking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // Ook na het herladen van de scene (Play again, Restart): dan is er een nieuwe XR Origin.
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => Install();

        static void Install()
        {
            foreach (var origin in FindObjectsByType<XROrigin>(FindObjectsInactive.Include))
                if (origin.GetComponent<PlayerBodyCollision>() == null)
                    origin.gameObject.AddComponent<PlayerBodyCollision>();
        }

        void Start()
        {
            rig = GetComponent<XROrigin>();
            if (TryGetComponent(out CharacterController controller))
            {
                controller.radius = ControllerRadius;
                controller.stepOffset = StepHeight;
                controller.skinWidth = SkinWidth;
            }
        }

        void OnEnable() => tracking = false;

        /// <summary>Losse voorwerpen wegduwen als je er met de joystick tegen loopt (zoals Unity's eigen voorbeeld).</summary>
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var body = hit.rigidbody;
            if (body == null || body.isKinematic || hit.moveDirection.y < -0.3f || IsOwn(hit.collider))
                return;
            var push = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            if (push.sqrMagnitude < 1e-4f)
                return;
            var speed = PushSpeed / Mathf.Sqrt(Mathf.Max(body.mass, 0.1f));
            var velocity = body.linearVelocity;
            var target = push.normalized * speed;
            if (Vector3.Dot(velocity, push.normalized) < speed)
                body.linearVelocity = new Vector3(target.x, velocity.y, target.z);
            // Schuiven, niet omkiepen: de wrijving aan de poten zou een stoel kantelen terwijl je hem duwt.
            body.angularVelocity = new Vector3(0f, body.angularVelocity.y, 0f);
        }

        void LateUpdate()
        {
            if (rig == null || rig.Camera == null)
                return;

            var origin = rig.Origin.transform;
            var head = rig.Camera.transform.position;
            var localHead = origin.InverseTransformPoint(head);

            // Alleen de beweging binnen de XR Origin: joystick, draaien en teleport verplaatsen de Origin zelf.
            var step = origin.TransformVector(localHead - lastHead);
            step.y = 0f;
            var wasTracking = tracking;
            lastHead = localHead;
            tracking = true;

            if (!wasTracking || step.sqrMagnitude > MaxStepPerFrame * MaxStepPerFrame)
                return;

            var allowed = Sweep(head - step, step, origin.position.y);
            origin.position += allowed - step;
        }

        /// <summary>Hoe ver het lichaam vanaf 'from' echt kan bewegen; langs een obstakel schuift het door.</summary>
        Vector3 Sweep(Vector3 from, Vector3 step, float floor)
        {
            var moved = Vector3.zero;
            for (var pass = 0; pass < 2 && step.sqrMagnitude > 1e-8f; pass++)
            {
                var direction = step.normalized;
                var distance = step.magnitude;
                if (!Cast(from + moved, direction, distance + Margin, floor, out var hit))
                    return moved + step;

                var free = Mathf.Clamp(hit.distance - Margin, 0f, distance);
                moved += direction * free;

                var normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                step = Vector3.ProjectOnPlane(direction * (distance - free), normal);
            }
            return moved;
        }

        bool Cast(Vector3 head, Vector3 direction, float distance, float floor, out RaycastHit closest)
        {
            var bottom = new Vector3(head.x, floor + KneeHeight + BodyRadius, head.z);
            var top = new Vector3(head.x, Mathf.Max(head.y, bottom.y), head.z);
            var count = Physics.CapsuleCastNonAlloc(bottom, top, BodyRadius, direction, Hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            closest = default;
            var found = false;
            for (var i = 0; i < count; i++)
            {
                var hit = Hits[i];
                // Afstand 0 = we zaten er al in (bv. bij het starten): dan moet je er nog uit kunnen.
                if (hit.distance <= 0f || (found && hit.distance >= closest.distance) || IsOwn(hit.collider))
                    continue;
                closest = hit;
                found = true;
            }
            return found;
        }

        /// <summary>Het eigen lichaam en alles wat je vasthoudt telt niet als obstakel.</summary>
        bool IsOwn(Collider other)
        {
            if (other.transform.IsChildOf(transform))
                return true;
            var grab = other.GetComponentInParent<XRGrabInteractable>();
            return grab != null && grab.isSelected;
        }
    }
}
