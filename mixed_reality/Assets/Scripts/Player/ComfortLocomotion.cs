using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using VRSchool.Visual;

namespace VRSchool.Player
{
    /// <summary>
    /// VR-comfort: lopen en draaien met de joystick versnellen geleidelijk in plaats van meteen op volle snelheid
    /// te starten. Een plotse sprong in snelheid is wat het meest misselijk maakt; dit zacht inzetten
    /// (ease-in over <see cref="rampSeconds"/>) samen met een rustige topsnelheid voelt natuurlijker aan.
    /// De topsnelheden zelf staan op de providers in de XR Origin (zie VRSchoolComfortSetup).
    /// Zolang de wake-up intro loopt (zwart beeld) staan lopen en draaien stil: wie niets ziet, mag ook niet
    /// wegwandelen, anders begin je het verhaal ergens anders dan bedoeld.
    /// Installeert zichzelf bij elke XR Origin met een ContinuousMoveProvider.
    /// </summary>
    public class ComfortLocomotion : MonoBehaviour
    {
        [Tooltip("Zoveel seconden duurt het om van stilstand op volle snelheid te komen.")]
        [SerializeField] float rampSeconds = 0.45f;
        [Tooltip("Startsnelheid als fractie van de topsnelheid: niet 0, anders voelt de stick traag aan.")]
        [SerializeField, Range(0f, 1f)] float startFraction = 0.3f;

        ContinuousMoveProvider move;
        ContinuousTurnProvider turn;
        float moveTop, turnTop;
        float moveTime, turnTime;
        bool introRunning = true;
        float nextIntroCheck;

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
            foreach (var provider in FindObjectsByType<ContinuousMoveProvider>(FindObjectsSortMode.None))
                if (provider.GetComponentInParent<ComfortLocomotion>() == null &&
                    provider.transform.root.GetComponentInChildren<ComfortLocomotion>() == null)
                    provider.transform.root.gameObject.AddComponent<ComfortLocomotion>();
        }

        void Awake()
        {
            move = GetComponentInChildren<ContinuousMoveProvider>(true);
            turn = GetComponentInChildren<ContinuousTurnProvider>(true);
            if (move != null)
                moveTop = move.moveSpeed;
            if (turn != null)
                turnTop = turn.turnSpeed;
        }

        void OnDisable()
        {
            // topsnelheden terugzetten, zodat niets anders een verlaagde waarde ziet
            if (move != null)
                move.moveSpeed = moveTop;
            if (turn != null)
                turn.turnSpeed = turnTop;
        }

        void Update()
        {
            // De intro verdwijnt één keer en komt niet terug: daarna hoeft er niet meer gezocht te worden.
            if (introRunning && Time.unscaledTime >= nextIntroCheck)
            {
                nextIntroCheck = Time.unscaledTime + 0.2f;
                introRunning = FindAnyObjectByType<WakeUpIntro>() != null;
            }
            var factor = introRunning ? 0f : 1f;
            if (move != null)
                move.moveSpeed = moveTop * factor * Ramp(move, ref moveTime);
            if (turn != null)
                turn.turnSpeed = turnTop * factor * Ramp(turn, ref turnTime);
        }

        float Ramp(LocomotionProvider provider, ref float time)
        {
            time = provider.locomotionState == LocomotionState.Moving ? time + Time.deltaTime : 0f;
            var t = rampSeconds > 0f ? Mathf.Clamp01(time / rampSeconds) : 1f;
            return Mathf.Lerp(startFraction, 1f, t * t * (3f - 2f * t));
        }
    }
}
