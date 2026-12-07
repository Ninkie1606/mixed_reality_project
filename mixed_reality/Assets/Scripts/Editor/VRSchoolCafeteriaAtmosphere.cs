using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VRSchool.Interaction;
using VRSchool.Visual;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// Sfeerlaag voor de refter (Cafeteria_01), bovenop de ruwbouw van VRSchoolCafeteriaBuilder:
    ///   - Geluid: gedempt geroezemoes (lowpass), tikkende klok, zoemende TL, af en toe een schrapende stoel.
    ///   - Licht: warmhoudlampen boven het buffet met zichtbare lichtkegels, lichtvlekken onder de TL's en één
    ///     flikkerende, koude TL boven de lege tafel aan het raam (scène 3: de jongen zit alleen). Additieve meshes
    ///     i.p.v. realtime lichten, want die rendert de URP-config van het project niet (zie BuildLighting).
    ///   - Aankleding: menubord met krijttekst, eten in de warmhoudbakken, fruit om te pakken, borden en bekers,
    ///     servethouders en peper/zout op elke tafel, lambrisering, prikbord, planten.
    ///   - Leerlingen: groepjes silhouetten aan tafel die vervagen als je dichterbij komt (DistantPresence).
    /// Alles hangt onder de root Cafeteria_01, dus het komt mee naar Main. Lichten staan niet onder "Lighting",
    /// zodat de Fase 2-overgang ze niet uitzet.
    /// </summary>
    public static class VRSchoolCafeteriaAtmosphere
    {
        /// <summary>Tafel aan het raam (zuidwesthoek) die leeg blijft: daar gaat de speler alleen zitten.</summary>
        public static readonly Vector2 EmptyTable = new(2.5f, 1.6f);

        const float W = 12f, D = 10f, Face = 0.1f, TableTop = 0.75f;
        const string MatDir = MaterialDir;
        const string AudioDir = "Assets/Audio/edit";
        const string MixerPath = "Assets/Audio/NewAudioMixer.mixer";
        const string MurmurClip = AudioDir + "/amb/s03_amb_cafeteria_murmur.wav";
        const string BuzzClip = AudioDir + "/sfx/s01_s04_3d_lamp_buzz.wav";
        const string TickClip = AudioDir + "/sfx/s02_3d_clock_ticking.wav";
        const string ScrapeClip = AudioDir + "/sfx/s03_3d_chair_scrape.wav";

        // Groepjes leerlingen: tafel (x, z) en bezette stoelen (kant -1 = zuid / +1 = noord, dx langs de tafel).
        static readonly (float x, float z, (int side, float dx)[] seats)[] Groups =
        {
            (6.0f, 1.6f, new[] { (-1, -0.9f), (-1, -0.3f), (1, -0.9f), (1, -0.3f) }),
            (9.5f, 4.0f, new[] { (-1, 0.3f), (-1, 0.9f), (1, -0.3f), (1, 0.3f), (1, 0.9f) }),
            (2.5f, 6.4f, new[] { (1, -0.3f), (1, 0.3f), (-1, -0.3f) }),
            (6.0f, 6.4f, new[] { (-1, 0.3f), (-1, 0.9f), (1, 0.9f), (1, 0.3f) }),
            (9.5f, 1.6f, new[] { (-1, 0.9f), (1, 0.9f) }),
        };

        static readonly Dictionary<string, Material> mats = new();

        public static void Build(Transform room, Transform ceiling, Transform tables, Transform serving, StringBuilder log)
        {
            mats.Clear();
            var rng = new System.Random(5);
            var ambience = Group(room, "Ambience");
            var lighting = Group(room, "RoomLighting");
            var decor = Group(room, "Decor");
            var food = Group(room, "Food");
            var students = Group(room, "Students");

            var occupied = BuildStudents(students, tables, rng);
            BuildLighting(lighting, ceiling, ambience);
            BuildAudio(ambience, room, occupied);
            BuildDecor(decor, tables, rng);
            BuildFood(food, serving, rng);
            InviteToEmptyTable(tables);

            log.AppendLine($"Refter-sfeer: {students.childCount} leerlingen, {lighting.GetComponentsInChildren<MeshFilter>().Count(m => m.name.Contains("Pool") || m.name.Contains("Cone"))} lichtvlekken/-kegels, " +
                           $"{ambience.GetComponentsInChildren<AudioSource>().Length} geluidsbronnen, " +
                           $"{decor.GetComponentsInChildren<Renderer>().Length + food.GetComponentsInChildren<Renderer>().Length} decor/eten-renderers");
        }

        // ------------------------------------------------------------------ leerlingen

        static List<Transform> BuildStudents(Transform parent, Transform tables, System.Random rng)
        {
            var palette = new[]
            {
                Mat("M_Cafe_Silhouette_A", new Color(0.10f, 0.11f, 0.15f, 0.85f), 0.1f, transparent: true),
                Mat("M_Cafe_Silhouette_B", new Color(0.15f, 0.12f, 0.12f, 0.85f), 0.1f, transparent: true),
                Mat("M_Cafe_Silhouette_C", new Color(0.09f, 0.13f, 0.13f, 0.85f), 0.1f, transparent: true),
            };
            var chairs = new List<Transform>();
            var n = 0;
            foreach (var (tx, tz, seats) in Groups)
            {
                // Hoofden draaien licht naar het midden van hun groepje: ze praten met elkaar, niet met jou.
                var centre = seats.Aggregate(Vector3.zero, (acc, s) => acc + new Vector3(tx + s.dx, 0f, tz + s.side * 0.6f)) / seats.Length;
                foreach (var (side, dx) in seats)
                {
                    var chairPos = new Vector3(tx + dx, 0f, tz + side * 0.6f);
                    var chair = Nearest(tables, "SM_Cafe_Chair", chairPos);
                    if (chair != null)
                        chairs.Add(chair);
                    var towardTable = side < 0 ? Vector3.forward : Vector3.back;
                    Student(parent, $"Student_{++n:00}", chairPos, towardTable, centre, palette[rng.Next(palette.Length)], rng);
                }
            }
            return chairs;
        }

        static void Student(Transform parent, string name, Vector3 seat, Vector3 towardTable, Vector3 groupCentre, Material mat, System.Random rng)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(seat, Quaternion.LookRotation(towardTable));

            var lean = Range(rng, 4f, 14f);
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.localRotation = Quaternion.Euler(lean * 0.3f, 0f, 0f);

            // Lokaal: +z = naar de tafel, zitvlak op ~0,45 m, tafelblad op 0,75 m.
            Part(PrimitiveType.Cube, body, "Thighs", new Vector3(0f, 0.52f, 0.12f), Quaternion.identity, new Vector3(0.34f, 0.14f, 0.42f), mat);
            Part(PrimitiveType.Cube, body, "Shins", new Vector3(0f, 0.26f, 0.31f), Quaternion.identity, new Vector3(0.30f, 0.5f, 0.11f), mat);
            Part(PrimitiveType.Capsule, body, "Torso", new Vector3(0f, 0.89f, -0.04f), Quaternion.Euler(lean, 0f, 0f), new Vector3(0.36f, 0.3f, 0.22f), mat);
            foreach (var s in new[] { -1f, 1f })
            {
                Limb(body, $"UpperArm{(s < 0 ? "L" : "R")}", new Vector3(s * 0.2f, 1.05f, -0.01f), new Vector3(s * 0.21f, 0.82f, 0.13f), 0.085f, mat);
                Limb(body, $"Forearm{(s < 0 ? "L" : "R")}", new Vector3(s * 0.21f, 0.82f, 0.13f),
                    new Vector3(s * Range(rng, 0.08f, 0.16f), 0.79f, Range(rng, 0.32f, 0.4f)), 0.075f, mat);
            }

            var neck = new GameObject("Neck").transform;
            neck.SetParent(body, false);
            neck.localPosition = new Vector3(0f, 1.15f, 0.02f + lean * 0.004f);
            var toCentre = root.InverseTransformPoint(groupCentre);
            var yaw = Mathf.Clamp(Mathf.Atan2(toCentre.x, Mathf.Max(0.3f, toCentre.z)) * Mathf.Rad2Deg, -40f, 40f);
            neck.localRotation = Quaternion.Euler(Range(rng, -5f, 10f), yaw + Range(rng, -10f, 10f), Range(rng, -6f, 6f));
            Part(PrimitiveType.Sphere, neck, "Head", new Vector3(0f, 0.11f, 0.01f), Quaternion.identity, new Vector3(0.19f, 0.22f, 0.2f), mat);

            var presence = new SerializedObject(root.gameObject.AddComponent<DistantPresence>());
            presence.FindProperty("sway").objectReferenceValue = neck;
            presence.FindProperty("swaySpeed").floatValue = Range(rng, 0.4f, 0.9f);
            presence.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Limb(Transform parent, string name, Vector3 from, Vector3 to, float thickness, Material mat)
        {
            var dir = to - from;
            Part(PrimitiveType.Capsule, parent, name, (from + to) / 2f, Quaternion.FromToRotation(Vector3.up, dir.normalized),
                new Vector3(thickness, dir.magnitude / 2f + thickness * 0.5f, thickness), mat);
        }

        static void Part(PrimitiveType type, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = Prim(type, parent, name, pos, rot, scale, mat, collider: false, isStatic: false);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ------------------------------------------------------------------ licht

        // Let op: de actieve URP-config (Performance URP Config, editor + Quest) rendert geen extra realtime lichten, en
        // Main heeft (nog) geen lightmaps. Wat je echt ziet, komt dus van emissie en van additieve "nep-licht"-meshes:
        // lichtvlekken op vloer/tafel/toog en lichtkegels onder de warmhoudlampen. Die werken overal en kosten bijna niets.
        // De Light-componenten zijn Baked (zoals de TL's): ze tellen pas mee wanneer iemand de lightmaps bakt.
        static void BuildLighting(Transform parent, Transform ceiling, Transform ambience)
        {
            var lampShade = Mat("M_Cafe_LampShade", new Color(0.12f, 0.12f, 0.12f), 0.5f, metallic: 0.6f);
            var heatGlow = Mat("M_Cafe_HeatLamp", new Color(1f, 0.55f, 0.25f), 0.5f, emission: new Color(1f, 0.45f, 0.15f) * 4f);
            var pool = GlowMesh("SM_Cafe_FX_LightPool", Disc);
            var cone = GlowMesh("SM_Cafe_FX_LightCone", Cone);
            var warmCone = Glow("M_Cafe_FX_HeatCone", new Color(1f, 0.5f, 0.2f, 0.15f));
            var warmPool = Glow("M_Cafe_FX_HeatPool", new Color(1f, 0.45f, 0.15f, 0.55f));
            var tlPool = Glow("M_Cafe_FX_TLPool", new Color(0.85f, 0.88f, 0.8f, 0.16f));
            var coldPool = Glow("M_Cafe_FX_ColdPool", new Color(0.7f, 0.82f, 1f, 0.3f));

            // Warmhoudlampen: twee per toog, aan een staafje van het plafond. Het warmste plekje van de zaal.
            foreach (var cx in new[] { 4.3f, 7.4f })
            foreach (var dx in new[] { -0.8f, 0.8f })
            {
                var p = new Vector3(cx + dx, 0f, 8.72f);
                // Lamp op 1,75 m: lager dan de zichtlijn naar het menubord erachter (gemeten vanaf ooghoogte aan de tafels).
                Prim(PrimitiveType.Cylinder, parent, "HeatLamp_Rod", p + Vector3.up * 2.39f, Quaternion.identity, new Vector3(0.012f, 0.61f, 0.012f), lampShade);
                Prim(PrimitiveType.Cylinder, parent, "HeatLamp_Shade", p + Vector3.up * 1.75f, Quaternion.identity, new Vector3(0.26f, 0.05f, 0.26f), lampShade);
                Prim(PrimitiveType.Cylinder, parent, "HeatLamp_Glow", p + Vector3.up * 1.695f, Quaternion.identity, new Vector3(0.2f, 0.008f, 0.2f), heatGlow);
                Fx(parent, "HeatLamp_Cone", cone, warmCone, p + Vector3.up * 1.69f, new Vector3(0.75f, 0.74f, 0.75f));
                Fx(parent, "HeatLamp_Pool", pool, warmPool, p + Vector3.up * 0.972f, new Vector3(0.9f, 1f, 0.55f));
                AddLight(parent, "HeatLamp_Light", LightType.Spot, p + Vector3.up * 1.66f, Quaternion.Euler(90f, 0f, 0f),
                    new Color(1f, 0.62f, 0.32f), 3f, 2.2f, 85f);
            }

            // Zachte lichtvlek op de vloer onder elke TL, behalve onder de flikkerende (die krijgt een koude, zie onder).
            var tl = Nearest(ceiling, "SM_Build_Light_TL", new Vector3(2f, 3f, 2f));
            foreach (var other in ceiling.Cast<Transform>().Where(t => t.name == "SM_Build_Light_TL" && t != tl))
                Fx(parent, "TL_FloorPool", pool, tlPool, new Vector3(other.position.x, 0.012f, other.position.z), new Vector3(3.2f, 1f, 2.6f));
            if (tl == null)
                return;

            // De TL boven de lege tafel: kouder licht dat flikkert, met eigen zoem. Realtime: op een PC-kwaliteit met
            // extra lichten flikkert ook het echte licht; op de Quest flikkeren de buis en de koude lichtvlekken.
            foreach (var l in tl.GetComponentsInChildren<Light>())
            {
                l.lightmapBakeType = LightmapBakeType.Realtime;
                l.color = new Color(0.82f, 0.9f, 1f);
                l.intensity = 1.6f;
                l.shadows = LightShadows.None;
            }
            var glows = new[]
            {
                Fx(parent, "Flicker_TablePool", pool, coldPool, new Vector3(EmptyTable.x, TableTop + 0.004f, EmptyTable.y), new Vector3(2.5f, 1f, 0.9f)),
                Fx(parent, "Flicker_FloorPool", pool, coldPool, new Vector3(tl.position.x, 0.014f, tl.position.z), new Vector3(3.6f, 1f, 3f)),
            };
            var hum = Source(ambience, "TL_Hum", tl.position + Vector3.down * 0.1f, BuzzClip, 0.3f, 0.5f, 5f);
            var flicker = new SerializedObject(tl.gameObject.AddComponent<FlickeringTL>());
            flicker.FindProperty("hum").objectReferenceValue = hum;
            var glowProp = flicker.FindProperty("glows");
            glowProp.arraySize = glows.Length;
            for (var i = 0; i < glows.Length; i++)
                glowProp.GetArrayElementAtIndex(i).objectReferenceValue = glows[i];
            flicker.ApplyModifiedPropertiesWithoutUndo();
        }

        static MeshRenderer Fx(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        /// <summary>Additief, onverlicht (URP Particles/Unlit): kleur x vertexkleur wordt opgeteld bij wat erachter staat.</summary>
        static Material Glow(string name, Color color)
        {
            var path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);   // Additive
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        const string FxMeshDir = "Assets/Art/Cafeteria/Generated";

        static Mesh GlowMesh(string name, System.Action<Mesh> build)
        {
            EnsureFolder(FxMeshDir);
            var path = $"{FxMeshDir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            build(mesh);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        const int Segments = 32;

        /// <summary>Schijf met straal 0,5 in het XZ-vlak: wit in het midden, zwart/transparant aan de rand (zachte lichtvlek).</summary>
        static void Disc(Mesh mesh)
        {
            var verts = new List<Vector3> { Vector3.zero };
            var colors = new List<Color> { Color.white };
            var tris = new List<int>();
            // Twee ringen: halverwege nog 45 %, zodat de vlek niet als een harde kegel oogt.
            foreach (var (radius, level) in new[] { (0.25f, 0.45f), (0.5f, 0f) })
                for (var i = 0; i < Segments; i++)
                {
                    var a = i * Mathf.PI * 2f / Segments;
                    verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                    colors.Add(new Color(level, level, level, level));
                }
            for (var i = 0; i < Segments; i++)
            {
                int n = (i + 1) % Segments, a = 1 + i, b = 1 + n, c = 1 + Segments + i, d = 1 + Segments + n;
                tris.AddRange(new[] { 0, b, a, a, b, d, a, d, c });
            }
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.SetNormals(Enumerable.Repeat(Vector3.up, verts.Count).ToList());
        }

        /// <summary>Open kegel van y = 0 (straal 0,2, helder) naar y = -1 (straal 0,5, uitgedoofd): een zichtbare lichtbundel.</summary>
        static void Cone(Mesh mesh)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (var i = 0; i < Segments; i++)
            {
                var a = i * Mathf.PI * 2f / Segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(dir * 0.2f);
                colors.Add(Color.white);
                verts.Add(dir * 0.5f + Vector3.down);
                colors.Add(new Color(0f, 0f, 0f, 0f));
            }
            for (var i = 0; i < Segments; i++)
            {
                int n = (i + 1) % Segments, t0 = i * 2, b0 = i * 2 + 1, t1 = n * 2, b1 = n * 2 + 1;
                tris.AddRange(new[] { t0, t1, b0, b0, t1, b1 });
            }
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
        }

        static Light AddLight(Transform parent, string name, LightType type, Vector3 pos, Quaternion rot, Color color, float intensity, float range, float spotAngle = 30f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = spotAngle;
            light.innerSpotAngle = spotAngle * 0.4f;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Baked;
            return light;
        }

        // ------------------------------------------------------------------ geluid

        static void BuildAudio(Transform parent, Transform room, List<Transform> occupiedChairs)
        {
            // Lang ambient-bestand (13 MB wav): streamen i.p.v. bij het laden volledig te decomprimeren.
            if (AssetImporter.GetAtPath(MurmurClip) is AudioImporter importer)
            {
                var settings = importer.defaultSampleSettings;
                if (settings.loadType != AudioClipLoadType.Streaming)
                {
                    settings.loadType = AudioClipLoadType.Streaming;
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }
            }

            // Geroezemoes: overal in de zaal even luid (minDistance), sterft weg in de gang. Lowpass = "gedempt, van ver".
            var murmur = Source(parent, "Murmur", new Vector3(6f, 1.4f, 5f), MurmurClip, 0.55f, 6.5f, 16f);
            if (murmur != null)
            {
                murmur.spread = 180f;
                murmur.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1800f;
            }

            var clock = room.GetComponentsInChildren<WallClock>().FirstOrDefault();
            if (clock != null)
                Source(parent, "Clock_Tick", clock.transform.position, TickClip, 0.35f, 0.5f, 4f);

            var scrapeGo = new GameObject("ChairScrapes");
            scrapeGo.transform.SetParent(parent, false);
            scrapeGo.transform.localPosition = new Vector3(6f, 0.3f, 4f);
            var scrapeSource = scrapeGo.AddComponent<AudioSource>();
            Configure3D(scrapeSource, 1f, 12f);
            var worldGroup = LoadWorldGroup();
            if (worldGroup != null)
            {
                scrapeSource.outputAudioMixerGroup = worldGroup;
                foreach (var src in parent.GetComponentsInChildren<AudioSource>(true))
                    src.outputAudioMixerGroup = worldGroup;
            }
            var scrapes = new SerializedObject(scrapeGo.AddComponent<AmbientOneShots>());
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ScrapeClip);
            var clips = scrapes.FindProperty("clips");
            clips.arraySize = clip != null ? 1 : 0;
            if (clip != null)
                clips.GetArrayElementAtIndex(0).objectReferenceValue = clip;
            var spots = scrapes.FindProperty("spots");
            spots.arraySize = occupiedChairs.Count;
            for (var i = 0; i < occupiedChairs.Count; i++)
                spots.GetArrayElementAtIndex(i).objectReferenceValue = occupiedChairs[i];
            scrapes.FindProperty("interval").vector2Value = new Vector2(7f, 20f);
            scrapes.ApplyModifiedPropertiesWithoutUndo();
        }

        static AudioSource Source(Transform parent, string name, Vector3 pos, string clipPath, float volume, float minDistance, float maxDistance)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (clip == null)
            {
                Debug.LogWarning($"Geluid ontbreekt: {clipPath}");
                return null;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = parent.InverseTransformPoint(pos);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = true;
            source.volume = volume;
            Configure3D(source, minDistance, maxDistance);
            return source;
        }

        static void Configure3D(AudioSource source, float minDistance, float maxDistance)
        {
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
        }

        static AudioMixerGroup LoadWorldGroup()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null) return null;
            var groups = mixer.FindMatchingGroups("World");
            return groups != null && groups.Length > 0 ? groups[0] : null;
        }

        // ------------------------------------------------------------------ decor

        static void BuildDecor(Transform parent, Transform tables, System.Random rng)
        {
            var teal = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Laminate_Teal.mat");
            var wood = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Wood_Light.mat");
            var chalkboard = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Chalkboard.mat");
            var chrome = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Metal_Chrome.mat");
            var paper = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Paper.mat");
            var black = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Plastic_Black.mat");
            var white = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Plastic_White.mat");

            // Lambrisering (tot 1 m) met houten lijst: noordwand en oostwand. De zuid- en westwand zijn in Main de gevel.
            void Wainscot(string name, Vector3 a, Vector3 b, Vector3 inward)
            {
                var along = b - a;
                var rot = Quaternion.LookRotation(-inward);
                var mid = (a + b) / 2f;
                Prim(PrimitiveType.Cube, parent, $"Wainscot_{name}", mid + Vector3.up * 0.5f + inward * 0.008f, rot,
                    new Vector3(along.magnitude, 1f, 0.016f), teal);
                Prim(PrimitiveType.Cube, parent, $"Wainscot_{name}_Rail", mid + Vector3.up * 1.02f + inward * 0.018f, rot,
                    new Vector3(along.magnitude, 0.045f, 0.036f), wood);
            }
            Wainscot("North", new Vector3(0.15f, 0f, D - Face), new Vector3(W - 0.15f, 0f, D - Face), Vector3.back);
            Wainscot("East_A", new Vector3(W - Face, 0f, 0.15f), new Vector3(W - Face, 0f, 2f), Vector3.left);
            Wainscot("East_B", new Vector3(W - Face, 0f, 6f), new Vector3(W - Face, 0f, D - 0.15f), Vector3.left);

            // Menubord boven het buffet, met krijttekst.
            const float bx = 5.85f, by0 = 1.88f, by1 = 2.8f, bw = 2.6f;
            var bz = D - Face - 0.02f;
            Prim(PrimitiveType.Cube, parent, "MenuBoard", new Vector3(bx, (by0 + by1) / 2f, bz), Quaternion.identity, new Vector3(bw, by1 - by0, 0.03f), chalkboard);
            foreach (var (name, pos, size) in new[]
            {
                ("MenuBoard_FrameTop", new Vector3(bx, by1, bz - 0.01f), new Vector3(bw + 0.08f, 0.05f, 0.04f)),
                ("MenuBoard_FrameBottom", new Vector3(bx, by0, bz - 0.01f), new Vector3(bw + 0.08f, 0.05f, 0.04f)),
                ("MenuBoard_FrameLeft", new Vector3(bx - bw / 2f, (by0 + by1) / 2f, bz - 0.01f), new Vector3(0.05f, by1 - by0, 0.04f)),
                ("MenuBoard_FrameRight", new Vector3(bx + bw / 2f, (by0 + by1) / 2f, bz - 0.01f), new Vector3(0.05f, by1 - by0, 0.04f)),
            })
                Prim(PrimitiveType.Cube, parent, name, pos, Quaternion.identity, size, wood);
            var chalk = new Color(0.94f, 0.94f, 0.88f);
            Text(parent, "MenuBoard_Title", new Vector3(bx, by1 - 0.16f, bz - 0.017f), Vector3.forward, new Vector2(bw - 0.3f, 0.18f),
                "<color=#F2C14E>TODAY'S MENU</color>", chalk, TMPro.TextAlignmentOptions.Center);
            Text(parent, "MenuBoard_Body", new Vector3(bx, by0 + 0.33f, bz - 0.017f), Vector3.forward, new Vector2(bw - 0.4f, 0.54f),
                "Tomato soup with meatballs<pos=80%>€ 1.20\n" +
                "Spaghetti bolognese<pos=80%>€ 4.50\n" +
                "Fries with vegetables<pos=80%>€ 4.00\n" +
                "Cheese or ham sandwich<pos=80%>€ 2.80\n" +
                "Piece of fruit<pos=80%>€ 0.50", chalk, TMPro.TextAlignmentOptions.Left);

            // Bordje boven de dienbladen.
            Prim(PrimitiveType.Cube, parent, "TraySign", new Vector3(2.25f, 1.75f, D - Face - 0.01f), Quaternion.identity, new Vector3(0.7f, 0.18f, 0.012f), white);
            Text(parent, "TraySign_Label", new Vector3(2.25f, 1.75f, D - Face - 0.018f), Vector3.forward, new Vector2(0.64f, 0.14f),
                "Take your tray here", new Color(0.1f, 0.1f, 0.1f), TMPro.TextAlignmentOptions.Center);

            // Prikbord met briefjes op de oostwand (naast de ingang).
            var toWest = Facing(Vector3.left);
            var cork = Spawn("SM_Class_Corkboard", parent, new Vector3(W - Face, 1.5f, 8.2f), toWest).transform;
            foreach (var (nx, nz) in new[] { (-0.4f, 0.12f), (-0.12f, -0.12f), (0.15f, 0.18f), (0.38f, -0.15f), (0.05f, -0.02f) })
                Spawn("SM_Class_PaperNote", parent, cork.position + cork.rotation * B2U(nx, -0.015f, nz),
                    cork.rotation * Quaternion.AngleAxis(Range(rng, -8f, 8f), Vector3.forward));

            // Planten.
            foreach (var p in new[] { new Vector3(11.35f, 0f, 9.3f), new Vector3(0.45f, 0f, 4.8f) })
            {
                Spawn("SM_Hall_Planter", parent, p, Quaternion.identity);
                Spawn("SM_Hall_Plant", parent, p + Vector3.up * 0.40f, Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f));
            }

            // Elke tafel: servethouder in het midden, peper en zout ertussen (in de gaten tussen de dienbladen).
            foreach (var table in tables.Cast<Transform>().Where(t => t.name == "SM_Cafe_LongTable"))
            {
                var c = table.position;
                Prim(PrimitiveType.Cube, parent, "NapkinHolder", new Vector3(c.x, TableTop + 0.05f, c.z), Quaternion.identity, new Vector3(0.07f, 0.1f, 0.12f), chrome);
                Prim(PrimitiveType.Cube, parent, "Napkins", new Vector3(c.x, TableTop + 0.105f, c.z), Quaternion.identity, new Vector3(0.05f, 0.015f, 0.11f), paper);
                Prim(PrimitiveType.Cylinder, parent, "Salt", new Vector3(c.x - 0.6f, TableTop + 0.04f, c.z - 0.03f), Quaternion.identity, new Vector3(0.035f, 0.04f, 0.035f), white);
                Prim(PrimitiveType.Cylinder, parent, "Pepper", new Vector3(c.x - 0.6f, TableTop + 0.04f, c.z + 0.03f), Quaternion.identity, new Vector3(0.035f, 0.04f, 0.035f), black);
            }
        }

        static void Text(Transform parent, string name, Vector3 pos, Vector3 intoWall, Vector2 size, string content, Color color,
            TMPro.TextAlignmentOptions alignment)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, Quaternion.LookRotation(intoWall));   // TMP is leesbaar vanaf de kant waar zijn -z naar wijst
            var text = go.AddComponent<TMPro.TextMeshPro>();
            text.rectTransform.sizeDelta = size;
            text.text = content;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.1f;
            text.fontSizeMax = 2f;
            text.lineSpacing = 12f;
        }

        // ------------------------------------------------------------------ eten

        static void BuildFood(Transform parent, Transform serving, System.Random rng)
        {
            var pasta = Mat("M_Food_Pasta", new Color(0.92f, 0.78f, 0.45f), 0.35f);
            var sauce = Mat("M_Food_Sauce", new Color(0.55f, 0.13f, 0.05f), 0.55f);
            var fries = Mat("M_Food_Fries", new Color(0.95f, 0.74f, 0.32f), 0.3f);
            var veg = Mat("M_Food_Veg", new Color(0.25f, 0.5f, 0.15f), 0.4f);
            var carrot = Mat("M_Food_Carrot", new Color(0.95f, 0.45f, 0.08f), 0.4f);
            var soup = Mat("M_Food_Soup", new Color(0.75f, 0.22f, 0.08f), 0.8f);
            var bread = Mat("M_Food_Bread", new Color(0.72f, 0.45f, 0.2f), 0.2f);
            var appleRed = Mat("M_Food_Apple_Red", new Color(0.7f, 0.06f, 0.05f), 0.65f);
            var appleGreen = Mat("M_Food_Apple_Green", new Color(0.45f, 0.7f, 0.15f), 0.65f);
            var orange = Mat("M_Food_Orange", new Color(0.98f, 0.5f, 0.05f), 0.35f);
            var chrome = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Metal_Chrome.mat");
            var ceramic = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Ceramic_White.mat");

            var counters = serving.Cast<Transform>().Where(t => t.name == "SM_Cafe_Counter").OrderBy(t => t.position.x).ToArray();
            if (counters.Length < 2)
                return;

            // Blender-coördinaten van de toog (zie build_cafeteria_kit.py): blad op 0,90 m, warmhoudbakken 0,6 x 0,35 m
            // op x = -0,8 / 0 / 0,8 en y = -0,05..0,30, bovenkant op 0,93 m. Klantenzijde = -Y.
            const float PanTop = 0.93f, CounterTop = 0.9f;
            Vector3 At(Transform counter, float x, float y, float z) => counter.position + counter.rotation * B2U(x, y, z);
            GameObject Slab(Transform counter, string name, float px, Material m) =>
                Prim(PrimitiveType.Cube, parent, name, At(counter, px, 0.125f, PanTop + 0.012f), counter.rotation, new Vector3(0.54f, 0.025f, 0.3f), m);
            Quaternion Yaw(Transform counter) => counter.rotation * Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);

            // Toog 1: spaghetti, frietjes, groenten.
            var c1 = counters[0];
            Slab(c1, "Pasta", -0.8f, pasta);
            for (var i = 0; i < 4; i++)
                Prim(PrimitiveType.Sphere, parent, "Sauce", At(c1, -0.8f + Range(rng, -0.2f, 0.2f), 0.125f + Range(rng, -0.08f, 0.08f), PanTop + 0.025f),
                    Yaw(c1), new Vector3(0.15f, 0.03f, 0.12f), sauce);
            Slab(c1, "Fries", 0f, fries);
            for (var i = 0; i < 18; i++)
                Prim(PrimitiveType.Cube, parent, "Fry", At(c1, Range(rng, -0.24f, 0.24f), 0.125f + Range(rng, -0.12f, 0.12f), PanTop + 0.03f),
                    Yaw(c1), new Vector3(0.012f, 0.012f, 0.075f), fries);
            Slab(c1, "Vegetables", 0.8f, veg);
            for (var i = 0; i < 14; i++)
                Prim(PrimitiveType.Cube, parent, "Carrot", At(c1, 0.8f + Range(rng, -0.24f, 0.24f), 0.125f + Range(rng, -0.12f, 0.12f), PanTop + 0.03f),
                    Yaw(c1), new Vector3(0.025f, 0.012f, 0.025f), carrot);
            for (var i = 0; i < 8; i++)
                Prim(PrimitiveType.Cylinder, parent, "Plate", At(c1, -1.25f, -0.28f, CounterTop + 0.003f + i * 0.012f), Quaternion.identity,
                    new Vector3(0.22f, 0.005f, 0.22f), ceramic);

            // Toog 2: soep, broodjes, fruit (om te pakken).
            var c2 = counters[1];
            var pot = At(c2, -0.8f, 0.125f, PanTop);
            Prim(PrimitiveType.Cylinder, parent, "SoupPot", pot + Vector3.up * 0.09f, Quaternion.identity, new Vector3(0.28f, 0.09f, 0.28f), chrome);
            Prim(PrimitiveType.Cylinder, parent, "Soup", pot + Vector3.up * 0.162f, Quaternion.identity, new Vector3(0.26f, 0.005f, 0.26f), soup);
            Prim(PrimitiveType.Cylinder, parent, "Ladle", pot + new Vector3(0.05f, 0.2f, 0f), Quaternion.Euler(0f, 0f, -25f), new Vector3(0.012f, 0.13f, 0.012f), chrome);
            Slab(c2, "BreadTray", 0f, AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Wood_Light.mat"));
            for (var i = 0; i < 8; i++)
            {
                var bx = -0.2f + (i % 4) * 0.13f;
                var byy = 0.125f + (i < 4 ? -0.07f : 0.07f);
                Prim(PrimitiveType.Capsule, parent, "BreadRoll", At(c2, bx, byy, PanTop + 0.05f), c2.rotation * Quaternion.Euler(Range(rng, -10f, 10f), 0f, 90f),
                    new Vector3(0.065f, 0.06f, 0.065f), bread);
            }
            var fruitMats = new[] { appleRed, appleGreen, orange };
            for (var i = 0; i < 8; i++)
            {
                var fx = 0.8f - 0.21f + (i % 4) * 0.14f;
                var fy = 0.125f + (i < 4 ? -0.07f : 0.07f);
                Fruit(parent, At(c2, fx, fy, PanTop + 0.042f), fruitMats[i % fruitMats.Length]);
            }
            for (var i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, parent, "Cup", At(c2, 1.25f, -0.28f, CounterTop + 0.045f + i * 0.02f), Quaternion.identity,
                    new Vector3(0.075f, 0.045f, 0.075f), ceramic);
        }

        static void Fruit(Transform parent, Vector3 pos, Material mat)
        {
            var go = Prim(PrimitiveType.Sphere, parent, mat.name.Replace("M_Food_", "Fruit_"), pos, Quaternion.identity, Vector3.one * 0.08f, mat,
                collider: true, isStatic: false);
            var body = go.AddComponent<Rigidbody>();
            body.mass = 0.18f;
            body.angularDamping = 2f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            go.AddComponent<XRGrabInteractable>();
        }

        // ------------------------------------------------------------------ lege tafel

        /// <summary>Eén stoel aan de lege tafel staat een eindje uitgeschoven: een stille uitnodiging om daar te gaan zitten.</summary>
        static void InviteToEmptyTable(Transform tables)
        {
            var chair = Nearest(tables, "SM_Cafe_Chair", new Vector3(EmptyTable.x + 0.3f, 0f, EmptyTable.y + 0.6f));
            if (chair == null)
                return;
            chair.position += new Vector3(0.08f, 0f, 0.28f);
            chair.rotation *= Quaternion.Euler(0f, 14f, 0f);
        }

        // ------------------------------------------------------------------ hulpen

        static Transform Group(Transform room, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(room, false);
            return t;
        }

        static Transform Nearest(Transform parent, string name, Vector3 position) =>
            parent.Cast<Transform>().Where(t => t.name == name)
                .OrderBy(t => (t.position - position).sqrMagnitude)
                .FirstOrDefault(t => (t.position - position).sqrMagnitude < 0.25f);

        static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat,
            bool collider = false, bool isStatic = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (isStatic)
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                                                           StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        /// <summary>Eigen refter-materialen (URP Lit, GPU instancing aan). Kleur in sRGB.</summary>
        static Material Mat(string name, Color color, float smoothness, float metallic = 0f, Color? emission = null, bool transparent = false)
        {
            if (mats.TryGetValue(name, out var cached) && cached != null)
                return cached;
            var path = $"{MatDir}/{name}.mat";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = lit;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.enableInstancing = true;
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            if (transparent)
            {
                // ZWrite aan: overlappende lichaamsdelen van één silhouet tekenen geen donkere naden.
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetShaderPassEnabled("ShadowCaster", false);
            }
            EditorUtility.SetDirty(mat);
            return mats[name] = mat;
        }

        static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}
