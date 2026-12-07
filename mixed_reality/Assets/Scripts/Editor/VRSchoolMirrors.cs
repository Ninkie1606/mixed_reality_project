using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRSchool.Visual;

namespace VRSchool.Editor
{
    /// <summary>
    /// Spiegels zonder extra camera of render texture: een stencil-portal laat een vooraf gebouwde, gespiegelde kopie van de kamer zien.
    /// EnsureRendering zet lagen, shaders-materialen en URP-renderer features klaar; AddMirror plaatst een spiegelvlak;
    /// BuildReflections bouwt de gespiegelde kopieen (ook spiegel-in-spiegel tot 'depth' niveaus).
    /// </summary>
    public static class VRSchoolMirrors
    {
        const string MaskLayerName = "MirrorMask";
        const string WorldLayerName = "MirrorWorld";
        const string ShaderDir = "Assets/Art/Shaders";
        const string StencilMatName = "M_MirrorStencil";
        const string SurfaceMatName = "M_MirrorSurface";
        const string GlassMatName = "M_MirrorGlass";
        const string EndMatName = "M_MirrorEnd";
        const float PlaneTolerance = 0.02f;     // spiegels binnen 2 cm op hetzelfde vlak = zelfde vlak
        const float BehindTolerance = 0.005f;

        // Types waarvan de transform in de bron kan bewegen (samen met een Rigidbody).
        static readonly HashSet<string> MovingTypes = new() { "SwingDoor", "HingeLid", "XRGrabInteractable", "XRSimpleInteractable" };

        // ------------------------------------------------------------------ rendering

        [MenuItem("VR School/Setup Mirror Rendering")]
        static void SetupMenu()
        {
            var log = new StringBuilder();
            EnsureRendering(log);
            Debug.Log(log.ToString());
        }

        /// <summary>Bitmask van MirrorMask + MirrorWorld, om uit ReflectionProbe.cullingMask en dergelijke te halen.</summary>
        public static int MirrorLayersMask()
        {
            var mask = 0;
            foreach (var name in new[] { MaskLayerName, WorldLayerName })
            {
                var layer = LayerMask.NameToLayer(name);
                if (layer >= 0)
                    mask |= 1 << layer;
            }
            return mask;
        }

        public static void EnsureRendering(StringBuilder log)
        {
            EnsureLayers(log);
            VRSchoolBuildCore.EnsureFolder(ShaderDir);
            VRSchoolBuildCore.EnsureFolder(VRSchoolBuildCore.MaterialDir);

            var stencil = EnsureMaterial(StencilMatName, LoadShader("MirrorStencil"), m => m.renderQueue = 2000);
            var surface = EnsureMaterial(SurfaceMatName, LoadShader("MirrorTint"), m =>
            {
                m.SetColor("_Tint", new Color(0.80f, 0.85f, 0.87f, 1f));
                m.SetFloat("_ZWrite", 1f);
                m.renderQueue = 2000;
            });
            EnsureMaterial(GlassMatName, LoadShader("MirrorTint"), m =>
            {
                m.SetColor("_Tint", new Color(0.80f, 0.84f, 0.85f, 1f));
                m.SetFloat("_ZWrite", 0f);
                m.renderQueue = 3000;
            });
            EnsureMaterial(EndMatName, Shader.Find("Universal Render Pipeline/Unlit"), m =>
            {
                m.SetColor("_BaseColor", Color.black);
                m.SetFloat("_Surface", 0f);
                m.renderQueue = 2000;
            });

            if (stencil != null && surface != null)
                EnsureFeatures(stencil, surface, log);
            else
                log.AppendLine("!! Spiegelmaterialen ontbreken (shaders nog niet geimporteerd?); voer 'VR School/Setup Mirror Rendering' opnieuw uit");
            AssetDatabase.SaveAssets();
        }

