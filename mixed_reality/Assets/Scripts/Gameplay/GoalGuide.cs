using System.Collections.Generic;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRSchool.Interaction;
using VRSchool.Visual;

namespace VRSchool.Gameplay
{
    /// <summary>
    /// Visuele routing naar het doel van de schooldag. Zolang er een wegwijs openstaat (SchoolDay.GoalActive):
    /// - een spoor van kleine, zacht oplichtende stippen op de vloer, van de speler naar de deur van het doel;
    ///   er loopt een trage lichtgolf door het spoor in de looprichting, zodat de richting zonder pijlen te lezen is;
    /// - een baken bij die deur: een koel lichtpunt boven de deur en een lichtvlek op de vloer ervoor.
    /// Kleur = de kleur van de gedachten (koel blauw), laag en zacht: het past in de donkere, koude sfeer.
    /// De route volgt de plattegrond van Main (plein → voordeur → instapgang → hoofdgang → deur van het lokaal).
    /// Installeert zichzelf in elke scene met een SchoolDay, dus Main.unity hoeft niet aangepast te worden.
    /// </summary>
    public class GoalGuide : MonoBehaviour
    {
        [Header("Plattegrond van Main (wereld, m), zie VRSchoolMainSceneBuilder")]
        [SerializeField] float frontZ = 16f;            // gevel met de voordeur
        [SerializeField] float entryWallZ = 19.3f;      // muur met de dubbele deur tussen inkomhal en instapgang
        [SerializeField] float entryHalfWidth = 2.1f;   // instapgang x -2,1..2,1
        [SerializeField] float hallSouthZ = 26f;
        [SerializeField] float hallNorthZ = 30.2f;

        [Header("Uitzicht")]
        [SerializeField] Color color = new(0.6f, 0.75f, 0.95f);   // dezelfde kleur als de gedachten
        [Tooltip("Helderheid van de stippen (0..1 van de kleur): laag houden, het is een hint en geen landingsbaan.")]
        [SerializeField, Range(0f, 1f)] float dotBrightness = 0.55f;
        [SerializeField] float dotSize = 0.08f;
        [SerializeField] float dotSpacing = 0.7f;
        [Tooltip("Zo ver (m) voor de speler uit is het spoor zichtbaar.")]
        [SerializeField] float trailLength = 9f;
        [Tooltip("Snelheid (m/s) van de lichtgolf door het spoor.")]
        [SerializeField] float waveSpeed = 1.8f;
        [SerializeField] float waveLength = 3.5f;
        [SerializeField] float beaconIntensity = 1.2f;
        [SerializeField] float beaconRange = 3.2f;
        [Tooltip("Zoveel seconden na de wegwijs komt het spoor op: eerst de tekst, dan de hint.")]
        [SerializeField] float showDelay = 2f;

        const float MinDoorHeight = 1.6f;   // kastjes en lockers zijn ook SwingDoors: alleen echte deuren
        const float FadeSpeed = 0.8f;
        const float SkipNearPlayer = 0.6f;
        const int MaxDots = 32;

        struct Opening
        {
            public Vector3 center;   // midden van de deur op vloerhoogte (bij een dubbele deur tussen beide bladen)
            public float width;
        }

        static Material material;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        SchoolDay day;
        Camera cam;
        XROrigin rig;
        readonly List<Opening> openings = new();
        readonly List<Vector3> path = new();
        readonly List<Transform> dots = new();
        MaterialPropertyBlock block;
        Transform beacon;
        Transform floorGlow;
        Light beaconLight;
        float alpha;
        float activeSince = -1f;
        int lastGoal = int.MinValue;
        Vector3 target;
        Vector3 targetOutward;   // van de deur naar de kant van waar de speler komt
        float nextPath;

