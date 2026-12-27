using UnityEditor;
using UnityEngine;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// De 10 posters van Hind in staande A1-kaders (SM_Class_Poster_Frame). Waar ze hangen:
    ///  1, 3 instapgang · 7, 9 hoofdgang bij de vitrine · 6 einde hoofdgang (VRSchoolMainSceneBuilder)
    ///  2, 10 klaslokaal (VRSchoolClassroomBuilder) · 5 refter (VRSchoolCafeteriaBuilder)
    ///  4 toiletten (VRSchoolToiletsBuilder) · 8 bibliotheek (VRSchoolMainSceneBuilder)
    /// Textures: Assets/Art/Textures/Posters/T_Poster_NN.png, gemaakt met blender/tools/prepare_posters.py uit docs/posters.
    /// Verhaalcontext per poster: docs/verhaal/verhaal_en_berichten.md, sectie 7.
    /// </summary>
    public static class VRSchoolPosters
    {
        public const string TexDir = "Assets/Art/Textures/Posters";
        public const string MatDir = "Assets/Art/Materials/Posters";

        public static string TexturePath(int number) => $"{TexDir}/T_Poster_{number:00}.png";
        public static string MaterialPath(int number) => $"{MatDir}/M_Poster_{number:00}.mat";

        /// <summary>Zet een posterkader tegen een muur; facing = de richting waarin de poster kijkt.</summary>
        public static GameObject Place(Transform parent, Vector3 position, Vector3 facing, int number)
        {
            var frame = Spawn("SM_Class_Poster_Frame", parent, position, Facing(facing));
            Apply(frame, number);
            return frame;
        }

        /// <summary>Hangt poster <paramref name="number"/> in een SM_Class_Poster_Frame (het child "_Poster" krijgt het materiaal).</summary>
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

        public static Material EnsureMaterial(int number)
        {
            var texPath = TexturePath(number);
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
                Debug.LogWarning($"Poster {number}: {texPath} ontbreekt (python blender/tools/prepare_posters.py)");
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
            mat.name = $"M_Poster_{number:00}";
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.15f);   // mat papier
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
