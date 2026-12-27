using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VRSchool.Player;

namespace VRSchool.Visual
{
    /// <summary>
    /// Je eigen reflectie in de spiegels van de toiletten. De spiegels tonen een vooraf gebouwde, gespiegelde kopie van de
    /// kamer (VRSchoolMirrors, layer MirrorWorld); de speler zat daar niet in. Dit zet in elke kopie een "spiegel-speler":
    /// per mesh van PF_Player_Body (ook het hoofd met de kap, dat in first person alleen schaduw werpt) een MeshRenderer
    /// op layer MirrorWorld. Elke frame wordt de huidige pose gebakken en krijgt die spiegel-speler dezelfde pose t.o.v.
    /// de gekopieerde kamer als de echte speler t.o.v. de echte kamer (zoals MirrorCopySync voor deuren). De negatieve
    /// schaal van de kopie spiegelt hem; de stencil van de spiegel knipt hem af. Spiegel-in-spiegel werkt vanzelf.
    /// Bakt alleen zolang de spiegelwereld aan staat (MirrorWorldToggle: camera in de toiletten).
    /// Installeert zichzelf bij de PlayerBody als de scene een MirrorWorld heeft.
    /// </summary>
    public class PlayerMirrorReflection : MonoBehaviour
    {
        const string MirrorWorldName = "MirrorWorld";

        struct Copy
        {
            public Transform source;      // de echte kamer
            public Transform[] parts;     // per gebakken mesh een object onder de gekopieerde kamer
        }

        GameObject mirrorWorld;
        SkinnedMeshRenderer[] skins;
        Mesh[] baked;
        readonly List<Copy> copies = new();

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
            var body = FindAnyObjectByType<PlayerBody>();
            if (body == null || body.GetComponent<PlayerMirrorReflection>() != null)
                return;
            var world = FindMirrorWorld();
            if (world != null)
                body.gameObject.AddComponent<PlayerMirrorReflection>().Init(world);
        }

        static GameObject FindMirrorWorld()
        {
            for (var i = 0; i < SceneManager.sceneCount; i++)
                foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name == MirrorWorldName)
                            return t.gameObject;
            return null;
        }

        void Init(GameObject world)
        {
            mirrorWorld = world;
            var layer = LayerMask.NameToLayer(MirrorWorldName);
            if (layer < 0)
                layer = world.layer;

            skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            baked = new Mesh[skins.Length];
            for (var i = 0; i < skins.Length; i++)
            {
                baked[i] = new Mesh { name = skins[i].name + "_Mirror" };
                baked[i].MarkDynamic();
            }

            // Elke kopie "Copy_k_i" bevat een kopie van de kamer met dezelfde naam als het origineel.
            foreach (Transform copy in world.transform)
            {
                if (!copy.name.StartsWith("Copy_") || copy.childCount == 0)
                    continue;
                var room = copy.GetChild(0);
                var source = FindSource(world.transform, room.name);
                if (source == null)
                    continue;
                var parts = new Transform[skins.Length];
                for (var i = 0; i < skins.Length; i++)
                {
                    var go = new GameObject("PlayerReflection_" + skins[i].name) { layer = layer };
                    go.transform.SetParent(room, false);
                    go.AddComponent<MeshFilter>().sharedMesh = baked[i];
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterials = skins[i].sharedMaterials;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.probeAnchor = skins[i].transform;   // licht van de echte speler, niet van achter de muur
                    parts[i] = go.transform;
                }
                copies.Add(new Copy { source = source, parts = parts });
            }
        }

        static Transform FindSource(Transform mirrorWorld, string name)
        {
            var parent = mirrorWorld.parent;
            var roots = parent != null ? new[] { parent.gameObject } : mirrorWorld.gameObject.scene.GetRootGameObjects();
            foreach (var root in roots)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name && !t.IsChildOf(mirrorWorld))
                        return t;
            return null;
        }

        void OnEnable() => Application.onBeforeRender += UpdateReflection;
        void OnDisable() => Application.onBeforeRender -= UpdateReflection;

        void OnDestroy()
        {
            foreach (var copy in copies)
                foreach (var part in copy.parts)
                    if (part != null)
                        Destroy(part.gameObject);
            if (baked != null)
                foreach (var mesh in baked)
                    if (mesh != null)
                        Destroy(mesh);
        }

        // Na PlayerBody (BeforeRenderOrder 100): het lichaam staat dan al op de nieuwste hoofd- en controllerstand.
        [BeforeRenderOrder(200)]
        void UpdateReflection()
        {
            if (mirrorWorld == null || !mirrorWorld.activeInHierarchy || copies.Count == 0)
                return;

            for (var i = 0; i < skins.Length; i++)
            {
                var skin = skins[i];
                var visible = skin != null && skin.enabled && skin.gameObject.activeInHierarchy && skin.sharedMesh != null;
                if (visible)
                    skin.BakeMesh(baked[i], true);   // in de ruimte van skin.transform, met schaal: zelf op schaal 1

                foreach (var copy in copies)
                {
                    var part = copy.parts[i];
                    if (part.gameObject.activeSelf != visible)
                        part.gameObject.SetActive(visible);
                    if (!visible)
                        continue;
                    part.SetLocalPositionAndRotation(copy.source.InverseTransformPoint(skin.transform.position),
                        Quaternion.Inverse(copy.source.rotation) * skin.transform.rotation);
                }
            }
        }
    }
}
