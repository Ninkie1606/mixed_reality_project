using UnityEngine;

namespace VRSchool.Player
{
    /// <summary>
    /// Benen van het first-person lichaam met procedurele voetplaatsing (zoals gangbaar bij VR-lichamen):
    /// - elke voet staat vast op de vloer tot hij te ver van zijn plek onder het lichaam staat of te ver weggedraaid is;
    ///   dan zet hij een stap in een boog naar zijn nieuwe plek, iets vooruit in de looprichting;
    /// - de voeten wisselen elkaar af (één tegelijk), een stap duurt korter naarmate je sneller gaat;
    /// - de benen reiken met two-bone IK naar de voeten, knieën naar voren: geen glijdende voeten, en ook
    ///   ter plaatse draaien, zijwaarts of achteruit stappen kloppen;
    /// - bukken (PlayerBody.Crouch): de heupen zakken, de knieën buigen, de voeten blijven staan;
    /// - teleport of scènewissel: de voeten springen meteen mee.
    /// PlayerBody roept Apply aan nadat het lichaam onder de headset staat en vóór de arm-IK.
    /// </summary>
    public class PlayerWalk : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [Tooltip("Zo ver (m, op ware grootte) mag een voet van zijn plek staan voor hij een stap zet.")]
        [SerializeField] float stepDistance = 0.22f;
        [Tooltip("Zoveel graden mag een voet weggedraaid staan t.o.v. het lichaam voor hij een stap zet.")]
        [SerializeField] float stepAngle = 35f;
        [Tooltip("Duur van een stap (s) bij stilstand; bij lopen korter (zie minStepTime).")]
        [SerializeField] float stepTime = 0.32f;
        [SerializeField] float minStepTime = 0.2f;
        [Tooltip("Hoogte van de boog van een stap (m).")]
        [SerializeField] float stepHeight = 0.09f;
        [Tooltip("Zoveel seconden vooruit in de looprichting zet een stap de voet neer.")]
        [SerializeField] float stepLead = 0.32f;
        [Tooltip("Heupen zakken licht bij elke stap (m).")]
        [SerializeField] float hipBob = 0.02f;
        [Tooltip("Zo ver mogen de heupen zakken bij bukken (fractie van de beenlengte).")]
        [SerializeField, Range(0f, 0.8f)] float maxCrouch = 0.55f;

        struct Foot
        {
            public Transform upper, lower, foot;
            public Quaternion upperRest, lowerRest, footRest;
            public Vector3 restOffset;     // plek van de enkel t.o.v. de root in rust (lokaal, zonder schaal)
            public Quaternion footRestRel; // voetrotatie t.o.v. de root in rust
            public Vector3 planted;        // enkel op de vloer (wereld)
            public float plantedYaw;
            public Vector3 from, to;
            public float fromYaw, toYaw;
            public float t;                // 0..1 tijdens een stap, < 0 = staat
            public float side;
        }

        Foot left, right;
        Transform hips;
        Vector3 hipsRest;
        float legLength;
        Vector3 lastRoot;
        Vector3 velocity;
        bool ready, planted;
        bool nextLeft = true;

        /// <summary>Hoe hard het lichaam over de vloer beweegt (m/s, horizontaal).</summary>
        public float Speed => velocity.magnitude;

