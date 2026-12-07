using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VRSchool.Editor
{
    /// <summary>
    /// Enige bron voor de versleten oppervlakken: welk materiaal welke texturefamilie krijgt (shader VRSchool/Surface).
    /// De materiaalbouwers roepen <see cref="Apply"/> aan, zodat een rebuild de textures niet wist.
    /// Kleur, metallic en smoothness blijven van de bouwer zelf; textures komen uit blender/tools/build_textures.py.
    /// </summary>
    public static class VRSchoolSurfaces
    {
        public const string TextureDir = "Assets/Art/Textures/Surfaces";
        const string ShaderName = "VRSchool/Surface";

        /// <summary>Algemene sterkte van de slijtage (1 = standaard).</summary>
        public static float Severity = 1f;

        struct Surface
        {
            public string Family;
            public float Tile, Wear;
            public Color WearColor;
            public bool World;
        }

        // Wereldprojectie (World) alleen voor materialen op niet-bewegende architectuur.
        static Surface Prop(string family, Color wearColor, float wear, float tile = 1f) => new Surface
        {
            Family = family, Tile = tile, Wear = wear, WearColor = wearColor,
        };

        static Surface Arch(string family, Color wearColor, float wear, float tile) => new Surface
        {
            Family = family, Tile = tile, Wear = wear, WearColor = wearColor, World = true,
        };

        static readonly Color Plaster = new Color(0.55f, 0.53f, 0.49f);
        static readonly Color PaleWood = new Color(0.86f, 0.75f, 0.58f);
        static readonly Color BareSteel = new Color(0.46f, 0.44f, 0.41f);

        static readonly Dictionary<string, Surface> Table = new()
        {
            ["M_Wall_Paint_White"] = Arch("WallPaint", Plaster, 0.7f, 2f),
            ["M_Wall_Paint_Cold"] = Arch("WallPaint", Plaster, 0.7f, 2f),
            ["M_Floor_Linoleum"] = Arch("Linoleum", new Color(0.62f, 0.66f, 0.63f), 0.35f, 2f),
            ["M_Wood_Light"] = Prop("Wood", PaleWood, 0.75f),
            ["M_Wood_Dark"] = Prop("Wood", new Color(0.56f, 0.40f, 0.26f), 0.65f),
            ["M_Metal_Painted"] = Prop("PaintedMetal", BareSteel, 0.85f),
            ["M_Metal_White"] = Prop("PaintedMetal", BareSteel, 0.55f),
            ["M_Metal_Chrome"] = Prop("BareMetal", new Color(0.62f, 0.60f, 0.57f), 0.4f, 0.5f),
            ["M_Plastic_Chair"] = Prop("Plastic", new Color(0.42f, 0.52f, 0.70f), 0.7f, 0.6f),
            ["M_Plastic_White"] = Prop("Plastic", new Color(0.70f, 0.68f, 0.62f), 0.4f, 0.6f),
            ["M_Plastic_Black"] = Prop("Plastic", new Color(0.30f, 0.30f, 0.30f), 0.6f, 0.6f),

            ["M_Brick"] = Arch("Brick", Plaster, 0f, 2f),
            ["M_Concrete"] = Arch("Concrete", Plaster, 0f, 2f),
            ["M_Paving"] = Arch("Paving", Plaster, 0f, 2f),
            ["M_Grass"] = Arch("Foliage", Plaster, 0f, 1.5f),
            ["M_Soil"] = Prop("Concrete", Plaster, 0f, 0.5f),
            ["M_Plant_Leaf"] = Prop("Foliage", Plaster, 0f, 0.5f),
            ["M_Plant_Conifer"] = Prop("Foliage", Plaster, 0f, 0.6f),
            ["M_Ceramic_White"] = Prop("Ceramic", new Color(0.68f, 0.66f, 0.60f), 0.3f, 0.5f),
            ["M_Laminate_Teal"] = Prop("Plastic", new Color(0.55f, 0.60f, 0.58f), 0.5f, 0.6f),
            ["M_Plastic_Green"] = Prop("Plastic", new Color(0.45f, 0.58f, 0.45f), 0.5f, 0.6f),
            ["M_Plastic_Pink"] = Prop("Plastic", new Color(0.82f, 0.62f, 0.64f), 0.4f, 0.6f),
            ["M_Plastic_Yellow"] = Prop("Plastic", new Color(0.78f, 0.68f, 0.40f), 0.5f, 0.6f),
            ["M_Paint_Red"] = Prop("PaintedMetal", BareSteel, 0.6f),
            ["M_Metal_Gold"] = Prop("BareMetal", new Color(0.70f, 0.62f, 0.42f), 0.4f, 0.5f),
            ["M_Fabric_Blue"] = Prop("Fabric", Plaster, 0f, 0.25f),
            ["M_Fabric_Red"] = Prop("Fabric", Plaster, 0f, 0.25f),
            ["M_Fabric_Dark"] = Prop("Fabric", Plaster, 0f, 0.25f),
            ["M_Rubber_Black"] = Prop("Rubber", new Color(0.18f, 0.18f, 0.18f), 0.4f, 0.4f),
            ["M_Paper"] = Prop("Paper", Plaster, 0f, 0.5f),
            ["M_Cork"] = Prop("Cork", Plaster, 0f, 0.5f),
            ["M_Chalkboard"] = Prop("Board", Plaster, 0f, 1.5f),
            ["M_Whiteboard"] = Prop("Board", Plaster, 0f, 1.5f),
            ["M_Food_Apple_Green"] = Prop("Food", Plaster, 0f, 0.3f),
            ["M_Food_Apple_Red"] = Prop("Food", Plaster, 0f, 0.3f),
            ["M_Food_Bread"] = Prop("Food", Plaster, 0f, 0.25f),
            ["M_Food_Carrot"] = Prop("Food", Plaster, 0f, 0.25f),
            ["M_Food_Fries"] = Prop("Food", Plaster, 0f, 0.2f),
            ["M_Food_Orange"] = Prop("Food", Plaster, 0f, 0.2f),
            ["M_Food_Pasta"] = Prop("Food", Plaster, 0f, 0.2f),
            ["M_Food_Sauce"] = Prop("Food", Plaster, 0f, 0.3f),
            ["M_Food_Soup"] = Prop("Food", Plaster, 0f, 0.4f),
            ["M_Food_Veg"] = Prop("Food", Plaster, 0f, 0.2f),
            ["Maze_Wall"] = Arch("WallPaint", Plaster, 0.7f, 2f),
            ["Maze_Floor"] = Arch("Concrete", Plaster, 0f, 2f),
            ["Maze_Ceiling"] = Arch("WallPaint", Plaster, 0.7f, 2f),
        };

        static string PathOf(string name) => name.StartsWith("Maze_")
            ? $"Assets/DarkRoomMaze/Materials/{name}.mat"
            : $"{VRSchoolBuildCore.MaterialDir}/{name}.mat";

        /// <summary>Na compileren: materialen uit de tabel die de shader nog niet hebben vanzelf bijwerken.</summary>
        [InitializeOnLoadMethod]
        static void ApplyMissingOnLoad() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            foreach (var name in Table.Keys)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(PathOf(name));
                if (mat != null && mat.shader.name != ShaderName)
                {
                    ApplyAll();
                    return;
                }
            }
        };

        /// <summary>Zet shader en textures op 'mat' als het materiaal in de tabel staat; anders gebeurt er niets.</summary>
        public static bool Apply(Material mat)
        {
            if (mat == null || !Table.TryGetValue(mat.name, out var s))
                return false;
            var shader = Shader.Find(ShaderName);
            var albedo = Load(s.Family, "Albedo");
            if (shader == null || albedo == null)
            {
                Debug.LogWarning($"VRSchoolSurfaces: shader of textures ontbreken voor {mat.name}; materiaal ongewijzigd.");
                return false;
            }

            mat.shader = shader;
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", Load(s.Family, "Normal"));
            mat.SetTexture("_MaskMap", Load(s.Family, "Mask"));
            mat.SetFloat("_Tile", s.Tile);
            mat.SetFloat("_BumpScale", 1f);
            mat.SetFloat("_DetailGain", 1.3f);
            mat.SetColor("_WearColor", s.WearColor);
            mat.SetFloat("_WearStrength", Mathf.Clamp01(s.Wear * Severity));
            mat.SetFloat("_WorldUV", s.World ? 1f : 0f);
            if (s.World)
                mat.EnableKeyword("_WORLDUV");
            else
                mat.DisableKeyword("_WORLDUV");
            EditorUtility.SetDirty(mat);
            return true;
        }

        static Texture2D Load(string family, string map) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureDir}/T_{family}_{map}.png");

        /// <summary>Werkt alleen de materialen uit de tabel bij; prefabs en scenes blijven ongemoeid.</summary>
        [MenuItem("VR School/Materialen bijwerken (versleten look)")]
        public static void ApplyAll()
        {
            // Opnieuw importeren: de textures kunnen er al gestaan hebben voor de importinstellingen gecompileerd waren.
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureDir }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            var count = 0;
            foreach (var name in Table.Keys)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(PathOf(name));
                if (Apply(mat))
                    count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"VRSchoolSurfaces: {count}/{Table.Count} materialen bijgewerkt.");
        }
    }

    /// <summary>Importinstellingen voor de oppervlaktetextures (ASTC op Android).</summary>
    public class VRSchoolSurfaceTextureImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(VRSchoolSurfaces.TextureDir + "/"))
                return;
            var importer = (TextureImporter)assetImporter;
            var isNormal = assetPath.EndsWith("_Normal.png");
            var isMask = assetPath.EndsWith("_Mask.png");
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !isNormal && !isMask;
            importer.alphaSource = isMask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = isNormal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);
        }
    }
}
