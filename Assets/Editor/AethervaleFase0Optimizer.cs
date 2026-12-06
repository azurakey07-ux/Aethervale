using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Aethervale.EditorTools
{
    /// <summary>
    /// Fase 0 — Optimasi Performa GTX 1650 (4 GB VRAM) + RAM 8 GB:
    /// 1. Mengaktifkan GPU Instancing pada seluruh material PBR V2.
    /// 2. Memasang LODGroup culling halus pada seluruh 23 Prefab V2 agar objek sangat jauh tidak membebani GPU.
    /// 3. Mengkalibrasi SSAO (half-res, radius 0.85m, falloff 220m) di PC_Renderer.asset untuk bayangan kontak BG3 2x lebih ringan.
    /// 4. Mengunci Bloom clamp & threshold di AethervaleAtmosphereVolume.asset agar pantulan matahari HDRI tidak pernah menyilaukan.
    /// </summary>
    public static class AethervaleFase0Optimizer
    {
        [MenuItem("Aethervale/Fase 0 - Optimize LOD, SSAO & GTX 1650 Performance", false, 5)]
        public static void RunFase0Optimization()
        {
            int instancedMats = EnableGpuInstancingOnProjectMaterials();
            int lodPrefabs = ConfigureLodGroupsOnV2Prefabs();
            bool ssaoTuned = TunePcRendererSsaoForBg3Scale();
            bool bloomTuned = TightenAtmosphereBloomClamp();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[Aethervale Fase 0 Optimizer — GTX 1650 Ready]\n" +
                $"- GPU Instancing aktif pada {instancedMats} material.\n" +
                $"- LODGroup culling terpasang pada {lodPrefabs} prefab di Assets/Prefabs/V2/.\n" +
                $"- PC_Renderer SSAO (half-res BG3 contact shadow): {(ssaoTuned ? "OK" : "Lewati (tidak ditemukan)")}.\n" +
                $"- Atmosphere Bloom anti-glare clamp: {(bloomTuned ? "OK" : "Lewati")}.");
        }

        private static int EnableGpuInstancingOnProjectMaterials()
        {
            string[] dirs = { "Assets/Data/Materials", "Assets/Art/AethervaleV2", "Assets/Art/BG3_HeroAssets" };
            int updated = 0;
            foreach (string dir in dirs)
            {
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                string[] guids = AssetDatabase.FindAssets("t:Material", new[] { dir });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null) continue;
                    if (!mat.enableInstancing)
                    {
                        mat.enableInstancing = true;
                        EditorUtility.SetDirty(mat);
                        updated++;
                    }
                }
            }
            return updated;
        }

        private static int ConfigureLodGroupsOnV2Prefabs()
        {
            const string v2Dir = "Assets/Prefabs/V2";
            if (!AssetDatabase.IsValidFolder(v2Dir)) return 0;

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { v2Dir });
            int count = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;

                try
                {
                    Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0)
                    {
                        LODGroup lodGroup = root.GetComponent<LODGroup>();
                        if (lodGroup == null) lodGroup = root.AddComponent<LODGroup>();

                        // Pisahkan renderer utama (tetap tampil jauh) vs props kecil (cull lebih cepat di jarak jauh)
                        List<Renderer> mainRenderers = new List<Renderer>(renderers.Length);
                        for (int r = 0; r < renderers.Length; r++)
                        {
                            string n = renderers[r].gameObject.name;
                            if (n.Contains("Barrel") || n.Contains("Table") || n.Contains("StatusLantern"))
                                continue;
                            mainRenderers.Add(renderers[r]);
                        }
                        if (mainRenderers.Count == 0) mainRenderers.AddRange(renderers);

                        bool isLandmark = path.Contains("Citadel") || path.Contains("Windmill") || path.Contains("Watchtower") || path.Contains("Portal");
                        float cullThreshold = isLandmark ? 0.008f : 0.015f;

                        LOD[] lods =
                        {
                            new LOD(0.06f, renderers),
                            new LOD(cullThreshold, mainRenderers.ToArray())
                        };
                        lodGroup.SetLODs(lods);
                        lodGroup.fadeMode = LODFadeMode.None;
                        lodGroup.RecalculateBounds();

                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        count++;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            return count;
        }

        private static bool TunePcRendererSsaoForBg3Scale()
        {
            const string rendererPath = "Assets/Settings/PC_Renderer.asset";
            Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(rendererPath);
            if (allAssets == null || allAssets.Length == 0) return false;

            bool changed = false;
            for (int i = 0; i < allAssets.Length; i++)
            {
                Object asset = allAssets[i];
                if (asset == null || asset.name != "ScreenSpaceAmbientOcclusion") continue;

                SerializedObject so = new SerializedObject(asset);
                SerializedProperty settings = so.FindProperty("m_Settings");
                if (settings != null)
                {
                    SetBool(settings, "Downsample", true);               // Half-res SSAO -> 2x lebih ringan di GTX 1650!
                    SetFloat(settings, "Intensity", 0.62f);              // Bayangan kontak BG3 lebih dalam & membumi
                    SetFloat(settings, "DirectLightingStrength", 0.28f);
                    SetFloat(settings, "Radius", 0.85f);                 // Disesuaikan skala realistis 3m/sel!
                    SetFloat(settings, "Falloff", 220f);                 // Tetap aktif saat zoom taktis 150m
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(asset);
                    changed = true;
                }
            }
            return changed;
        }

        private static bool TightenAtmosphereBloomClamp()
        {
            bool anyOk = false;

            // 1. Perbaiki sub-asset VolumeProfile utama agar ACES + Bloom clamp 2.0 benar-benar tersimpan di disk!
            const string profilePath = "Assets/Data/AethervaleAtmosphereVolume.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile != null)
            {
                profile.components.RemoveAll(c => c == null);
                Tonemapping tonemap = AethervaleSceneSetup.GetOrAddVolumeSubAsset<Tonemapping>(profile);
                tonemap.active = true;
                tonemap.mode.Override(TonemappingMode.ACES);

                ColorAdjustments colorAdj = AethervaleSceneSetup.GetOrAddVolumeSubAsset<ColorAdjustments>(profile);
                colorAdj.active = true;
                colorAdj.postExposure.Override(-0.08f);
                colorAdj.contrast.Override(11.0f);
                colorAdj.saturation.Override(5.0f);
                colorAdj.colorFilter.Override(new Color(1.0f, 0.99f, 0.96f, 1f));

                Bloom bloom = AethervaleSceneSetup.GetOrAddVolumeSubAsset<Bloom>(profile);
                bloom.active = true;
                bloom.threshold.Override(1.80f);
                bloom.intensity.Override(0.06f);
                bloom.scatter.Override(0.42f);
                bloom.clamp.Override(2.0f);
                bloom.highQualityFiltering.Override(false);

                Vignette vignette = AethervaleSceneSetup.GetOrAddVolumeSubAsset<Vignette>(profile);
                vignette.active = true;
                vignette.intensity.Override(0.15f);
                vignette.smoothness.Override(0.42f);

                EditorUtility.SetDirty(profile);
                anyOk = true;
            }

            // 2. Juga clamp Bloom di DefaultVolumeProfile & SampleSceneProfile agar tidak pernah 65472!
            string[] extraProfiles = { "Assets/Settings/DefaultVolumeProfile.asset", "Assets/Settings/SampleSceneProfile.asset" };
            for (int i = 0; i < extraProfiles.Length; i++)
            {
                VolumeProfile ep = AssetDatabase.LoadAssetAtPath<VolumeProfile>(extraProfiles[i]);
                if (ep != null && ep.TryGet(out Bloom b) && b != null)
                {
                    b.clamp.Override(2.0f);
                    b.threshold.Override(1.80f);
                    EditorUtility.SetDirty(ep);
                    anyOk = true;
                }
            }

            return anyOk;
        }

        private static void SetBool(SerializedProperty parent, string name, bool val)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null) p.boolValue = val;
        }

        private static void SetFloat(SerializedProperty parent, string name, float val)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null) p.floatValue = val;
        }
    }
}
