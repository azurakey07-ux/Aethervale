using System;
using System.Collections.Generic;
using System.IO;
using Aethervale.Farming;
using Aethervale.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aethervale.Core
{
    /// <summary>
    /// Interface opsional bagi modul lanjutan (ProductionBuilding, CivilizationManager, Barracks, WorldMarket)
    /// agar bisa menyimpan state JSON dan menerima perhitungan offline progress secara otomatis.
    /// </summary>
    public interface ISaveableModule
    {
        string SaveModuleKey { get; }
        string ExportModuleJson();
        void ImportModuleJson(string json, double offlineElapsedSeconds);
    }

    [Serializable]
    public class ModuleSaveEntry
    {
        public string key;
        public string jsonPayload;
    }

    [Serializable]
    public class GameSaveData
    {
        public int saveVersion = 1;
        public long lastSaveTimeUtcUnix;
        public string lastSaveTimeIso;
        public InventorySaveData inventory;
        public List<CropPlotSaveData> cropPlots = new List<CropPlotSaveData>();
        public List<ModuleSaveEntry> moduleEntries = new List<ModuleSaveEntry>();
    }

    /// <summary>
    /// Menyimpan dan memuat seluruh progres game ke format JSON di Application.persistentDataPath.
    /// Menghitung selisih waktu nyata sejak lastSaveTime untuk offline progress timer tanaman dan modul lainnya.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }

        [Header("Save File Settings")]
        [SerializeField] private string saveFileName = "aethervale_save.json";
        [SerializeField] private bool autoLoadOnStart = true;
        [SerializeField] private bool autoSaveOnPauseAndQuit = true;
        [SerializeField] private float autoSaveIntervalSeconds = 30f;

        [Header("Scene References")]
        [SerializeField] private InventoryManager inventoryManager;
        [SerializeField] private GridManager gridManager;
        [Tooltip("Opsional: Prefab CropPlot untuk memunculkan ulang lahan yang ditaruh pemain secara dinamis saat Load.")]
        [SerializeField] private PlaceableObject cropPlotPrefab;

        [Header("Editor Debug Hotkeys")]
        [Tooltip("F5 = Save, F9 = Load, F12 = Hapus Save File.")]
        [SerializeField] private bool enableDebugHotkeys = true;

        private readonly List<ISaveableModule> _registeredModules = new List<ISaveableModule>();
        private float _autoSaveTimer;
        private bool _hasLoadedOnce;

        public string SaveFilePath => Path.Combine(Application.persistentDataPath, saveFileName);
        public double LastOfflineElapsedSeconds { get; private set; }
        public long LastSavedUtcUnix { get; private set; }

        public event Action<GameSaveData> OnGameSaved;
        public event Action<GameSaveData, double> OnGameLoaded;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (gridManager != null)
            {
                gridManager.OnObjectPlaced += HandleGridObjectPlaced;
            }
        }

        private void OnDisable()
        {
            if (gridManager != null)
            {
                gridManager.OnObjectPlaced -= HandleGridObjectPlaced;
            }
        }

        private void Start()
        {
            ResolveReferences();
            if (autoLoadOnStart)
            {
                LoadGame();
            }
        }

        private void Update()
        {
            if (autoSaveIntervalSeconds > 0f && _hasLoadedOnce)
            {
                _autoSaveTimer += Time.unscaledDeltaTime;
                if (_autoSaveTimer >= autoSaveIntervalSeconds)
                {
                    _autoSaveTimer = 0f;
                    SaveGame();
                }
            }

            HandleDebugHotkeys();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && autoSaveOnPauseAndQuit && _hasLoadedOnce)
            {
                SaveGame();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && autoSaveOnPauseAndQuit && _hasLoadedOnce)
            {
                SaveGame();
            }
        }

        private void OnApplicationQuit()
        {
            if (autoSaveOnPauseAndQuit && _hasLoadedOnce)
            {
                SaveGame();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void RegisterModule(ISaveableModule module)
        {
            if (module != null && !_registeredModules.Contains(module))
            {
                _registeredModules.Add(module);
            }
        }

        public void UnregisterModule(ISaveableModule module)
        {
            if (module != null)
            {
                _registeredModules.Remove(module);
            }
        }

        private void ResolveReferences()
        {
            if (inventoryManager == null)
            {
                inventoryManager = InventoryManager.Instance != null
                    ? InventoryManager.Instance
                    : FindAnyObjectByType<InventoryManager>();
            }

            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
        }

        private void HandleGridObjectPlaced(PlaceableObject placedObject, Vector2Int origin)
        {
            if (placedObject == null)
            {
                return;
            }

            CropPlot plot = placedObject.GetComponent<CropPlot>();
            if (plot != null && _hasLoadedOnce)
            {
                plot.WasDynamicallyPlaced = true;
            }
        }

        [ContextMenu("Save Game Now")]
        public void SaveGame()
        {
            ResolveReferences();

            DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
            long nowUnix = nowUtc.ToUnixTimeSeconds();

            GameSaveData data = new GameSaveData
            {
                saveVersion = 1,
                lastSaveTimeUtcUnix = nowUnix,
                lastSaveTimeIso = nowUtc.ToString("O"),
                inventory = inventoryManager != null ? inventoryManager.ExportSaveData() : new InventorySaveData(),
                cropPlots = new List<CropPlotSaveData>(),
                moduleEntries = new List<ModuleSaveEntry>()
            };

            IReadOnlyList<CropPlot> allPlots = CropPlot.AllPlots;
            for (int i = 0; i < allPlots.Count; i++)
            {
                CropPlot plot = allPlots[i];
                if (plot == null || (plot.Placeable != null && plot.Placeable.IsPreview))
                {
                    continue;
                }

                data.cropPlots.Add(plot.ExportSaveData());
            }

            for (int i = 0; i < _registeredModules.Count; i++)
            {
                ISaveableModule module = _registeredModules[i];
                if (module == null || string.IsNullOrEmpty(module.SaveModuleKey))
                {
                    continue;
                }

                data.moduleEntries.Add(new ModuleSaveEntry
                {
                    key = module.SaveModuleKey,
                    jsonPayload = module.ExportModuleJson()
                });
            }

            string json = JsonUtility.ToJson(data, true);
            WriteFileAtomically(SaveFilePath, json);

            LastSavedUtcUnix = nowUnix;
            _autoSaveTimer = 0f;
            OnGameSaved?.Invoke(data);
            Debug.Log($"[SaveSystem] Game tersimpan ({data.cropPlots.Count} petak lahan) ke: {SaveFilePath}");
        }

        [ContextMenu("Load Game Now")]
        public bool LoadGame()
        {
            ResolveReferences();
            _hasLoadedOnce = true;

            if (!File.Exists(SaveFilePath))
            {
                LastOfflineElapsedSeconds = 0.0;
                Debug.Log($"[SaveSystem] Belum ada file save di {SaveFilePath}. Memulai permainan baru.");
                return false;
            }

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
                if (data == null)
                {
                    Debug.LogWarning("[SaveSystem] File save kosong atau rusak.");
                    return false;
                }

                long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                LastOfflineElapsedSeconds = data.lastSaveTimeUtcUnix > 0
                    ? Math.Max(0.0, nowUnix - data.lastSaveTimeUtcUnix)
                    : 0.0;
                LastSavedUtcUnix = data.lastSaveTimeUtcUnix;

                if (inventoryManager != null && data.inventory != null)
                {
                    inventoryManager.ImportSaveData(data.inventory);
                }

                // Pulihkan LandExpansions terlebih dahulu agar tile zona terbuka siap menerima objek dinamis.
                RestoreSpecificModule(data.moduleEntries, "LandExpansions", LastOfflineElapsedSeconds);
                RestoreCropPlots(data.cropPlots, LastOfflineElapsedSeconds);
                RestoreModules(data.moduleEntries, LastOfflineElapsedSeconds, skipKey: "LandExpansions");

                OnGameLoaded?.Invoke(data, LastOfflineElapsedSeconds);
                Debug.Log($"[SaveSystem] Save dimuat! Offline progress: {LastOfflineElapsedSeconds:F0} detik ({data.cropPlots.Count} petak lahan dipulihkan).");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Gagal memuat file save: {ex.Message}");
                return false;
            }
        }

        [ContextMenu("Delete Save File")]
        public void DeleteSaveFile()
        {
            if (File.Exists(SaveFilePath))
            {
                File.Delete(SaveFilePath);
                Debug.Log($"[SaveSystem] File save dihapus: {SaveFilePath}");
            }
            else
            {
                Debug.Log("[SaveSystem] Tidak ada file save untuk dihapus.");
            }
        }

        [ContextMenu("Log Save File Path")]
        public void LogSaveFilePath()
        {
            Debug.Log($"[SaveSystem] Path file save: {SaveFilePath}");
        }

        private void RestoreCropPlots(List<CropPlotSaveData> savedPlots, double offlineElapsedSeconds)
        {
            if (savedPlots == null || savedPlots.Count == 0)
            {
                return;
            }

            Dictionary<string, CropPlot> existingById = new Dictionary<string, CropPlot>();
            Dictionary<Vector2Int, CropPlot> existingByGrid = new Dictionary<Vector2Int, CropPlot>();

            IReadOnlyList<CropPlot> scenePlots = CropPlot.AllPlots;
            for (int i = 0; i < scenePlots.Count; i++)
            {
                CropPlot plot = scenePlots[i];
                if (plot == null || (plot.Placeable != null && plot.Placeable.IsPreview))
                {
                    continue;
                }

                existingById[plot.PlotId] = plot;
                if (plot.Placeable != null && plot.Placeable.IsPlaced)
                {
                    existingByGrid[plot.Placeable.OriginGridPosition] = plot;
                }
            }

            for (int i = 0; i < savedPlots.Count; i++)
            {
                CropPlotSaveData entry = savedPlots[i];
                Vector2Int savedPos = new Vector2Int(entry.gridX, entry.gridY);
                CropPlot targetPlot = null;

                if (!string.IsNullOrEmpty(entry.plotId) && existingById.TryGetValue(entry.plotId, out CropPlot byId))
                {
                    targetPlot = byId;
                }
                else if (existingByGrid.TryGetValue(savedPos, out CropPlot byGrid))
                {
                    targetPlot = byGrid;
                }
                else if (entry.wasDynamicallyPlaced && cropPlotPrefab != null && gridManager != null)
                {
                    PlaceableObject spawnedObj = Instantiate(cropPlotPrefab);
                    if (gridManager.TryPlaceObject(spawnedObj, savedPos))
                    {
                        targetPlot = spawnedObj.GetComponent<CropPlot>();
                        if (targetPlot != null)
                        {
                            targetPlot.WasDynamicallyPlaced = true;
                        }
                    }
                    else
                    {
                        Destroy(spawnedObj.gameObject);
                    }
                }

                if (targetPlot != null)
                {
                    targetPlot.ImportSaveData(entry, offlineElapsedSeconds);
                }
            }
        }

        private void RestoreSpecificModule(List<ModuleSaveEntry> entries, string targetKey, double offlineElapsedSeconds)
        {
            if (entries == null || entries.Count == 0 || _registeredModules.Count == 0 || string.IsNullOrEmpty(targetKey))
            {
                return;
            }

            string payload = null;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].key == targetKey)
                {
                    payload = entries[i].jsonPayload;
                    break;
                }
            }

            if (payload == null)
            {
                return;
            }

            for (int i = 0; i < _registeredModules.Count; i++)
            {
                ISaveableModule module = _registeredModules[i];
                if (module != null && module.SaveModuleKey == targetKey)
                {
                    module.ImportModuleJson(payload, offlineElapsedSeconds);
                    break;
                }
            }
        }

        private void RestoreModules(List<ModuleSaveEntry> entries, double offlineElapsedSeconds, string skipKey = null)
        {
            if (entries == null || entries.Count == 0 || _registeredModules.Count == 0)
            {
                return;
            }

            Dictionary<string, string> payloadMap = new Dictionary<string, string>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                if (!string.IsNullOrEmpty(entries[i].key))
                {
                    payloadMap[entries[i].key] = entries[i].jsonPayload;
                }
            }

            for (int i = 0; i < _registeredModules.Count; i++)
            {
                ISaveableModule module = _registeredModules[i];
                if (module == null || (!string.IsNullOrEmpty(skipKey) && module.SaveModuleKey == skipKey))
                {
                    continue;
                }

                if (payloadMap.TryGetValue(module.SaveModuleKey, out string payload))
                {
                    module.ImportModuleJson(payload, offlineElapsedSeconds);
                }
            }
        }

        private void WriteFileAtomically(string path, string content)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, content);

            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(tempPath, path);
        }

        private void HandleDebugHotkeys()
        {
            if (!enableDebugHotkeys)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.f5Key.wasPressedThisFrame)
            {
                SaveGame();
            }
            else if (kb.f9Key.wasPressedThisFrame)
            {
                LoadGame();
            }
            else if (kb.f12Key.wasPressedThisFrame)
            {
                DeleteSaveFile();
            }
        }
    }
}
