using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRSchool.Interaction;
using VRSchool.Visual;
using static VRSchool.Editor.VRSchoolBuildCore;

namespace VRSchool.Editor
{
    /// <summary>
    /// Gedeelde hallway-assets (textures, materialen, volumeprofiel, ExitSign-prefab en plaatsingshulpen)
    /// voor Hallway_01 en de gangen in Main.unity. Laat globale materialen van andere lokalen ongemoeid.
    /// </summary>
    public static class VRSchoolHallwayAssets
    {
        public const string TexDir = "Assets/Art/Textures/Hallway";
        public const string MatDir = "Assets/Art/Materials/Hallway";
        public const string ColdVolumePath = "Assets/Settings/Volumes/VP_Hallway_Cold.asset";

        public const string MatAffiche1 = MatDir + "/M_Hall_Affiche1.mat";
        public const string MatAffiche5 = MatDir + "/M_Hall_Affiche5.mat";
        public const string MatInfoScreen = MatDir + "/M_Screen_HallInfo.mat";
        public const string MatExitSign = MatDir + "/M_Hall_ExitSign.mat";
        public const string MatFloorLinoleum = MatDir + "/M_Hall_Floor_Linoleum.mat";
        public const string MatColdTL = MatDir + "/M_Hall_TL_Cold.mat";
        public const string MatCeilingGrid = MatDir + "/M_Hall_Ceiling_Grid.mat";

        public static void BuildAll(StringBuilder log)
        {
            AssetDatabase.Refresh();
            EnsureFolder(MatDir);
            ConfigureTextures(log);
            BuildMaterials(log);
            BuildColdVolumeProfile(log);
            EnsureExitSignPrefab(log);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ textures & materials

        static void ConfigureTextures(StringBuilder log)
        {
            var count = 0;
            foreach (var name in new[] { "T_Hall_Affiche1.png", "T_Hall_Affiche5.png", "T_Hall_InfoScreen.png", "T_Hall_ExitSign.png" })
            {
                if (ConfigureTexture($"{TexDir}/{name}", isNormal: false, clamp: true, maxSize: 2048))
                    count++;
            }
            if (ConfigureTexture($"{TexDir}/T_Hall_Linoleum_BaseColor.png", isNormal: false, clamp: false, maxSize: 1024))
                count++;
            if (ConfigureTexture($"{TexDir}/T_Hall_Linoleum_Normal.png", isNormal: true, clamp: false, maxSize: 1024))
                count++;
            log.AppendLine($"Hallway textures geconfigureerd: {count}");
        }

        static bool ConfigureTexture(string path, bool isNormal, bool clamp, int maxSize)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                return false;
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !isNormal;
            importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = maxSize;
            importer.SaveAndReimport();
            return true;
        }

        static void BuildMaterials(StringBuilder log)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");

            var affiche1Tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_Hall_Affiche1.png");
            var affiche5Tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_Hall_Affiche5.png");
            var infoTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_Hall_InfoScreen.png");
            var exitTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_Hall_ExitSign.png");
            var linoBase = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_Hall_Linoleum_BaseColor.png");
            var linoNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_Hall_Linoleum_Normal.png");

            SetupLitMaterial(lit, MatAffiche1, "M_Hall_Affiche1", Color.white, 0f, 0.15f, affiche1Tex, null, 0f, null, Color.black, false);
            SetupLitMaterial(lit, MatAffiche5, "M_Hall_Affiche5", Color.white, 0f, 0.15f, affiche5Tex, null, 0f, null, Color.black, false);
            SetupLitMaterial(lit, MatInfoScreen, "M_Screen_HallInfo", Color.white, 0f, 0.85f, infoTex, null, 0f, infoTex, new Color(0.92f, 0.96f, 1f) * 0.85f, realtimeEmissive: true);
            SetupLitMaterial(lit, MatExitSign, "M_Hall_ExitSign", Color.white, 0f, 0.4f, exitTex, null, 0f, exitTex, Color.white * 1.6f, realtimeEmissive: false);
            SetupLitMaterial(lit, MatFloorLinoleum, "M_Hall_Floor_Linoleum", Color.white, 0f, 0.48f, linoBase, linoNorm, 0.35f, null, Color.black, false);
            SetupLitMaterial(lit, MatColdTL, "M_Hall_TL_Cold", new Color(0.90f, 0.95f, 1f), 0f, 0.5f, null, null, 0f, null, new Color(0.84f, 0.92f, 1f) * 1.9f, realtimeEmissive: false);
            SetupLitMaterial(lit, MatCeilingGrid, "M_Hall_Ceiling_Grid", new Color(0.76f, 0.78f, 0.80f), 0f, 0.08f, null, null, 0f, null, Color.black, false);

