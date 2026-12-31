using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRSchool.Visual;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Deur-tutorial: zolang de speler nog geen enkele deur geopend heeft, verschijnt bij een gesloten deur waar hij
    /// voor blijft staan een korte uitleg ("Squeeze the GRIP button to open the door"). Zodra er één deur opengaat,
    /// verdwijnt de hint voorgoed. In de praktijk is dat de voordeur van de school, na de graffiti met de besturing.
    /// Deuren openen via XRI "select", en dat is op de Quest-controllers de grip-knop (niet de trigger).
    /// Installeert zichzelf in elke scene met deuren, dus er is geen aanpassing in de scenes nodig.
    /// </summary>
    public class DoorHint : MonoBehaviour
    {
        const string Line1 = "Squeeze the <b>GRIP</b> button to open the door";
        const string Line2 = "<size=70%>(the button under your middle finger)</size>";

        const float MinDoorHeight = 1.6f;     // kastjes en lockers zijn ook SwingDoors: alleen echte deuren
        const float ShowDistance = 2.0f;      // horizontale afstand camera - deur
        const float LingerSeconds = 1.2f;     // eerst even blijven staan: wie gewoon doorloopt, krijgt geen tekst
        const float FadeSeconds = 0.9f;       // zelfde zachte fade als de gedachte-ondertitel (ThoughtSubtitleView)
        const float AboveEyes = 0.14f;        // boven de kijkrichting (als hoek: tan ~8°); de gedachte-ondertitel staat eronder
        const float TowardPlayer = 0.75f;     // ruim voor de deur, zodat grepen en deurbladen de tekst niet doorsnijden
        const float MaxFromEyes = VRSchool.UI.ReadingComfort.TextDistance;   // het bord schaalt mee: even groot in beeld
        const float MinFromEyes = 1.0f;       // nooit dichterbij: anders staat de tekst vlak voor je ogen

        static bool doorOpenedOnce;           // per run: Play again / Restart = een nieuwe speler, die krijgt de hint opnieuw

        readonly List<SwingDoor> doors = new();
        Camera cam;
        HintPanel panel;                      // zelfde bord als MoveHint en de gedachte-ondertitel
        SwingDoor current;
        float lingered;
        float alpha;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // Ook bij het herladen van de scene (Play again, Restart): die start enkel AfterSceneLoad niet opnieuw.
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            doorOpenedOnce = false;   // nieuwe run: nieuwe speler
            Install();
        }

        static void Install()
        {
            if (doorOpenedOnce || FindAnyObjectByType<DoorHint>() != null)
                return;
            if (FindObjectsByType<SwingDoor>(FindObjectsInactive.Exclude).Length == 0)
                return;
            new GameObject("DoorHint").AddComponent<DoorHint>();
        }

        void Awake()
        {
            // Alleen deuren die dicht beginnen: de schoolpoort staat bij de start al open en telt niet als "geopend".
            foreach (var door in FindObjectsByType<SwingDoor>(FindObjectsInactive.Exclude))
                if (!door.IsOpen && Height(door) >= MinDoorHeight)
                    doors.Add(door);

            // bovenop alles getekend: ook als je tegen de deur staat en het bord dus vóór de deur zweeft,
            // snijdt geen deurblad, glas of klink het door
            panel = new HintPanel(transform, $"{Line1}\n{Line2}");
        }

        static float Height(SwingDoor door)
        {
            var renderers = door.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return 0f;
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1))
                b.Encapsulate(r.bounds);
            return b.size.y;
        }

        void Update()
        {
            if (!doorOpenedOnce && doors.Any(d => d != null && d.IsOpen))
                doorOpenedOnce = true;
            if (doorOpenedOnce)
            {
                Fade(0f);
                if (alpha <= 0f)
                    Destroy(gameObject);
                return;
            }

            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            // niet tijdens het zwarte intro-beeld
            if (cam == null || FindAnyObjectByType<WakeUpIntro>() != null)
            {
                Fade(0f);
                return;
            }

            var nearest = Nearest(cam.transform.position);
            if (nearest != current)
            {
                current = nearest;
                lingered = 0f;
            }
            lingered = current != null ? lingered + Time.deltaTime : 0f;
            Fade(current != null && lingered >= LingerSeconds ? 1f : 0f);
            if (current != null && alpha > 0f)
                Place(current, cam.transform.position);
        }

        SwingDoor Nearest(Vector3 eye)
        {
            SwingDoor best = null;
            var bestDistance = ShowDistance;
            foreach (var door in doors)
            {
                if (door == null || !door.isActiveAndEnabled || door.IsOpen)
                    continue;
                var d = door.transform.position - eye;
                d.y = 0f;
                if (d.magnitude < bestDistance)
                {
                    bestDistance = d.magnitude;
                    best = door;
                }
            }
            return best;
        }

        void Place(SwingDoor door, Vector3 eye)
        {
            // midden van de deur (bij een dubbele deur: tussen beide bladen), op klinkhoogte, iets naar de speler toe;
            // altijd naar de speler gedraaid
            var leaves = doors.Where(d => d != null && d.transform.parent == door.transform.parent &&
                                          (d.transform.position - door.transform.position).magnitude < 2.5f).ToArray();
            var renderers = leaves.SelectMany(d => d.GetComponentsInChildren<Renderer>()).ToArray();
            var center = door.transform.position;
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers.Skip(1))
                    b.Encapsulate(r.bounds);
                center = b.center;
            }
            var floorY = door.transform.position.y;
            var toPlayer = eye - center;
            toPlayer.y = 0f;
            var distance = toPlayer.magnitude;
            var dir = distance > 1e-2f ? toPlayer / distance : -door.transform.forward;
            // Afstand tot de ogen: liefst net voor de deur, maar altijd tussen MinFromEyes en MaxFromEyes.
            // Sta je tegen de deur, dan zweeft de tekst dus 'in' de deur (bovenop getekend) in plaats van in je gezicht.
            var fromEyes = Mathf.Clamp(distance - TowardPlayer, MinFromEyes, MaxFromEyes);
            var spot = eye - dir * fromEyes;
            var height = Mathf.Clamp(eye.y + AboveEyes * fromEyes, floorY + 1.1f, floorY + 2.0f);
            panel.Place(new Vector3(spot.x, height, spot.z), Quaternion.LookRotation(-dir, Vector3.up), fromEyes);
        }

        void OnDestroy() => panel?.Destroy();

        void Fade(float target)
        {
            alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime / FadeSeconds);
            panel.SetAlpha(alpha);
        }
    }
}
