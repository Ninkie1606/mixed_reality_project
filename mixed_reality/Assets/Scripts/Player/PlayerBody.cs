using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRSchool.Player
{
    /// <summary>
    /// First-person lichaam van de speler (SK_Char_Player).
    /// - Zet het lichaam onder de headset: voeten op de vloer, ogen onder de camera, draait mee met het hoofd.
    /// - Armen reiken met two-bone IK naar de controllers; handen nemen de rotatie van de controllers over.
    /// - Het hoofd-mesh (hoofd, haar, kap) werpt in first person alleen schaduw, zodat je niet tegen de
    ///   binnenkant van je eigen kap kijkt. Een spiegel kan het later weer tonen (SetFirstPerson(false)).
    /// Hangt aan de root van PF_Player_Body; zoekt de XR Origin, camera en controllers zelf als ze leeg zijn.
    /// </summary>
    [DefaultExecutionOrder(1010)]   // na de XR-tracking, de locomotion en PlayerBodyCollision (1000)
    public class PlayerBody : MonoBehaviour
    {
        [Header("XR (leeg = automatisch zoeken)")]
        [SerializeField] Transform head;
        [SerializeField] Transform leftController;
        [SerializeField] Transform rightController;
        [SerializeField] Transform floor;

        [Header("Personage")]
        [SerializeField] Animator animator;
        [Tooltip("Loopanimatie van de benen (leeg = zoeken op dit object).")]
        [SerializeField] PlayerWalk walk;
        [Tooltip("Hoofd-, haar- en kap-mesh: onzichtbaar voor de speler in first person (alleen schaduw).")]
        [SerializeField] Renderer[] headRenderers;
        [SerializeField] bool firstPerson = true;
        [Tooltip("Ooghoogte en -positie van het personage t.o.v. zijn root (uit Blender, met de gebogen houding).")]
        [SerializeField] Vector3 eyeLocal = new Vector3(0f, 1.5875f, 0.2064f);
        [Tooltip("Lichaam schaalt mee met de lengte van de speler, binnen deze grenzen.")]
        [SerializeField] Vector2 scaleRange = new Vector2(0.85f, 1.15f);

        [Header("Draaien")]
        [Tooltip("Hoeveel graden het hoofd mag draaien voor het lichaam meedraait.")]
        [SerializeField] float maxHeadTwist = 40f;
        [Tooltip("Hoe snel het lichaam zich naar de kijkrichting draait.")]
        [SerializeField] float turnSpeed = 2.5f;

        [Header("Handen")]
        [Tooltip("Verberg het controllermodel van de XR-template: je ziet de handen van het personage.")]
        [SerializeField] bool hideControllerModels = true;
        [Tooltip("Pols t.o.v. de controller (lokale ruimte van de controller).")]
        [SerializeField] Vector3 wristOffset = new Vector3(0f, -0.01f, -0.06f);

        struct Arm
        {
            public Transform upper, lower, hand;
            public Quaternion handOffset;   // controller-rotatie -> handrotatie
            public float side;              // +1 links, -1 rechts
        }

        Arm left, right;
        Transform headBone;
        Quaternion headOffset;
        float bodyYaw;
        float scale = 1f;
        bool ready;

        void Awake()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (walk == null)
                walk = GetComponent<PlayerWalk>();
            FindXR();
            SetupBones();
            ApplyFirstPerson();
        }

        void OnValidate()
        {
            if (Application.isPlaying)
                ApplyFirstPerson();
        }

        public void SetFirstPerson(bool value)
        {
            firstPerson = value;
            ApplyFirstPerson();
        }

        void ApplyFirstPerson()
        {
            if (headRenderers == null)
                return;
            foreach (var r in headRenderers)
                if (r != null)
                    r.shadowCastingMode = firstPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        void FindXR()
        {
            var origin = FindAnyObjectByType<XROrigin>();
            if (origin == null)
                return;
            if (floor == null)
                floor = origin.transform;
            if (head == null && origin.Camera != null)
                head = origin.Camera.transform;
            foreach (var t in origin.GetComponentsInChildren<Transform>(true))
            {
                if (leftController == null && t.name == "Left Controller")
                    leftController = t;
                if (rightController == null && t.name == "Right Controller")
                    rightController = t;
            }
        }

        // Het controllermodel van de XR-template ("Left/Right Controller Visual") valt anders samen met de handen
        // van het personage. Alleen dat model gaat uit; stralen, poke-punt en tooltips blijven werken.
        void SetControllerModels(bool visible)
        {
            foreach (var c in new[] { leftController, rightController })
            {
                if (c == null)
                    continue;
                foreach (Transform child in c)
                    if (child.name.EndsWith("Controller Visual"))
                        child.gameObject.SetActive(visible);
            }
        }

        void OnEnable()
        {
            if (hideControllerModels)
                SetControllerModels(false);
            Application.onBeforeRender += OnBeforeRender;
        }

        void OnDisable()
        {
            if (hideControllerModels)
                SetControllerModels(true);
            Application.onBeforeRender -= OnBeforeRender;
        }

        // In een headset zet de XR-tracking hoofd en controllers vlak voor het renderen nog eens op hun nieuwste
        // stand, ná LateUpdate. Zonder deze tweede pas loopt het lichaam (en vooral de handen) dan één frame achter
        // op de camera en de controllers, en dat zie je als trillen zodra je beweegt. dt = 0: alleen herplaatsen,
        // geen extra stap in de loopanimatie of het meeschalen.
        [BeforeRenderOrder(100)]
        void OnBeforeRender() => Tick(0f);

        void SetupBones()
        {
            if (animator == null || !animator.isHuman)
            {
                Debug.LogWarning("PlayerBody: geen Humanoid Animator gevonden op het personage.", this);
                return;
            }
            // Rustpose: het personage kijkt langs de root-forward. Controller "rechtuit, bovenkant omhoog"
            // = hand langs de onderarm, zoals in de A-pose.
            left = MakeArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 1f);
            right = MakeArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, -1f);
            headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            if (headBone != null)
                headOffset = Quaternion.Inverse(transform.rotation) * headBone.rotation;
            bodyYaw = transform.eulerAngles.y;
            ready = left.hand != null && right.hand != null;
        }

        Arm MakeArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, float side)
        {
            var arm = new Arm
            {
                upper = animator.GetBoneTransform(upper),
                lower = animator.GetBoneTransform(lower),
                hand = animator.GetBoneTransform(hand),
                side = side,
            };
            if (arm.hand != null && arm.lower != null)
            {
                var along = (arm.hand.position - arm.lower.position).normalized;
                var restController = Quaternion.LookRotation(along, transform.up);
                arm.handOffset = Quaternion.Inverse(restController) * arm.hand.rotation;
            }
            return arm;
        }

        void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>Eén frame: lichaam onder de headset, benen stappen (PlayerWalk), hoofd en armen volgen.</summary>
        public void Tick(float dt)
        {
            if (head == null)
                return;
            PlaceBody(dt);
            if (walk != null)
                walk.Apply(dt);
            if (!ready)
                return;
            if (headBone != null)
                headBone.rotation = head.rotation * headOffset;
            SolveArm(left, leftController);
            SolveArm(right, rightController);
        }

        void PlaceBody(float dt)
        {
            var floorY = floor != null ? floor.position.y : 0f;
            var eyeHeight = head.position.y - floorY;
            var target = Mathf.Clamp(eyeHeight / eyeLocal.y, scaleRange.x, scaleRange.y);
            scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-4f * dt));

            var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f)   // recht naar boven/onder: gebruik de bovenkant van het hoofd
                flat = Vector3.ProjectOnPlane(head.up, Vector3.up);
            var headYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            var delta = Mathf.DeltaAngle(bodyYaw, headYaw);
            if (Mathf.Abs(delta) > maxHeadTwist)
                bodyYaw += delta - Mathf.Sign(delta) * maxHeadTwist;
            bodyYaw = Mathf.LerpAngle(bodyYaw, headYaw, 1f - Mathf.Exp(-turnSpeed * dt));

            var rot = Quaternion.Euler(0f, bodyYaw, 0f);
            var eyeFlat = new Vector3(eyeLocal.x, 0f, eyeLocal.z) * scale;
            var pos = head.position - rot * eyeFlat;
            pos.y = floorY;
            transform.SetPositionAndRotation(pos, rot);
            transform.localScale = Vector3.one * scale;
        }

        void SolveArm(Arm arm, Transform controller)
        {
            if (controller == null || !controller.gameObject.activeInHierarchy)
                return;
            var wrist = controller.TransformPoint(wristOffset);
            var up = transform.up;
            var hint = arm.upper.position + transform.right * (arm.side * 0.25f) - up * 0.35f - transform.forward * 0.15f;
            SolveTwoBone(arm.upper, arm.lower, arm.hand, wrist, hint);
            arm.hand.rotation = controller.rotation * arm.handOffset;
        }

        /// <summary>Analytische two-bone IK: a (bovenarm) - b (onderarm) - c (pols) naar target, elleboog richting hint.</summary>
        static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            Vector3 aPos = a.position, bPos = b.position, cPos = c.position;
            var ab = (bPos - aPos).magnitude;
            var bc = (cPos - bPos).magnitude;
            var at = Mathf.Clamp((target - aPos).magnitude, 0.01f, ab + bc - 0.001f);

            // 1. elleboog: juiste hoek zodat de afstand schouder-pols klopt
            var cosB = Mathf.Clamp((ab * ab + bc * bc - at * at) / (2f * ab * bc), -1f, 1f);
            var desiredB = Mathf.Acos(cosB);
            var currentB = Vector3.Angle(aPos - bPos, cPos - bPos) * Mathf.Deg2Rad;
            var axis = Vector3.Cross(bPos - aPos, cPos - bPos);
            if (axis.sqrMagnitude < 1e-8f)
                axis = Vector3.Cross(bPos - aPos, hint - aPos);
            if (axis.sqrMagnitude > 1e-8f)
                b.rotation = Quaternion.AngleAxis((currentB - desiredB) * Mathf.Rad2Deg, axis.normalized) * b.rotation;

            // 2. bovenarm: pols naar het doel
            a.rotation = Quaternion.FromToRotation(c.position - aPos, target - aPos) * a.rotation;

            // 3. draai rond schouder-pols zodat de elleboog naar de hint wijst
            var dir = (target - aPos).normalized;
            var pole = Vector3.ProjectOnPlane(b.position - aPos, dir);
            var want = Vector3.ProjectOnPlane(hint - aPos, dir);
            if (pole.sqrMagnitude > 1e-8f && want.sqrMagnitude > 1e-8f)
                a.rotation = Quaternion.FromToRotation(pole, want) * a.rotation;
        }
    }
}
