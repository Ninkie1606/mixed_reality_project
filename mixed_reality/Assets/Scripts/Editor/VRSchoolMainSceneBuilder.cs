using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VRSchool.Gameplay;
using VRSchool.Interaction;
using VRSchool.Visual;
using static VRSchool.Editor.VRSchoolBuildCore;
using Object = UnityEngine.Object;

namespace VRSchool.Editor
{
    /// <summary>
    /// Hoofdscene Assets/Scenes/Main.unity: het volledige schoolgebouw met de buitenkant uit Entrance_01.
    ///
    /// Plattegrond (wereld, gridlijnen in m; gevel 0,3 m dik op x = ±16, z = 16 en z = 42,2):
    ///   inkomhal (gevel, z 16..19,2) -> instapgang x -2..2, z 19,3..26 -> hoofdgang (oost-west) z 26..30,2
    ///   voorkant (diepte 10): kantoor | klas A | instapgang | klas B | leraarskamer
    ///   achterkant (diepte 12): refter | toiletten | bibliotheek | computerlokaal
    /// Elke deur in de gangen hoort bij een lokaal. Lokalen staan 0,2 m uit elkaar (twee muren rug aan rug);
    /// waar een lokaal tegen de gevel ligt, is de gevel (baksteen met ramen) zijn buitenmuur.
    /// Klas A/B, de refter, de toiletten en de ingang worden als gedeelde room-prefabs (PF_Room_*) geplaatst,
    /// zodat aanpassingen in de losse ruimtescenes automatisch doorwerken in Main.unity.
    /// De overige lokalen (kantoor, leraarskamer, bibliotheek, computerlokaal) bouwt dit script met de kit-prefabs.
    /// Vereist dat Fase 1-5 en de graffiti gebouwd zijn. Opnieuw uitvoeren is veilig.
    /// </summary>
    public static class VRSchoolMainSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string EntrancePath = "Assets/Scenes/Entrance_01.unity";
        const string ConcretePath = "Assets/Art/Materials/M_Concrete.mat";
        const string BrickPath = "Assets/Art/Materials/M_Brick.mat";

        // Gebouw
        const float FrontZ = 16f, BackZ = 42.2f, SideX = 16f, FacadeHeight = 6.4f;
        const float LobbyBackZ = 19.2f;                    // achterkant inkomhal (gevel-gridlijn + 0,15 + 3 + 0,05)
        const float EntryWallZ = LobbyBackZ + 0.1f;        // muur met de dubbele deur tussen inkomhal en instapgang
        const float HallSouthZ = 26f, HallNorthZ = 30.2f;  // gridlijnen van de hoofdgang
        const float EntryX = 2.1f;                         // gridlijnen van de instapgang (±)
        const float Face = 0.1f;                           // halve muurdikte
        const float Ceiling = 3f;

        // Eindeloze gang: de hoofdgang loopt door de oostgevel en de terreinmuur nog 300 m verder.
        // Donkere mist binnen (InteriorZone) laat hem in het zwart verdwijnen; de TL's stoppen na 200 m.
        const float EndlessLength = 300f, EndlessLitLength = 200f, EndlessSegment = 12f;

        // Terreinmuur rond het hele grasveld (x -20..20, z -12..48): de start en de poort liggen erbinnen.
        // 4 m hoog: vanaf ooghoogte binnen de muur is niets lager dan 3,4 m erachter te zien (de gang buiten de muur).
        const float PerimeterX = 20f, PerimeterFrontZ = -12f, PerimeterBackZ = 48f, PerimeterHeight = 4f, PerimeterHalf = 0.15f;
        const float WingRoofTop = 3.4f, WingSkin = 0.3f;   // dak en baksteenhuid van de gang tussen gebouw en terreinmuur

        [Flags] enum Side { None = 0, N = 1, S = 2, W = 4, E = 8 }

        struct RoomRect
        {
            public float x0, z0, x1, z1;
            public RoomRect(float x0, float z0, float x1, float z1) { this.x0 = x0; this.z0 = z0; this.x1 = x1; this.z1 = z1; }
            public float Cx => (x0 + x1) / 2f;
            public float Cz => (z0 + z1) / 2f;
        }

