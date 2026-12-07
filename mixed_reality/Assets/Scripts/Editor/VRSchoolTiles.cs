using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// Toiletlook: tegeltexturen, koude materialen, getegelde vlakken (één quad per stuk, UV in tegelblokken)
    /// en kleine hulpen die zowel de hoofdscene als Toilets_01 gebruiken. Alles is veilig opnieuw uit te voeren.
    /// </summary>
    public static class VRSchoolTiles
    {
        public const string TextureDir = "Assets/Art/Toilets/Textures";
        public const string MeshDir = "Assets/Art/Toilets/Generated";
        public const string WallTilePath = MaterialDir + "/M_Tile_Wall.mat";
        public const string FloorTilePath = MaterialDir + "/M_Tile_Floor.mat";
        public const string PaintColdPath = MaterialDir + "/M_Wall_Paint_Cold.mat";
        public const string ColdLightPath = MaterialDir + "/M_Emissive_Light_Cold.mat";

        /// <summary>Hoogte van de tegels tegen de muur (m).</summary>
        public const float TileTop = 2f;
        // Eén texture = 4 x 4 tegels: wand 15 cm-tegels (0,6 m), vloer 30 cm-tegels (1,2 m).
        public const float WallRepeat = 0.6f, FloorRepeat = 1.2f;

        static readonly Color ColdLightColor = new Color(0.85f, 0.93f, 1f);

        // ------------------------------------------------------------------ assets

        public static void EnsureAssets(StringBuilder log)
        {
            EnsureFolder(TextureDir);
            EnsureFolder(MeshDir);
            var wall = EnsureTexture($"{TextureDir}/T_Tile_Wall.png", new Color(0.86f, 0.88f, 0.89f), new Color(0.52f, 0.55f, 0.57f), 11);
            var floor = EnsureTexture($"{TextureDir}/T_Tile_Floor.png", new Color(0.42f, 0.47f, 0.50f), new Color(0.22f, 0.25f, 0.27f), 12);

            EnsureMaterial(WallTilePath, Color.white, 0.75f, wall);
            EnsureMaterial(FloorTilePath, Color.white, 0.45f, floor);
            EnsureMaterial(PaintColdPath, new Color(0.60f, 0.64f, 0.66f), 0.2f, null);

            var cold = AssetDatabase.LoadAssetAtPath<Material>(ColdLightPath);
            if (cold == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/M_Emissive_Light.mat");
                cold = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(cold, ColdLightPath);
            }
            cold.EnableKeyword("_EMISSION");
            cold.SetColor("_BaseColor", ColdLightColor);
            cold.SetColor("_EmissionColor", new Color(0.82f, 0.92f, 1f).gamma * 3f);   // zelfde opbouw als M_Emissive_Light (gamma x 3)
            cold.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(cold);

            AssetDatabase.SaveAssets();
            log.AppendLine("Tegelmaterialen: M_Tile_Wall, M_Tile_Floor, M_Wall_Paint_Cold, M_Emissive_Light_Cold");
        }

        static Material EnsureMaterial(string path, Color color, float smoothness, Texture2D map)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", map);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);
            VRSchoolSurfaces.Apply(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>PNG met 4 x 4 tegels (512 px, voeg 3 px) met een lichte tint per tegel; wordt alleen gemaakt als hij ontbreekt.</summary>
        static Texture2D EnsureTexture(string path, Color tile, Color grout, int seed)
        {
            const int size = 512, cell = 128, groutPx = 3;
            var fullPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), path);
            if (!System.IO.File.Exists(fullPath))
            {
                var rng = new System.Random(seed);
                var tint = new Color[16];
                for (var i = 0; i < tint.Length; i++)
                {
                    var b = 1f + ((float)rng.NextDouble() - 0.5f) * 0.06f;
                    tint[i] = new Color(b + ((float)rng.NextDouble() - 0.5f) * 0.015f, b, b + ((float)rng.NextDouble() - 0.5f) * 0.015f);
                }
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var isGrout = (x + 1) % cell < groutPx || (y + 1) % cell < groutPx;
                    var t = tint[((y + size - 2) % size / cell) * 4 + (x + size - 2) % size / cell];
                    var noise = 1f + ((float)rng.NextDouble() - 0.5f) * 0.02f;
                    var c = isGrout ? grout * noise : new Color(tile.r * t.r, tile.g * t.g, tile.b * t.b) * noise;
                    pixels[y * size + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                }
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.SetPixels32(pixels);
                System.IO.File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.wrapMode != TextureWrapMode.Repeat || !importer.mipmapEnabled || importer.anisoLevel != 4)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ getegelde vlakken

        /// <summary>
        /// Eén quad vanaf 'origin' langs right (breedte) en up (hoogte); de voorkant (cross(up, right)) kijkt de kamer in.
        /// UV = wereldmeters / repeatSize, zodat gesplitste stukken naadloos aansluiten. Mesh wordt als asset hergebruikt.
        /// </summary>
        public static GameObject TiledQuad(Transform parent, string name, Vector3 origin, Vector3 right, Vector3 up,
            float width, float height, Material mat, float repeatSize)
        {
            right.Normalize();
            up.Normalize();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(Vector3.Cross(right, up), up));
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh(width, height, repeatSize,
                Frac(Vector3.Dot(origin, right) / repeatSize), Frac(Vector3.Dot(origin, up) / repeatSize));
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;   // alleen schaduw ontvangen
            mr.receiveShadows = true;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            return go;
        }

        /// <summary>
        /// Muurvlak van de vloer tot tileTop. origin = onderste hoek (u = 0), right loopt langs de muur, up is omhoog.
        /// Openingen (u0,u1,v0,v1 in m langs de muur) blijven vrij; het vlak wordt in quads rond de openingen gesplitst.
        /// </summary>
        public static void TiledWall(Transform parent, string name, Vector3 origin, Vector3 right, float length, float tileTop,
            Material mat, params (float u0, float u1, float v0, float v1)[] openings)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            var cuts = new[] { 0f, length }.Concat(openings.SelectMany(o => new[] { o.u0, o.u1 }))
                .Select(u => Mathf.Clamp(u, 0f, length)).Distinct().OrderBy(u => u).ToList();
            var count = 0;
            void Piece(float start, float end, float bottom, float top)
            {
                if (end - start > 0.005f && top - bottom > 0.005f)
                    TiledQuad(group, $"{name}_{count++}", origin + right * start + Vector3.up * bottom, right, Vector3.up,
                        end - start, top - bottom, mat, WallRepeat);
            }
            for (var i = 0; i + 1 < cuts.Count; i++)
            {
                float a = cuts[i], b = cuts[i + 1], v = 0f;
                foreach (var hole in openings.Where(o => o.u0 <= a + 1e-4f && o.u1 >= b - 1e-4f).OrderBy(o => o.v0))
                {
                    Piece(a, b, v, Mathf.Min(hole.v0, tileTop));
                    v = Mathf.Max(v, hole.v1);
                }
                Piece(a, b, v, tileTop);
            }
        }

        /// <summary>Getegelde vloer over [x0,x1] x [z0,z1] op hoogte y, boven op de kitvloer.</summary>
        public static GameObject TiledFloor(Transform parent, string name, float x0, float z0, float x1, float z1, float y, Material mat)
            => TiledQuad(parent, name, new Vector3(x0, y, z0), Vector3.right, Vector3.forward, x1 - x0, z1 - z0, mat, FloorRepeat);

        /// <summary>Zet de renderers van de kitvloer uit (colliders en teleportgebied blijven) en geeft de bovenkant terug.</summary>
        public static float HideKitFloor(Transform floor)
        {
            var renderers = floor.GetComponentsInChildren<Renderer>();
            var top = renderers.Max(r => r.bounds.max.y);
            foreach (var r in renderers)
                r.enabled = false;
            return top;
        }

        static Mesh QuadMesh(float width, float height, float repeat, float u0, float v0)
        {
            int wMm = Mathf.RoundToInt(width * 1000f), hMm = Mathf.RoundToInt(height * 1000f), rMm = Mathf.RoundToInt(repeat * 1000f);
            int uK = Mathf.RoundToInt(u0 * 1000f) % 1000, vK = Mathf.RoundToInt(v0 * 1000f) % 1000;
            var path = $"{MeshDir}/Quad_{wMm}x{hMm}_r{rMm}_u{uK}_v{vK}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
                return mesh;

            float w = wMm / 1000f, h = hMm / 1000f, ua = uK / 1000f, va = vK / 1000f;
            mesh = new Mesh
            {
                name = System.IO.Path.GetFileNameWithoutExtension(path),
                vertices = new[] { new Vector3(0, 0, 0), new Vector3(0, h, 0), new Vector3(w, h, 0), new Vector3(w, 0, 0) },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                uv = new[] { new Vector2(ua, va), new Vector2(ua, va + h / repeat), new Vector2(ua + w / repeat, va + h / repeat), new Vector2(ua + w / repeat, va) },
                // lichtkaart-UV: het hele quad één keer (de tegel-UV herhaalt en kan daar niet voor dienen)
                uv2 = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static float Frac(float v) => v - Mathf.Floor(v);

        // ------------------------------------------------------------------ gedeelde hulpen

        /// <summary>Vervangt in alle renderers onder root elk materiaalslot met de naam 'from' door 'to'.</summary>
        public static void ReplaceMaterial(Transform root, string oldName, Material to)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                var changed = false;
                for (var i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name == oldName)
                    {
                        mats[i] = to;
                        changed = true;
                    }
                if (!changed)
                    continue;
                r.sharedMaterials = mats;
                if (PrefabUtility.IsPartOfPrefabInstance(r))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        /// <summary>Koud TL-licht: emissief materiaal van de buizen en de (baked) lichtkleur.</summary>
        public static void CoolLights(Transform ceiling)
        {
            var cold = AssetDatabase.LoadAssetAtPath<Material>(ColdLightPath);
            foreach (var tl in ceiling.Cast<Transform>().Where(t => t.name == "SM_Build_Light_TL"))
            {
                ReplaceMaterial(tl, "M_Emissive_Light", cold);
                foreach (var light in tl.GetComponentsInChildren<Light>(true))
                {
                    light.color = ColdLightColor;
                    if (PrefabUtility.IsPartOfPrefabInstance(light))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(light);
                }
            }
        }

        // Lichtsterkte in de gedimde lokalen (de kitlamp staat op 1,5).
        const float DimLightIntensity = 0.7f;

        /// <summary>
        /// Maakt een lokaal even koel en donker als de toiletten: koude TL-buizen, zwakker koud licht en koude muurverf.
        /// De lichtsterkte is een vaste waarde, dus opnieuw uitvoeren is veilig.
        /// </summary>
        public static void DimRoom(Transform room)
        {
            var ceiling = room.Find("Ceiling");
            CoolLights(ceiling);
            foreach (var light in ceiling.GetComponentsInChildren<Light>(true))
            {
                light.intensity = DimLightIntensity;
                if (PrefabUtility.IsPartOfPrefabInstance(light))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(light);
            }
            ReplaceMaterial(room, "M_Wall_Paint_White", AssetDatabase.LoadAssetAtPath<Material>(PaintColdPath));
        }

        /// <summary>
        /// Papierhouder op het zijpaneel van een cabine, 0,7 m hoog en 0,35 m voor de achterwand.
        /// pivot = achterkant-midden van de cabine op de wand, dir = richting waarin de cabine de ruimte in loopt.
        /// </summary>
        public static void AddPaperHolder(Transform parent, Vector3 pivot, Vector3 dir)
        {
            var side = Vector3.Cross(Vector3.up, dir);          // zijpaneel op 0,45 m, 2,5 cm dik
            var p = pivot + dir * 0.35f + side * 0.425f + Vector3.up * 0.7f;
            Spawn("SM_WC_PaperHolder", parent, p, Facing(-side));
        }
    }
}
