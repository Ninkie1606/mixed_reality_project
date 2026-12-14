using UnityEditor;
using UnityEngine;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// De affiches van Hind in de lokalen: affiche 2 in de klas, 3 in de refter, 4 in de toiletten
    /// (affiche 1 en 5 hangen in de gang, zie VRSchoolHallwayAssets). Staande A1-posters in SM_Class_Poster_Frame.
    /// Textures: Assets/Art/Textures/Posters, gemaakt met blender/tools/generate_posters.py.
    /// Teksten: docs/verhaal/verhaal_en_berichten.md (sectie affiches).
    /// </summary>
    public static class VRSchoolPosters
    {
        public const string TexDir = "Assets/Art/Textures/Posters";
        public const string MatDir = "Assets/Art/Materials/Posters";

        public static string MaterialPath(int number) => $"{MatDir}/M_Poster_Affiche{number}.mat";

        /// <summary>Hangt een affiche in een SM_Class_Poster_Frame (het child "_Poster" krijgt het materiaal).</summary>
        public static void Apply(GameObject frame, int number)
        {
            if (frame == null)
                return;
            var mat = EnsureMaterial(number);
            if (mat == null)
                return;
            foreach (var r in frame.GetComponentsInChildren<MeshRenderer>(true))
                if (r.gameObject.name.EndsWith("_Poster"))
                    r.sharedMaterial = mat;
        }

        static Material EnsureMaterial(int number)
        {
            var texPath = $"{TexDir}/T_Poster_Affiche{number}.png";
            if (AssetImporter.GetAtPath(texPath) is TextureImporter importer &&
                (importer.wrapMode != TextureWrapMode.Clamp || importer.maxTextureSize != 2048 || !importer.mipmapEnabled))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                Debug.LogWarning($"Affiche {number}: {texPath} ontbreekt (python blender/tools/generate_posters.py)");
                return null;
            }

            EnsureFolder(MatDir);
            var path = MaterialPath(number);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.name = $"M_Poster_Affiche{number}";
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.15f);   // mat papier, zoals affiche 1 en 5
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
