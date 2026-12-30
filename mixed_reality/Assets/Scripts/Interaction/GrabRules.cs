using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Realistisch oppakken, voor elk grijpbaar voorwerp in de game (XRGrabInteractable):
    /// - alleen binnen handbereik: de straal van de controller kan voorwerpen niet meer aanwijzen of vastpakken.
    ///   Zo kan je ook geen stoelen meer van ver uit de map trekken, en trilt de controller niet bij elk voorwerp
    ///   waar de straal over gaat. Knoppen, deuren en het menu werken nog steeds zoals voorheen;
    /// - niet door muren: een vastgehouden voorwerp volgt de hand met fysica (Velocity Tracking) en botst dus met
    ///   muren en meubels. Duw je de hand ver door een muur, dan laat je het voorwerp los;
    /// - een vastgehouden voorwerp botst niet met je eigen lichaam, zodat je het tegen je aan kunt houden;
    /// - een losgelaten voorwerp valt altijd: het mag niet in de lucht blijven 'slapen', en een vastgeprikt briefje
    ///   dat je van het prikbord haalt, blijft niet zweven;
    /// - hoge voorwerpen (stoelen, vuilbakken) hebben hun gewicht onderaan: ze schuiven als je ertegen loopt.
    /// Zet zichzelf op bij het laden van elke scene en vangt ook voorwerpen die later verschijnen (automaat).
    /// Er is dus geen aanpassing in de scenes of prefabs nodig.
    /// </summary>
    public class GrabRules : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
    {
        [Tooltip("Zo dicht (m) moet de hand bij een voorwerp zijn om het aan te wijzen of vast te pakken.")]
        [SerializeField] float reach = 0.25f;
        [Tooltip("Een vastgehouden voorwerp laat je pas los als de hand zo ver (m) weg is, bv. als de hand door een " +
                 "muur gaat en het voorwerp blijft hangen. Ruimer dan 'reach': het voorwerp volgt de hand met fysica.")]
        [SerializeField] float holdReach = 0.5f;

        static GrabRules instance;
        readonly HashSet<XRGrabInteractable> configured = new();
        readonly HashSet<XRInteractionManager> managers = new();
        Collider[] playerColliders = new Collider[0];

        public bool canProcess => isActiveAndEnabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Setup();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Setup();

        static void Setup()
        {
            if (instance == null)
            {
                var go = new GameObject(nameof(GrabRules));
                DontDestroyOnLoad(go);
                instance = go.AddComponent<GrabRules>();
            }
            instance.Scan();
        }

        void Scan()
        {
            var origin = FindAnyObjectByType<XROrigin>();
            playerColliders = origin != null ? origin.GetComponentsInChildren<Collider>(true) : new Collider[0];

            foreach (var manager in FindObjectsByType<XRInteractionManager>(FindObjectsInactive.Include))
                if (managers.Add(manager))
                    manager.interactableRegistered += OnRegistered;
            foreach (var grab in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include))
                Configure(grab);
        }

        void OnRegistered(InteractableRegisteredEventArgs args)
        {
            if (args.interactableObject is XRGrabInteractable grab)
                Configure(grab);
        }

        void Configure(XRGrabInteractable grab)
        {
            if (grab == null || !configured.Add(grab))
                return;
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.hoverFilters.Add(this);
            grab.selectFilters.Add(this);
            grab.selectEntered.AddListener(OnGrabbed);
            grab.selectExited.AddListener(OnReleased);
            LowerCenterOfMass(grab);
        }

        /// <summary>
        /// Hoge losse voorwerpen (stoelen, vuilbakken, rugzakken, brandblussers) hebben hun gewicht onderaan. Zonder dit
        /// kiept een stoel om zodra je er met je lichaam tegen loopt; nu schuift hij, en valt hij nog wel bij een echte duw.
        /// </summary>
        static void LowerCenterOfMass(XRGrabInteractable grab)
        {
            var body = grab.GetComponent<Rigidbody>();
            if (body == null || grab.colliders.Count == 0)
                return;
            var bounds = grab.colliders[0].bounds;
            foreach (var c in grab.colliders)
                if (c != null)
                    bounds.Encapsulate(c.bounds);
            if (bounds.size.y < 0.3f || bounds.size.y < 0.8f * Mathf.Max(bounds.size.x, bounds.size.z))
                return;   // plat of laag: daar verandert niets aan
            var low = new Vector3(bounds.center.x, bounds.min.y + 0.25f * bounds.size.y, bounds.center.z);
            body.centerOfMass = body.transform.InverseTransformPoint(low);
        }

        // --- alleen binnen handbereik ---

        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) =>
            InReach(interactor, interactable);

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) =>
            InReach(interactor, interactable);

        bool InReach(IXRInteractor interactor, IXRInteractable interactable)
        {
            if (interactable is not XRGrabInteractable grab)
                return true;
            var hand = interactor.transform.position;
            var max = interactor is IXRSelectInteractor selector && grab.interactorsSelecting.Contains(selector)
                ? holdReach : reach;
            foreach (var c in grab.colliders)
            {
                if (c == null || !c.enabled || c.isTrigger)
                    continue;
                // ClosestPoint kan niet met een niet-convexe MeshCollider: dan de bounding box.
                var point = c is MeshCollider { convex: false } ? c.bounds.ClosestPoint(hand) : c.ClosestPoint(hand);
                if ((point - hand).sqrMagnitude <= max * max)
                    return true;
            }
            return false;
        }

        // --- niet botsen met het eigen lichaam terwijl je het vasthoudt ---

        void OnGrabbed(SelectEnterEventArgs args)
        {
            if (args.interactableObject is XRGrabInteractable grab)
                IgnorePlayer(grab, true);
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (args.interactableObject is XRGrabInteractable grab && !grab.isSelected)
            {
                StartCoroutine(RestoreWhenClear(grab));
                StartCoroutine(KeepAwake(grab));
            }
        }

        /// <summary>
        /// Een losgelaten voorwerp moet vallen. Laat je het stil los, dan kan de fysica het meteen laten 'slapen' en
        /// blijft het in de lucht hangen (zwevende stoelen). Daarom een seconde wakker houden.
        /// </summary>
        IEnumerator KeepAwake(XRGrabInteractable grab)
        {
            var body = grab.GetComponent<Rigidbody>();
            if (body == null)
                yield break;
            // Vastgeprikt (kinematisch, bv. een briefje op het prikbord): eenmaal eraf gehaald valt het gewoon.
            // XRI zet isKinematic pas bij het loslaten terug, dus één fysicastap wachten.
            var wait = new WaitForFixedUpdate();
            yield return wait;
            if (grab == null || grab.isSelected)
                yield break;
            body.isKinematic = false;
            for (var t = 0f; t < 1f && grab != null && !grab.isSelected; t += Time.fixedDeltaTime)
            {
                if (!body.isKinematic)
                    body.WakeUp();
                yield return wait;
            }
        }

        /// <summary>Pas weer botsen met de speler als het losgelaten voorwerp niet meer in het lichaam zit.</summary>
        IEnumerator RestoreWhenClear(XRGrabInteractable grab)
        {
            var wait = new WaitForFixedUpdate();
            while (grab != null && !grab.isSelected && OverlapsPlayer(grab))
                yield return wait;
            if (grab != null && !grab.isSelected)
                IgnorePlayer(grab, false);
        }

        bool OverlapsPlayer(XRGrabInteractable grab)
        {
            foreach (var c in grab.colliders)
                foreach (var p in playerColliders)
                    if (c != null && p != null && c.enabled && p.enabled && c.bounds.Intersects(p.bounds))
                        return true;
            return false;
        }

        void IgnorePlayer(XRGrabInteractable grab, bool ignore)
        {
            foreach (var c in grab.colliders)
                foreach (var p in playerColliders)
                    if (c != null && p != null)
                        Physics.IgnoreCollision(c, p, ignore);
        }
    }
}
