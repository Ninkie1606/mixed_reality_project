using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// Maakt de TMP sprite-asset voor de emoji in de berichten uit de PNG's in Assets/_Project/UI/Emoji
    /// (Twemoji, CC-BY 4.0; naamsvermelding in README.md). De sprites heten naar hun Unicode-code, zodat
    /// EmojiText ze vindt. Opnieuw uitvoeren is veilig (de asset houdt zijn GUID).
    /// Daarna koppelt VRSchoolGsmSetup de asset aan de gsm en de banner.
    /// </summary>
    public static class VRSchoolEmojiSetup
    {
        const string Folder = "Assets/_Project/UI/Emoji";
        const string AtlasPath = Folder + "/Emoji_Atlas.png";
        public const string AssetPath = Folder + "/Emoji.asset";

        static readonly (string name, uint unicode)[] Emoji = { ("2764", 0x2764), ("1f602", 0x1F602), ("1f605", 0x1F605) };

        const int Size = 72, Padding = 4;

        [MenuItem("VR School/Emoji sprite-asset maken")]
        public static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            // atlas: de emoji naast elkaar met een transparante rand ertussen (geen doorbloeden bij filteren)
            var cell = Size + 2 * Padding;
            var atlas = new Texture2D(cell * Emoji.Length, cell, TextureFormat.RGBA32, false);
            atlas.SetPixels32(new Color32[atlas.width * atlas.height]);
            for (var i = 0; i < Emoji.Length; i++)
            {
                var source = $"{Folder}/{Emoji[i].name}.png";
                if (!File.Exists(source))
                {
                    Object.DestroyImmediate(atlas);
                    return $"!! {source} ontbreekt.";
                }
                var png = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                png.LoadImage(File.ReadAllBytes(source));
                var fits = png.width == Size && png.height == Size;
                if (fits)
                    atlas.SetPixels32(i * cell + Padding, Padding, Size, Size, png.GetPixels32());
                Object.DestroyImmediate(png);
                if (!fits)
                {
                    Object.DestroyImmediate(atlas);
                    return $"!! {source} is niet {Size} x {Size} px.";
                }
            }
            File.WriteAllBytes(AtlasPath, atlas.EncodeToPNG());
            Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;   // de tekst op de gsm is klein in beeld
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);

            var asset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            // versie invullen, anders probeert TMP de asset als oud formaat om te zetten
            var so = new SerializedObject(asset);
            so.FindProperty("m_Version").stringValue = "1.1.0";
            so.ApplyModifiedPropertiesWithoutUndo();

            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetPath);
            if (material == null)
            {
                material = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "Emoji Material" };
                AssetDatabase.AddObjectToAsset(material, asset);
            }
            material.SetTexture(ShaderUtilities.ID_MainTex, texture);
            asset.material = material;
            asset.spriteSheet = texture;

            var glyphs = asset.spriteGlyphTable;
            glyphs.Clear();
            for (var i = 0; i < Emoji.Length; i++)
                glyphs.Add(new TMP_SpriteGlyph((uint)i,
                    new GlyphMetrics(Size, Size, 0f, Size * 0.85f, Size * 1.05f),
                    new GlyphRect(i * cell + Padding, Padding, Size, Size), 1f, 0));
            var characters = asset.spriteCharacterTable;
            characters.Clear();
            for (var i = 0; i < Emoji.Length; i++)
                characters.Add(new TMP_SpriteCharacter(Emoji[i].unicode, glyphs[i]) { name = Emoji[i].name, scale = 1.1f });
            asset.UpdateLookupTables();

            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return $"{AssetPath}: {Emoji.Length} emoji.";
        }
    }
}
