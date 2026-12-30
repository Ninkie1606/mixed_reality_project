using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRSchool.Visual
{
    /// <summary>
    /// Aangedampte schoolspiegels: legt over elk echt spiegelvlak (MirrorSurface) een doorschijnende damplaag
    /// (shader VRSchool/MirrorFog, materiaal Resources/M_MirrorFog). Het spiegelbeeld wordt zachter: kleine afwijkingen
    /// tussen het lichaam van Noah en dat van de speler vallen weg, en het past bij het spiegelmoment ("Sometimes I don't
    /// even recognize myself anymore"). Waar het gezicht van de speler in de spiegel valt, blijft de damp dunner.
    /// Installeert zichzelf in elke scene met spiegels.
    /// </summary>
    public class MirrorFog : MonoBehaviour
    {
        const string MirrorName = "MirrorSurface";
        const float Offset = 0.002f;   // net voor het spiegelvlak, de kamer in

        static readonly int ClearCenter = Shader.PropertyToID("_ClearCenter");
        static readonly int QuadSize = Shader.PropertyToID("_QuadSize");

        struct Fog
        {
            public Transform mirror;
            public Renderer renderer;
        }

        readonly List<Fog> fogs = new();
        MaterialPropertyBlock block;
        Camera cam;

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
            if (FindAnyObjectByType<MirrorFog>() != null)
                return;
            var material = Resources.Load<Material>("M_MirrorFog");
            if (material == null)
                return;
            var go = new GameObject("MirrorFog");
            var fog = go.AddComponent<MirrorFog>();
            fog.Build(material);
            if (fog.fogs.Count == 0)
                Destroy(go);
        }

        void Build(Material material)
        {
            block = new MaterialPropertyBlock();
            for (var i = 0; i < SceneManager.sceneCount; i++)
                foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name == MirrorName && !InMirrorWorld(t))
                            fogs.Add(Create(t, material));
        }

        static bool InMirrorWorld(Transform t)
        {
            for (var p = t.parent; p != null; p = p.parent)
                if (p.name == "MirrorWorld")
                    return true;
            return false;
        }

        Fog Create(Transform mirror, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "MirrorFogLayer";
            Destroy(quad.GetComponent<Collider>());
            quad.layer = 0;   // gewone laag: getekend in de transparante pass, over het spiegelbeeld heen
            quad.transform.SetParent(mirror.parent, false);
            quad.transform.SetPositionAndRotation(mirror.position - mirror.forward * Offset, mirror.rotation);
            quad.transform.localScale = mirror.localScale;
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var size = mirror.lossyScale;
            r.GetPropertyBlock(block);
            block.SetVector(QuadSize, new Vector4(Mathf.Abs(size.x), Mathf.Abs(size.y), 0f, 0f));
            r.SetPropertyBlock(block);
            return new Fog { mirror = mirror, renderer = r };
        }

        void LateUpdate()
        {
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            if (cam == null)
                return;
            var eye = cam.transform.position;
            foreach (var fog in fogs)
            {
                if (fog.renderer == null)
                    continue;
                // Het gezicht valt in de spiegel op de loodrechte projectie van de ogen op het spiegelvlak.
                var n = -fog.mirror.forward;
                var onMirror = eye - n * Vector3.Dot(eye - fog.mirror.position, n);
                fog.renderer.GetPropertyBlock(block);
                block.SetVector(ClearCenter, onMirror);
                fog.renderer.SetPropertyBlock(block);
            }
        }
    }
}