        void Awake()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman)
                return;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            left = MakeFoot(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 1f);
            right = MakeFoot(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, -1f);
            ready = hips != null && left.foot != null && right.foot != null;
            if (!ready)
                return;
            hipsRest = hips.localPosition;
            legLength = ((left.lower.position - left.upper.position).magnitude +
                         (left.foot.position - left.lower.position).magnitude) / Mathf.Max(transform.lossyScale.y, 1e-3f);
        }

        Foot MakeFoot(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot, float side)
        {
            var f = new Foot
            {
                upper = animator.GetBoneTransform(upper),
                lower = animator.GetBoneTransform(lower),
                foot = animator.GetBoneTransform(foot),
                side = side,
                t = -1f,
            };
            if (f.upper == null || f.lower == null || f.foot == null)
                return f;
            f.upperRest = f.upper.localRotation;
            f.lowerRest = f.lower.localRotation;
            f.footRest = f.foot.localRotation;
            f.restOffset = transform.InverseTransformPoint(f.foot.position);   // lokaal: schaal valt weg
            f.footRestRel = Quaternion.Inverse(transform.rotation) * f.foot.rotation;
            return f;
        }

        /// <summary>Eén frame. dt = 0: alleen herplaatsen (vlak voor het renderen). crouch = hoeveel lager de ogen zijn (m).</summary>
        public void Apply(float dt, float crouch = 0f)
        {
            if (!ready)
                return;
            var scale = transform.lossyScale.y;
            var root = transform.position;
            var yaw = transform.eulerAngles.y;

            if (dt > 0f)
            {
                var delta = root - lastRoot;
                delta.y = 0f;
                if (!planted || delta.magnitude > 1f)   // eerste frame, teleport of scènewissel: voeten meteen mee
                {
                    Snap(ref left, root, yaw);
                    Snap(ref right, root, yaw);
                    planted = true;
                    velocity = Vector3.zero;
                }
                else
                    velocity = Vector3.Lerp(velocity, delta / dt, 1f - Mathf.Exp(-8f * dt));
                lastRoot = root;

                Step(ref left, root, yaw, scale, dt);
                Step(ref right, root, yaw, scale, dt);
                if (left.t < 0f && right.t < 0f)
                    TryStart(root, yaw, scale);
            }

            // Rustpose, heupen omlaag bij bukken en een lichte bob tijdens een stap
            Restore(left);
            Restore(right);
            hips.localPosition = hipsRest;
            var drop = Mathf.Min(crouch, maxCrouch * legLength * scale);
            var bob = hipBob * scale * (Bob(left) + Bob(right));
            hips.position += Vector3.down * (drop + bob);

            Solve(left, scale);
            Solve(right, scale);
        }

        Vector3 Home(Foot f, Vector3 root, float yaw) =>
            root + Quaternion.Euler(0f, yaw, 0f) * Vector3.Scale(new Vector3(f.restOffset.x, 0f, f.restOffset.z), transform.lossyScale);

        void Snap(ref Foot f, Vector3 root, float yaw)
        {
            f.planted = Home(f, root, yaw);
            f.plantedYaw = yaw;
            f.t = -1f;
        }

        void TryStart(Vector3 root, float yaw, float scale)
        {
            // De voet die het verst van zijn plek staat, stapt eerst; bij gelijkstand wisselen ze af.
            var dl = Need(left, root, yaw, scale);
            var dr = Need(right, root, yaw, scale);
            if (dl < 1f && dr < 1f)
                return;
            var useLeft = Mathf.Approximately(dl, dr) ? nextLeft : dl > dr;
            if (useLeft)
                Begin(ref left, root, yaw, scale);
            else
                Begin(ref right, root, yaw, scale);
            nextLeft = !useLeft;
        }

        /// <summary>&gt;= 1: de voet moet stappen (te ver weg of te ver gedraaid).</summary>
        float Need(Foot f, Vector3 root, float yaw, float scale)
        {
            var home = Home(f, root, yaw) + velocity * 0.1f;
            var d = home - f.planted;
            d.y = 0f;
            var angle = Mathf.Abs(Mathf.DeltaAngle(f.plantedYaw, yaw));
            return Mathf.Max(d.magnitude / (stepDistance * scale), angle / stepAngle);
        }

        void Begin(ref Foot f, Vector3 root, float yaw, float scale)
        {
            f.from = f.planted;
            f.fromYaw = f.plantedYaw;
            var lead = Vector3.ClampMagnitude(velocity * stepLead, stepDistance * 1.6f * scale);
            f.to = Home(f, root, yaw) + lead;
            f.toYaw = yaw;
            f.t = 0f;
        }

        void Step(ref Foot f, Vector3 root, float yaw, float scale, float dt)
        {
            if (f.t < 0f)
                return;
            var duration = Mathf.Lerp(stepTime, minStepTime, Mathf.InverseLerp(0.3f, 1.5f, velocity.magnitude));
            f.t += dt / duration;
            // Het doel schuift mee met het lichaam zolang de voet in de lucht is.
            var lead = Vector3.ClampMagnitude(velocity * stepLead, stepDistance * 1.6f * scale);
            f.to = Vector3.Lerp(f.to, Home(f, root, yaw) + lead, 1f - Mathf.Exp(-10f * dt));
            f.toYaw = yaw;
            if (f.t >= 1f)
            {
                f.planted = f.to;
                f.plantedYaw = f.toYaw;
                f.t = -1f;
            }
        }

        static float Bob(Foot f) => f.t < 0f ? 0f : Mathf.Sin(f.t * Mathf.PI);

        static void Restore(Foot f)
        {
            f.upper.localRotation = f.upperRest;
            f.lower.localRotation = f.lowerRest;
            f.foot.localRotation = f.footRest;
        }

        void Solve(Foot f, float scale)
        {
            Vector3 ground;
            float footYaw, lift = 0f;
            if (f.t < 0f)
            {
                ground = f.planted;
                footYaw = f.plantedYaw;
            }
            else
            {
                var e = f.t * f.t * (3f - 2f * f.t);   // zacht vertrekken en neerzetten
                ground = Vector3.Lerp(f.from, f.to, e);
                footYaw = Mathf.LerpAngle(f.fromYaw, f.toYaw, e);
                lift = Mathf.Sin(f.t * Mathf.PI);
            }
            var floorY = transform.position.y;
            var ankle = new Vector3(ground.x, floorY + f.restOffset.y * scale + stepHeight * scale * lift, ground.z);

            var forward = Quaternion.Euler(0f, footYaw, 0f) * Vector3.forward;
            var hint = forward + transform.forward;   // knieën naar voren
            PlayerBody.SolveTwoBone(f.upper, f.lower, f.foot, ankle, hint);

            // Voet plat en in zijn eigen richting; tijdens de stap licht de neus op en rolt hij af.
            var pitch = f.t < 0f ? 0f : Mathf.Sin(f.t * Mathf.PI * 2f) * -12f;
            f.foot.rotation = Quaternion.Euler(0f, footYaw, 0f) * Quaternion.AngleAxis(pitch, Vector3.right) * f.footRestRel;
        }
    }
}
