using System.Linq;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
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

        const string TestScenePath = "Assets/Scenes/Test_Player.unity";

        /// <summary>
        /// Testscene voor het speler-lichaam en de movement: gang van 6 x 20 m uit de bouwkit (zelfde helpers als
        /// Test_Modular), XR Origin met simulator (Play in de editor) en PF_Player_Body. Main.unity blijft onaangeroerd.
        /// </summary>
        [MenuItem("VR School/Build Test Scene - Player")]
        public static void BuildTestSceneMenu() => Debug.Log(BuildTestScene());

        public static string BuildTestScene()
        {
            var log = new StringBuilder("VR School - Testscene speler\n");
            if (SceneManager.GetActiveScene().path == TestScenePath)
                return $"!! {TestScenePath} is open: open eerst een andere scene en voer dit opnieuw uit.";
            var previousActive = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                VRSchoolBuildCore.DetectAxes(log);
                var corridor = new GameObject("Corridor_6x20").transform;
                var floor = new GameObject("Floor").transform;
                var ceiling = new GameObject("Ceiling").transform;
                var walls = new GameObject("Walls").transform;
                foreach (var t in new[] { floor, ceiling, walls })
                    t.SetParent(corridor, false);
                // Alleen de vloer: zonder plafond valt het licht van de standaard Directional Light binnen.
                VRSchoolKitBuilder.FloorAndCeiling(floor, ceiling, 3, 10);
                Object.DestroyImmediate(ceiling.gameObject);
                var piece = Enumerable.Repeat("SM_Build_Wall_4m", 5).ToArray();
                VRSchoolBuildCore.Run(walls, new Vector3(0, 0, 0), Vector3.forward, Vector3.right, piece);
                VRSchoolBuildCore.Run(walls, new Vector3(6, 0, 0), Vector3.forward, Vector3.left, piece);

                VRSchoolBuildCore.PlaceXROrigin(scene, new Vector3(3f, 0f, 2f), Quaternion.identity, log);
                AddToScene(scene, log);
                EditorSceneManager.SaveScene(scene, TestScenePath);
                log.AppendLine($"Scene opgeslagen: {TestScenePath}");
            }
            finally
            {
                if (previousActive.IsValid())
                    SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
            }
            return log.ToString();
        }

        [MenuItem("VR School/Speler-lichaam in scene zetten")]
        public static void AddToOpenSceneMenu()
        {
            var log = new StringBuilder("VR School - Speler-lichaam\n");
            var scene = SceneManager.GetActiveScene();
            if (AddToScene(scene, log) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine($"Scene opgeslagen: {scene.path}");
            }
            Debug.Log(log.ToString());
        }

        /// <summary>Batchmode-ingang: -executeMethod VRSchool.Editor.VRSchoolCharacterBuilder.AddToMainBatch</summary>
        public static void AddToMainBatch()
        {
            try
            {
                var log = new StringBuilder("VR School - Speler-lichaam -> Main\n");
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
                if (AddToScene(scene, log) == null)
                {
                    Debug.LogError(log.ToString());
                    EditorApplication.Exit(1);
                    return;
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine($"Scene opgeslagen: {scene.path}");
                Debug.Log(log.ToString());
                EditorApplication.Exit(0);
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Zet PF_Player_Body naast de XR Origin (zelfde ouder, bv. "Player" in Main.unity), zonder op te slaan.
        /// Laat een bestaand lichaam ongemoeid. Gebruikt door de testscene (Test_Player); Main.unity volgt na het testen.
        /// </summary>
        public static GameObject AddToScene(Scene scene, StringBuilder log)
        {
            var roots = scene.GetRootGameObjects();
            var rig = roots.Select(g => g.GetComponentInChildren<XROrigin>(true)).FirstOrDefault(r => r != null);
            if (rig == null)
            {
                log.AppendLine("!! Geen XR Origin in de scene: speler-lichaam niet geplaatst.");
                return null;
            }
            var existing = roots.SelectMany(g => g.GetComponentsInChildren<PlayerBody>(true)).FirstOrDefault();
            if (existing != null)
            {
                log.AppendLine($"Speler-lichaam staat al in de scene ({existing.name}).");
                return existing.gameObject;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                log.AppendLine($"!! {PrefabPath} ontbreekt: draai eerst VR School/Build Player Character.");
                return null;
            }
            // Naast de XR Origin, niet erin: PlayerBody zet zelf elke frame zijn wereldpositie onder de headset.
            var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            body.transform.SetParent(rig.transform.parent, false);
            body.transform.SetPositionAndRotation(rig.transform.position, rig.transform.rotation);
            body.transform.SetSiblingIndex(rig.transform.GetSiblingIndex() + 1);
            log.AppendLine($"Speler-lichaam geplaatst naast {rig.name}.");
            return body;
        }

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

            var walk = root.AddComponent<PlayerWalk>();
            var walkSo = new SerializedObject(walk);
            walkSo.FindProperty("animator").objectReferenceValue = animator;
            walkSo.ApplyModifiedPropertiesWithoutUndo();

            var body = root.AddComponent<PlayerBody>();
            var so = new SerializedObject(body);
            so.FindProperty("animator").objectReferenceValue = animator;
            so.FindProperty("walk").objectReferenceValue = walk;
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
