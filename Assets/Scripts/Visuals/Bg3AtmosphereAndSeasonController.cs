using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethervale.Core;
using Aethervale.UI;

namespace Aethervale.Visuals
{
    public enum Bg3TimeOfDayPreset
    {
        Dawn = 0,
        Noon = 1,
        GoldenHour = 2,
        Night = 3
    }

    /// <summary>
    /// Mengendalikan siklus Siang-Malam (hotkey F6) dan 4 Musim (hotkey F7) bergaya Baldur's Gate 3.
    /// Secara otomatis mematikan/meredupkan BG3_AtmosphereLight di siang hari untuk mencegah glare & hemat GPU.
    /// </summary>
    public sealed class Bg3AtmosphereAndSeasonController : MonoBehaviour
    {
        public static Bg3AtmosphereAndSeasonController Instance { get; private set; }

        [Header("Current Atmosphere State")]
        [SerializeField] private Bg3TimeOfDayPreset currentTimePreset = Bg3TimeOfDayPreset.GoldenHour;
        [SerializeField] private WorldSeason currentSeason = WorldSeason.Spring;
        [SerializeField] private bool autoCycleEnabled = false;
        [SerializeField] private float fullDayDurationSeconds = 480f;

        private Light _sunLight;
        private readonly List<Light> _atmospherePointLights = new List<Light>();
        private readonly List<float> _basePointIntensities = new List<float>();
        private Material _terrainMaterial;
        private float _cycleClockSeconds;

        public Bg3TimeOfDayPreset CurrentTimePreset => currentTimePreset;
        public WorldSeason CurrentSeason => currentSeason;

