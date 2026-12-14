using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using VRSchool.Interaction;
using VRSchool.Visual;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// Inrichting en sfeerlaag voor de bibliotheek (Main, kamer "Library", x 0..8, z 30,2..42,2), naar het voorbeeld van
    /// VRSchoolCafeteriaAtmosphere:
    ///   - Inrichting: boekenkasten langs de zijmuren, dubbele kasten die gangpaden vormen, twee leestafels met lampen,
    ///     balie met lege stoel (de bibliothecaris is er niet), boekenkar, tapijt, losse boeken om te pakken.
    ///   - Licht: koude lichtvlekken onder de TL's, één flikkerende TL boven het achterste pad, één dode TL boven het
    ///     verste pad, en zwakke warme lichtvlekken van de leeslampen als enige warme plek. Additieve meshes i.p.v.
    ///     realtime lichten (de URP-config rendert die niet, zie de refter).
    ///   - Geluid: zoemende TL, tikkende klok, verre bladzijden en stoelen uit de achterste paden, zachte kamertoon.
    ///   - Leerlingen: twee silhouetten (aan een tafel en in een pad) die vervagen als je dichterbij komt.
    /// Alles hangt onder de room-root "Library", dus het komt mee met Main.
    /// </summary>
    public static class VRSchoolLibraryAtmosphere
    {
        // ------------------------------------------------------------------ oriëntatie van de Lib-prefabs

        // De SM_Lib_*-prefabs hebben dezelfde conventie als SM_Class_Bookshelf (gecontroleerd in build_library_kit.py):
        // pivot onderaan-midden van de voetafdruk, voorkant = Blender -Y (dus Facing(richting) laat de voorkant die kant op kijken).
        const bool FlipFront = false;

        static Quaternion Orient(Vector3 front) => Facing(front) * (FlipFront ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);

        // ------------------------------------------------------------------ constanten

        // Binnenkant van de muren: zij- en zuidmuur 0,1 dik vanaf de gridlijn, gevel (noord) 0,15 (vensterbank steekt tot 42,0).
        const float X0 = 0.1f, X1 = 7.9f, Z0 = 30.3f, Z1 = 42.05f;
        // Kit-hoogtes: leestafel 0,75 (scheidingswand tot 1,05), balie: toonbank 1,05 aan de bezoekerskant (Blender y -0,35..-0,05),
        // werkblad 0,75 aan de personeelskant (y -0,05..0,35); boekenkar: bovenste legplank 0,52 (de kar heeft geen dichte bovenkant).
        const float DeskTop = 0.75f, CounterTop = 1.05f, WorktopTop = 0.75f, CartShelf = 0.52f, CarpetTop = 0.008f;
        const string MatDir = MaterialDir;
        const string AudioDir = "Assets/Audio/edit";
        const string MixerPath = "Assets/Audio/NewAudioMixer.mixer";
        const string BuzzClip = AudioDir + "/sfx/s01_s04_3d_lamp_buzz.wav";
        const string TickClip = AudioDir + "/sfx/s02_3d_clock_ticking.wav";
        const string PagesClip = AudioDir + "/sfx/s02_2d_book_pages.wav";
        const string ScrapeClip = AudioDir + "/sfx/s03_3d_chair_scrape.wav";
        const string DroneClip = AudioDir + "/sfx/s03_s04_sub_drone_40_60hz.wav";
        const string FxMeshDir = "Assets/Art/Library/Generated";

        // Leestafels (1,6 x 0,8, scheidingswand in het midden): tafel, lamp en de kant waar de lezer zit. De voorkant van tafel
        // en lamp (Blender -Y) kijkt naar de lezer; de lamp staat in de helft van de lezer, tegen de scheidingswand.
        // Tafel A is die van "hem": de stoel aan de zuidkant staat uitgeschoven. Aan tafel B zit een leerling (noordkant).
        static readonly (Vector3 pos, Vector3 lamp, Vector3 reader)[] Desks =
        {
            (new Vector3(2.4f, 0f, 35.0f), new Vector3(2.95f, DeskTop, 34.88f), Vector3.back),
            (new Vector3(4.2f, 0f, 36.4f), new Vector3(3.7f, DeskTop, 36.52f), Vector3.forward),
        };
        // Boekenkar in de opening van de oostkast (z 36,4..37,4), tegen de muur; voorkant (-Y) naar het westen.
        static readonly Vector3 CartPos = new(7.6f, 0f, 36.9f);
        // Silhouetten: leerling aan tafel B (noordkant) en iemand die in het pad tussen de middelste en derde kast staat te lezen.
        static readonly Vector3 SeatedPos = new(4.6f, 0f, 37.25f), StandingPos = new(4.35f, CarpetTop, 40.0f);
        // De TL's staan in een raster (x 1,33 / 4 / 6,67 en z 32,2 / 36,2 / 40,2): flikkerend boven het achterste pad, dood boven het verste.
        static readonly Vector3 FlickerTL = new(4f, 3f, 40.2f), DeadTL = new(1.333f, 3f, 40.2f);

        // Pivot van de boeken = onderaan-midden. Op de kar: bovenste legplank, op Blender-x 0,27 van de kar (rechts van de boekenrij,
        // de kar is naar het westen gedraaid, dus 0,27 m naar -z), lange kant langs de diepte van de kar.
        static readonly (string text, string book, Vector3 pos, float yaw)[] Thoughts =
        {
            ("I've read this line four times. Nothing sticks.", "SM_Prop_Book_A", new Vector3(2.2f, DeskTop + 0.005f, 34.79f), 40f),
            ("Everyone here looks like they know what they're doing.", "SM_Prop_Book_C", new Vector3(4.4f, DeskTop + 0.005f, 36.6f), 110f),
            ("I used to read stuff like this for fun.", "SM_Prop_Book_B", CartPos + new Vector3(0f, CartShelf + 0.005f, -0.27f), 90f),
            ("Maybe I'll just sit here until the bell.", "SM_Prop_Book_B", new Vector3(4.3f, CarpetTop + 0.005f, 38.9f), 250f),
        };

        static readonly Dictionary<string, Material> mats = new();

        public static void Build(Transform room, Transform furniture, Transform props, StringBuilder log)
        {
            mats.Clear();
            var missing = VRSchoolLibraryKit.Assets.Where(a => AssetDatabase.LoadAssetAtPath<GameObject>(a.PrefabPath) == null).Select(a => a.Prefab).ToArray();
            if (missing.Length > 0)
            {
                var msg = $"!! Bibliotheek leeg gelaten: prefabs ontbreken ({string.Join(", ", missing)}). Voer eerst 'VR School/Build Library Kit' uit.";
                Debug.LogWarning(msg);
                log.AppendLine(msg);
                return;
            }
            var rng = new System.Random(11);
            var ambience = Group(room, "Ambience");
            var lighting = Group(room, "RoomLighting");
            var people = Group(room, "People");
            var group = LoadGroup("World");

            Furnish(furniture, props, rng);
            Thinkers(props, group);
            BuildPeople(people, rng);
            BuildLighting(lighting, ambience, room.Find("Ceiling"), group);
            BuildAudio(ambience, room, group);

            log.AppendLine($"Bibliotheek: {furniture.childCount} meubels, {props.childCount} props, " +
                           $"{ambience.GetComponentsInChildren<AudioSource>().Length} geluidsbronnen, {people.childCount} silhouetten");
        }

        // ------------------------------------------------------------------ inrichting

        static void Furnish(Transform furniture, Transform props, System.Random rng)
        {
            var wallPath = $"{MatDir}/M_Plastic_White.mat";

            // Tapijt: dunne doos (geen collider: anders blokkeert hij het teleporteren naar de vloer), gedempt blauwgrijs.
            // Begint pas na de zwaai van de deur (blad 0,89 m, draait de kamer in) zodat de deur er niet door snijdt.
            Mat("M_Lib_Carpet", new Color(0.30f, 0.36f, 0.42f), 0.05f);
            VRSchoolMainSceneBuilder.Box(furniture, "Carpet", new Vector3(X0, 0f, Z0 + 0.95f), new Vector3(X1, CarpetTop, Z1), $"{MatDir}/M_Lib_Carpet.mat", false);

            // Hoge kasten (diepte 0,35) langs de westwand (volle lengte) en de oostwand (met één opening waar de boekenkar staat),
            // 1 cm van de muur zoals SM_Class_Bookshelf.
            for (var i = 0; i < 11; i++)
            {
                Spawn("SM_Lib_Bookcase_Tall", furniture, new Vector3(X0 + 0.185f, 0f, 30.9f + i), Orient(Vector3.right));
                if (i != 6)
                    Spawn("SM_Lib_Bookcase_Tall", furniture, new Vector3(X1 - 0.185f, 0f, 30.9f + i), Orient(Vector3.left));
            }

            // Dubbele kasten (2 x 0,6) in de achterste helft: drie rijen langs z, gangpaden van ~1,1 m. De westelijke rij is de
            // verste gang. Tot z 41,9: vrij van de vensterbank van de gevel (steekt tot z 42,0).
            foreach (var (x, zs) in new[] { (1.8f, new[] { 38.9f, 40.9f }), (3.5f, new[] { 38.9f, 40.9f }), (5.2f, new[] { 38.9f }) })
            foreach (var z in zs)
                Spawn("SM_Lib_Bookcase_Double", furniture, new Vector3(x, 0f, z), Orient(Vector3.right));

            // Verste gang: eindigt op het donkere gevelraam (x 0,72..3,18); een boekenstapel op de grond.
            Spawn("SM_Lib_BookStack", props, new Vector3(1.0f, CarpetTop, 41.5f), Quaternion.Euler(0f, 25f, 0f));

            // Balie bij de deur (de bibliothecaris is weg): lege stoel, dichte laptop, boekenstapel, retourplaatje, stilte-bordje.
            // Bezoekerskant (-Y) naar het zuiden: toonbank (1,05) op z 31,85..32,15, werkblad (0,75) op z 32,15..32,55.
            var counter = new Vector3(2.6f, 0f, 32.2f);
            Spawn("SM_Lib_FrontDesk", furniture, counter, Orient(Vector3.back));
            Spawn("SM_Class_Chair_A", furniture, new Vector3(2.7f, 0f, 33.05f), Facing(Vector3.back) * Quaternion.Euler(0f, 12f, 0f));
            Spawn("SM_Class_Laptop_Closed", props, new Vector3(2.15f, WorktopTop, counter.z + 0.15f), Facing(Vector3.forward) * Quaternion.Euler(0f, 20f, 0f));
            Spawn("SM_Lib_BookStack", props, new Vector3(3.3f, CounterTop, counter.z - 0.2f), Quaternion.Euler(0f, -15f, 0f));
            // Plaatje (pivot = achterkant) tegen het frontpaneel (z = counter.z - 0,356), tekst net voor het plaatje (dikte 11 mm).
            Spawn("SM_Lib_ReturnSlot_Sign", props, new Vector3(1.9f, 0.85f, counter.z - 0.36f), Orient(Vector3.back));
            Label(props, "ReturnsLabel", new Vector3(1.9f, 0.85f, counter.z - 0.374f), new Vector2(0.36f, 0.1f), "RETURNS", new Color(0.9f, 0.9f, 0.85f));
            VRSchoolMainSceneBuilder.Box(props, "QuietSign", new Vector3(2.55f, CounterTop, counter.z - 0.205f), new Vector3(2.95f, CounterTop + 0.2f, counter.z - 0.193f), wallPath, false);
            Label(props, "QuietLabel", new Vector3(2.75f, CounterTop + 0.1f, counter.z - 0.207f), new Vector2(0.36f, 0.16f), "PLEASE BE QUIET", new Color(0.12f, 0.12f, 0.14f));

            // Leestafels met lamp en stoelen. Tafel A: stoel aan de zuidkant uitgeschoven en scheef (waar hij zou zitten).
            foreach (var (pos, lamp, reader) in Desks)
            {
                Spawn("SM_Lib_ReadingDesk", furniture, pos, Orient(reader));
                Spawn("SM_Lib_DeskLamp", furniture, lamp, Orient(reader));
            }
            Spawn("SM_Cafe_Chair", furniture, new Vector3(2.0f, 0f, 33.85f), Facing(Vector3.forward) * Quaternion.Euler(0f, -16f, 0f));
            Spawn("SM_Cafe_Chair", furniture, new Vector3(2.8f, 0f, 35.85f), Facing(Vector3.back));
            Spawn("SM_Cafe_Chair", furniture, new Vector3(3.8f, 0f, 35.6f), Facing(Vector3.forward));
            Spawn("SM_Cafe_Chair", furniture, SeatedPos, Facing(Vector3.back));

            // Boekenkar in de opening van de oostwand.
            Spawn("SM_Lib_BookCart", furniture, CartPos, Orient(Vector3.left));

            // Wat boeken zonder gedachte.
            Spawn("SM_Prop_Book_C", props, new Vector3(2.7f, DeskTop + 0.005f, 35.2f), Quaternion.Euler(0f, 70f, 0f));
            Spawn("SM_Prop_Notebook", props, new Vector3(3.8f, DeskTop + 0.005f, 36.2f), Quaternion.Euler(0f, -25f, 0f));

            // De klok blijft (tikt), tegen de zuidwand.
            Spawn("SM_Class_WallClock", props, new Vector3(4.2f, 2.45f, Z0), Facing(Vector3.forward));
        }

        /// <summary>De losse boeken: pakbaar (de Book-prefabs hebben al Rigidbody + XRGrabInteractable) en met een gedachte.</summary>
        static void Thinkers(Transform props, AudioMixerGroup group)
        {
            var pages = AssetDatabase.LoadAssetAtPath<AudioClip>(PagesClip);
            var n = 0;
            foreach (var (text, prefab, pos, yaw) in Thoughts)
            {
                var book = Spawn(prefab, props, pos, Quaternion.Euler(0f, yaw, 0f));
                book.name = $"{prefab}_Thought_{++n}";
                var thought = book.AddComponent<LibraryBookThought>();
                thought.Configure(text, pages, group);
                EditorUtility.SetDirty(thought);
            }
        }

        static void Label(Transform parent, string name, Vector3 pos, Vector2 size, string content, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, Quaternion.LookRotation(Vector3.forward));   // leesbaar vanaf de zuidkant (TMP: -z kijkt naar de lezer)
            var text = go.AddComponent<TMPro.TextMeshPro>();
            text.rectTransform.sizeDelta = size;
            text.text = content;
            text.color = color;
            text.alignment = TMPro.TextAlignmentOptions.Center;
            text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.1f;
            text.fontSizeMax = 1f;
        }

        // ------------------------------------------------------------------ leerlingen

        static void BuildPeople(Transform parent, System.Random rng)
        {
            var a = Mat("M_Lib_Silhouette_A", new Color(0.10f, 0.11f, 0.15f, 0.85f), 0.1f, transparent: true);
            var b = Mat("M_Lib_Silhouette_B", new Color(0.12f, 0.12f, 0.13f, 0.85f), 0.1f, transparent: true);
            Silhouette(parent, "Student_Seated", SeatedPos, Vector3.back, true, a, rng);
            Silhouette(parent, "Student_Standing", StandingPos, Vector3.left, false, b, rng);
        }

        /// <summary>Lokaal: +z = naar de tafel / het boek. Zittend: zitvlak op ~0,45 m; staand: heup op 0,9 m.</summary>
        static void Silhouette(Transform parent, string name, Vector3 pos, Vector3 facing, bool seated, Material mat, System.Random rng)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(pos, Quaternion.LookRotation(facing));

            var lean = Range(rng, 6f, 14f);
            var up = seated ? 0f : 0.38f;
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.localRotation = Quaternion.Euler(lean * 0.3f, 0f, 0f);

            if (seated)
            {
                Part(PrimitiveType.Cube, body, "Thighs", new Vector3(0f, 0.52f, 0.12f), Quaternion.identity, new Vector3(0.34f, 0.14f, 0.42f), mat);
                Part(PrimitiveType.Cube, body, "Shins", new Vector3(0f, 0.26f, 0.31f), Quaternion.identity, new Vector3(0.30f, 0.5f, 0.11f), mat);
            }
            else
            {
                Part(PrimitiveType.Capsule, body, "Legs", new Vector3(0f, 0.53f, -0.02f), Quaternion.identity, new Vector3(0.32f, 0.53f, 0.2f), mat);   // 0..1,06 m: overlapt de torso, geen zwevend bovenlijf
            }
            Part(PrimitiveType.Capsule, body, "Torso", new Vector3(0f, 0.89f + up, -0.04f), Quaternion.Euler(lean, 0f, 0f), new Vector3(0.36f, 0.3f, 0.22f), mat);
            foreach (var s in new[] { -1f, 1f })
            {
                var shoulder = new Vector3(s * 0.2f, 1.05f + up, -0.01f);
                var elbow = new Vector3(s * 0.21f, 0.82f + up, 0.13f);
                var hand = new Vector3(s * 0.1f, 0.79f + up, 0.36f);
                Limb(body, $"UpperArm{(s < 0 ? "L" : "R")}", shoulder, elbow, 0.085f, mat);
                Limb(body, $"Forearm{(s < 0 ? "L" : "R")}", elbow, hand, 0.075f, mat);
            }

            var neck = new GameObject("Neck").transform;
            neck.SetParent(body, false);
            neck.localPosition = new Vector3(0f, 1.15f + up, 0.02f + lean * 0.004f);
            neck.localRotation = Quaternion.Euler(Range(rng, 8f, 18f), Range(rng, -8f, 8f), Range(rng, -4f, 4f));   // hoofd naar beneden: lezen
            Part(PrimitiveType.Sphere, neck, "Head", new Vector3(0f, 0.11f, 0.01f), Quaternion.identity, new Vector3(0.19f, 0.22f, 0.2f), mat);

            var presence = new SerializedObject(root.gameObject.AddComponent<DistantPresence>());
            presence.FindProperty("sway").objectReferenceValue = neck;
            presence.FindProperty("swaySpeed").floatValue = Range(rng, 0.3f, 0.6f);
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
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ------------------------------------------------------------------ licht

        // Zie VRSchoolCafeteriaAtmosphere.BuildLighting: de URP-config rendert geen extra realtime lichten en Main heeft geen
        // lightmaps. Wat je ziet komt van emissie en van additieve "nep-licht"-meshes (lichtvlekken en een lichtkegel).
        static void BuildLighting(Transform parent, Transform ambience, Transform ceiling, AudioMixerGroup group)
        {
            var pool = GlowMesh("SM_Lib_FX_LightPool", Disc);
            var cone = GlowMesh("SM_Lib_FX_LightCone", Cone);
            var tlPool = Glow("M_Lib_FX_TLPool", new Color(0.78f, 0.86f, 0.95f, 0.15f));
            var coldPool = Glow("M_Lib_FX_ColdPool", new Color(0.7f, 0.82f, 1f, 0.28f));
            var deadPool = Glow("M_Lib_FX_DimPool", new Color(0.7f, 0.8f, 0.95f, 0.035f));
            var warmPool = Glow("M_Lib_FX_LampPool", new Color(1f, 0.62f, 0.3f, 0.3f));
            var warmCone = Glow("M_Lib_FX_LampCone", new Color(1f, 0.6f, 0.28f, 0.07f));

            // Leeslampen: de enige warme plek. De kap zelf is emissief via M_Lib_LampShade_Emissive (eigendom van VRSchoolLibraryKit).
            // Kegel van de kap (~0,24 boven het blad) naar het blad, iets naar de lezer; lichtvlek in de helft van de lezer,
            // binnen de tafelrand en vóór de scheidingswand.
            foreach (var (desk, lamp, reader) in Desks)
            {
                var toCentre = new Vector3(Mathf.Sign(desk.x - lamp.x) * 0.2f, 0f, 0f);
                Fx(parent, "Lamp_Cone", cone, warmCone, lamp + reader * 0.06f + Vector3.up * 0.24f, new Vector3(0.5f, 0.24f, 0.34f));
                Fx(parent, "Lamp_Pool", pool, warmPool, new Vector3(lamp.x, DeskTop + 0.004f, desk.z) + toCentre + reader * 0.2f, new Vector3(0.9f, 1f, 0.36f));
            }

            var tls = ceiling.Cast<Transform>().Where(t => t.name == "SM_Build_Light_TL").ToArray();
            var flicker = Nearest(ceiling, "SM_Build_Light_TL", FlickerTL);
            var dead = Nearest(ceiling, "SM_Build_Light_TL", DeadTL);
            foreach (var tl in tls.Where(t => t != flicker))
                Fx(parent, "TL_FloorPool", pool, tl == dead ? deadPool : tlPool, new Vector3(tl.position.x, CarpetTop + 0.01f, tl.position.z),
                    tl == dead ? new Vector3(2.4f, 1f, 2.4f) : new Vector3(3.2f, 1f, 2.6f));

            if (dead != null)
                SwitchOff(dead);
            if (flicker == null)
                return;

            // Flikkerende TL boven het achterste pad: kouder licht met eigen zoem (zie de refter).
            foreach (var l in flicker.GetComponentsInChildren<Light>())
            {
                l.lightmapBakeType = LightmapBakeType.Realtime;
                l.color = new Color(0.82f, 0.9f, 1f);
                l.intensity = 1.6f;
                l.shadows = LightShadows.None;
            }
            var glows = new[]
            {
                Fx(parent, "Flicker_FloorPool", pool, coldPool, new Vector3(flicker.position.x, CarpetTop + 0.012f, flicker.position.z), new Vector3(3.4f, 1f, 3f)),
            };
            var hum = Source(ambience, "TL_Hum", flicker.position + Vector3.down * 0.1f, BuzzClip, 0.3f, 0.5f, 5f, group);
            var so = new SerializedObject(flicker.gameObject.AddComponent<FlickeringTL>());
            so.FindProperty("hum").objectReferenceValue = hum;
            var glowProp = so.FindProperty("glows");
            glowProp.arraySize = glows.Length;
            for (var i = 0; i < glows.Length; i++)
                glowProp.GetArrayElementAtIndex(i).objectReferenceValue = glows[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>De TL boven het verste pad is uit: geen licht, buis niet meer emissief. DimRoom/CoolLights laten dit ongemoeid (andere materiaalnaam).</summary>
        static void SwitchOff(Transform tl)
        {
            foreach (var l in tl.GetComponentsInChildren<Light>(true))
            {
                l.enabled = false;
                // Child uit: LightFixture zoekt alleen actieve lichten, dus de lichtschakelaar zet deze TL niet meer aan.
                if (l.gameObject != tl.gameObject)
                    l.gameObject.SetActive(false);
            }
            var off = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_Plastic_White.mat");
            foreach (var r in tl.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterials;
                for (var i = 0; i < m.Length; i++)
                    if (m[i] != null && m[i].name.StartsWith("M_Emissive_Light"))
                        m[i] = off;
                r.sharedMaterials = m;
            }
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

        // ------------------------------------------------------------------ geluid

        static void BuildAudio(Transform parent, Transform room, AudioMixerGroup world)
        {
            // Kamertoon: heel zacht en met een kleine maxDistance, zodat hij alleen deze zaal vult. Via World (zoals de refter):
            // de Drone-groep staat in het start-snapshot (Reality) op -80 dB en is van de verhaal-snapshots.
            Source(parent, "RoomTone", new Vector3(4f, 1.5f, 36.2f), DroneClip, 0.12f, 3f, 7.5f, world);

            var clock = room.GetComponentsInChildren<WallClock>().FirstOrDefault();
            if (clock != null)
                Source(parent, "Clock_Tick", clock.transform.position, TickClip, 0.35f, 0.5f, 4f, world);

            // Onzichtbare plekken in de achterste paden: bladzijden vaak, een stoel zelden.
            var spots = new[] { new Vector3(1.0f, 1.2f, 40.6f), new Vector3(2.7f, 1.2f, 41.4f), new Vector3(4.35f, 1.2f, 41.5f), new Vector3(6.5f, 1.2f, 40.5f) }
                .Select((p, i) =>
                {
                    var t = new GameObject($"Spot_{i + 1}").transform;
                    t.SetParent(parent, false);
                    t.localPosition = parent.InverseTransformPoint(p);
                    return t;
                }).ToArray();
            OneShots(parent, "PageTurns", PagesClip, spots, new Vector2(8f, 20f), new Vector2(0.25f, 0.5f), world);
            OneShots(parent, "ChairScrapes", ScrapeClip, spots, new Vector2(25f, 55f), new Vector2(0.2f, 0.45f), world);
        }

        static void OneShots(Transform parent, string name, string clipPath, Transform[] spots, Vector2 interval, Vector2 volume, AudioMixerGroup group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = spots[0].position;
            var source = go.AddComponent<AudioSource>();
            Configure3D(source, 1f, 9f);
            source.outputAudioMixerGroup = group;

            var so = new SerializedObject(go.AddComponent<AmbientOneShots>());
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            var clips = so.FindProperty("clips");
            clips.arraySize = clip != null ? 1 : 0;
            if (clip != null)
                clips.GetArrayElementAtIndex(0).objectReferenceValue = clip;
            else
                Debug.LogWarning($"Geluid ontbreekt: {clipPath}");
            var spotsProp = so.FindProperty("spots");
            spotsProp.arraySize = spots.Length;
            for (var i = 0; i < spots.Length; i++)
                spotsProp.GetArrayElementAtIndex(i).objectReferenceValue = spots[i];
            so.FindProperty("interval").vector2Value = interval;
            so.FindProperty("volume").vector2Value = volume;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static AudioSource Source(Transform parent, string name, Vector3 pos, string clipPath, float volume, float minDistance, float maxDistance, AudioMixerGroup group)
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
            source.outputAudioMixerGroup = group;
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

        static AudioMixerGroup LoadGroup(string name)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null) return null;
            var groups = mixer.FindMatchingGroups(name);
            return groups != null && groups.Length > 0 ? groups[0] : null;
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

        /// <summary>Eigen bibliotheek-materialen (URP Lit, GPU instancing aan). Kleur in sRGB.</summary>
        static Material Mat(string name, Color color, float smoothness, Color? emission = null, bool transparent = false)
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
            mat.SetFloat("_Metallic", 0f);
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