        static void EnsureLayers(StringBuilder log)
        {
            var tagManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
            var so = new SerializedObject(tagManager);
            var layers = so.FindProperty("layers");
            foreach (var name in new[] { MaskLayerName, WorldLayerName })
            {
                if (LayerMask.NameToLayer(name) >= 0)
                    continue;
                for (var i = 8; i < layers.arraySize; i++)
                {
                    var slot = layers.GetArrayElementAtIndex(i);
                    if (!string.IsNullOrEmpty(slot.stringValue))
                        continue;
                    slot.stringValue = name;
                    so.ApplyModifiedProperties();
                    log.AppendLine($"Layer {name} op slot {i}");
                    break;
                }
            }
            so.ApplyModifiedProperties();
        }

        static Shader LoadShader(string name) => AssetDatabase.LoadAssetAtPath<Shader>($"{ShaderDir}/{name}.shader");

        static Material EnsureMaterial(string name, Shader shader, System.Action<Material> setup)
        {
            if (shader == null)
                return null;
            var path = $"{VRSchoolBuildCore.MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            setup(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LoadMaterial(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{VRSchoolBuildCore.MaterialDir}/{name}.mat");

        static void EnsureFeatures(Material stencil, Material surface, StringBuilder log)
        {
            var maskLayer = LayerMask.NameToLayer(MaskLayerName);
            var worldLayer = LayerMask.NameToLayer(WorldLayerName);
            var bothLayers = (1 << maskLayer) | (1 << worldLayer);

            foreach (var path in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/Settings" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (data == null)
                    continue;

                // De normale passes tekenen de spiegellagen niet; alleen de features hieronder.
                data.opaqueLayerMask = data.opaqueLayerMask.value & ~bothLayers;
                data.transparentLayerMask = data.transparentLayerMask.value & ~bothLayers;

                AddFeature(data, "Mirror_Stencil", maskLayer, RenderQueueType.Opaque, stencil, CompareFunction.Always, StencilOp.Replace, log);
                AddFeature(data, "Mirror_World", worldLayer, RenderQueueType.Opaque, null, CompareFunction.Equal, StencilOp.Keep, log);
                AddFeature(data, "Mirror_WorldGlass", worldLayer, RenderQueueType.Transparent, null, CompareFunction.Equal, StencilOp.Keep, log);
                AddFeature(data, "Mirror_Surface", maskLayer, RenderQueueType.Opaque, surface, CompareFunction.Equal, StencilOp.Keep, log);

                data.SetDirty();
                EditorUtility.SetDirty(data);
                log.AppendLine($"Renderer {path}: mirror features gecontroleerd");
            }
        }

        static void AddFeature(UniversalRendererData data, string name, int layer, RenderQueueType queue, Material overrideMaterial,
            CompareFunction compare, StencilOp pass, StringBuilder log)
        {
            if (data.rendererFeatures.Any(f => f != null && f.name == name))
                return;

            var feature = ScriptableObject.CreateInstance<RenderObjects>();
            feature.name = name;
            var s = feature.settings;
            s.passTag = name;
            s.Event = RenderPassEvent.BeforeRenderingOpaques;
            s.filterSettings.LayerMask = 1 << layer;
            s.filterSettings.RenderQueueType = queue;
            s.overrideMode = overrideMaterial != null
                ? RenderObjects.RenderObjectsSettings.OverrideMaterialMode.Material
                : RenderObjects.RenderObjectsSettings.OverrideMaterialMode.None;
            s.overrideMaterial = overrideMaterial;
            s.stencilSettings.overrideStencilState = true;
            s.stencilSettings.stencilReference = 1;
            s.stencilSettings.stencilCompareFunction = compare;
            s.stencilSettings.passOperation = pass;
            s.stencilSettings.failOperation = StencilOp.Keep;
            s.stencilSettings.zFailOperation = StencilOp.Keep;

            AssetDatabase.AddObjectToAsset(feature, data);
            var so = new SerializedObject(data);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();

            feature.Create();
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
            log.AppendLine($"Feature {name} toegevoegd aan {data.name}");
        }

        // ------------------------------------------------------------------ spiegelvlak

