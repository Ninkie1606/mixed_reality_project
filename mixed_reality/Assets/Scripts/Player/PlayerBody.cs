using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;

namespace VRSchool.Player
{
    /// <summary>
    /// First-person lichaam van de speler (SK_Char_Player).
    /// - Zet het lichaam onder de headset: voeten op de vloer, ogen onder de camera, draait mee met het hoofd.
    /// - Lengte: de experience speel je rechtop. De ooghoogte rechtop wordt geijkt en bepaalt de schaal van het
    ///   lichaam. Bukken verkleint het lichaam dus niet: de heupen zakken en de knieën buigen (PlayerWalk), de voeten
    ///   blijven op de vloer. Robuust geijkt: korte pieken (headset opzetten, op de tenen) tellen niet, rechtop schuift
    ///   de ijking zacht naar de echte hoogte, en een paar cm verschil telt niet als bukken (een bijna gestrekt been
    ///   is heel gevoelig: 3 cm lager gaf al een knie van 150°, gemeten op de Quest 2).
    /// - Armen reiken met two-bone IK naar de controllers. Elke frame vanuit de rustpose (geen opstapelende fouten),
    ///   ellebogen naar buiten-onder-achter, schouder heft licht mee bij hoog of ver reiken.
    /// - Handen: het model houdt in rust een denkbeeldige Quest-controller vast (palm naar het lichaam, vingers rond
    ///   de greep, duim vooraan; zie build_character_player.py). Die greep wordt op de grip-pose van de echte
    ///   controller gezet: de greep staat schuin (<see cref="gripTilt"/>), dus de pols blijft recht. De draaiing van
    ///   de pols wordt half over de onderarm verdeeld en het knikken van de pols is begrensd.
    /// - Wat je ziet (VR-middenweg): in first person alleen de handen en onderarmen (mesh "_Hands"); die volgen de
    ///   controllers en kloppen dus voor elke speler. Lichaam en hoofd werpen in first person alleen schaduw: zo zie je
    ///   geen gegokte ellebogen, schouders, romp en benen van dichtbij, ongeacht je eigen lengte of bouw. Volledig zie
    ///   je Noah in de spiegel (PlayerMirrorReflection) en in je schaduw.
    /// - Arm-stretch: is de arm van het model iets te kort voor de speler, dan rekt hij een paar procent uit, zodat de
    ///   hand altijd op de controller blijft (ijken van de armlengte is dan niet nodig).
    /// - Opnieuw ijken: als de headset wordt afgezet (de app verliest de focus of de headset meldt dat er niemand in
    ///   zit) en bij Start in het hoofdmenu. Zo klopt het ook als de headset tijdens een demo wordt doorgegeven.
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
        [Tooltip("Meshes met deze naam-uitgang zijn in first person zichtbaar (handen en onderarmen); de rest werpt " +
                 "alleen schaduw.")]
        [SerializeField] string firstPersonMeshSuffix = "_Hands";
        [SerializeField] bool firstPerson = true;
        [Tooltip("Ooghoogte en -positie van het personage t.o.v. zijn root (uit Blender, met de gebogen houding).")]
        [SerializeField] Vector3 eyeLocal = new Vector3(0f, 1.5875f, 0.2064f);
        [Tooltip("Lichaam schaalt mee met de lengte van de speler, binnen deze grenzen.")]
        [SerializeField] Vector2 scaleRange = new Vector2(0.85f, 1.15f);
        [Tooltip("Onder deze ooghoogte (m) staat de headset niet op een staand hoofd (bv. op tafel): niet ijken.")]
        [SerializeField] float minStandingEye = 1.1f;
        [Tooltip("Zoveel lager (m) dan rechtop telt nog als rechtop: geen gebogen knieën.")]
        [SerializeField] float crouchDeadZone = 0.04f;
        [Tooltip("Binnen deze marge (m) onder de ijking schuift de ijking zacht naar de echte ooghoogte (rechtop staan).")]
        [SerializeField] float standingBand = 0.08f;
        [Tooltip("Zo ver (m, op ware grootte) staan de schoudergewrichten horizontaal achter de ogen. Gemeten op de " +
                 "Quest 2 (rechtop, 30-12-2026): ~0,09 m. Het lichaam wordt op de schouders geplaatst, niet op het " +
                 "oogpunt van het (licht voorovergebogen) model: anders staan de schouders te ver achteraan.")]
        [SerializeField] float shoulderBehindEyes = 0.09f;

