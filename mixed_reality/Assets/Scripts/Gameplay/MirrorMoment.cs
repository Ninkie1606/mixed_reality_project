using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRSchool.Notifications;

namespace VRSchool.Gameplay
{
    /// <summary>
    /// Het spiegelmoment: wie in de toiletten even in de spiegel naar zichzelf kijkt (dichtbij, recht ervoor,
    /// <see cref="lookSeconds"/> lang), krijgt één keer een gedachte van Noah. De reflectie zelf: PlayerMirrorReflection.
    /// Tekst uit de reservegedachten (docs/verhaal/verhaal_en_berichten.md, sectie 4 scène 4 en sectie 8).
    /// Wacht tot er even geen gesprek of andere gedachte loopt (<see cref="quietSeconds"/>: tussen twee berichten van een
    /// gesprek is de gsm heel kort vrij, daar mag de gedachte niet tussen). Installeert zichzelf in elke scene met spiegels.
    /// </summary>
    public class MirrorMoment : MonoBehaviour
    {
        public const string ThoughtText = "Sometimes I don't even recognize myself anymore.";

        const string MirrorName = "MirrorSurface";
        const float MaxDistance = 1.6f;    // van de ogen tot het spiegelvlak
        const float MinFacing = 0.7f;      // cos van de hoek tussen kijkrichting en spiegel (ongeveer 45 graden)

        [SerializeField] float lookSeconds = 1.5f;
        [SerializeField] float quietSeconds = 2f;

        readonly List<Transform> mirrors = new();
        Camera cam;
        float looked, quiet;
        bool done;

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
            if (FindAnyObjectByType<MirrorMoment>() != null)
                return;
            var go = new GameObject("MirrorMoment");
            var moment = go.AddComponent<MirrorMoment>();
            if (moment.mirrors.Count == 0)
                Destroy(go);
        }

        void Awake()
        {
            for (var i = 0; i < SceneManager.sceneCount; i++)
                foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name == MirrorName && !IsMirrorCopy(t))
                            mirrors.Add(t);
        }

        // In de gespiegelde kopieën zitten geen spiegels meer, maar voor de zekerheid: alleen echte spiegelvlakken.
        static bool IsMirrorCopy(Transform t)
        {
            for (var p = t.parent; p != null; p = p.parent)
                if (p.name == "MirrorWorld")
                    return true;
            return false;
        }

        void Update()
        {
            if (done)
                return;
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            if (cam == null)
                return;

            var manager = NotificationManager.Instance;
            quiet = manager != null && !manager.IsBusy ? quiet + Time.deltaTime : 0f;
            looked = LookingAtMirror(cam.transform) ? looked + Time.deltaTime : 0f;
            if (looked < lookSeconds || quiet < quietSeconds)
                return;   // blijft klaarstaan tot het stil is, zolang de speler blijft kijken

            done = true;
            NotificationManager.Show(CreateThought());
            enabled = false;
        }

        bool LookingAtMirror(Transform eye)
        {
            foreach (var mirror in mirrors)
            {
                if (mirror == null || !mirror.gameObject.activeInHierarchy)
                    continue;
                var normal = -mirror.forward;               // wijst de kamer in (zie VRSchoolMirrors.AddMirror)
                var offset = eye.position - mirror.position;
                var distance = Vector3.Dot(offset, normal);
                if (distance <= 0.05f || distance > MaxDistance)
                    continue;
                var size = mirror.lossyScale;
                if (Mathf.Abs(Vector3.Dot(offset, mirror.right)) > Mathf.Abs(size.x) * 0.5f)
                    continue;                               // naast de spiegel
                if (Vector3.Dot(eye.forward, -normal) >= MinFacing)
                    return true;
            }
            return false;
        }

        static NotificationData CreateThought()
        {
            var thought = ScriptableObject.CreateInstance<NotificationData>();
            thought.name = "4_Gedachte_Spiegel";
            thought.kind = MessageKind.Thought;
            thought.sender = "Thought";
            thought.senderColor = new Color(0.6f, 0.75f, 0.95f);   // zelfde kleur als de andere gedachten
            thought.message = ThoughtText;
            thought.displayDuration = 5f;
            thought.triggerHaptics = false;
            return thought;
        }
    }
}