            log.AppendLine($"Hallway materialen opgebouwd in {MatDir}");
        }

        static void SetupLitMaterial(Shader lit, string path, string matName, Color baseColor, float metallic, float smoothness,
            Texture2D baseMap, Texture2D normalMap, float bumpScale, Texture2D emissionMap, Color emissionColor, bool realtimeEmissive)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = lit;
            mat.name = matName;
            // (versleten look wordt onderaan toegepast als dit materiaal in VRSchoolSurfaces staat)
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetTexture("_BaseMap", baseMap);

            if (normalMap != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetFloat("_BumpScale", bumpScale);
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", null);
            }

            if (emissionColor.maxColorComponent > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emissionMap);
                mat.SetColor("_EmissionColor", emissionColor);
                mat.globalIlluminationFlags = realtimeEmissive
                    ? MaterialGlobalIlluminationFlags.RealtimeEmissive
                    : MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", null);
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            VRSchoolSurfaces.Apply(mat);
            EditorUtility.SetDirty(mat);
        }

        public static VolumeProfile BuildColdVolumeProfile(StringBuilder log)
        {
            EnsureFolder("Assets/Settings/Volumes");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ColdVolumePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ColdVolumePath);
            }

            var colorAdj = Override<ColorAdjustments>(profile);
            colorAdj.saturation.Override(-28f);
            colorAdj.contrast.Override(6f);
            colorAdj.colorFilter.Override(new Color(0.88f, 0.93f, 1.0f));

            var vignette = Override<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.85f);

            var bloom = Override<Bloom>(profile);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.18f);

            EditorUtility.SetDirty(profile);
            log.AppendLine($"Hallway volumeprofiel: {ColdVolumePath}");
            return profile;
        }

        static T Override<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component))
                return component;
            component = profile.Add<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        static void EnsureExitSignPrefab(StringBuilder log)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Building/SM_Build_ExitSign.fbx");
            if (model == null)
                return;
            var hasFaceInModel = model.GetComponentsInChildren<Transform>(true).Any(t => t.name.EndsWith("_Face"));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Building/SM_Build_ExitSign.prefab");
            var hasFaceInPrefab = prefab != null && prefab.GetComponentsInChildren<Transform>(true).Any(t => t.name.EndsWith("_Face"));

            if (hasFaceInModel && !hasFaceInPrefab)
            {
                var defs = new[] { new AssetDef("SM_Build_ExitSign", "Building", Kind.Static) };
                RemapModelMaterials(defs, log);
                BuildPrefabs(defs, log);
                log.AppendLine("SM_Build_ExitSign.prefab opnieuw opgebouwd met _Face UV-child.");
            }
        }

        // ------------------------------------------------------------------ scene helpers

        public static void ApplyPictureMaterial(GameObject pictureFrame, string matPath)
        {
            if (pictureFrame == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) return;
            foreach (var r in pictureFrame.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.gameObject.name.EndsWith("_Picture"))
                    r.sharedMaterial = mat;
            }
        }

        public static void ApplyInfoScreen(GameObject infoScreen)
        {
            if (infoScreen == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatInfoScreen);
            if (mat != null)
            {
                foreach (var r in infoScreen.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.gameObject.name.EndsWith("_Screen"))
                        r.sharedMaterial = mat;
                }
            }
            var toggle = infoScreen.GetComponent<ScreenToggle>();
            if (toggle != null)
            {
                var so = new SerializedObject(toggle);
                so.FindProperty("onColor").colorValue = new Color(0.92f, 0.96f, 1f);
                so.FindProperty("onIntensity").floatValue = 0.85f;
                so.FindProperty("startOn").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        public static void ApplyExitSign(GameObject exitSign)
        {
            if (exitSign == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatExitSign);
            if (mat == null) return;

            var applied = false;
            foreach (var r in exitSign.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.gameObject.name.EndsWith("_Face"))
                {
                    r.sharedMaterial = mat;
                    applied = true;
                }
            }
            if (applied) return;

            foreach (var r in exitSign.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                var changed = false;
                for (var i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name == "M_ExitSign")
                    {
                        mats[i] = mat;
                        changed = true;
                    }
                }
                if (changed)
                    r.sharedMaterials = mats;
            }
        }

        public static void ApplyHallwayFloor(Transform floorRoot)
        {
            if (floorRoot == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatFloorLinoleum);
            if (mat == null) return;
            foreach (var r in floorRoot.GetComponentsInChildren<MeshRenderer>(true))
                r.sharedMaterial = mat;
        }

        public static void ApplyHallwayCeiling(Transform ceilingRoot)
        {
            if (ceilingRoot == null) return;
            var gridMat = AssetDatabase.LoadAssetAtPath<Material>(MatCeilingGrid);
            foreach (var r in ceilingRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.gameObject.name.Contains("Ceiling"))
                    continue;
                r.shadowCastingMode = ShadowCastingMode.TwoSided;
                if (gridMat == null)
                    continue;
                var mats = r.sharedMaterials;
                var changed = false;
                for (var i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name == "M_Metal_White")
                    {
                        mats[i] = gridMat;
                        changed = true;
                    }
                }
                if (changed)
                    r.sharedMaterials = mats;
            }
        }

        public static void ApplyColdTL(GameObject tlGo, bool keepLight, float intensity = 3.0f, float range = 7.5f,
            bool flicker = false, int flickerSeed = 1)
        {
            if (tlGo == null) return;
            var coldMat = AssetDatabase.LoadAssetAtPath<Material>(MatColdTL);
            if (coldMat != null)
            {
                foreach (var r in tlGo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = r.sharedMaterials;
                    var changed = false;
                    for (var i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] != null && mats[i].name == "M_Emissive_Light")
                        {
                            mats[i] = coldMat;
                            changed = true;
                        }
                    }
                    if (changed)
                        r.sharedMaterials = mats;
                }
            }

            foreach (var light in tlGo.GetComponentsInChildren<Light>(true))
            {
                if (!keepLight)
                {
                    Object.DestroyImmediate(light);
                    continue;
                }
                light.type = LightType.Spot;
                light.transform.localPosition = new Vector3(0f, -0.10f, 0f);
                light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                light.spotAngle = 135f;
                light.innerSpotAngle = 55f;
                light.color = new Color(0.82f, 0.91f, 1.0f);
                light.intensity = intensity;
                light.range = range;
                light.lightmapBakeType = LightmapBakeType.Mixed;
                light.shadows = LightShadows.None;
            }

            if (flicker && tlGo.GetComponent<FlickeringTL>() == null)
            {
                var fl = tlGo.AddComponent<FlickeringTL>();
                var so = new SerializedObject(fl);
                so.FindProperty("seed").intValue = flickerSeed;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        public static ReflectionProbe AddReflectionProbe(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var probe = new GameObject(name).AddComponent<ReflectionProbe>();
            probe.transform.SetParent(parent, false);
            probe.transform.position = center;
            probe.mode = ReflectionProbeMode.Baked;
            probe.boxProjection = true;
            probe.size = size;
            probe.resolution = 128;
            return probe;
        }

        public static void SetWallClockFixedTime(GameObject clockGo, string time)
        {
            if (clockGo == null) return;
            var clock = clockGo.GetComponent<WallClock>();
            if (clock == null) return;
            var so = new SerializedObject(clock);
            so.FindProperty("fixedTime").stringValue = time;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetLockerDoorPartiallyOpen(GameObject lockerGo, int doorNumber, float angle)
        {
            if (lockerGo == null) return;
            var suffix = doorNumber <= 0 ? "_Door" : $"_Door_{doorNumber}";
            var doorTf = lockerGo.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.EndsWith(suffix));
            if (doorTf == null) return;
            var swing = doorTf.GetComponent<SwingDoor>();
            if (swing == null) return;
            var so = new SerializedObject(swing);
            so.FindProperty("openAngle").floatValue = angle;
            so.FindProperty("startOpen").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SpawnTrophiesInCase(Transform trophyCase, Transform propsParent, int seed = 7)
        {
            if (trophyCase == null || propsParent == null) return;
            var rng = new System.Random(seed);
            var count = 0;
            foreach (var bz in new[] { 0.8f, 1.156f, 1.506f })
            foreach (var bx in new[] { -0.35f, 0f, 0.35f })
            {
                var prefab = count++ % 2 == 0 ? "SM_Prop_Trophy_A" : "SM_Prop_Trophy_B";
                Spawn(prefab, propsParent, trophyCase.position + trophyCase.rotation * B2U(bx, -0.22f, bz),
                    trophyCase.rotation * Quaternion.Euler(0f, (float)rng.NextDouble() * 30f - 15f, 0f));
            }
        }
    }
}