        [Header("Draaien")]
        [Tooltip("Hoeveel graden het hoofd mag draaien voor het lichaam meedraait.")]
        [SerializeField] float maxHeadTwist = 40f;
        [Tooltip("Hoe snel het lichaam zich naar de kijkrichting draait.")]
        [SerializeField] float turnSpeed = 2.5f;

        [Header("Handen")]
        [Tooltip("Verberg het controllermodel van de XR-template: je ziet de handen van het personage.")]
        [SerializeField] bool hideControllerModels = true;
        [Tooltip("Hoek (graden) tussen de onderarm en de greep van de controller, gezien in de grip-pose (OpenXR): " +
                 "de greep van een Quest-controller staat schuin in de hand.")]
        [SerializeField, Range(0f, 90f)] float gripTilt = 60f;
        [Tooltip("Pols tot het midden van de greep, langs de onderarm (m).")]
        [SerializeField] float wristToGrip = 0.075f;
        [Tooltip("Midden van de greep tot het midden van de pols, loodrecht op de palm (m).")]
        [SerializeField] float palmDepth = 0.03f;
        [Tooltip("Zoveel van de draaiing van de pols neemt de onderarm over (0 = alles in de pols).")]
        [SerializeField, Range(0f, 1f)] float forearmTwist = 0.5f;
        [Tooltip("Zo ver (graden) mag de pols knikken t.o.v. de onderarm.")]
        [SerializeField, Range(10f, 90f)] float maxWristBend = 65f;
        [Tooltip("Zo ver mag een arm uitrekken (1,1 = 10 %) als de speler verder reikt dan de arm van het model.")]
        [SerializeField, Range(1f, 1.2f)] float maxArmStretch = 1.1f;

        [Header("Ellebogen en schouders")]
        [Tooltip("Richting van de elleboog in het lichaam: x = naar buiten, y = omhoog, z = naar voren.")]
        [SerializeField] Vector3 elbowHint = new Vector3(0.45f, -1f, -0.35f);
        [Tooltip("Hoeveel verder naar buiten de elleboog gaat als de hand boven de schouder komt.")]
        [SerializeField] float elbowOutWhenRaised = 0.8f;
        [Tooltip("Deel van de reikbeweging dat de schouder (sleutelbeen) overneemt, en het maximum in graden.")]
        [SerializeField, Range(0f, 0.5f)] float shoulderFollow = 0.2f;
        [SerializeField, Range(0f, 40f)] float shoulderMaxAngle = 18f;

        struct Arm
        {
            public Transform shoulder, upper, lower, hand;
            public Quaternion shoulderRest, upperRest, lowerRest, handRest;   // lokale rustrotaties
            public Vector3 lowerRestPos, handRestPos;                         // lokale rustposities (voor stretch)
            public Quaternion handOffset;   // grip-pose van de controller -> handrotatie
            public float side;              // +1 links, -1 rechts
        }

        Arm left, right;
        Transform headBone;
        Quaternion headOffset;
        float bodyYaw;
        float scale = 1f;
        float standingEye;   // geijkte ooghoogte rechtop (m), 0 = nog niet geijkt
        float eyeFiltered;   // ooghoogte zonder korte pieken
        Vector3 shoulderMid; // midden tussen de schoudergewrichten t.o.v. de root, in rust (lokaal, zonder schaal)
        bool hasShoulders;

        /// <summary>Hoeveel lager (m) de ogen nu zijn dan rechtop: bukken of door de knieën gaan.</summary>
        public float Crouch { get; private set; }

