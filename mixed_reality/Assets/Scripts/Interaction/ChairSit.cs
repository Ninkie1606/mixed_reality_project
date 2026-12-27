using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using VRSchool.Visual;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Zitten op een stoel. Sta naast een stoel (die rechtop staat en die je niet vasthebt) en druk op A (rechts):
    /// de speler komt op de stoel terecht, kijkend in de richting van de stoel, met het zicht een stuk lager.
    /// Nog eens A, de joystick gebruiken of wegwandelen: weer rechtstaan. In de Editor/simulator ook met C.
    /// Niet op X: die opent de gsm (GsmToggleController), anders ging je zitten als je in de klas of refter je gsm pakte.
    /// Terwijl je zit, ligt de stoel stil (kinematic) en lopen en draaien met de stick staan uit.
    /// Installeert zichzelf in elke scene met stoelen, dus er is geen aanpassing in de scenes nodig.
    /// </summary>
    public class ChairSit : MonoBehaviour
    {
        static readonly string[] ChairNames = { "SM_Class_Chair_A", "SM_Cafe_Chair", "SM_Class_OfficeChair" };

        const float ReachDistance = 0.75f;   // horizontale afstand hoofd - zitvlak om te mogen gaan zitten
        const float SeatDrop = 0.45f;        // zoveel lager komt het zicht als je zit
        const float LeaveDistance = 0.55f;   // fysiek zo ver wegwandelen = rechtstaan
        const float HintLinger = 0.8f;
        const float FadeSpeed = 3f;
        static readonly Color32 Panel = new(12, 12, 16, 235);

        readonly List<Transform> chairs = new();
        Camera cam;
        XROrigin rig;
        InputAction toggle;
        InputAction stick;
        TextMeshPro text;
        Transform nearest;
        float lingered;
        float alpha;

        Transform seat;                  // de stoel waarop we zitten (null = rechtop)
        Rigidbody seatBody;
        bool seatWasKinematic;
        Vector3 seatHead;                // hoofdpositie bij het gaan zitten
        readonly List<Behaviour> pausedProviders = new();
        readonly List<(Collider, Collider)> ignored = new();
        float standCooldown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAdd();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryAdd();

        static void TryAdd()
        {
            if (FindAnyObjectByType<ChairSit>() != null || FindAnyObjectByType<XROrigin>() == null)
                return;
            if (!FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None).Any(IsChair))
                return;
            new GameObject("ChairSit").AddComponent<ChairSit>();
        }

        static bool IsChair(Component c) => ChairNames.Any(n => c.name.StartsWith(n));

        void Awake()
        {
            foreach (var grab in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include))
                if (IsChair(grab))
                    chairs.Add(grab.transform);

            toggle = new InputAction("SitToggle", InputActionType.Button);
            toggle.AddBinding("<XRController>{RightHand}/primaryButton");
            toggle.AddBinding("<Keyboard>/c");
            toggle.performed += _ => OnToggle();

            stick = new InputAction("SitStick", InputActionType.Value);
            stick.AddBinding("<XRController>{LeftHand}/primary2DAxis");
            stick.AddBinding("<XRController>{RightHand}/primary2DAxis");

            var go = new GameObject("Text");
            go.transform.SetParent(transform, false);
            text = go.AddComponent<TextMeshPro>();
            text.fontSize = 0.45f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(1.6f, 0.3f);
            text.color = new Color(1f, 1f, 1f, 0f);
            go.SetActive(false);
        }

        void OnEnable()
        {
            toggle.Enable();
            stick.Enable();
        }

        void OnDisable()
        {
            toggle.Disable();
            stick.Disable();
            if (seat != null)
                StandUp();
        }

        void OnDestroy()
        {
            toggle.Dispose();
            stick.Dispose();
        }

        void Update()
        {
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            if (rig == null)
                rig = FindAnyObjectByType<XROrigin>();
            if (cam == null || rig == null || FindAnyObjectByType<WakeUpIntro>() != null)
            {
                Fade(0f);
                return;
            }

            standCooldown -= Time.deltaTime;
            if (seat != null)
            {
                // de stick gebruiken of fysiek wegwandelen = rechtstaan
                var walkedAway = Flat(cam.transform.position - seatHead).magnitude > LeaveDistance;
                if ((stick.ReadValue<Vector2>().magnitude > 0.5f && standCooldown <= 0f) || walkedAway)
                    StandUp();
                Fade(0f);
                return;
            }

            var candidate = Nearest(cam.transform.position);
            if (candidate != nearest)
            {
                nearest = candidate;
                lingered = 0f;
            }
            lingered = nearest != null ? lingered + Time.deltaTime : 0f;
            Fade(nearest != null && lingered >= HintLinger ? 1f : 0f);
            if (nearest != null && alpha > 0f)
                PlaceHint(nearest);
        }

        Transform Nearest(Vector3 eye)
        {
            Transform best = null;
            var bestDistance = ReachDistance;
            foreach (var chair in chairs)
            {
                if (chair == null || !chair.gameObject.activeInHierarchy)
                    continue;
                if (Vector3.Dot(chair.up, Vector3.up) < 0.9f)            // omgevallen
                    continue;
                var grab = chair.GetComponent<XRGrabInteractable>();
                if (grab != null && grab.isSelected)                       // vastgehouden
                    continue;
                var d = Flat(SeatPoint(chair) - eye).magnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = chair;
                }
            }
            return best;
        }

        static Bounds ChairBounds(Transform chair)
        {
            var renderers = chair.GetComponentsInChildren<Renderer>();
            var b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(chair.position, Vector3.zero);
            foreach (var r in renderers.Skip(1))
                b.Encapsulate(r.bounds);
            return b;
        }

        // midden van het zitvlak: de rugleuning zit achteraan (tegen chair.forward in), dus iets naar voren
        static Vector3 SeatPoint(Transform chair)
        {
            var c = ChairBounds(chair).center;
            return new Vector3(c.x, chair.position.y, c.z) + chair.forward * 0.05f;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void OnToggle()
        {
            if (cam == null || rig == null)
                return;
            if (seat != null)
                StandUp();
            else if (nearest != null)
                SitOn(nearest);
        }

        void SitOn(Transform chair)
        {
            seat = chair;
            seatBody = chair.GetComponent<Rigidbody>();
            if (seatBody != null)
            {
                seatWasKinematic = seatBody.isKinematic;
                seatBody.isKinematic = true;
            }
            // geen botsing tussen de speler en de stoel waar hij op zit
            var playerColliders = rig.GetComponentsInChildren<Collider>().Concat(rig.GetComponents<CharacterController>()).Distinct().ToArray();
            foreach (var a in playerColliders)
            foreach (var b in chair.GetComponentsInChildren<Collider>())
            {
                Physics.IgnoreCollision(a, b, true);
                ignored.Add((a, b));
            }

            // lopen en draaien met de stick pauzeren (teleport en grijpen blijven gewoon werken)
            pausedProviders.Clear();
            foreach (var provider in rig.GetComponentsInChildren<LocomotionProvider>())
                if (provider.enabled && provider.GetType().Name is "DynamicMoveProvider" or "ContinuousMoveProvider"
                        or "ContinuousTurnProvider" or "SnapTurnProvider")
                {
                    provider.enabled = false;
                    pausedProviders.Add(provider);
                }

            // draaien zodat de speler in de richting van de stoel kijkt, en het hoofd boven het zitvlak zetten
            var yaw = Vector3.SignedAngle(Flat(cam.transform.forward), Flat(chair.forward), Vector3.up);
            rig.RotateAroundCameraUsingOriginUp(yaw);
            var head = cam.transform.position;
            var target = SeatPoint(chair);
            rig.transform.position += new Vector3(target.x - head.x, 0f, target.z - head.z);
            var offset = rig.CameraFloorOffsetObject.transform;
            offset.localPosition -= Vector3.up * SeatDrop;

            seatHead = cam.transform.position;
            standCooldown = 0.6f;
            Fade(0f);
        }

        void StandUp()
        {
            if (rig != null)
                rig.CameraFloorOffsetObject.transform.localPosition += Vector3.up * SeatDrop;
            foreach (var provider in pausedProviders)
                if (provider != null)
                    provider.enabled = true;
            pausedProviders.Clear();
            foreach (var (a, b) in ignored)
                if (a != null && b != null)
                    Physics.IgnoreCollision(a, b, false);
            ignored.Clear();
            if (seatBody != null)
                seatBody.isKinematic = seatWasKinematic;
            seat = null;
            seatBody = null;
            nearest = null;
            lingered = 0f;
        }

        void PlaceHint(Transform chair)
        {
            var eye = cam.transform.position;
            var p = SeatPoint(chair) + Vector3.up * 0.95f;
            var toEye = Flat(eye - p);
            var dir = toEye.sqrMagnitude > 1e-4f ? toEye.normalized : -chair.forward;
            text.transform.position = p + dir * 0.15f;
            text.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);   // TMP is leesbaar vanaf zijn -z
        }

        void Fade(float target)
        {
            var next = Mathf.MoveTowards(alpha, target, FadeSpeed * Time.deltaTime);
            if (Mathf.Approximately(next, alpha) && text.gameObject.activeSelf == next > 0f)
                return;
            alpha = next;
            text.gameObject.SetActive(alpha > 0f);
            var c = Panel;
            c.a = (byte)(Panel.a * alpha);
            text.text = $"<mark=#{ColorUtility.ToHtmlStringRGBA(c)} padding=\"24,24,10,10\">Press <b>A</b> to sit down</mark>";
            text.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