        /// <summary>Spiegelquad op layer MirrorMask. 'normal' wijst de kamer in (daar is de quad zichtbaar); center is wereldpositie.</summary>
        public static GameObject AddMirror(Transform parent, Vector3 center, Vector3 normal, Vector2 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "MirrorSurface";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.layer = LayerMask.NameToLayer(MaskLayerName);
            go.transform.SetParent(parent, false);
            normal.Normalize();
            // Een Unity-quad is zichtbaar vanaf zijn -Z kant.
            var up = Mathf.Abs(normal.y) > 0.99f ? Vector3.forward : Vector3.up;
            go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-normal, up));
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = LoadMaterial(SurfaceMatName);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        // ------------------------------------------------------------------ reflecties

        class MirrorPlane
        {
            public Vector3 Point;
            public Vector3 Normal;
        }

        struct SourceInfo
        {
            public bool HasRenderer;
            public bool RendererDisabled;
            public Vector3 Center;
        }

        public static Transform BuildReflections(Transform room, Transform parent, int depth, StringBuilder log)
        {
            var maskLayer = LayerMask.NameToLayer(MaskLayerName);
            var worldLayer = LayerMask.NameToLayer(WorldLayerName);
            if (maskLayer < 0 || worldLayer < 0)
            {
                log.AppendLine("!! Spiegellagen ontbreken: roep eerst EnsureRendering aan");
                return parent;
            }
            if (!IsIdentity(parent.localToWorldMatrix) || parent.IsChildOf(room))
            {
                log.AppendLine($"!! Spiegelouder {parent.name} moet op de wereldidentiteit staan en buiten de kamer hangen");
                return parent;
            }

            // Spiegelquads in de bron en hun vlakken.
            var quads = room.GetComponentsInChildren<MeshFilter>(true).Where(m => m.gameObject.layer == maskLayer).Select(m => m.transform).ToList();
            var planes = new List<MirrorPlane>();
            foreach (var quad in quads)
            {
                var n = (-quad.forward).normalized;
                var d = Vector3.Dot(n, quad.position);
                if (!planes.Any(p => Vector3.Dot(p.Normal, n) > 0.999f && Mathf.Abs(Vector3.Dot(p.Normal, p.Point) - d) < PlaneTolerance))
                    planes.Add(new MirrorPlane { Point = n * d, Normal = n });
            }
            if (planes.Count == 0)
            {
                log.AppendLine($"Geen spiegels in {room.name}");
                return parent;
            }

            // Sequenties van vlakken: elk volgend vlak kijkt naar het vorige.
            var sequences = new List<int[]>();
            void Extend(List<int> current)
            {
                if (current.Count > 0)
                    sequences.Add(current.ToArray());
                if (current.Count == depth)
                    return;
                for (var j = 0; j < planes.Count; j++)
                {
                    if (current.Count > 0)
                    {
                        var last = current[^1];
                        if (j == last || Vector3.Dot(planes[last].Normal, planes[j].Normal) >= -0.9f)
                            continue;
                    }
                    current.Add(j);
                    Extend(current);
                    current.RemoveAt(current.Count - 1);
                }
            }
            Extend(new List<int>());

            // Meting op de bron (bounds kloppen alleen in de originele kamer).
            var sourceTs = room.GetComponentsInChildren<Transform>(true);
            var info = new SourceInfo[sourceTs.Length];
            for (var i = 0; i < sourceTs.Length; i++)
            {
                var r = sourceTs[i].GetComponent<Renderer>();
                if (r == null)
                    continue;
                info[i] = new SourceInfo { HasRenderer = true, RendererDisabled = !r.enabled, Center = r.bounds.center };
            }
            var syncIndices = Enumerable.Range(0, sourceTs.Length).Where(i => IsMoving(sourceTs[i])).ToList();
            var glass = LoadMaterial(GlassMatName);
            var end = LoadMaterial(EndMatName);

            var perDepthCount = new int[depth + 1];
            var rendererTotal = 0;
            foreach (var seq in sequences)
            {
                var k = seq.Length;
                var matrix = Matrix4x4.identity;
                foreach (var idx in seq)
                    matrix *= Reflection(planes[idx].Point, planes[idx].Normal);
                var inner = planes[seq[^1]];

                var copyRoot = new GameObject($"Copy_{k}_{perDepthCount[k]++}").transform;
                copyRoot.SetParent(parent, false);
                copyRoot.gameObject.layer = worldLayer;

                var clone = Object.Instantiate(room.gameObject);
                clone.name = room.name;
                foreach (var t in clone.GetComponentsInChildren<Transform>(true))
                    if (t != null && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                        PrefabUtility.UnpackPrefabInstance(t.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                clone.transform.SetParent(copyRoot, true);

                var cloneTs = clone.GetComponentsInChildren<Transform>(true);
                if (cloneTs.Length != sourceTs.Length)
                {
                    log.AppendLine($"!! Kopie {copyRoot.name}: hierarchie wijkt af van de bron ({cloneTs.Length} vs {sourceTs.Length})");
                    Object.DestroyImmediate(copyRoot.gameObject);
                    continue;
                }

                // Opruimen: spiegels, muur achter het spiegelvlak, uitgezette renderers.
                for (var i = 0; i < cloneTs.Length; i++)
                {
                    var t = cloneTs[i];
                    if (t == null)
                        continue;       // al weg met zijn ouder
                    // spiegels, UI-canvassen en deeltjes (speelt alleen via scripts) gaan weg; 3D-TMP (ook RectTransform) blijft
                    if (t.gameObject.layer == maskLayer || t.GetComponent<Canvas>() != null || t.GetComponent<ParticleSystem>() != null)
                    {
                        Object.DestroyImmediate(t.gameObject);
                        continue;
                    }
                    var behind = info[i].HasRenderer && Vector3.Dot(info[i].Center - inner.Point, inner.Normal) < -BehindTolerance;
                    if (info[i].HasRenderer && (behind || info[i].RendererDisabled))
                    {
                        if (t.childCount == 0)
                        {
                            Object.DestroyImmediate(t.gameObject);
                            continue;
                        }
                        t.GetComponent<Renderer>().enabled = false;   // kinderen blijven; colliders en scripts moeten toch weg
                    }
                    StripComponents(t.gameObject);
                }

                // Sync-doelen (kunnen al verwijderd zijn).
                var sources = new List<Transform>();
                var targets = new List<Transform>();
                foreach (var i in syncIndices)
                {
                    if (cloneTs[i] == null)
                        continue;
                    sources.Add(sourceTs[i]);
                    targets.Add(cloneTs[i]);
                }

                // Laag, schaduwen en static.
                var targetSet = new HashSet<Transform>(targets);
                foreach (var t in cloneTs)
                {
                    if (t == null)
                        continue;
                    t.gameObject.layer = worldLayer;
                    var moving = false;
                    for (var up = t; up != null && up != copyRoot; up = up.parent)
                        if (targetSet.Contains(up))
                        {
                            moving = true;
                            break;
                        }
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, moving ? 0 : StaticEditorFlags.BatchingStatic);
                    if (t.TryGetComponent<Renderer>(out var r))
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    }
                }

                // Glas (of zwart eindvlak) op de plek van elke bronspiegel die nog voor het innerlijke vlak ligt.
                foreach (var quad in quads)
                {
                    if (Vector3.Dot(quad.position - inner.Point, inner.Normal) < -BehindTolerance)
                        continue;
                    AddWorldQuad(clone.transform, quad, k < depth ? glass : end, worldLayer);
                }

                // Pas nu de matrix toepassen (de quads hierboven staan nog op wereldposities van de bron).
                ApplyMatrix(copyRoot, matrix);

                if (targets.Count > 0)
                    AddSync(copyRoot.gameObject, sources, targets);
                rendererTotal += clone.GetComponentsInChildren<Renderer>(true).Length;
            }

            var copies = perDepthCount.Sum();
            log.AppendLine($"Spiegelreflecties van {room.name}: {planes.Count} vlak(ken), {copies} kopie(en), " +
                           $"{(copies > 0 ? rendererTotal / copies : 0)} renderers per kopie, {syncIndices.Count} bewegende onderdelen");
            return parent;
        }

