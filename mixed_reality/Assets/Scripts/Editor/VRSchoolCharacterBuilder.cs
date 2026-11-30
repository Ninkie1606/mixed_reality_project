using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using VRSchool.Player;

namespace VRSchool.Editor
{
    /// <summary>
    /// Zet het spelerspersonage (blender/tools/build_character_player.py -> SK_Char_Player.fbx) klaar:
    /// URP-materialen M_Char_*, material-remap en de prefab PF_Player_Body met PlayerBody (first person).
    /// Opnieuw draaien na elke nieuwe export uit Blender.
    /// </summary>
    public static class VRSchoolCharacterBuilder
    {
        const string ModelPath = "Assets/Art/Characters/SK_Char_Player.fbx";
        const string MaterialDir = "Assets/Art/Materials/Characters";
        const string PrefabDir = "Assets/Prefabs/Characters";
        const string PrefabPath = PrefabDir + "/PF_Player_Body.prefab";
        const string HeadMesh = "SK_Char_Player_Head";

        // Moet overeenkomen met MATERIALS in build_character_player.py (lineaire kleur, metallic, roughness).
        static readonly (string name, Color linear, float metallic, float roughness)[] Materials =
        {
            ("M_Char_Skin", new Color(0.78f, 0.62f, 0.54f), 0f, 0.75f),
            ("M_Char_Skin_Dark", new Color(0.58f, 0.46f, 0.43f), 0f, 0.8f),
            ("M_Char_Hair", new Color(0.10f, 0.08f, 0.07f), 0f, 0.9f),
            ("M_Char_Dark", new Color(0.04f, 0.04f, 0.04f), 0f, 0.8f),
            ("M_Char_Hoodie", new Color(0.22f, 0.25f, 0.29f), 0f, 0.95f),
            ("M_Char_Hoodie_Dark", new Color(0.14f, 0.16f, 0.18f), 0f, 0.95f),
            ("M_Char_Print", new Color(0.40f, 0.40f, 0.38f), 0f, 0.95f),
            ("M_Char_Pants", new Color(0.11f, 0.11f, 0.13f), 0f, 0.95f),
            ("M_Char_Shoe", new Color(0.50f, 0.48f, 0.43f), 0f, 0.85f),
        };

        [MenuItem("VR School/Build Player Character")]
        public static void Build()
        {
            var log = new StringBuilder("VR School - Player Character\n");
            if (AssetImporter.GetAtPath(ModelPath) is not ModelImporter importer)
            {
                Debug.LogError($"Model ontbreekt: {ModelPath} (exporteer eerst uit Blender met EXPORT = True)");
                return;
            }

            // 1. materialen (zelfde aanpak als VRSchoolBuildCore.BuildMaterials)
            VRSchoolBuildCore.EnsureFolder(MaterialDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var (name, linear, metallic, roughness) in Materials)
            {
                var path = $"{MaterialDir}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(lit) { name = name };
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = lit;
                mat.SetColor("_BaseColor", linear.gamma);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", 1f - roughness);
                EditorUtility.SetDirty(mat);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
            }
            AssetDatabase.SaveAssets();
            importer.SaveAndReimport();
            log.AppendLine($"Materialen: {Materials.Length} in {MaterialDir}, remap op {ModelPath}");

            // 2. prefab: lege root (PlayerBody) met het model als child
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var root = new GameObject("PF_Player_Body");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            var animator = instance.GetComponent<Animator>();
            var avatarOk = animator != null && animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid;
            log.AppendLine(avatarOk ? "Humanoid avatar: OK" : "!! Humanoid avatar ontbreekt of is ongeldig");
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in renderers)
                r.updateWhenOffscreen = true;   // lichaam staat vlak bij de camera: nooit wegcullen
            var head = renderers.Where(r => r.name == HeadMesh).Cast<Renderer>().ToArray();
            log.AppendLine($"Meshes: {string.Join(", ", renderers.Select(r => r.name))}; hoofd-mesh: {head.Length}");

            var body = root.AddComponent<PlayerBody>();
            var so = new SerializedObject(body);
            so.FindProperty("animator").objectReferenceValue = animator;
            var headProp = so.FindProperty("headRenderers");
            headProp.arraySize = head.Length;
            for (var i = 0; i < head.Length; i++)
                headProp.GetArrayElementAtIndex(i).objectReferenceValue = head[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            VRSchoolBuildCore.EnsureFolder(PrefabDir);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            log.AppendLine($"Prefab: {PrefabPath}");
            Debug.Log(log.ToString());
        }
    }
}