        /// <summary>Lengte opnieuw ijken (bv. als een andere speler de headset opzet).</summary>
        public void RecalibrateHeight() => standingEye = eyeFiltered = 0f;
        bool ready;
        bool recalibrateOnReturn;   // headset afgezet: bij terugkomst opnieuw ijken
        bool lastPresent = true;
        bool menuWasOpen;
        VRSchool.UI.MainMenuController menu;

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
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.updateWhenOffscreen = true;   // staat vlak bij de camera: nooit wegcullen
                var visible = !firstPerson || r.name.EndsWith(firstPersonMeshSuffix);
                r.shadowCastingMode = visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            }
        }

        // Headset afgezet: op de Quest pauzeert de app of verliest ze de focus. Bij terugkomst opnieuw ijken.
        void OnApplicationFocus(bool focus) => OnPresence(focus);
        void OnApplicationPause(bool paused) => OnPresence(!paused);

        void OnPresence(bool present)
        {
            if (!present)
                recalibrateOnReturn = true;
            else if (recalibrateOnReturn)
            {
                recalibrateOnReturn = false;
                RecalibrateHeight();
            }
        }

        void Update()
        {
            // Nabijheidssensor van de headset (als het toestel die doorgeeft): niemand meer in de headset -> opnieuw ijken.
            var hmd = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head);
            if (hmd.isValid && hmd.TryGetFeatureValue(UnityEngine.XR.CommonUsages.userPresence, out var present) &&
                present != lastPresent)
            {
                lastPresent = present;
                OnPresence(present);
            }
            // Start in het hoofdmenu: de speler staat dan rechtop, een betrouwbaar meetmoment.
            if (menu == null)
                menu = FindAnyObjectByType<VRSchool.UI.MainMenuController>();
            if (menu != null)
            {
                var open = !menu.IsDismissed;
                if (menuWasOpen && !open)
                    RecalibrateHeight();
                menuWasOpen = open;
            }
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
            left = MakeArm(HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                           HumanBodyBones.LeftHand, 1f);
            right = MakeArm(HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
                            HumanBodyBones.RightHand, -1f);
            if (left.upper != null && right.upper != null)
            {
                shoulderMid = transform.InverseTransformPoint((left.upper.position + right.upper.position) * 0.5f);
                hasShoulders = true;
            }
            headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            if (headBone != null)
                headOffset = Quaternion.Inverse(transform.rotation) * headBone.rotation;
            bodyYaw = transform.eulerAngles.y;
            ready = left.hand != null && right.hand != null;
        }

        Arm MakeArm(HumanBodyBones shoulder, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, float side)
        {
            var arm = new Arm
            {
                shoulder = animator.GetBoneTransform(shoulder),
                upper = animator.GetBoneTransform(upper),
                lower = animator.GetBoneTransform(lower),
                hand = animator.GetBoneTransform(hand),
                side = side,
            };
            if (arm.upper == null || arm.lower == null || arm.hand == null)
                return arm;
            if (arm.shoulder != null)
                arm.shoulderRest = arm.shoulder.localRotation;
            arm.upperRest = arm.upper.localRotation;
            arm.lowerRest = arm.lower.localRotation;
            arm.handRest = arm.hand.localRotation;
            arm.lowerRestPos = arm.lower.localPosition;
            arm.handRestPos = arm.hand.localPosition;
            // In rust houdt de hand een denkbeeldige controller vast; welke grip-pose hoort daarbij?
            var forearm = (arm.hand.position - arm.lower.position).normalized;
            arm.handOffset = Quaternion.Inverse(GripFrame(forearm, transform.right)) * arm.hand.rotation;
            return arm;
        }

        /// <summary>
        /// Grip-pose (OpenXR, in Unity-assen) van een controller in een hand met deze onderarm. +X wijst voor beide
        /// handen naar rechts (links: weg van de palm, rechts: de palm in), +Z loopt langs de greep van pink naar duim.
        /// De onderarm ligt in het Y-Z-vlak, <see cref="gripTilt"/> graden van de greep: forearm = cos·Z − sin·Y.
        /// </summary>
        Quaternion GripFrame(Vector3 forearm, Vector3 right)
        {
            var x = Vector3.ProjectOnPlane(right, forearm).normalized;
            var w = Vector3.Cross(forearm, x);
            var t = gripTilt * Mathf.Deg2Rad;
            var z = forearm * Mathf.Cos(t) + w * Mathf.Sin(t);
            var y = -forearm * Mathf.Sin(t) + w * Mathf.Cos(t);
            return Quaternion.LookRotation(z, y);
        }

        /// <summary>Onderarmrichting in de lokale ruimte van de grip-pose (zie GripFrame).</summary>
        Vector3 ForearmInGrip => new Vector3(0f, -Mathf.Sin(gripTilt * Mathf.Deg2Rad), Mathf.Cos(gripTilt * Mathf.Deg2Rad));

        void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>Eén frame: lichaam onder de headset, benen stappen (PlayerWalk), hoofd en armen volgen.</summary>
        public void Tick(float dt)
        {
            if (head == null)
                return;
            PlaceBody(dt);
            if (walk != null)
                walk.Apply(dt, Crouch);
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
            if (dt > 0f)
            {
                // Pieken korter dan ~1 s (headset opzetten, op de tenen) wegfilteren, dan ijken.
                eyeFiltered = eyeFiltered <= 0f ? eyeHeight : Mathf.Lerp(eyeFiltered, eyeHeight, 1f - Mathf.Exp(-1.5f * dt));
                if (eyeFiltered > minStandingEye)
                {
                    if (eyeFiltered > standingEye)
                        standingEye = eyeFiltered;
                    else if (standingEye - eyeFiltered < standingBand)   // min of meer rechtop: zacht naar de echte hoogte
                        standingEye = Mathf.Lerp(standingEye, eyeFiltered, 1f - Mathf.Exp(-0.5f * dt));
                }
            }
            var target = standingEye > 0f ? Mathf.Clamp(standingEye / eyeLocal.y, scaleRange.x, scaleRange.y) : 1f;
            scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-4f * dt));
            Crouch = standingEye > 0f ? Mathf.Max(0f, standingEye - eyeHeight - crouchDeadZone) : 0f;

            var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f)   // recht naar boven/onder: gebruik de bovenkant van het hoofd
                flat = Vector3.ProjectOnPlane(head.up, Vector3.up);
            var headYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            var delta = Mathf.DeltaAngle(bodyYaw, headYaw);
            if (Mathf.Abs(delta) > maxHeadTwist)
                bodyYaw += delta - Mathf.Sign(delta) * maxHeadTwist;
            bodyYaw = Mathf.LerpAngle(bodyYaw, headYaw, 1f - Mathf.Exp(-turnSpeed * dt));

            var rot = Quaternion.Euler(0f, bodyYaw, 0f);
            // Schouders (midden) recht onder de ogen en shoulderBehindEyes erachter; zonder schouders het oogpunt.
            var anchor = hasShoulders
                ? new Vector3(shoulderMid.x, 0f, shoulderMid.z + shoulderBehindEyes)
                : new Vector3(eyeLocal.x, 0f, eyeLocal.z);
            var pos = head.position - rot * (anchor * scale);
            pos.y = floorY;
            transform.SetPositionAndRotation(pos, rot);
            transform.localScale = Vector3.one * scale;
        }

        void SolveArm(Arm arm, Transform controller)
        {
            if (controller == null || !controller.gameObject.activeInHierarchy)
                return;

            // 1. Rustpose: elke frame vanaf nul, dus geen opgestapelde draaiing.
            if (arm.shoulder != null)
                arm.shoulder.localRotation = arm.shoulderRest;
            arm.upper.localRotation = arm.upperRest;
            arm.lower.localRotation = arm.lowerRest;
            arm.hand.localRotation = arm.handRest;
            arm.lower.localPosition = arm.lowerRestPos;
            arm.hand.localPosition = arm.handRestPos;

            // 2. Doel: de pols, terug uit het midden van de greep langs de onderarm en weg van de palm.
            GripPose(arm.side, controller, out var gripPos, out var grip);
            var forearmDir = grip * ForearmInGrip;
            var palm = grip * (arm.side > 0f ? Vector3.right : Vector3.left);   // palm wijst naar de greep
            var wrist = gripPos - (forearmDir * wristToGrip + palm * palmDepth) * scale;

            // 3. Schouder heft mee als de hand boven schouderhoogte komt (niet bij vooruit reiken: dan zou de
            //    schouder naar voren schuiven en buigt de elleboog terwijl de echte arm gestrekt is).
            var aboveShoulder = Mathf.Clamp01((wrist.y - arm.upper.position.y) / (0.3f * scale));
            if (arm.shoulder != null && shoulderFollow > 0f && aboveShoulder > 0f)
            {
                var clavicle = arm.upper.position - arm.shoulder.position;
                var reach = Quaternion.FromToRotation(clavicle, wrist - arm.shoulder.position);
                var follow = Quaternion.Slerp(Quaternion.identity, reach, shoulderFollow * aboveShoulder);
                follow.ToAngleAxis(out var angle, out var axis);
                if (angle > 180f) angle -= 360f;
                angle = Mathf.Clamp(angle, -shoulderMaxAngle, shoulderMaxAngle);
                arm.shoulder.rotation = Quaternion.AngleAxis(angle, axis) * arm.shoulder.rotation;
            }

            // 4. Elleboog: analytisch, in het vlak door schouder en pols, naar de hint (buiten-onder-achter).
            var outward = arm.side > 0f ? -transform.right : transform.right;   // links ligt aan -right
            var raised = Mathf.Clamp01((wrist.y - arm.upper.position.y) / (0.3f * scale));
            var hint = outward * (elbowHint.x + elbowOutWhenRaised * raised) + transform.up * elbowHint.y
                       + transform.forward * elbowHint.z;
            // Stretch: reikt de speler verder dan de arm van het model, dan rekt hij een beetje uit (hand blijft op de controller).
            var armLength = (arm.lower.position - arm.upper.position).magnitude + (arm.hand.position - arm.lower.position).magnitude;
            var stretch = Mathf.Clamp((wrist - arm.upper.position).magnitude / armLength, 1f, maxArmStretch);
            if (stretch > 1f)
            {
                arm.lower.localPosition = arm.lowerRestPos * stretch;
                arm.hand.localPosition = arm.handRestPos * stretch;
            }
            SolveTwoBone(arm.upper, arm.lower, arm.hand, wrist, hint);

            // 5. Hand op de controller; de draaiing langs de onderarm deels in de onderarm, knik begrensd.
            var target = grip * arm.handOffset;
            var axisWorld = (arm.hand.position - arm.lower.position).normalized;
            var straight = arm.hand.rotation;                       // hand recht in het verlengde van de onderarm
            var delta = target * Quaternion.Inverse(straight);
            SwingTwist(delta, axisWorld, out var swing, out var twist);
            arm.lower.rotation = Quaternion.Slerp(Quaternion.identity, twist, forearmTwist) * arm.lower.rotation;
            swing.ToAngleAxis(out var bend, out var bendAxis);
            if (bend > 180f) bend -= 360f;
            if (Mathf.Abs(bend) > maxWristBend)
                swing = Quaternion.AngleAxis(Mathf.Sign(bend) * maxWristBend, bendAxis);
            arm.hand.rotation = swing * twist * straight;
        }

        /// <summary>
        /// Grip-pose van de controller (hoe hij in de hand ligt). Het object "Left/Right Controller" van de XRI-template
        /// volgt eerst de aim-pose (pointerPosition/-Rotation: de richting van de straal, vooraan op de controller),
        /// en die staat schuin en verder naar voren dan de hand. Daarom lezen we de grip-pose (devicePosition/-Rotation)
        /// rechtstreeks van het toestel, in dezelfde tracking-ruimte (de ouder van de controller, "Camera Offset").
        /// Zonder getrackt toestel (bv. tests met een vaste pose) valt dit terug op de transform van de controller.
        /// </summary>
        static void GripPose(float side, Transform controller, out Vector3 position, out Quaternion rotation)
        {
            var device = side > 0f ? XRController.leftHand : XRController.rightHand;
            var space = controller.parent;
            if (device != null && device.added && space != null && device.isTracked.isPressed)
            {
                position = space.TransformPoint(device.devicePosition.ReadValue());
                rotation = space.rotation * device.deviceRotation.ReadValue();
                return;
            }
            position = controller.position;
            rotation = controller.rotation;
        }

        /// <summary>Splitst q in een draaiing rond 'axis' (twist) en de rest (swing): q = swing * twist.</summary>
        static void SwingTwist(Quaternion q, Vector3 axis, out Quaternion swing, out Quaternion twist)
        {
            var r = new Vector3(q.x, q.y, q.z);
            var p = Vector3.Project(r, axis);
            twist = new Quaternion(p.x, p.y, p.z, q.w);
            var len = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
            twist = len < 1e-6f ? Quaternion.identity : new Quaternion(twist.x / len, twist.y / len, twist.z / len, twist.w / len);
            swing = q * Quaternion.Inverse(twist);
        }

        /// <summary>
        /// Analytische two-bone IK: bovenarm a, onderarm b, pols c naar 'target'; de elleboog ligt in het vlak door
        /// schouder en doel, aan de kant van 'hint' (een richting). Verwacht de botten in rustpose (zie SolveArm).
        /// </summary>
        internal static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            var aPos = a.position;
            var lenA = (b.position - aPos).magnitude;
            var lenB = (c.position - b.position).magnitude;
            var toTarget = target - aPos;
            var dist = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(lenA - lenB) + 1e-3f, lenA + lenB - 1e-4f);
            var dir = toTarget.normalized;
            var bendDir = Vector3.ProjectOnPlane(hint, dir);
            if (bendDir.sqrMagnitude < 1e-8f)
                bendDir = Vector3.ProjectOnPlane(Vector3.down, dir);
            bendDir.Normalize();

            var cosA = Mathf.Clamp((lenA * lenA + dist * dist - lenB * lenB) / (2f * lenA * dist), -1f, 1f);
            var elbow = aPos + dir * (lenA * cosA) + bendDir * (lenA * Mathf.Sqrt(1f - cosA * cosA));
            var wrist = aPos + dir * dist;

            a.rotation = Quaternion.FromToRotation(b.position - aPos, elbow - aPos) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, wrist - b.position) * b.rotation;
        }
    }
}