        static bool IsIdentity(Matrix4x4 m)
        {
            for (var i = 0; i < 16; i++)
                if (Mathf.Abs(m[i] - Matrix4x4.identity[i]) > 1e-4f)
                    return false;
            return true;
        }

        /// <summary>Spiegelmatrix over het vlak (punt, normaal): I - 2nn^T met translatie 2(n.p)n.</summary>
        static Matrix4x4 Reflection(Vector3 point, Vector3 n)
        {
            var d = Vector3.Dot(n, point);
            var m = Matrix4x4.identity;
            m.m00 = 1f - 2f * n.x * n.x; m.m01 = -2f * n.x * n.y;     m.m02 = -2f * n.x * n.z;     m.m03 = 2f * d * n.x;
            m.m10 = -2f * n.y * n.x;     m.m11 = 1f - 2f * n.y * n.y; m.m12 = -2f * n.y * n.z;     m.m13 = 2f * d * n.y;
            m.m20 = -2f * n.z * n.x;     m.m21 = -2f * n.z * n.y;     m.m22 = 1f - 2f * n.z * n.z; m.m23 = 2f * d * n.z;
            return m;
        }

        static void ApplyMatrix(Transform t, Matrix4x4 m)
        {
            var c0 = (Vector3)m.GetColumn(0);
            var c1 = (Vector3)m.GetColumn(1);
            var c2 = (Vector3)m.GetColumn(2);
            var scale = Vector3.one;
            if (Vector3.Dot(Vector3.Cross(c0, c1), c2) < 0f)
            {
                // Oneven aantal spiegelingen: M = R * Scale(-1,1,1); R heeft dezelfde kolommen 1 en 2 als M.
                scale = new Vector3(-1f, 1f, 1f);
            }
            t.SetPositionAndRotation(m.GetColumn(3), Quaternion.LookRotation(c2, c1));
            t.localScale = scale;
        }