        // ------------------------------------------------------------------ installatie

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
            if (FindAnyObjectByType<GoalGuide>() != null)
                return;
            var schoolDay = FindAnyObjectByType<SchoolDay>();
            if (schoolDay != null)
                new GameObject("GoalGuide").AddComponent<GoalGuide>().day = schoolDay;
        }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                    shader = Shader.Find("Unlit/Color");
                material = new Material(shader) { name = "M_GoalGuide (runtime)" };
            }

            for (var i = 0; i < MaxDots; i++)
                dots.Add(Disc($"Dot_{i}", transform));

            beacon = new GameObject("Beacon").transform;
            beacon.SetParent(transform, false);
            beaconLight = beacon.gameObject.AddComponent<Light>();
            beaconLight.type = LightType.Point;
            beaconLight.shadows = LightShadows.None;
            beaconLight.color = color;
            beaconLight.range = beaconRange;
            beaconLight.intensity = 0f;
            floorGlow = Disc("FloorGlow", transform);

            SetVisible(false);
        }

        Transform Disc(string name, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.layer = 2;   // Ignore Raycast: de XR-rays en de speler negeren het spoor
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go.transform;
        }

        void Start() => CollectOpenings();

        void CollectOpenings()
        {
            // Deuren groeperen tot openingen: de twee bladen van een dubbele deur horen samen.
            openings.Clear();
            var doors = FindObjectsByType<SwingDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(d => (door: d, bounds: Bounds(d)))
                .Where(d => d.bounds.size.y >= MinDoorHeight)
                .ToList();
            var used = new HashSet<SwingDoor>();
            foreach (var (door, bounds) in doors)
            {
                if (!used.Add(door))
                    continue;
                var b = bounds;
                foreach (var (other, ob) in doors)
                {
                    if (used.Contains(other) || other.transform.parent != door.transform.parent)
                        continue;
                    if ((other.transform.position - door.transform.position).magnitude < 2.5f)
                    {
                        used.Add(other);
                        b.Encapsulate(ob);
                    }
                }
                openings.Add(new Opening
                {
                    center = new Vector3(b.center.x, door.transform.position.y, b.center.z),
                    width = Mathf.Max(b.size.x, b.size.z),
                });
            }
        }

        static Bounds Bounds(SwingDoor door)
        {
            var renderers = door.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(door.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1))
                b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------ elke frame

        void Update()
        {
            if (day == null)
            {
                day = FindAnyObjectByType<SchoolDay>();
                if (day == null)
                    return;
            }
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            if (rig == null)
                rig = FindAnyObjectByType<XROrigin>();

            var goal = day.GoalActive ? day.GoalStep : int.MinValue;
            if (goal != lastGoal)
            {
                lastGoal = goal;
                activeSince = day.GoalActive ? Time.time : -1f;
                nextPath = 0f;
                if (day.GoalActive && !ResolveTarget(goal))
                    activeSince = -1f;
            }

            var show = activeSince >= 0f && Time.time - activeSince >= showDelay &&
                       cam != null && FindAnyObjectByType<WakeUpIntro>() == null;
            alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, FadeSpeed * Time.deltaTime);
            if (alpha <= 0f)
            {
                SetVisible(false);
                return;
            }
            SetVisible(true);

            var player = PlayerFeet();
            if (Time.time >= nextPath)
            {
                nextPath = Time.time + 0.25f;
                BuildPath(player, goal);
            }
            DrawTrail(player);
            DrawBeacon();
        }

        Vector3 PlayerFeet()
        {
            var eye = cam != null ? cam.transform.position : Vector3.zero;
            var floorY = rig != null ? rig.transform.position.y : eye.y - 1.6f;
            return new Vector3(eye.x, floorY, eye.z);
        }

        void SetVisible(bool visible)
        {
            if (beacon.gameObject.activeSelf == visible)
                return;
            foreach (var d in dots)
                d.gameObject.SetActive(visible);
            beacon.gameObject.SetActive(visible);
            floorGlow.gameObject.SetActive(visible);
        }

        // ------------------------------------------------------------------ doel en route

        float HallZ => (hallSouthZ + hallNorthZ) / 2f;

        bool OnHallWall(Vector3 p) => Mathf.Abs(p.z - hallSouthZ) < 1f || Mathf.Abs(p.z - hallNorthZ) < 1f;

        bool InHall(Vector3 p) => p.z >= hallSouthZ - 0.2f && p.z <= hallNorthZ + 0.2f;

        bool InEntry(Vector3 p) => Mathf.Abs(p.x) <= entryHalfWidth && p.z >= frontZ && p.z < hallSouthZ;

        bool Outside(Vector3 p) => p.z < frontZ;

        bool ResolveTarget(int goal)
        {
            if (openings.Count == 0)
                CollectOpenings();

            if (goal < 0)
            {
                // de voordeur: de opening in de gevel, in het midden
                if (!TryNearest(o => Mathf.Abs(o.center.x) <= entryHalfWidth + 1f, new Vector3(0f, 0f, frontZ), out var front))
                    return false;
                target = front.center;
                targetOutward = Vector3.back;
                return true;
            }

            var area = day.GetStepArea(goal);
            if (area == null)
                return false;
            var b = area.bounds;
            var player = PlayerFeet();

            // de deur van het lokaal: een opening op de rand van het gebied (niet erin, zoals toilethokjes),
            // aan de gang, en daarvan de dichtste bij de speler. Ligt het gebied zelf in de gang (de eindeloze gang),
            // dan is er geen deur: dan telt het begin van het gebied.
            var best = float.MaxValue;
            var found = false;
            foreach (var o in openings)
            {
                if (InHall(b.center))
                    break;
                if (EdgeDistance(b, o.center) > 0.8f || !OnHallWall(o.center))
                    continue;
                var d = Flat(o.center - player).magnitude;
                if (d < best)
                {
                    best = d;
                    target = o.center;
                    found = true;
                }
            }
            if (found)
            {
                targetOutward = target.z < HallZ ? Vector3.forward : Vector3.back;
                return true;
            }

            // geen deur (bv. de eindeloze gang): het dichtste punt van het gebied, midden in de gang
            var p = b.ClosestPoint(new Vector3(player.x, b.center.y, HallZ));
            target = new Vector3(p.x, b.min.y, InHall(b.center) ? HallZ : p.z);
            targetOutward = Flat(player - target).normalized;
            return true;
        }

        bool TryNearest(System.Func<Opening, bool> filter, Vector3 near, out Opening result)
        {
            result = default;
            var best = float.MaxValue;
            foreach (var o in openings)
            {
                if (!filter(o))
                    continue;
                var d = Flat(o.center - near).magnitude;
                if (d < best)
                {
                    best = d;
                    result = o;
                }
            }
            return best < float.MaxValue;
        }

        // horizontale afstand tot de rand van de box (0 op de rand, ook vanbinnen gemeten)
        static float EdgeDistance(Bounds b, Vector3 p)
        {
            var inside = p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z;
            if (!inside)
                return Flat(b.ClosestPoint(new Vector3(p.x, b.center.y, p.z)) - p).magnitude;
            return Mathf.Min(Mathf.Min(p.x - b.min.x, b.max.x - p.x), Mathf.Min(p.z - b.min.z, b.max.z - p.z));
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void BuildPath(Vector3 player, int goal)
        {
            path.Clear();
            path.Add(player);
            var y = player.y;
            Vector3 At(float x, float z) => new(x, y, z);

            if (goal < 0)
            {
                // naar binnen: tot net voorbij de voordeur
                path.Add(At(target.x, target.z - 1.2f));
                path.Add(At(target.x, target.z + 0.8f));
                return;
            }

            if (!InHall(player) && !InEntry(player) && !Outside(player))
            {
                // in een lokaal: eerst naar buiten langs de dichtste deur aan de gang
                if (TryNearest(o => OnHallWall(o.center), player, out var exit))
                {
                    var inward = exit.center.z < HallZ ? Vector3.back : Vector3.forward;   // de kant van het lokaal
                    path.Add(At(exit.center.x, exit.center.z) + inward * 0.8f);
                    path.Add(At(exit.center.x, HallZ));
                }
            }
            else if (InEntry(player) || Outside(player))
            {
                // inkomhal of instapgang: door de dubbele deur, dan rechtdoor tot in de hoofdgang
                if (player.z < entryWallZ &&
                    TryNearest(o => Mathf.Abs(o.center.x) <= entryHalfWidth, new Vector3(0f, 0f, entryWallZ), out var entry))
                {
                    path.Add(At(entry.center.x, entry.center.z - 0.6f));
                    path.Add(At(entry.center.x, entry.center.z + 0.6f));
                }
                path.Add(At(0f, HallZ));
            }

            var doorInHall = OnHallWall(target) && !InHall(target);
            if (doorInHall)
            {
                path.Add(At(target.x, HallZ));
                path.Add(At(target.x, target.z));
                path.Add(At(target.x, target.z) - targetOutward * 0.8f);   // over de drempel
            }
            else
            {
                path.Add(At(target.x, target.z));
            }
        }

        // ------------------------------------------------------------------ tekenen

        void DrawTrail(Vector3 player)
        {
            // totale lengte en afstand-tot-het-doel per punt: de stippen liggen vast op veelvouden van de
            // afstand tot het doel, zodat ze niet meeschuiven als de speler wandelt
            var total = 0f;
            for (var i = 1; i < path.Count; i++)
                total += Vector3.Distance(path[i - 1], path[i]);

            var used = 0;
            var startK = Mathf.CeilToInt(Mathf.Max(0f, total - trailLength) / dotSpacing);
            for (var k = startK; used < dots.Count; k++)
            {
                var toGoal = k * dotSpacing;            // afstand tot het doel
                var fromPlayer = total - toGoal;
                if (fromPlayer < SkipNearPlayer)
                    break;
                if (fromPlayer > trailLength)
                    continue;
                var pos = PointAt(fromPlayer);
                var wave = Mathf.Cos(2f * Mathf.PI * (toGoal + Time.time * waveSpeed) / waveLength);
                wave = Mathf.Pow(Mathf.Max(0f, wave), 6f);
                var fadeFar = Mathf.Clamp01((trailLength - fromPlayer) / 2f);
                var fadeNear = Mathf.Clamp01((fromPlayer - SkipNearPlayer) / 0.8f);
                var a = alpha * fadeFar * fadeNear;
                var size = dotSize * (0.75f + 0.45f * wave) * a;
                var dot = dots[used++];
                dot.position = pos + Vector3.up * 0.012f;
                dot.localScale = new Vector3(size, 0.004f, size);
                Tint(dot, dotBrightness * (0.45f + 0.55f * wave) * a);
            }
            for (var i = used; i < dots.Count; i++)
                dots[i].localScale = Vector3.zero;
        }

        Vector3 PointAt(float s)
        {
            for (var i = 1; i < path.Count; i++)
            {
                var len = Vector3.Distance(path[i - 1], path[i]);
                if (s <= len || i == path.Count - 1)
                    return Vector3.Lerp(path[i - 1], path[i], len > 1e-4f ? Mathf.Clamp01(s / len) : 1f);
                s -= len;
            }
            return path[path.Count - 1];
        }

        void DrawBeacon()
        {
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.6f);
            beacon.position = target + Vector3.up * 2.35f + targetOutward * 0.45f;
            beaconLight.range = beaconRange;
            beaconLight.intensity = beaconIntensity * alpha * (0.7f + 0.3f * pulse);

            floorGlow.position = target + targetOutward * 0.55f + Vector3.up * 0.01f;
            var size = 0.9f * alpha;
            floorGlow.localScale = new Vector3(size, 0.003f, size);
            Tint(floorGlow, dotBrightness * 0.35f * (0.6f + 0.4f * pulse) * alpha);
        }

        void Tint(Transform t, float brightness)
        {
            var c = color * brightness;
            c.a = 1f;
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            t.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }
    }
}
