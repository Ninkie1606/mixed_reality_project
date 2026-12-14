using System.Collections.Generic;
using System.Linq;
using TMPro;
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
        const float MaxFromEyes = 1.2f;       // verder weg wordt de tekst onleesbaar klein
        const float MinFromEyes = 0.7f;       // nooit dichterbij: anders staat de tekst vlak voor je ogen
        const float FontPerMeter = 0.36f;     // lettergrootte schaalt mee met de afstand: altijd even groot in beeld
        static readonly Color32 Panel = new(12, 12, 16, 235);   // donkere achtergrond: leesbaar tegen glas en tl-licht

        static bool doorOpenedOnce;           // over scenes heen: een geleerde les blijft geleerd

        readonly List<SwingDoor> doors = new();
        Camera cam;
        TextMeshPro text;
        SwingDoor current;
        float lingered;
        float alpha;
        Material onTop;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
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

            var go = new GameObject("Text");
            go.transform.SetParent(transform, false);
            text = go.AddComponent<TextMeshPro>();
            text.fontSize = FontPerMeter * MaxFromEyes;
            // bovenop alles: ook als je tegen de deur staat en de tekst dus vóór de deur moet zweven, snijdt geen
            // deurblad, glas of klink hem door
            onTop = text.fontMaterial;   // instantie: het gedeelde font-materiaal blijft onaangeroerd
            onTop.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            onTop.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Overlay;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(1.8f, 0.35f);
            text.color = new Color(1f, 1f, 1f, 0f);
            SetText(0f);
            go.SetActive(false);
        }

        // Tekst met een donker vlak erachter (TMP <mark>: hetzelfde font-shader, dus niets extra om in een build mee te nemen).
        // Het vlak vervaagt mee met de tekst.
        void SetText(float a)
        {
            var c = Panel;
            c.a = (byte)(Panel.a * a);
            var mark = $"<mark=#{ColorUtility.ToHtmlStringRGBA(c)} padding=\"28,28,12,12\">";
            text.text = $"{mark}{Line1}</mark>\n{mark}{Line2}</mark>";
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
            text.transform.position = new Vector3(spot.x, height, spot.z);
            text.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);   // TMP is leesbaar vanaf zijn -z
            text.fontSize = FontPerMeter * fromEyes;
        }

        void OnDestroy()
        {
            if (onTop != null)
                Destroy(onTop);
        }

        void Fade(float target)
        {
            var next = Mathf.MoveTowards(alpha, target, Time.deltaTime / FadeSeconds);
            if (Mathf.Approximately(next, alpha) && text.gameObject.activeSelf == next > 0f)
                return;
            alpha = next;
            text.gameObject.SetActive(alpha > 0f);
            var c = text.color;
            c.a = alpha;
            text.color = c;
            SetText(alpha);
        }
    }
}