        static void AddWorldQuad(Transform cloneRoot, Transform sourceQuad, Material material, int layer)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "MirrorWorldSurface";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.layer = layer;
            go.transform.SetPositionAndRotation(sourceQuad.position, sourceQuad.rotation);
            go.transform.localScale = sourceQuad.lossyScale;
            go.transform.SetParent(cloneRoot, true);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        static bool IsKept(Component c)
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer)
                return true;
            var name = c.GetType().FullName;
            return name == "TMPro.TextMeshPro" || name == "TMPro.TMP_SubMesh";
        }

        /// <summary>Laat alleen Transform, MeshFilter, MeshRenderer en TMP-tekst staan. Eerst scripts (die hebben vaak
        /// RequireComponent op een Rigidbody/Collider), dan de rest, daarna overige renderers; elke keer van achter naar voren.</summary>
        static void StripComponents(GameObject go)
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            for (var pass = 0; pass < 3; pass++)
            {
                var comps = go.GetComponents<Component>();
                for (var i = comps.Length - 1; i >= 0; i--)
                {
                    var c = comps[i];
                    if (c == null || IsKept(c))
                        continue;
                    var isScript = c is MonoBehaviour;
                    var isRenderer = c is Renderer;
                    if (pass == 0 ? isScript : pass == 1 ? !isScript && !isRenderer : isRenderer)
                        Object.DestroyImmediate(c);
                }
            }
        }

        static bool IsMoving(Transform t)
        {
            if (t.GetComponent<Rigidbody>() == null)
                return false;
            foreach (var mb in t.GetComponents<MonoBehaviour>())
                for (var type = mb == null ? null : mb.GetType(); type != null; type = type.BaseType)
                    if (MovingTypes.Contains(type.Name))
                        return true;
            return false;
        }

        static void AddSync(GameObject copyRootGo, List<Transform> sources, List<Transform> targets)
        {
            var sync = copyRootGo.AddComponent<MirrorCopySync>();
            var so = new SerializedObject(sync);
            SetArray(so.FindProperty("sources"), sources);
            SetArray(so.FindProperty("targets"), targets);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetArray(SerializedProperty array, List<Transform> items)
        {
            array.arraySize = items.Count;
            for (var i = 0; i < items.Count; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
