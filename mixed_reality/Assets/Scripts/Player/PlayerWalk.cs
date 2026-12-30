using UnityEngine;

namespace VRSchool.Player
{
    /// <summary>
    /// Benen van het first-person lichaam met procedurele voetplaatsing (zoals gangbaar bij VR-lichamen):
    /// - wandelen: een echte gang met een vast ritme. Links en rechts wisselen af op een halve cyclus; elke voet landt
    ///   een halve pas vóór het lichaam en vertrekt een halve pas erachter. Paslengte en ritme groeien met de snelheid
    ///   (traag ~1,6 stappen/s, vlot ~2,4), met een kort moment op twee voeten zoals bij echt wandelen;
    /// - stilstaan en ter plaatse draaien: elke voet blijft staan tot hij te ver van zijn plek staat of te ver
    ///   weggedraaid is en zet dan een kleine stap; na het stoppen sluiten de voeten netjes aan;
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
        [Tooltip("Paslengte (m, op ware grootte) bij wandelen: basis + extra per m/s, met een maximum.")]
        [SerializeField] float strideBase = 0.3f;
        [SerializeField] float stridePerSpeed = 0.3f;
        [SerializeField] float strideMax = 0.75f;
        [Tooltip("Duur van de zwaai van een voet (s) bij traag en bij vlot wandelen.")]
        [SerializeField] Vector2 swingTime = new Vector2(0.42f, 0.3f);
        [Tooltip("Vanaf deze snelheid (m/s) wandel je; eronder zet het lichaam alleen losse stapjes.")]
        [SerializeField] float walkSpeed = 0.15f;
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
        bool walking;
        float phase;   // ritme van de gang: links vertrekt bij 0, rechts bij 0,5
        float settle;  // > 0: net gestopt, de voeten sluiten aan (kleinere drempel)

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
                Gait(root, yaw, scale, dt);
                if (!walking && left.t < 0f && right.t < 0f)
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

        /// <summary>Paslengte (m, wereld) bij de huidige snelheid.</summary>
        float Stride(float scale) => Mathf.Min(strideBase + stridePerSpeed * Speed / scale, strideMax) * scale;

        float SwingTime(float scale) => Mathf.Lerp(swingTime.x, swingTime.y, Mathf.InverseLerp(0.4f, 1.6f, Speed / scale));

        /// <summary>Wandelen: vast ritme, de voeten wisselen af op een halve cyclus.</summary>
        void Gait(Vector3 root, float yaw, float scale, float dt)
        {
            var v = Speed;
            var was = walking;
            walking = v > (walking ? 0.7f : 1f) * walkSpeed * scale;   // hysterese: geen flikkeren rond de grens
            if (!walking)
            {
                if (was)
                    settle = 1.5f;
                settle -= dt;
                return;
            }
            settle = 0f;
            var swing = SwingTime(scale);
            var cycle = Mathf.Max(swing + Stride(scale) / v, 2f * swing);   // zwaai + tijd op de vloer, per voet
            if (!was)
            {
                // De voet die het verst achter staat, vertrekt meteen.
                var useLeft = Need(left, root, yaw, scale) >= Need(right, root, yaw, scale);
                phase = useLeft ? -1e-4f : 0.5f - 1e-4f;
            }
            var before = phase;
            phase += dt / cycle;
            if (Crossed(before, phase, 0f) && left.t < 0f)
                Begin(ref left, root, yaw, scale);
            if (Crossed(before, phase, 0.5f) && right.t < 0f)
                Begin(ref right, root, yaw, scale);
            phase = Mathf.Repeat(phase, 1f);
        }

        static bool Crossed(float a, float b, float mark)
        {
            // a < mark + k <= b voor een geheel getal k
            return Mathf.Floor(b - mark) > Mathf.Floor(a - mark);
        }

        /// <summary>Waar de voet neerkomt t.o.v. zijn plek: bij wandelen een halve pas vooruit.</summary>
        Vector3 Lead(float scale)
        {
            if (walking)
                return velocity.normalized * (Stride(scale) * 0.5f);
            return Vector3.ClampMagnitude(velocity * stepLead, stepDistance * 1.6f * scale);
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
            var distance = settle > 0f ? 0.09f : stepDistance;   // na het stoppen: voeten netjes naast elkaar
            return Mathf.Max(d.magnitude / (distance * scale), angle / stepAngle);
        }

        void Begin(ref Foot f, Vector3 root, float yaw, float scale)
        {
            f.from = f.planted;
            f.fromYaw = f.plantedYaw;
            f.to = Home(f, root, yaw) + Lead(scale);
            f.toYaw = yaw;
            f.t = 0f;
        }

        void Step(ref Foot f, Vector3 root, float yaw, float scale, float dt)
        {
            if (f.t < 0f)
                return;
            var duration = walking ? SwingTime(scale)
                : Mathf.Lerp(stepTime, minStepTime, Mathf.InverseLerp(0.3f, 1.5f, velocity.magnitude));
            f.t += dt / duration;
            // Het doel schuift mee met het lichaam zolang de voet in de lucht is. Bij wandelen rechtstreeks (een
            // vertraagd doel laat de voeten achter het lichaam aan slepen); bij losse stapjes zacht.
            var target = Home(f, root, yaw) + Lead(scale);
            f.to = walking ? target : Vector3.Lerp(f.to, target, 1f - Mathf.Exp(-10f * dt));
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
