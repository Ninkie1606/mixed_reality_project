using UnityEngine;
using UnityEngine.SceneManagement;
using VRSchool.Visual;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Bewegings-tutorial, het eerste stukje van de onboarding (daarna volgen de graffiti met de besturing en DoorHint).
    /// De graffiti hangt naast de voordeur, maar om daar te geraken moet je al kunnen lopen. Blijft de speler na de
    /// wake-up intro <see cref="WaitSeconds"/> lang op de startplek staan, dan verschijnt voor hem een korte uitleg
    /// ("Push the LEFT STICK to walk"). Zodra hij een stukje gelopen of geteleporteerd is, verdwijnt ze voorgoed.
    /// Wie meteen wegloopt, ziet niets. Zelfde bord als DoorHint en de gedachte-ondertitel (HintPanel), met een zachte fade.
    /// Installeert zichzelf in elke scene met een WakeUpIntro (Main), dus er is geen aanpassing in de scenes nodig.
    /// </summary>
    public class MoveHint : MonoBehaviour
    {
        const string Line1 = "Push the <b>LEFT STICK</b> to walk";
        const string Line2 = "<size=70%>right stick: turn, push it forward to teleport</size>";

        const float WaitSeconds = 6f;         // na de intro: eerst de eerste gedachten en het gsm-bericht laten landen
        const float StandStill = 0.6f;        // zo weinig bewogen (horizontaal) telt als "staat nog op de startplek"
        const float Learned = 1.2f;           // zo ver gelopen: de les is geleerd
        const float FadeSeconds = 0.9f;       // zelfde als DoorHint en de gedachte-ondertitel
        const float FromEyes = VRSchool.UI.ReadingComfort.TextDistance;   // rustige leesafstand; het bord schaalt mee
        const float AboveEyes = 0.14f;        // zoals DoorHint: boven de kijkrichting, de gedachte-ondertitel staat eronder
        const float FollowSpeed = 3f;         // volgt het hoofd zacht (lazy follow), geen tekst die aan je gezicht plakt

        static bool learned;                  // per run: Play again / Restart = een nieuwe speler, die krijgt de hint opnieuw

        Camera cam;
        HintPanel panel;
        Vector3 startPosition;
        bool introDone;
        float waited, alpha, nextIntroCheck, yaw;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAdd();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            learned = false;   // nieuwe run (Play again, Restart): nieuwe speler
            TryAdd();
        }

        static void TryAdd()
        {
            if (learned || FindAnyObjectByType<MoveHint>() != null || FindAnyObjectByType<WakeUpIntro>() == null)
                return;
            new GameObject("MoveHint").AddComponent<MoveHint>();
        }

        void Awake() => panel = new HintPanel(transform, $"{Line1}\n{Line2}");

        void Update()
        {
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            if (cam == null)
                return;
            var eye = cam.transform.position;

            // Wachten tot het hoofdmenu en de wake-up intro voorbij zijn; dan geldt de plek van de speler als startplek.
            if (!introDone)
            {
                if (Time.unscaledTime < nextIntroCheck)
                    return;
                nextIntroCheck = Time.unscaledTime + 0.5f;
                if (FindAnyObjectByType<WakeUpIntro>() != null)
                    return;
                introDone = true;
                startPosition = eye;
                yaw = cam.transform.eulerAngles.y;
            }

            var moved = eye - startPosition;
            moved.y = 0f;
            if (moved.magnitude >= Learned)
                learned = true;
            if (learned)
            {
                Fade(0f);
                if (alpha <= 0f)
                    Destroy(gameObject);
                return;
            }

            waited += Time.deltaTime;
            Fade(waited >= WaitSeconds && moved.magnitude < StandStill ? 1f : 0f);
            if (alpha > 0f)
                Place(eye);
        }

        void Place(Vector3 eye)
        {
            yaw = Mathf.LerpAngle(yaw, cam.transform.eulerAngles.y, 1f - Mathf.Exp(-FollowSpeed * Time.deltaTime));
            var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            panel.Place(eye + dir * FromEyes + Vector3.up * (AboveEyes * FromEyes),
                Quaternion.LookRotation(dir, Vector3.up), FromEyes);   // canvas is leesbaar vanaf zijn -z
        }

        void Fade(float target)
        {
            alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime / FadeSeconds);
            panel.SetAlpha(alpha);
        }

        void OnDestroy() => panel?.Destroy();
    }
}
