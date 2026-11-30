using UnityEngine;

namespace VRSchool.Player
{
    /// <summary>
    /// Procedurele loopanimatie voor het first-person lichaam: de benen stappen mee met hoe snel het lichaam
    /// over de vloer beweegt (joystick, simulator of echt rondlopen), in de richting van de beweging.
    /// Geen animatieclips nodig. PlayerBody roept Apply aan, nadat het lichaam onder de headset staat
    /// en vóór de arm-IK (de heupen bewegen licht mee, de handen blijven op de controllers).
    /// </summary>
    public class PlayerWalk : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [Tooltip("Afstand (m) van één volledige stapcyclus: links + rechts.")]
        [SerializeField] float cycleLength = 1.3f;
        [Tooltip("Onder deze snelheid (m/s) staat het personage stil.")]
        [SerializeField] float minSpeed = 0.15f;
        [Tooltip("Zwaai van het bovenbeen naar voren/achteren (graden).")]
        [SerializeField] float thighSwing = 26f;
        [Tooltip("Hoe ver de knie buigt tijdens de zwaaifase (graden).")]
        [SerializeField] float kneeBend = 48f;
        [Tooltip("Voet licht mee laten afrollen (graden).")]
        [SerializeField] float footRoll = 15f;
        [Tooltip("Heupen zakken licht bij elke stap (m).")]
        [SerializeField] float hipBob = 0.025f;

        struct Leg
        {
            public Transform upper, lower, foot;
            public Quaternion upperRest, lowerRest, footRest;
        }

        Leg left, right;
        Transform hips;
        Vector3 hipsRest;
        Vector3 lastPosition;
        Vector3 velocity;
        float phase;
        float weight;
        bool ready;

        /// <summary>0 = stil, 1 = volle loopbeweging.</summary>
        public float Weight => weight;

        void Awake()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman)
                return;
            left = MakeLeg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            right = MakeLeg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            hipsRest = hips.localPosition;
            lastPosition = transform.position;
            ready = left.upper != null && right.upper != null && hips != null;
        }

        Leg MakeLeg(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot)
        {
            var leg = new Leg
            {
                upper = animator.GetBoneTransform(upper),
                lower = animator.GetBoneTransform(lower),
                foot = animator.GetBoneTransform(foot),
            };
            if (leg.upper != null) leg.upperRest = leg.upper.localRotation;
            if (leg.lower != null) leg.lowerRest = leg.lower.localRotation;
            if (leg.foot != null) leg.footRest = leg.foot.localRotation;
            return leg;
        }

        /// <summary>Zet de rustpose terug en legt er de loopbeweging over. dt = frametijd.</summary>
        public void Apply(float dt)
        {
            if (!ready || dt <= 0f)
                return;

            var delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            if (delta.magnitude > 1f)   // teleport of scènewissel: geen stap
                delta = Vector3.zero;
            velocity = Vector3.Lerp(velocity, delta / dt, 1f - Mathf.Exp(-10f * dt));
            var speed = velocity.magnitude;

            var target = Mathf.InverseLerp(minSpeed, minSpeed + 0.3f, speed);
            weight = Mathf.MoveTowards(weight, target, 4f * dt);
            if (target > 0f)
                phase = Mathf.Repeat(phase + speed * dt / cycleLength * 2f * Mathf.PI, 2f * Mathf.PI);
            else if (weight <= 0f)
                phase = 0f;

            Restore(left);
            Restore(right);
            hips.localPosition = hipsRest;
            if (weight <= 0f)
                return;

            var scale = transform.lossyScale.y;
            var dir = speed > 0.01f ? velocity / speed : transform.forward;
            var swingAxis = Vector3.Cross(Vector3.up, dir).normalized;   // rond deze as zwaait het been in de looprichting
            var kneeAxis = transform.right;                              // knieën buigen altijd naar achteren
            Step(left, phase, swingAxis, kneeAxis);
            Step(right, phase + Mathf.PI, swingAxis, kneeAxis);
            hips.position += Vector3.down * (hipBob * scale * weight * Mathf.Abs(Mathf.Sin(phase)));
        }

        static void Restore(Leg leg)
        {
            leg.upper.localRotation = leg.upperRest;
            if (leg.lower != null) leg.lower.localRotation = leg.lowerRest;
            if (leg.foot != null) leg.foot.localRotation = leg.footRest;
        }

        void Step(Leg leg, float p, Vector3 swingAxis, Vector3 kneeAxis)
        {
            var swing = Mathf.Sin(p);                     // +1 = been voor, -1 = been achter
            var lift = Mathf.Max(0f, Mathf.Cos(p));       // zwaaifase: been komt naar voren, knie buigt
            // Rond swingAxis draait een positieve hoek de voet naar achteren, dus naar voren = negatief.
            leg.upper.rotation = Quaternion.AngleAxis(-thighSwing * weight * swing, swingAxis) * leg.upper.rotation;
            if (leg.lower != null)
                leg.lower.rotation = Quaternion.AngleAxis(kneeBend * weight * lift, kneeAxis) * leg.lower.rotation;
            if (leg.foot != null)
                leg.foot.rotation = Quaternion.AngleAxis(-footRoll * weight * (lift - 0.5f * Mathf.Max(0f, -swing)), kneeAxis)
                                    * leg.foot.rotation;
        }
    }
}