        public event Action<Bg3TimeOfDayPreset> OnTimePresetChanged;
        public event Action<WorldSeason> OnSeasonApplied;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            CacheSceneReferences();
            ApplyTimeOfDay(currentTimePreset, showToast: false);
            ApplySeason(currentSeason, showToast: false);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f6Key.wasPressedThisFrame)
                {
                    CycleTimeOfDay();
                }
                else if (kb.f7Key.wasPressedThisFrame)
                {
                    CycleSeason();
                }
            }

            if (autoCycleEnabled && fullDayDurationSeconds > 30f)
            {
                _cycleClockSeconds += Time.deltaTime;
                if (_cycleClockSeconds >= fullDayDurationSeconds * 0.25f)
                {
                    _cycleClockSeconds = 0f;
                    CycleTimeOfDay();
                }
            }
        }

        public void CacheSceneReferences()
        {
            _atmospherePointLights.Clear();
            _basePointIntensities.Clear();

            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null) continue;

                if (l.type == LightType.Directional && (_sunLight == null || l.gameObject.name.Contains("Directional")))
                {
                    _sunLight = l;
                }
                else if (l.type == LightType.Point && l.gameObject.name.Contains("BG3_AtmosphereLight"))
                {
                    _atmospherePointLights.Add(l);
                    _basePointIntensities.Add(Mathf.Max(0.4f, l.intensity));
                }
            }

            if (_terrainMaterial == null)
            {
                MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    if (mr == null || mr.sharedMaterial == null) continue;
                    Shader sh = mr.sharedMaterial.shader;
                    if (sh != null && sh.name == "Aethervale/BG3TerrainPBR")
                    {
                        _terrainMaterial = mr.sharedMaterial;
                        break;
                    }
                }
            }
        }

        public void CycleTimeOfDay()
        {
            int next = ((int)currentTimePreset + 1) % 4;
            ApplyTimeOfDay((Bg3TimeOfDayPreset)next, showToast: true);
        }

        public void CycleSeason()
        {
            int next = ((int)currentSeason + 1) % 4;
            ApplySeason((WorldSeason)next, showToast: true);
        }

        public void ApplyTimeOfDay(Bg3TimeOfDayPreset preset, bool showToast = true)
        {
            if (_sunLight == null) CacheSceneReferences();
            currentTimePreset = preset;

            Vector3 euler;
            Color sunCol;
            float sunIntensity;
            float shadowStr;
            float skyExp;
            float ambInt;
            float reflInt;
            float lanternMult;
            string label;

            switch (preset)
            {
                case Bg3TimeOfDayPreset.Dawn:
                    euler = new Vector3(18f, -68f, 0f);
                    sunCol = new Color(1.0f, 0.78f, 0.62f, 1f);
                    sunIntensity = 1.10f;
                    shadowStr = 0.72f;
                    skyExp = 0.68f;
                    ambInt = 0.62f;
                    reflInt = 0.78f;
                    lanternMult = 0.55f;
                    label = "Fajar Lembah (Dawn)";
                    break;
                case Bg3TimeOfDayPreset.Noon:
                    euler = new Vector3(62f, -24f, 0f);
                    sunCol = new Color(1.0f, 0.97f, 0.92f, 1f);
                    sunIntensity = 1.50f;
                    shadowStr = 0.76f;
                    skyExp = 0.84f;
                    ambInt = 0.74f;
                    reflInt = 0.88f;
                    lanternMult = 0f; // Matikan point light lentera di tengah hari supaya zero glare!
                    label = "Siang Terik (Noon)";
                    break;
                case Bg3TimeOfDayPreset.Night:
                    euler = new Vector3(28f, 138f, 0f);
                    sunCol = new Color(0.46f, 0.58f, 0.86f, 1f);
                    sunIntensity = 0.34f;
                    shadowStr = 0.60f;
                    skyExp = 0.24f;
                    ambInt = 0.34f;
                    reflInt = 0.42f;
                    lanternMult = 1.25f;
                    label = "Malam Berbintang (Night)";
                    break;
                case Bg3TimeOfDayPreset.GoldenHour:
                default:
                    euler = new Vector3(36f, -42f, 0f);
                    sunCol = new Color(1.0f, 0.93f, 0.82f, 1f);
                    sunIntensity = 1.42f;
                    shadowStr = 0.78f;
                    skyExp = 0.78f;
                    ambInt = 0.68f;
                    reflInt = 0.90f;
                    lanternMult = 0.32f;
                    label = "Senja Emas BG3 (Golden Hour)";
                    break;
            }

            if (_sunLight != null)
            {
                _sunLight.transform.rotation = Quaternion.Euler(euler);
                _sunLight.color = sunCol;
                _sunLight.intensity = sunIntensity;
                _sunLight.shadowStrength = shadowStr;
            }

            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure"))
            {
                RenderSettings.skybox.SetFloat("_Exposure", skyExp);
            }
            RenderSettings.ambientIntensity = ambInt;
            RenderSettings.reflectionIntensity = reflInt;

            for (int i = 0; i < _atmospherePointLights.Count; i++)
            {
                Light l = _atmospherePointLights[i];
                if (l == null) continue;
                bool active = lanternMult > 0.01f;
                l.enabled = active;
                if (active)
                {
                    l.intensity = _basePointIntensities[i] * lanternMult;
                }
            }

            OnTimePresetChanged?.Invoke(preset);
            if (showToast && UIManager.Instance != null)
            {
                UIManager.Instance.ShowToast($"[F6] Waktu: {label}", 2.6f);
            }
        }

        public void ApplySeason(WorldSeason season, bool showToast = true)
        {
            if (_terrainMaterial == null) CacheSceneReferences();
            currentSeason = season;

            if (AethervaleWorldState.Instance != null)
            {
                AethervaleWorldState.Instance.SetSeason(season);
            }

            Color grassBright;
            Color grassDeep;
            Color forestMoss;
            Color meadowTint;
            Vector4 snowParams;
            Color fogCol;
            string label;

            switch (season)
            {
                case WorldSeason.Summer:
                    grassBright = new Color(0.56f, 0.76f, 0.34f, 1f);
                    grassDeep = new Color(0.30f, 0.52f, 0.22f, 1f);
                    forestMoss = new Color(0.22f, 0.40f, 0.18f, 1f);
                    meadowTint = new Color(0.74f, 0.70f, 0.32f, 1f);
                    snowParams = new Vector4(24.5f, 34.0f, 0.0f, 0.85f);
                    fogCol = new Color(0.74f, 0.84f, 0.92f, 1f);
                    label = "Musim Panas (Summer - Panen +20%)";
                    break;
                case WorldSeason.Autumn:
                    grassBright = new Color(0.74f, 0.60f, 0.30f, 1f);
                    grassDeep = new Color(0.46f, 0.44f, 0.22f, 1f);
                    forestMoss = new Color(0.44f, 0.38f, 0.20f, 1f);
                    meadowTint = new Color(0.84f, 0.58f, 0.26f, 1f);
                    snowParams = new Vector4(17.5f, 26.5f, 0.10f, 0.90f);
                    fogCol = new Color(0.78f, 0.78f, 0.80f, 1f);
                    label = "Musim Gugur (Autumn - Ekspor +15%)";
                    break;
                case WorldSeason.Winter:
                    grassBright = new Color(0.62f, 0.70f, 0.64f, 1f);
                    grassDeep = new Color(0.44f, 0.54f, 0.50f, 1f);
                    forestMoss = new Color(0.36f, 0.46f, 0.44f, 1f);
                    meadowTint = new Color(0.70f, 0.76f, 0.80f, 1f);
                    snowParams = new Vector4(-1.0f, 8.5f, 0.74f, 0.92f);
                    fogCol = new Color(0.78f, 0.84f, 0.92f, 1f);
                    label = "Musim Dingin (Winter - Salju Lembah)";
                    break;
                case WorldSeason.Spring:
                default:
                    grassBright = new Color(0.50f, 0.72f, 0.34f, 1f);
                    grassDeep = new Color(0.28f, 0.49f, 0.22f, 1f);
                    forestMoss = new Color(0.22f, 0.39f, 0.19f, 1f);
                    meadowTint = new Color(0.68f, 0.66f, 0.32f, 1f);
                    snowParams = new Vector4(20.5f, 30.0f, 0.0f, 0.92f);
                    fogCol = new Color(0.72f, 0.80f, 0.88f, 1f);
                    label = "Musim Semi (Spring - Padang Eropa Hijau)";
                    break;
            }

            if (_terrainMaterial != null)
            {
                _terrainMaterial.SetColor("_GrassBright", grassBright);
                _terrainMaterial.SetColor("_GrassDeep", grassDeep);
                _terrainMaterial.SetColor("_ForestMoss", forestMoss);
                _terrainMaterial.SetColor("_GoldenMeadow", meadowTint);
                if (_terrainMaterial.HasProperty("_SnowParams"))
                {
                    _terrainMaterial.SetVector("_SnowParams", snowParams);
                }
                _terrainMaterial.SetColor("_FogColor", fogCol);
            }

            OnSeasonApplied?.Invoke(season);
            if (showToast && UIManager.Instance != null)
            {
                UIManager.Instance.ShowToast($"[F7] Musim: {label}", 2.8f);
            }
        }
    }
}