        [MenuItem("VR School/Build Main Scene")]
        public static void BuildAllMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            var log = new StringBuilder();
            VRSchoolMirrors.EnsureRendering(log);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EntrancePath) == null)
                return $"!! {EntrancePath} ontbreekt: bouw eerst Fase 5 - Entrance (menu VR School).";
            foreach (var path in new[]
            {
                VRSchoolRoomSync.ClassroomPrefabPath,
                VRSchoolRoomSync.HallwaySharedPrefabPath,
                VRSchoolRoomSync.CafeteriaPrefabPath,
                VRSchoolRoomSync.BathroomPrefabPath,
                VRSchoolRoomSync.EntrancePrefabPath,
            })
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    return $"!! {path} ontbreekt: bouw eerst de bijbehorende fase (of 'VR School/Rebuild Alle Room Prefabs + Main').";
            }
            if (SceneManager.GetActiveScene().path == ScenePath)
                return $"!! {ScenePath} is open: open eerst een andere scene en voer dit opnieuw uit.";

            var previousActive = SceneManager.GetActiveScene();
            VRSchoolRoomSync.SuppressAutoSync = true;
            var main = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(main);
                var environment = Root("Environment");
                var outdoor = Child(environment, "Outdoor");
                var school = Root("SchoolBuilding");
                var shell = Child(school, "Shell");
                var corridors = Child(school, "Corridors");
                var rooms = Child(school, "Rooms");
                Root("Lighting");
                var player = Root("Player");
                var systems = Root("Systems");

                EnsureBlankFacadePrefab(log);
                ImportEntrance(main, environment, outdoor, shell, player, log);
                BuildShell(shell, log);
                FixGround(environment, outdoor, log);
                VRSchoolHallwayAssets.BuildAll(log);
                BuildCorridors(corridors, log);
                BuildEndlessCorridor(corridors, log);
                BuildRooms(rooms, log);
                AddRoomSigns(rooms, log);
                // als laatste van alles wat in de toiletten komt: de spiegelwereld kopieert het lokaal
                VRSchoolMirrors.BuildReflections(rooms.Find("Bathroom"), Child(school, "MirrorWorld"), 4, log);
                AddMirrorWorldToggle(systems, school.Find("MirrorWorld").gameObject, log);
                BuildPerimeterWall(Child(environment, "PerimeterWall"), log);
                PlaceGraffiti(Child(environment, "Graffiti"), log);
                AddInteriorZone(systems, log);
                AddPhase2Transition(systems, environment, log);
                VRSchoolDayBuilder.Add(systems, log);
                AddHallwayEndSequence(systems, corridors, rooms, log);
                VRSchoolGsmSetup.AddToScene(main, log);   // meldingen en 3D-gsm: hier komen de schooldagberichten binnen
                VRSchoolAudioSetup.AddToMainScene(main, log);
                VRSchoolMainMenuSetup.AddToScene(main, log);
                VRSchoolCharacterBuilder.AddToScene(main, log);
                VRSchoolHallwaySync.SyncFromHallwayAssetInto(main, log);

                EditorSceneManager.SaveScene(main, ScenePath);
                AddToBuildSettings(log);
                log.Insert(0, $"Scene opgeslagen: {ScenePath}\n");
            }
            finally
            {
                if (previousActive.IsValid())
                    SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(main, true);
                VRSchoolRoomSync.SuppressAutoSync = false;
            }
            return log.ToString();
        }

        // ------------------------------------------------------------------ buitenkant

        /// <summary>Koppelt Entrance_01 via PF_Room_Entrance_01 en neemt fog + XROrigin uit Entrance_01.unity over.</summary>
        static void ImportEntrance(Scene main, Transform environment, Transform outdoor, Transform shell, Transform player, StringBuilder log)
        {
            var scene = EditorSceneManager.OpenScene(EntrancePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var fog = (RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor,
                       RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
            var rig = scene.GetRootGameObjects().First(g => g.GetComponent<Unity.XR.CoreUtils.XROrigin>() != null);
            SceneManager.MoveGameObjectToScene(rig, main);
            EditorSceneManager.CloseScene(scene, true);

            SceneManager.SetActiveScene(main);
            (RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor,
             RenderSettings.fogStartDistance, RenderSettings.fogEndDistance) = fog;

            rig.transform.SetParent(player, true);
            // Start voor het plein (bestrating x -8..8, z 8..16), kijkend naar de ingang; WakeUpIntro speelt daar.
            rig.transform.SetPositionAndRotation(StartPosition, Quaternion.identity);

            var site = VRSchoolRoomSync.InstantiateRoomPrefab(
                VRSchoolRoomSync.EntrancePrefabPath, environment, "Entrance_01", Vector3.zero, Quaternion.identity).transform;
            var building = site.Find("Building");

            // Gevelmodule links van de ingang zonder raam op het gelijkvloers: muur voor de controls-graffiti.
            var left = building.Cast<Transform>().First(t => t.name == "SM_Out_Facade_4m" && Mathf.Abs(Center(t).x - GraffitiModuleX) < 1f);
            Spawn(BlankFacade, shell, left.position, left.rotation);

            // De 4m-gevelmodules worden in Main vervangen door BuildShell(); deactiveer als prefab-override.
            var deactivated = 0;
            foreach (Transform piece in building)
            {
                if (piece.name == "SM_Out_Facade_4m")
                {
                    piece.gameObject.SetActive(false);
                    deactivated++;
                }
            }
            log.AppendLine($"Buitenkant uit PF_Room_Entrance_01 gekoppeld ({deactivated} 4m-gevelstukken gedeactiveerd, blinde module op x = {GraffitiModuleX})");
        }

        // 14 m voor de gevel (de voordeur op z = 16): de speler ziet eerst het gebouw en de graffiti, en loopt er dan naartoe.
        static readonly Vector3 StartPosition = new Vector3(0f, 0f, 2f);

        const string BlankFacade = "SM_Out_Facade_4m_Blank";
        const float GraffitiModuleX = -6f;   // module x -8..-4, direct links van de ingang

        static void EnsureBlankFacadePrefab(StringBuilder log)
        {
            var defs = new[] { new AssetDef(BlankFacade, "Outdoor", Kind.Static) };
            RemapModelMaterials(defs, log);
            DetectAxes(log);
            BuildPrefabs(defs, log);
        }

        /// <summary>
        /// Gevels in traveeën per lokaal: elke travee loopt van gridlijn tot gridlijn (midden van de 0,2 m tussen twee lokalen),
        /// zodat een binnenmuur altijd op baksteen tussen twee ramen uitkomt en nooit midden door een raam.
        /// De blinde graffitimodule (x -8..-4) en de ingang (x -4..4) uit Entrance_01 blijven staan.
        /// </summary>
        static void BuildShell(Transform shell, StringBuilder log)
        {
            foreach (var piece in shell.Cast<Transform>().Where(t => t.name == "SM_Out_Facade_4m" && Mathf.Abs(Center(t).z - FrontZ) < 1f).ToArray())
                Object.DestroyImmediate(piece.gameObject);
            // voor: kantoor | klas A tot de blinde module; klas B | leraarskamer vanaf de ingang
            Bays(shell, new Vector3(-SideX, 0f, FrontZ), Vector3.right, Vector3.back, (5.8f, 2), (2.2f, 1));
            Bays(shell, new Vector3(4f, 0f, FrontZ), Vector3.right, Vector3.back, (6.2f, 2), (5.8f, 2));
            // achter: refter | toiletten | bibliotheek | computerlokaal
            Bays(shell, new Vector3(-SideX, 0f, BackZ), Vector3.right, Vector3.forward, (10.1f, 3), (5.8f, 1), (8.2f, 2), (7.9f, 2));   // toiletten: één raam in het midden
            // zijkanten: voorste lokaal | einde hoofdgang | achterste lokaal; oost blijft de gang open (eindeloze gang)
            Bays(shell, new Vector3(-SideX, 0f, FrontZ), Vector3.forward, Vector3.left, (HallSouthZ - FrontZ, 3), (HallNorthZ - HallSouthZ, 1), (BackZ - HallNorthZ, 3));
            Bays(shell, new Vector3(SideX, 0f, FrontZ), Vector3.forward, Vector3.right, (HallSouthZ - FrontZ, 3), (HallNorthZ - HallSouthZ, 0), (BackZ - HallNorthZ, 3));
            foreach (var x in new[] { -SideX, SideX })
                Spawn("SM_Out_Facade_Corner", shell, new Vector3(x, 0f, BackZ), Quaternion.identity);

            // Boven de doorgang naar de eindeloze gang: baksteen tot de dakrand (de kitmaterialen zijn effen kleuren, dus een kubus past naadloos)
            var half = 0.15f;
            Box(shell, "Passage_Lintel", new Vector3(SideX - half, Ceiling, HallSouthZ), new Vector3(SideX + half, FacadeHeight, HallNorthZ), BrickPath, true);
            Box(shell, "Passage_RoofEdge", new Vector3(SideX - half - 0.02f, FacadeHeight, HallSouthZ), new Vector3(SideX + half + 0.05f, FacadeHeight + 0.12f, HallNorthZ), ConcretePath, false);

            var depth = BackZ - FrontZ;
            Box(shell, "Roof", new Vector3(-SideX, FacadeHeight - 0.2f, FrontZ), new Vector3(SideX, FacadeHeight, BackZ), ConcretePath, false);
            log.AppendLine($"Gebouw: {2 * SideX} x {depth:0.0} m, gevels in traveeën per lokaal, doorgang oost naar de eindeloze gang, dak");
        }

        /// <summary>Opeenvolgende traveeën langs dir: per (lengte, aantal) evenveel gelijke modules; aantal 0 = open laten.</summary>
        static void Bays(Transform parent, Vector3 start, Vector3 dir, Vector3 outward, params (float length, int count)[] bays)
        {
            foreach (var (length, count) in bays)
            {
                if (count > 0)
                    FacadeRun(parent, start, dir, outward, count, length / count);
                start += dir * length;
            }
        }

        /// <summary>Kubus van min tot max met een kitmateriaal; collider alleen waar de speler ertegen kan lopen.</summary>
        internal static GameObject Box(Transform parent, string name, Vector3 min, Vector3 max, string materialPath, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) / 2f;
            go.transform.localScale = max - min;
            go.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            return go;
        }

        /// <summary>Gevelmodules (4 m, buitenkant = Blender -Y) achter elkaar; geschaald als de lengte geen 4 m is.</summary>
        static void FacadeRun(Transform parent, Vector3 start, Vector3 dir, Vector3 outward, int count, float length)
        {
            var rot = Facing(outward);
            var along = rot * B2U(1, 0, 0);
            for (var i = 0; i < count; i++)
            {
                var a = start + dir * (i * length);
                var pivot = Vector3.Dot(along, dir) > 0f ? a : a + dir * length;
                Spawn("SM_Out_Facade_4m", parent, pivot, rot).transform.localScale = new Vector3(length / 4f, 1f, 1f);
            }
        }

        /// <summary>
        /// Gras en vloeren lagen allebei op y = 0 (z-fighting binnen). Gras 2 cm omlaag; de bestrating (bovenkant 0,02)
        /// en de binnenvloeren blijven erboven. Extra rij gras achter het gebouw.
        /// </summary>
        static void FixGround(Transform environment, Transform outdoor, StringBuilder log)
        {
            var ground = environment.Find("Entrance_01/Ground");
            var grass = ground.Cast<Transform>().Where(t => t.name == "SM_Out_Ground_Grass_20x20").ToList();
            var extraGround = Child(outdoor, "ExtraGround");
            var corner = B2U(1f, 1f, 0f);
            foreach (var x0 in new[] { -20f, 0f })
                grass.Add(Spawn("SM_Out_Ground_Grass_20x20", extraGround,
                    new Vector3(x0 + (corner.x < 0 ? 20f : 0f), 0f, 28f + (corner.z < 0 ? 20f : 0f)), Quaternion.identity).transform);
            foreach (var g in grass)
                g.position = new Vector3(g.position.x, -0.02f, g.position.z);
            log.AppendLine($"Grond: {grass.Count} grasvelden 2 cm verlaagd (geen z-fighting meer met de vloeren)");
        }

        // ------------------------------------------------------------------ gangen

        static void BuildCorridors(Transform corridors, StringBuilder log)
        {
            // --- Instapgang: muur met dubbele deur achter de inkomhal; de zijmuren zijn de muren van klas A en B.
            var entry = Child(corridors, "EntryCorridor");
            var walls = Child(entry, "Walls");
            var props = Child(entry, "Props");
            var door = Run(walls, new Vector3(-2f, 0f, EntryWallZ), Vector3.right, Vector3.forward, "SM_Build_Wall_Door_Double")[0];
            SpawnLocal("SM_Build_Door_Double", walls, door, 1.15f, 0f, 0f);
            VRSchoolHallwayAssets.ApplyExitSign(SpawnLocal("SM_Build_ExitSign", props, door, 2.0f, -0.1f, 2.35f));
            FloorCeiling(entry, -EntryX, EntryWallZ, EntryX, HallSouthZ);
            VRSchoolHallwayAssets.ApplyHallwayFloor(entry.Find("Floor"));
            VRSchoolHallwayAssets.ApplyHallwayCeiling(entry.Find("Ceiling"));
            foreach (var z in new[] { 21.2f, 24.4f })
                VRSchoolHallwayAssets.ApplyColdTL(
                    Spawn("SM_Build_Light_TL", Child(entry, "Ceiling"), new Vector3(0f, Ceiling, z), Quaternion.identity),
                    keepLight: true);
            var wallW = -EntryX + Face;
            var wallE = EntryX - Face;
            Spawn("SM_Hall_Bench", props, new Vector3(wallW + 0.3f, 0f, 22.6f), Facing(Vector3.right));
            VRSchoolHallwayAssets.ApplyPictureMaterial(
                Spawn("SM_Hall_PictureFrame", props, new Vector3(wallW, 1.6f, 24.6f), Facing(Vector3.right)),
                VRSchoolHallwayAssets.MatAffiche1);
            VRSchoolHallwayAssets.ApplyInfoScreen(
                Spawn("SM_Hall_InfoScreen", props, new Vector3(wallE, 1.7f, 22.6f), Facing(Vector3.left)));
            foreach (var x in new[] { -1.55f, 1.55f })
            {
                Spawn("SM_Hall_Planter", props, new Vector3(x, 0f, EntryWallZ + 0.45f), Quaternion.identity);
                Spawn("SM_Hall_Plant", props, new Vector3(x, 0.40f, EntryWallZ + 0.45f), Quaternion.Euler(0f, x * 70f, 0f));
            }

            // --- Hoofdgang oost-west: beide zijden zijn deurmuren van de lokalen.
            var hall = Child(corridors, "MainCorridor");
            props = Child(hall, "Props");
            var lockers = Child(hall, "Lockers");
            FloorCeiling(hall, -SideX, HallSouthZ, SideX, HallNorthZ);
            VRSchoolHallwayAssets.ApplyHallwayFloor(hall.Find("Floor"));
            var ceiling = Child(hall, "Ceiling");
            VRSchoolHallwayAssets.ApplyHallwayCeiling(ceiling);
            var midZ = (HallSouthZ + HallNorthZ) / 2f;
            for (var x = -14f; x <= 14f; x += 4f)
                VRSchoolHallwayAssets.ApplyColdTL(
                    Spawn("SM_Build_Light_TL", ceiling, new Vector3(x, Ceiling, midZ), Quaternion.identity),
                    keepLight: true);
            foreach (var x in new[] { -8f, 8f })
                Spawn("SM_Build_SmokeDetector", ceiling, new Vector3(x, Ceiling, midZ), Quaternion.identity);

            // Zuidzijde (kijkt naar het noorden): lockers in de vrije stukken tussen de deuren
            var south = HallSouthZ + Face;
            var toNorth = Facing(Vector3.forward);
            var count = 0;
            GameObject firstSouthLocker = null;
            foreach (var (a, b) in new[] { (-15.75f, -12.8f), (-7.8f, -2.4f), (4.4f, 10.2f), (12.8f, 15.75f) })
                for (var x = a + 0.75f; x + 0.75f <= b; x += 1.5f, count++)
                {
                    var locker = Spawn("SM_Hall_Locker_Row_5", lockers, new Vector3(x, 0f, south), toNorth);
                    if (firstSouthLocker == null)
                        firstSouthLocker = locker;
                }
            VRSchoolHallwayAssets.SetLockerDoorPartiallyOpen(firstSouthLocker, 3, 38f);

            // Noordzijde (kijkt naar het zuiden): automaat + fontein bij de refter, vitrine recht tegenover de instapgang
            var north = HallNorthZ - Face;
            var toSouth = Facing(Vector3.back);
            Spawn("SM_Hall_VendingMachine", props, new Vector3(-9.1f, 0f, north), toSouth);
            Spawn("SM_Hall_WaterFountain", props, new Vector3(-8.2f, 0f, north), toSouth);
            Spawn("SM_Hall_Bench", props, new Vector3(-6.2f, 0f, north - 0.3f), toSouth);
            var trophyCase = Spawn("SM_Hall_TrophyCase", props, new Vector3(0f, 0f, north), toSouth).transform;
            VRSchoolHallwayAssets.SpawnTrophiesInCase(trophyCase, props, 7);
            VRSchoolHallwayAssets.ApplyPictureMaterial(
                Spawn("SM_Hall_PictureFrame", props, new Vector3(-1.4f, 1.6f, north), toSouth),
                VRSchoolHallwayAssets.MatAffiche1);
            VRSchoolHallwayAssets.ApplyPictureMaterial(
                Spawn("SM_Hall_PictureFrame", props, new Vector3(1.4f, 1.6f, north), toSouth),
                VRSchoolHallwayAssets.MatAffiche5);
            Spawn("SM_Hall_Bench", props, new Vector3(3.3f, 0f, north - 0.3f), toSouth);

            // Extra gangprops en subtiele "net verlaten"-details
            VRSchoolHallwayAssets.SetWallClockFixedTime(
                Spawn("SM_Class_WallClock", props, new Vector3(-3.9f, 2.45f, north), toSouth), "08:25");
            Spawn("SM_Build_Speaker", props, new Vector3(0f, 2.55f, south), toNorth);
            Spawn("SM_Class_TrashBin", props, new Vector3(-10.0f, 0f, north - 0.25f), Quaternion.identity);
            Spawn("SM_Class_TrashBin", props, new Vector3(10.6f, 0f, south + 0.25f), Quaternion.identity);
            Spawn("SM_Build_LightSwitch", props, new Vector3(-2.35f, 1.1f, south), toNorth);
            Spawn("SM_Prop_Backpack_A", props, new Vector3(-5.1f, 0f, north - 0.35f), Quaternion.Euler(0f, 20f, 0f));
            Spawn("SM_Prop_Notebook", props, new Vector3(3.6f, 0.46f, north - 0.3f), Quaternion.Euler(0f, -14f, 0f));

            GameObject firstNorthLocker = null;
            foreach (var x in new[] { 11.8f, 13.3f })
            {
                var locker = Spawn("SM_Hall_Locker_Row_5", lockers, new Vector3(x, 0f, north), toSouth);
                if (firstNorthLocker == null)
                    firstNorthLocker = locker;
            }
            VRSchoolHallwayAssets.SetLockerDoorPartiallyOpen(firstNorthLocker, 2, 52f);
            // alleen aan het westelijke einde: het oosten loopt door in de eindeloze gang
            Spawn("SM_Hall_Planter", props, new Vector3(-15.4f, 0f, midZ), Quaternion.identity);
            Spawn("SM_Hall_Plant", props, new Vector3(-15.4f, 0.40f, midZ), Quaternion.Euler(0f, -15.4f * 11f, 0f));
            Spawn("SM_Build_FireExtinguisher", props, new Vector3(-6.8f, 0f, south + 0.15f), Quaternion.identity);
            Spawn("SM_Build_FireExtinguisher", props, new Vector3(7.2f, 0f, north - 0.15f), Quaternion.identity);
            VRSchoolHallwayAssets.AddReflectionProbe(hall, "HallwayReflectionProbe",
                new Vector3(0f, 1.5f, midZ), new Vector3(2 * SideX, Ceiling, HallNorthZ - HallSouthZ));
            VRSchoolRoomSync.InstantiateRoomPrefab(
                VRSchoolRoomSync.HallwaySharedPrefabPath, hall, "SyncedFromHallway", new Vector3(0f, 0f, midZ), Quaternion.identity);
            log.AppendLine($"Gangen: instapgang {HallSouthZ - EntryWallZ:0.0} m, hoofdgang {2 * SideX} m met {count + 2} lockerblokken, 9 trofeeën");
        }

        /// <summary>
        /// Verlengt de hoofdgang naar het oosten met EndlessLength: om de EndlessSegment meter een gesloten klasdeur
        /// (zuid en noord verspringend) en twee lockerblokken per kant. De deuren zijn op slot: erachter is niets.
        /// Tussen de oostgevel en de terreinmuur krijgt de gang een baksteenhuid en een dak; verder ziet niemand de buitenkant.
        /// </summary>
        static void BuildEndlessCorridor(Transform corridors, StringBuilder log)
        {
            var wing = Child(corridors, "EndlessCorridor");
            var walls = Child(wing, "Walls");
            var props = Child(wing, "Props");
            var lockers = Child(wing, "Lockers");
            float x0 = SideX, x1 = SideX + EndlessLength;
            FloorCeiling(wing, x0, HallSouthZ, x1, HallNorthZ, 6f);
            VRSchoolHallwayAssets.ApplyHallwayFloor(wing.Find("Floor"));
            var midZ = (HallSouthZ + HallNorthZ) / 2f;
            var ceiling = Child(wing, "Ceiling");
            VRSchoolHallwayAssets.ApplyHallwayCeiling(ceiling);
            var tlIdx = 0;
            for (var x = x0 + 2f; x < x0 + EndlessLitLength; x += 4f, tlIdx++)
            {
                var tl = Spawn("SM_Build_Light_TL", ceiling, new Vector3(x, Ceiling, midZ), Quaternion.identity);
                var keepLight = x < x0 + 96f && (tlIdx % 3 == 0);
                var flicker = tlIdx == 2 || tlIdx == 7;
                VRSchoolHallwayAssets.ApplyColdTL(tl, keepLight, intensity: 2.2f, range: 9.5f, flicker: flicker, flickerSeed: 100 + tlIdx);
            }

            float south = HallSouthZ + Face, north = HallNorthZ - Face;
            for (var a = x0; a < x1 - 0.01f; a += EndlessSegment)
            {
                var b = a + EndlessSegment;
                WallWithDoor(walls, props, new Vector3(a, 0f, HallSouthZ), new Vector3(b, 0f, HallSouthZ), Vector3.forward, 3f);
                WallWithDoor(walls, props, new Vector3(a, 0f, HallNorthZ), new Vector3(b, 0f, HallNorthZ), Vector3.back, 9f);
                foreach (var dx in new[] { 6.25f, 7.75f })
                    Spawn("SM_Hall_Locker_Row_5", lockers, new Vector3(a + dx, 0f, south), Facing(Vector3.forward));
                foreach (var dx in new[] { 3.25f, 4.75f })
                    Spawn("SM_Hall_Locker_Row_5", lockers, new Vector3(a + dx, 0f, north), Facing(Vector3.back));
            }
            PlainWall(walls, new Vector3(x1, 0f, HallSouthZ), new Vector3(x1, 0f, HallNorthZ), Vector3.left);

            var doors = walls.GetComponentsInChildren<SwingDoor>(true);
            foreach (var door in doors)
            {
                var leaf = door.gameObject;
                Object.DestroyImmediate(door);
                foreach (var interactable in leaf.GetComponentsInChildren<XRBaseInteractable>(true))
                    Object.DestroyImmediate(interactable);
            }

            var lockerDoors = lockers.GetComponentsInChildren<SwingDoor>(true);
            foreach (var door in lockerDoors)
            {
                var leaf = door.gameObject;
                Object.DestroyImmediate(door);
                foreach (var interactable in leaf.GetComponentsInChildren<XRBaseInteractable>(true))
                    Object.DestroyImmediate(interactable);
                foreach (var rb in leaf.GetComponentsInChildren<Rigidbody>(true))
                    Object.DestroyImmediate(rb);
            }

            // buitenkant tussen oostgevel en terreinmuur
            var skin = Child(wing, "Exterior");
            float xa = SideX + 0.15f, xb = PerimeterX - PerimeterHalf;
            Box(skin, "Skin_S", new Vector3(xa, 0f, HallSouthZ - Face - WingSkin), new Vector3(xb, WingRoofTop, HallSouthZ - Face), BrickPath, true);
            Box(skin, "Skin_N", new Vector3(xa, 0f, HallNorthZ + Face), new Vector3(xb, WingRoofTop, HallNorthZ + Face + WingSkin), BrickPath, true);
            Box(skin, "Roof", new Vector3(SideX, Ceiling + 0.1f, HallSouthZ - Face - WingSkin), new Vector3(xb, WingRoofTop, HallNorthZ + Face + WingSkin), ConcretePath, false);
            log.AppendLine($"Eindeloze gang: {EndlessLength} m oostwaarts, {doors.Length} klasdeuren + {lockerDoors.Length} lockerdeuren gestript, TL's tot {EndlessLitLength} m");
        }

        // ------------------------------------------------------------------ lokalen

        static void BuildRooms(Transform rooms, StringBuilder log)
        {
            // Voorkant (deur in de zuidmuur van de hoofdgang, z = 26)
            var classA = VRSchoolRoomSync.InstantiateRoomPrefab(
                VRSchoolRoomSync.ClassroomPrefabPath, rooms, "Classroom_A", new Vector3(-EntryX, 0f, FrontZ), Quaternion.Euler(0f, -90f, 0f)).transform;
            var classB = VRSchoolRoomSync.InstantiateRoomPrefab(
                VRSchoolRoomSync.ClassroomPrefabPath, rooms, "Classroom_B", new Vector3(10.1f, 0f, FrontZ), Quaternion.Euler(0f, -90f, 0f)).transform;
            BuildOffice(rooms, new RoomRect(-SideX, FrontZ, -10.3f, HallSouthZ));
            BuildTeachersRoom(rooms, new RoomRect(10.3f, FrontZ, SideX, HallSouthZ));

            // Achterkant (deur in de noordmuur van de hoofdgang, z = 30,2)
            var cafeteria = VRSchoolRoomSync.InstantiateRoomPrefab(
                VRSchoolRoomSync.CafeteriaPrefabPath, rooms, "Cafeteria", new Vector3(-SideX, 0f, BackZ), Quaternion.Euler(0f, 90f, 0f)).transform;
            VRSchoolRoomSync.InstantiateRoomPrefab(
                VRSchoolRoomSync.BathroomPrefabPath, rooms, "Bathroom", new Vector3(-5.8f, 0f, HallNorthZ), Quaternion.identity);
            BuildLibrary(rooms, new RoomRect(0f, HallNorthZ, 8f, BackZ));
            BuildComputerLab(rooms, new RoomRect(8.2f, HallNorthZ, SideX, BackZ));

            // klas A/B en de refter zijn al gedimd in hun room-prefab; hier alleen de lokalen die dit script zelf bouwt
            foreach (var name in new[] { "Office", "TeachersRoom", "Library", "ComputerLab" })
                VRSchoolTiles.DimRoom(rooms.Find(name));

            var deactivated = new[] { classA, classB, cafeteria }.Sum(DeactivateFacadeSide);
            log.AppendLine($"Lokalen: {rooms.childCount} ({string.Join(", ", rooms.Cast<Transform>().Select(t => t.name))}); " +
                           $"{deactivated} muurstukken/ramen/radiatoren aan de gevelkant van de room-prefabs gedeactiveerd");
        }

        /// <summary>Waar een room-prefab tegen de gevel ligt, is de gevel de buitenmuur: eigen muur, ramen en radiatoren uit (prefab-override).</summary>
        static int DeactivateFacadeSide(Transform room)
        {
            var doomed = room.GetComponentsInChildren<Transform>(true)
                .Where(t => t.parent != null && t.parent.parent == room)
                .Where(t => t.name.StartsWith("SM_Build_Wall") || t.name == "SM_Build_Window_Glass" || t.name == "SM_Build_Radiator")
                .Where(t => NearFacade(Center(t)))
                .ToArray();
            foreach (var t in doomed)
                t.gameObject.SetActive(false);
            return doomed.Length;
        }

        static bool NearFacade(Vector3 p) =>
            Mathf.Abs(p.x + SideX) < 0.35f || Mathf.Abs(p.x - SideX) < 0.35f ||
            Mathf.Abs(p.z - FrontZ) < 0.35f || Mathf.Abs(p.z - BackZ) < 0.35f;

        /// <summary>Kaal lokaal: vloer, plafond, muren aan de niet-gevelkanten, één klasdeur, hoeken en TL's.</summary>
        static Transform CustomRoom(Transform rooms, string name, RoomRect r, Side facades, Side doorSide, float doorAt,
            out Transform furniture, out Transform props)
        {
            var room = Child(rooms, name);
            var walls = Child(room, "Walls");
            furniture = Child(room, "Furniture");
            props = Child(room, "Props");
            FloorCeiling(room, r.x0, r.z0, r.x1, r.z1);

            void Side_(Side side, Vector3 a, Vector3 b, Vector3 inward, float along)
            {
                if ((facades & side) != 0)
                    return;
                if (side == doorSide)
                    WallWithDoor(walls, room.Find("Props"), a, b, inward, along);
                else
                    PlainWall(walls, a, b, inward);
            }
            Side_(Side.S, new Vector3(r.x0, 0, r.z0), new Vector3(r.x1, 0, r.z0), Vector3.forward, doorAt - r.x0);
            Side_(Side.N, new Vector3(r.x0, 0, r.z1), new Vector3(r.x1, 0, r.z1), Vector3.back, doorAt - r.x0);
            Side_(Side.W, new Vector3(r.x0, 0, r.z0), new Vector3(r.x0, 0, r.z1), Vector3.right, doorAt - r.z0);
            Side_(Side.E, new Vector3(r.x1, 0, r.z0), new Vector3(r.x1, 0, r.z1), Vector3.left, doorAt - r.z0);

            foreach (var (x, z, a, b) in new[] { (r.x0, r.z0, Side.W, Side.S), (r.x1, r.z0, Side.E, Side.S),
                                                (r.x0, r.z1, Side.W, Side.N), (r.x1, r.z1, Side.E, Side.N) })
                if ((facades & (a | b)) == 0)
                    Spawn("SM_Build_Wall_Corner_In", walls, new Vector3(x, 0f, z), Quaternion.identity);

            // TL's in een raster van ongeveer 3 m
            var ceiling = room.Find("Ceiling");
            var nx = Mathf.Max(1, Mathf.RoundToInt((r.x1 - r.x0) / 3f));
            var nz = Mathf.Max(1, Mathf.RoundToInt((r.z1 - r.z0) / 3.5f));
            for (var i = 0; i < nx; i++)
            for (var j = 0; j < nz; j++)
                Spawn("SM_Build_Light_TL", ceiling,
                    new Vector3(Mathf.Lerp(r.x0, r.x1, (i + 0.5f) / nx), Ceiling, Mathf.Lerp(r.z0, r.z1, (j + 0.5f) / nz)), Quaternion.identity);
            Spawn("SM_Build_SmokeDetector", ceiling, new Vector3(r.Cx + 0.6f, Ceiling, r.Cz), Quaternion.identity);
            return room;
        }

        static void BuildOffice(Transform rooms, RoomRect r)
        {
            // Secretariaat: twee werkplekken met de rug naar het raam, kasten tegen de oostmuur.
            CustomRoom(rooms, "Office", r, Side.W | Side.S, Side.N, -11.5f, out var furniture, out var props);
            float xe = r.x1 - Face, zn = r.z1 - Face;
            foreach (var z in new[] { 19f, 23f })
            {
                Spawn("SM_Class_TeacherDesk", furniture, new Vector3(-13.5f, 0f, z), Facing(Vector3.back));
                Spawn("SM_Class_OfficeChair", furniture, new Vector3(-13.3f, 0f, z - 0.65f), Facing(Vector3.forward));
                Spawn("SM_Class_PC_Monitor", props, new Vector3(-13.85f, 0.75f, z + 0.15f), Facing(Vector3.back));
                Spawn("SM_Class_Keyboard", props, new Vector3(-13.85f, 0.75f, z - 0.18f), Facing(Vector3.back));
                foreach (var dx in new[] { -0.5f, 0.5f })
                    Spawn("SM_Class_Chair_A", furniture, new Vector3(-13.5f + dx, 0f, z + 0.8f), Facing(Vector3.back));
            }
            Spawn("SM_Class_Laptop_Closed", props, new Vector3(-13f, 0.75f, 23.1f), Facing(Vector3.back) * Quaternion.Euler(0f, 20f, 0f));
            Spawn("SM_Class_Cabinet", furniture, new Vector3(xe - 0.25f, 0f, 17.2f), Facing(Vector3.left));
            Spawn("SM_Class_Bookshelf", furniture, new Vector3(xe - 0.17f, 0f, 18.4f), Facing(Vector3.left));
            Spawn("SM_Class_Bookshelf", furniture, new Vector3(xe - 0.17f, 0f, 19.35f), Facing(Vector3.left));
            Spawn("SM_Class_Cabinet", furniture, new Vector3(xe - 0.25f, 0f, 21.6f), Facing(Vector3.left));
            Spawn("SM_Class_WallClock", props, new Vector3(xe, 2.3f, 23.4f), Facing(Vector3.left));
            Spawn("SM_Class_Poster_Frame", props, new Vector3(xe, 1.55f, 24.6f), Facing(Vector3.left));
            Spawn("SM_Class_Corkboard", props, new Vector3(-14.2f, 1.5f, zn), Facing(Vector3.back));
            Spawn("SM_Class_CoatRack", props, new Vector3(-12.8f, 1.65f, zn), Facing(Vector3.back));
            Spawn("SM_Class_TrashBin", props, new Vector3(-14.5f, 0f, 18.3f), Quaternion.identity);
            Planter(furniture, new Vector3(-15.4f, 0f, 25.3f));
        }

        static void BuildTeachersRoom(Transform rooms, RoomRect r)
        {
            // Leraarskamer: twee lange tafels, lockers en een keukenhoek met microgolf.
            CustomRoom(rooms, "TeachersRoom", r, Side.E | Side.S, Side.N, 11.5f, out var furniture, out var props);
            float xw = r.x0 + Face, zn = r.z1 - Face;
            var rng = new System.Random(21);
            foreach (var z in new[] { 19.2f, 22.4f })
            {
                Spawn("SM_Cafe_LongTable", furniture, new Vector3(13.4f, 0f, z), Quaternion.identity);
                foreach (var side in new[] { -1f, 1f })
                foreach (var dx in new[] { -0.8f, 0f, 0.8f })
                    Spawn("SM_Cafe_Chair", furniture, new Vector3(13.4f + dx, 0f, z + side * 0.6f), Facing(new Vector3(0f, 0f, -side)));
                foreach (var (prefab, dx) in new[] { ("SM_Prop_WaterBottle", -0.7f), ("SM_Prop_LunchBox", 0.2f), ("SM_Prop_Notebook", 0.9f) })
                    Spawn(prefab, props, new Vector3(13.4f + dx, 0.75f, z + (float)rng.NextDouble() * 0.3f - 0.15f),
                        Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            }
            Spawn("SM_Hall_Locker_Row_5", furniture, new Vector3(xw, 0f, 17.4f), Facing(Vector3.right));
            foreach (var z in new[] { 20.1f, 21.1f })
                Spawn("SM_Class_Cabinet", furniture, new Vector3(xw + 0.25f, 0f, z), Facing(Vector3.right));
            Spawn("SM_Cafe_Microwave", props, new Vector3(xw + 0.25f, 1.0f, 20.1f), Facing(Vector3.right));
            Spawn("SM_Class_Bookshelf", furniture, new Vector3(xw + 0.17f, 0f, 23.4f), Facing(Vector3.right));
            Spawn("SM_Class_WallClock", props, new Vector3(xw, 2.3f, 22.3f), Facing(Vector3.right));
            Spawn("SM_Class_Corkboard", props, new Vector3(14.1f, 1.5f, zn), Facing(Vector3.back));
            Spawn("SM_Class_CoatRack", props, new Vector3(12.8f, 1.65f, zn), Facing(Vector3.back));
            Spawn("SM_Class_TrashBin", props, new Vector3(xw + 0.35f, 0f, 24.6f), Quaternion.identity);
            Planter(furniture, new Vector3(15.4f, 0f, 16.6f));
        }

        // Toiletten komen uit PF_Room_Bathroom (gebouwd door VRSchoolToiletsBuilder).

        static void BuildLibrary(Transform rooms, RoomRect r)
        {
            // Bibliotheek: boekenrekken langs beide zijmuren, twee leestafels met boeken.
            CustomRoom(rooms, "Library", r, Side.N, Side.S, 6f, out var furniture, out var props);
            float xw = r.x0 + Face, xe = r.x1 - Face, zs = r.z0 + Face;
            for (var z = 31.0f; z <= 40.6f; z += 0.95f)
                Spawn("SM_Class_Bookshelf", furniture, new Vector3(xw + 0.17f, 0f, z), Facing(Vector3.right));
            for (var z = 32.4f; z <= 40.6f; z += 0.95f)
                Spawn("SM_Class_Bookshelf", furniture, new Vector3(xe - 0.17f, 0f, z), Facing(Vector3.left));
            var rng = new System.Random(3);
            var books = new[] { "SM_Prop_Book_A", "SM_Prop_Book_B", "SM_Prop_Book_C", "SM_Prop_Notebook" };
            foreach (var z in new[] { 34.6f, 38.4f })
            {
                Spawn("SM_Cafe_LongTable", furniture, new Vector3(4f, 0f, z), Quaternion.identity);
                foreach (var side in new[] { -1f, 1f })
                foreach (var dx in new[] { -0.8f, 0f, 0.8f })
                    Spawn("SM_Cafe_Chair", furniture, new Vector3(4f + dx, 0f, z + side * 0.6f), Facing(new Vector3(0f, 0f, -side)));
                for (var i = 0; i < 4; i++)
                    Spawn(books[rng.Next(books.Length)], props,
                        new Vector3(4f + (float)rng.NextDouble() * 2f - 1f, 0.76f, z + (float)rng.NextDouble() * 0.4f - 0.2f),
                        Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            }
            Spawn("SM_Class_WorldMap", props, new Vector3(2.5f, 1.65f, zs), Facing(Vector3.forward));
            Spawn("SM_Class_WallClock", props, new Vector3(4.2f, 2.45f, zs), Facing(Vector3.forward));
            foreach (var x in new[] { 1.5f, 6.5f })
                Planter(furniture, new Vector3(x, 0f, 41.5f));
        }

        static void BuildComputerLab(Transform rooms, RoomRect r)
        {
            // Computerlokaal: smartboard op de westmuur, 3 kolommen pc-tafels die ernaar kijken.
            CustomRoom(rooms, "ComputerLab", r, Side.N | Side.E, Side.S, 9.5f, out var furniture, out var props);
            var xw = r.x0 + Face;
            Spawn("SM_Class_SmartBoard", props, new Vector3(xw, 0.9f, 36.4f), Facing(Vector3.right));
            Spawn("SM_Class_TeacherDesk", furniture, new Vector3(9.8f, 0f, 36.4f), Facing(Vector3.left));
            Spawn("SM_Class_OfficeChair", furniture, new Vector3(9.15f, 0f, 36.6f), Facing(Vector3.right));
            Spawn("SM_Class_PC_Monitor", props, new Vector3(9.95f, 0.75f, 36.2f), Facing(Vector3.left));
            Spawn("SM_Class_Keyboard", props, new Vector3(9.62f, 0.75f, 36.2f), Facing(Vector3.left));
            foreach (var x in new[] { 11.6f, 13.2f, 14.8f })
            foreach (var z in new[] { 31.9f, 32.65f, 34.5f, 35.25f, 37.4f, 38.15f, 40.0f, 40.75f })
            {
                Spawn("SM_Class_Desk_A", furniture, new Vector3(x, 0f, z), Facing(Vector3.right));
                Spawn("SM_Class_Chair_A", furniture, new Vector3(x + 0.42f, 0f, z), Facing(Vector3.left));
                Spawn("SM_Class_PC_Monitor", props, new Vector3(x - 0.1f, 0.76f, z), Facing(Vector3.right));
                Spawn("SM_Class_Keyboard", props, new Vector3(x + 0.13f, 0.76f, z), Facing(Vector3.right));
            }
            Spawn("SM_Class_Cabinet", furniture, new Vector3(xw + 0.25f, 0f, 40.9f), Facing(Vector3.right));
            Spawn("SM_Class_TrashBin", props, new Vector3(xw + 0.3f, 0f, 31.0f), Quaternion.identity);
            Spawn("SM_Class_WallClock", props, new Vector3(xw, 2.45f, 33.6f), Facing(Vector3.right));
        }

        static void Planter(Transform parent, Vector3 p)
        {
            Spawn("SM_Hall_Planter", parent, p, Quaternion.identity);
            Spawn("SM_Hall_Plant", parent, p + Vector3.up * 0.40f, Quaternion.Euler(0f, p.x * 37f % 360f, 0f));
        }

        // ------------------------------------------------------------------ muren, vloeren

        /// <summary>Gladde muur van a naar b (een geschaald 4 m-stuk); de kamerzijde kijkt naar inward.</summary>
        internal static void PlainWall(Transform parent, Vector3 a, Vector3 b, Vector3 inward)
        {
            var length = Vector3.Distance(a, b);
            if (length < 0.05f)
                return;
            var dir = (b - a) / length;
            var rot = Facing(inward);
            var pivot = Vector3.Dot(rot * B2U(1, 0, 0), dir) > 0f ? a : b;
            Spawn("SM_Build_Wall_4m", parent, pivot, rot).transform.localScale = new Vector3(length / 4f, 1f, 1f);
        }

        /// <summary>Muur van a naar b met een klasdeur (2 m-stuk) waarvan het midden op 'doorAt' meter vanaf a ligt.</summary>
        internal static void WallWithDoor(Transform walls, Transform props, Vector3 a, Vector3 b, Vector3 inward, float doorAt)
        {
            var dir = (b - a).normalized;
            var d0 = a + dir * (doorAt - 1f);
            PlainWall(walls, a, d0, inward);
            var door = Run(walls, d0, dir, inward, "SM_Build_Wall_Door")[0];
            SpawnLocal("SM_Build_Door_Classroom", walls, door, 0.555f, 0f, 0f);
            SpawnLocal("SM_Build_LightSwitch", props, door, 1.75f, -0.1f, 1.1f);
            PlainWall(walls, d0 + dir * 2f, b, inward);
        }

        /// <summary>
        /// Vloer- en plafondtegels over [x0,x1] x [z0,z1], 2 m diep en tileX breed (2 x 2 m-tegel geschaald);
        /// de laatste rij/kolom wordt geschaald.
        /// </summary>
        internal static void FloorCeiling(Transform room, float x0, float z0, float x1, float z1, float tileX = 2f)
        {
            var floor = Child(room, "Floor");
            var ceiling = Child(room, "Ceiling");
            var corner = B2U(1f, 1f, 0f);
            for (var x = x0; x < x1 - 0.01f; x += tileX)
            for (var z = z0; z < z1 - 0.01f; z += 2f)
            {
                var w = Mathf.Min(tileX, x1 - x);
                var d = Mathf.Min(2f, z1 - z);
                var p = new Vector3(corner.x < 0 ? x + w : x, 0f, corner.z < 0 ? z + d : z);
                var scale = new Vector3(w / 2f, 1f, d / 2f);
                Spawn("SM_Build_Floor_2x2", floor, p, Quaternion.identity).transform.localScale = scale;
                Spawn("SM_Build_Ceiling_2x2", ceiling, p + Vector3.up * Ceiling, Quaternion.identity).transform.localScale = scale;
            }
        }

        // ------------------------------------------------------------------ graffiti, systemen

        /// <summary>
        /// Controls-graffiti op de blinde gevelmodule links van de ingang (baksteen x -8..-3,4 op het gelijkvloers),
        /// zo dicht mogelijk bij de ingang zodat hij binnen de scherpe focusafstand vanaf de startplek valt.
        /// </summary>
        static void PlaceGraffiti(Transform parent, StringBuilder log)
        {
            var go = Spawn("SM_Deco_Graffiti_Controls", parent, Vector3.zero, Quaternion.LookRotation(Vector3.back));
            var b = Bounds(go);
            const float maxWidth = 3.4f, rightEdge = -4.0f;
            if (b.size.x > maxWidth)
                go.transform.localScale *= maxWidth / b.size.x;
            b = Bounds(go);
            var outerFace = FrontZ - 0.15f - 0.01f;
            go.transform.position += new Vector3(rightEdge - b.max.x, 1.65f - b.center.y, outerFace - b.max.z);
            b = Bounds(go);
            log.AppendLine($"Graffiti op de voorgevel: {b.size.x:0.00} x {b.size.y:0.00} m rond ({b.center.x:0.0}, {b.center.y:0.0}, {b.max.z:0.00})");
        }

        /// <summary>Betonmuur rond het grasveld; in de oostmuur een opening met latei waar de eindeloze gang doorloopt.</summary>
        static void BuildPerimeterWall(Transform parent, StringBuilder log)
        {
            float h = PerimeterHeight, t = PerimeterHalf, x = PerimeterX;
            Box(parent, "Wall_Front", new Vector3(-x - t, 0f, PerimeterFrontZ - t), new Vector3(x + t, h, PerimeterFrontZ + t), ConcretePath, true);
            Box(parent, "Wall_Back", new Vector3(-x - t, 0f, PerimeterBackZ - t), new Vector3(x + t, h, PerimeterBackZ + t), ConcretePath, true);
            Box(parent, "Wall_West", new Vector3(-x - t, 0f, PerimeterFrontZ), new Vector3(-x + t, h, PerimeterBackZ), ConcretePath, true);
            float gap0 = HallSouthZ - Face - WingSkin, gap1 = HallNorthZ + Face + WingSkin;
            Box(parent, "Wall_East_Front", new Vector3(x - t, 0f, PerimeterFrontZ), new Vector3(x + t, h, gap0), ConcretePath, true);
            Box(parent, "Wall_East_Back", new Vector3(x - t, 0f, gap1), new Vector3(x + t, h, PerimeterBackZ), ConcretePath, true);
            Box(parent, "Wall_East_Lintel", new Vector3(x - t, WingRoofTop, gap0), new Vector3(x + t, h, gap1), ConcretePath, false);
            log.AppendLine($"Terreinmuur: {2 * x} x {PerimeterBackZ - PerimeterFrontZ} m, {h} m hoog, opening voor de eindeloze gang");
        }

        /// <summary>Spiegelwereld alleen aan in de toiletten (x -5,8..-0,2, z 30,2..42,2) plus 1,5 m gang voor de deur.</summary>
        static void AddMirrorWorldToggle(Transform systems, GameObject mirrorWorld, StringBuilder log)
        {
            var go = new GameObject("MirrorWorldToggle");
            go.transform.SetParent(systems, false);
            var min = new Vector3(-5.8f, -1f, HallNorthZ - 1.5f);
            var max = new Vector3(-0.2f, Ceiling + 1f, BackZ);
            var toggle = new SerializedObject(go.AddComponent<MirrorWorldToggle>());
            toggle.FindProperty("mirrorWorld").objectReferenceValue = mirrorWorld;
            toggle.FindProperty("area").boundsValue = new Bounds((min + max) / 2f, max - min);
            toggle.ApplyModifiedPropertiesWithoutUndo();
            mirrorWorld.SetActive(false);   // de toggle zet hem aan zodra de camera in de toiletten staat
            log.AppendLine("Spiegelwereld: alleen actief in de toiletten (MirrorWorldToggle)");
        }

        static void AddInteriorZone(Transform systems, StringBuilder log)
        {
            var go = new GameObject("InteriorZone");
            go.transform.SetParent(systems, false);
            var min = new Vector3(-SideX, 0f, LobbyBackZ + 0.05f);
            var max = new Vector3(SideX, Ceiling + 0.2f, BackZ);
            go.transform.position = (min + max) / 2f;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = max - min;
            // tweede box: de eindeloze gang (alleen zijn eigen strook, zodat de tuin ernaast buiten blijft)
            var wingMin = new Vector3(SideX, 0f, HallSouthZ);
            var wingMax = new Vector3(SideX + EndlessLength, Ceiling + 0.2f, HallNorthZ);
            var wing = go.AddComponent<BoxCollider>();
            wing.isTrigger = true;
            wing.center = (wingMin + wingMax) / 2f - go.transform.position;
            wing.size = wingMax - wingMin;

            var moodGo = new GameObject("InteriorMoodVolume");
            moodGo.transform.SetParent(go.transform, false);
            var moodVolume = moodGo.AddComponent<Volume>();
            moodVolume.isGlobal = true;
            moodVolume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VRSchoolHallwayAssets.ColdVolumePath);
            moodVolume.weight = 0f;
            moodVolume.priority = 1f;

            var focus = Object.FindObjectsByType<FocusOnTarget>(FindObjectsInactive.Include).FirstOrDefault();
            var zone = new SerializedObject(go.AddComponent<InteriorZone>());
            zone.FindProperty("outdoorFocus").objectReferenceValue = focus;
            zone.FindProperty("outdoorVolume").objectReferenceValue = focus != null ? focus.GetComponent<Volume>() : null;
            zone.FindProperty("interiorVolume").objectReferenceValue = moodVolume;
            zone.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"InteriorZone {box.size.x:0.0} x {box.size.z:0.0} m (focus {(focus != null ? "gekoppeld" : "NIET gevonden")}, moodVolume gekoppeld)");
        }

        static void AddHallwayEndSequence(Transform systems, Transform corridors, Transform rooms, StringBuilder log)
        {
            var go = new GameObject("HallwayEndSequence");
            go.transform.SetParent(systems, false);
            var seq = go.AddComponent<HallwayEndSequence>();

            var hallwayDoors = new List<SwingDoor>();
            var entryWalls = corridors.Find("EntryCorridor/Walls");
            if (entryWalls != null)
                hallwayDoors.AddRange(entryWalls.GetComponentsInChildren<SwingDoor>(true));

            foreach (var door in rooms.GetComponentsInChildren<SwingDoor>(true))
            {
                var c = Bounds(door.gameObject).center;
                if (Mathf.Abs(c.x) <= SideX + 0.5f &&
                    (Mathf.Abs(c.z - HallSouthZ) < 0.35f || Mathf.Abs(c.z - HallNorthZ) < 0.35f))
                {
                    hallwayDoors.Add(door);
                }
            }

            var zone = systems.GetComponentInChildren<InteriorZone>(true);
            var so = new SerializedObject(seq);
            SetArray(so.FindProperty("hallwayDoors"), hallwayDoors.ToArray());
            so.FindProperty("interiorZone").objectReferenceValue = zone;
            so.ApplyModifiedPropertiesWithoutUndo();

            var connected = VRSchoolDayBuilder.ConnectHallwayLockdown(systems.GetComponentInChildren<SchoolDay>(true), seq);

            log.AppendLine($"Scène 5 HallwayEndSequence: {hallwayDoors.Count} gangdeuren, {(connected ? "gekoppeld aan aankomst in scène 5" : "NIET gekoppeld")}");
        }

        // Naambordjes boven de gangdeuren: de doelen op de telefoon noemen een lokaal ("Room A", "cafeteria").
        internal static readonly Dictionary<string, string> RoomSignNames = new()
        {
            { "Office", "Office" }, { "Classroom_A", "Room A" }, { "Classroom_B", "Room B" },
            { "TeachersRoom", "Staff room" }, { "Cafeteria", "Cafeteria" }, { "Bathroom", "Restrooms" },
            { "Library", "Library" }, { "ComputerLab", "Computer lab" },
        };

        static void AddRoomSigns(Transform rooms, StringBuilder log)
        {
            var signs = Child(rooms, "RoomSigns");   // niet in de lokalen zelf: die zijn soms gedraaid, Box werkt in wereldassen
            var count = 0;
            foreach (var (roomName, label) in RoomSignNames)
            {
                var room = rooms.Find(roomName);
                // De deur in de gangmuur: klasdeur of dubbele deur op de zuid- (z = 26) of noordmuur (z = 30,2) van de hoofdgang.
                var door = room == null ? default : room.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name is "SM_Build_Door_Classroom" or "SM_Build_Door_Double")
                    .Select(t => Bounds(t.gameObject))
                    .FirstOrDefault(b => Mathf.Abs(b.center.z - HallSouthZ) < 0.3f || Mathf.Abs(b.center.z - HallNorthZ) < 0.3f);
                if (door.size == Vector3.zero)
                {
                    log.AppendLine($"!! Geen gangdeur gevonden voor {roomName}");
                    continue;
                }
                var wallZ = Mathf.Abs(door.center.z - HallSouthZ) < 0.3f ? HallSouthZ : HallNorthZ;
                var outward = wallZ == HallSouthZ ? 1f : -1f;            // naar de gang toe
                var face = wallZ + outward * Face;
                float x0 = door.center.x - 0.4f, x1 = door.center.x + 0.4f, y0 = 2.14f, y1 = 2.36f;
                var sign = Box(signs, $"Sign_{roomName}",
                    new Vector3(x0, y0, Mathf.Min(face, face + outward * 0.02f)),
                    new Vector3(x1, y1, Mathf.Max(face, face + outward * 0.02f)), "Assets/Art/Materials/M_Plastic_Black.mat", false);

                var textGo = new GameObject("Label");
                textGo.transform.SetParent(signs, false);
                textGo.transform.position = new Vector3(door.center.x, (y0 + y1) / 2f, face + outward * 0.022f);
                textGo.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, -outward));   // TMP is leesbaar vanaf de kant waar zijn -z naar wijst
                textGo.transform.SetParent(sign.transform, true);
                var text = textGo.AddComponent<TMPro.TextMeshPro>();
                text.rectTransform.sizeDelta = new Vector2(0.74f, 0.18f);
                text.text = label;
                text.color = new Color(1f, 0.97f, 0.9f);
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                text.enableAutoSizing = true;
                text.fontSizeMin = 0.1f;
                text.fontSizeMax = 1.2f;
                count++;
            }
            log.AppendLine($"Naambordjes: {count} boven de gangdeuren");
        }

        // Fase 2: de trigger begint in de inkomhal, voorbij het bereik van de opengedraaide voordeurbladen,
        // en loopt door tot de achtergevel: wie met teleport over de inkomhal springt, zit er toch in.
        const float TransitionStartZ = 17.6f;

        static void AddPhase2Transition(Transform systems, Transform environment, StringBuilder log)
        {
            var go = new GameObject("Phase2Transition");
            go.transform.SetParent(systems, false);
            var min = new Vector3(-SideX, 0f, TransitionStartZ);
            var max = new Vector3(SideX, Ceiling + 0.2f, BackZ);
            go.transform.position = (min + max) / 2f;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = max - min;

            var entrance = environment.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith("SM_Out_Facade_Entrance"));
            var doors = entrance.GetComponentsInChildren<SwingDoor>(true);
            var scene = systems.gameObject.scene;
            var lights = FindSceneOutdoorLights(scene);
            // Realtime: een Mixed-licht laat na het baken zijn weerkaatst licht in de lightmaps achter, ook als het uit staat.
            foreach (var light in lights)
                light.lightmapBakeType = LightmapBakeType.Realtime;

            var so = new SerializedObject(go.AddComponent<Gameplay.Phase2Transition>());
            SetArray(so.FindProperty("frontDoors"), doors);
            SetArray(so.FindProperty("outdoorLights"), lights);
            so.FindProperty("interiorZone").objectReferenceValue = systems.GetComponentInChildren<InteriorZone>();
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"Fase 2-overgang: {doors.Length} voordeurbladen, {lights.Length} buitenlichten");
        }

        internal static void RefreshPhase2OutdoorLights(Scene mainScene)
        {
            var lights = FindSceneOutdoorLights(mainScene);
            foreach (var light in lights)
            {
                light.lightmapBakeType = LightmapBakeType.Realtime;
                EditorUtility.SetDirty(light);
            }
            var phase2 = mainScene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Gameplay.Phase2Transition>(true))
                .FirstOrDefault();
            if (phase2 == null)
                return;
            var so = new SerializedObject(phase2);
            SetArray(so.FindProperty("outdoorLights"), lights);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(phase2);
        }

        static Light[] FindSceneOutdoorLights(Scene scene) =>
            Object.FindObjectsByType<Light>(FindObjectsInactive.Include)
                .Where(l => l.gameObject.scene == scene)
                .Where(l => l.type == LightType.Directional || l.transform.root.name is "Lighting" or "Environment")
                .ToArray();

        static void SetArray(SerializedProperty array, Object[] items)
        {
            array.arraySize = items.Length;
            for (var i = 0; i < items.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        static void AddToBuildSettings(StringBuilder log)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            log.AppendLine("Main staat op index 0 in de Build Settings");
        }

        // ------------------------------------------------------------------ hulpen

        static Transform Root(string name) => new GameObject(name).transform;

        static Transform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null)
                return existing;
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Vector3 Center(Transform t) => Bounds(t.gameObject).center;

        static Bounds Bounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1))
                b.Encapsulate(r.bounds);
            return b;
        }
    }
}
