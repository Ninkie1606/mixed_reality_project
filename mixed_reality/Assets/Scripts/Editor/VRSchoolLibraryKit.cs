using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// Bibliotheek-props: boekenkasten (boeken in het mesh gebakken), leestafel, bureaulamp, balie, boekenkar,
    /// boekenstapel en inleverbus-bordje. FBX'en komen uit blender/tools/build_library_kit.py (Assets/Art/Library).
    /// Maakt ook de eigen gedempte M_Lib_* materialen en remapt de modellen erop. Opnieuw uitvoeren is veilig.
    /// Geen scene: de ruimte zelf wordt door een andere builder opgebouwd met deze prefabs.
    /// </summary>
    public static class VRSchoolLibraryKit
    {
        public static readonly AssetDef[] Assets =
        {
            new("SM_Lib_Bookcase_Tall", "Library", Kind.Static),
            new("SM_Lib_Bookcase_Double", "Library", Kind.Static),
            new("SM_Lib_ReadingDesk", "Library", Kind.Static),
            new("SM_Lib_DeskLamp", "Library", Kind.StaticUcx),       // geen collider
            new("SM_Lib_FrontDesk", "Library", Kind.Static),
            new("SM_Lib_BookCart", "Library", Kind.StaticMesh),     // MeshCollider: er ligt een pakbaar boek op de legplank
            new("SM_Lib_BookStack", "Library", Kind.StaticUcx),      // geen collider
            new("SM_Lib_ReturnSlot_Sign", "Library", Kind.StaticUcx),
        };

        // Moet overeenkomen met kit["MATERIALS"] in build_library_kit.py (lineaire kleuren).
        struct LibMaterial
        {
            public string Name;
            public Color Linear;
            public float Metallic, Roughness, EmissionStrength;
            public Color Emission;
        }

        static LibMaterial M(string name, float r, float g, float b, float metallic, float roughness,
            float er = 0f, float eg = 0f, float eb = 0f, float emissionStrength = 0f) => new LibMaterial
        {
            Name = name, Linear = new Color(r, g, b, 1f), Metallic = metallic, Roughness = roughness,
            Emission = new Color(er, eg, eb), EmissionStrength = emissionStrength,
        };

        static readonly LibMaterial[] Materials =
        {
            M("M_Lib_Book_Slate", 0.10f, 0.14f, 0.20f, 0, 0.85f),
            M("M_Lib_Book_Grey", 0.22f, 0.23f, 0.24f, 0, 0.85f),
            M("M_Lib_Book_Teal", 0.09f, 0.19f, 0.20f, 0, 0.85f),
            M("M_Lib_Book_Maroon", 0.21f, 0.09f, 0.10f, 0, 0.85f),
            M("M_Lib_Book_Sand", 0.40f, 0.37f, 0.30f, 0, 0.85f),
            M("M_Lib_Book_Olive", 0.17f, 0.19f, 0.11f, 0, 0.85f),
            M("M_Lib_Book_Navy", 0.05f, 0.08f, 0.17f, 0, 0.85f),
            M("M_Lib_Label", 0.46f, 0.47f, 0.44f, 0, 0.9f),
            M("M_Lib_Shelf", 0.20f, 0.24f, 0.27f, 0, 0.6f),
            M("M_Lib_Wood", 0.36f, 0.35f, 0.32f, 0, 0.6f),
            M("M_Lib_LampBase", 0.30f, 0.29f, 0.22f, 0.8f, 0.4f),
            // Kaplamp: emissie staat aan. Enige eigenaar van dit materiaal (VRSchoolLibraryAtmosphere maakt het niet opnieuw).
            M("M_Lib_LampShade_Emissive", 0.55f, 0.62f, 0.50f, 0, 0.3f, 0.75f, 0.85f, 0.70f, 2f),
        };

        [MenuItem("VR School/Build Library Kit")]
        public static void BuildAllMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            var log = new StringBuilder();
            AssetDatabase.Refresh();
            BuildMaterials(log);                 // gedeelde kitmaterialen (M_Metal_*, M_Paper, ...)
            BuildLibraryMaterials(log);
            RemapModelMaterials(Assets, log);
            RemapLibraryMaterials(log);
            BuildPrefabs(Assets, log);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static void BuildLibraryMaterials(StringBuilder log)
        {
            EnsureFolder(MaterialDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var def in Materials)
            {
                var path = $"{MaterialDir}/{def.Name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(lit) { name = def.Name };
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = lit;
                var c = def.Linear.gamma;
                c.a = 1f;
                mat.SetColor("_BaseColor", c);
                mat.SetFloat("_Metallic", def.Metallic);
                mat.SetFloat("_Smoothness", 1f - def.Roughness);
                if (def.EmissionStrength > 0f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", def.Emission.gamma * def.EmissionStrength);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                }
                EditorUtility.SetDirty(mat);
            }
            log.AppendLine($"Bibliotheekmaterialen: {Materials.Length} in {MaterialDir}");
        }

        // RemapModelMaterials kent alleen de gedeelde kitmaterialen; de M_Lib_* koppelen we hier.
        static void RemapLibraryMaterials(StringBuilder log)
        {
            var count = 0;
            foreach (var asset in Assets)
            {
                if (AssetImporter.GetAtPath(asset.ModelPath) is not ModelImporter importer)
                    continue;
                foreach (var def in Materials)
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/{def.Name}.mat");
                    if (mat != null)
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), def.Name), mat);
                }
                importer.SaveAndReimport();
                count++;
            }
            log.AppendLine($"Bibliotheekmodellen gekoppeld aan M_Lib_*: {count}");
        }
    }
}
