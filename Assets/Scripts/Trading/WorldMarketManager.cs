using System;
using System.Collections.Generic;
using Aethervale.Civilization;
using Aethervale.Core;
using UnityEngine;

namespace Aethervale.Trading
{
    [Serializable]
    public class WorldExportQuote
    {
        public string itemId;
        public float currentMultiplier;
        public int unitPriceCoins;
        public bool isHotDemand;
    }

    [Serializable]
    public class WorldImportStock
    {
        public string itemId;
        public int importPriceCoins;
        public int remainingStock;
        public int maxStock;
        public int unlockCitadelLevel;
    }

    [Serializable]
    public class WorldMarketRuntimeState
    {
        public string worldId;
        public List<WorldExportQuote> exportQuotes = new List<WorldExportQuote>();
        public List<WorldImportStock> importStocks = new List<WorldImportStock>();
    }

    [Serializable]
    public class WorldMarketSaveData
    {
        public int cycleIndex;
        public double timeUntilNextRotationSeconds;
        public List<WorldMarketRuntimeState> worlds = new List<WorldMarketRuntimeState>();
    }

    /// <summary>
    /// Simulasi pasar 3 Dunia NPC (Pyrelia, Sylvanis, Frostheim) dengan harga ekspor
    /// supply-demand yang berotasi berkala serta stok impor material langka per siklus.
    /// Terintegrasi dengan SaveSystem untuk menghitung rotasi pasar selama offline.
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public class WorldMarketManager : MonoBehaviour, ISaveableModule
    {
        public static WorldMarketManager Instance { get; private set; }

        [Header("Market Rotation Settings")]
        [Tooltip("Jika <= 0, otomatis membaca starterConfig.marketRotationSeconds dari economy_data.json (14400d / 4 jam).")]
        [SerializeField] private double overrideRotationSeconds = 0.0;
        [SerializeField] private float nonDemandSellMultiplier = 0.9f;

        private readonly List<TradingWorldDefinition> _worldDefinitions = new List<TradingWorldDefinition>();
        private readonly Dictionary<string, WorldMarketRuntimeState> _runtimeByWorld = new Dictionary<string, WorldMarketRuntimeState>();

        private double _rotationDurationSeconds = 14400.0;
        private double _timeUntilNextRotation;
        private int _cycleIndex;

        public string SaveModuleKey => "WorldMarket";
        public int CycleIndex => _cycleIndex;
        public double TimeUntilNextRotationSeconds => _timeUntilNextRotation;
        public double RotationDurationSeconds => _rotationDurationSeconds;
        public IReadOnlyList<TradingWorldDefinition> WorldDefinitions => _worldDefinitions;

        public event Action OnMarketRotated;
        public event Action OnMarketUpdated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            InitializeWorlds();
        }

        private void Start()
        {
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.RegisterModule(this);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            AdvanceMarketClock(Time.unscaledDeltaTime);
        }

        private void InitializeWorlds()
        {
            _worldDefinitions.Clear();
            _runtimeByWorld.Clear();

            EconomyDatabase db = EconomyDatabase.Instance;
            if (db != null && db.IsLoaded)
            {
                if (overrideRotationSeconds > 0.0)
                {
                    _rotationDurationSeconds = overrideRotationSeconds;
                }
                else if (db.Root.starterConfig != null && db.Root.starterConfig.marketRotationSeconds > 0)
                {
                    _rotationDurationSeconds = db.Root.starterConfig.marketRotationSeconds;
                }

                if (db.Root.tradingWorlds != null)
                {
                    _worldDefinitions.AddRange(db.Root.tradingWorlds);
                }
            }

            RotateAllWorlds(incrementCycle: false);
            _timeUntilNextRotation = _rotationDurationSeconds;
        }

        public TradingWorldDefinition GetWorldDefinition(string worldId)
        {
            for (int i = 0; i < _worldDefinitions.Count; i++)
            {
                if (_worldDefinitions[i].id == worldId)
                {
                    return _worldDefinitions[i];
                }
            }

            return null;
        }

        public WorldMarketRuntimeState GetWorldState(string worldId)
        {
            return !string.IsNullOrEmpty(worldId) && _runtimeByWorld.TryGetValue(worldId, out WorldMarketRuntimeState state)
                ? state
                : null;
        }

        public bool IsWorldUnlocked(string worldId)
        {
            TradingWorldDefinition def = GetWorldDefinition(worldId);
            if (def == null)
            {
                return false;
            }

            int citadelLv = CivilizationManager.Instance != null ? CivilizationManager.Instance.CitadelLevel : 1;
            return citadelLv >= def.unlockCitadelLevel;
        }

        /// <summary>
        /// Mendapatkan harga jual per unit saat ini untuk item tertentu di dunia tujuan.
        /// Item yang sedang dicari dunia tersebut mendapat multiplier tinggi (1.35x - 2.0x).
        /// </summary>
        public int GetExportUnitPrice(string worldId, string itemId, out float multiplier, out bool isDemand)
        {
            multiplier = nonDemandSellMultiplier;
            isDemand = false;

            WorldMarketRuntimeState state = GetWorldState(worldId);
            if (state != null)
            {
                for (int i = 0; i < state.exportQuotes.Count; i++)
                {
                    WorldExportQuote q = state.exportQuotes[i];
                    if (q.itemId == itemId)
                    {
                        multiplier = q.currentMultiplier;
                        isDemand = true;
                        return q.unitPriceCoins;
                    }
                }
            }

            ItemDefinition itemDef = EconomyDatabase.Instance.GetItem(itemId);
            int basePrice = itemDef != null ? itemDef.basePrice : 10;
            return Mathf.Max(1, Mathf.RoundToInt(basePrice * nonDemandSellMultiplier));
        }

        public int CalculateCargoTotalValue(string worldId, IReadOnlyList<ItemAmount> cargo)
        {
            if (cargo == null)
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < cargo.Count; i++)
            {
                if (!string.IsNullOrEmpty(cargo[i].itemId) && cargo[i].quantity > 0)
                {
                    int unitPrice = GetExportUnitPrice(worldId, cargo[i].itemId, out float _, out bool _);
                    total += unitPrice * cargo[i].quantity;
                }
            }

            return total;
        }

        public bool CanBuyImport(string worldId, string itemId, int quantity, out string reason)
        {
            reason = string.Empty;
            if (quantity <= 0)
            {
                reason = "Jumlah beli tidak valid.";
                return false;
            }

            TradingWorldDefinition worldDef = GetWorldDefinition(worldId);
            if (worldDef == null)
            {
                reason = "Dunia tujuan tidak ditemukan.";
                return false;
            }

            int citadelLv = CivilizationManager.Instance != null ? CivilizationManager.Instance.CitadelLevel : 1;
            if (citadelLv < worldDef.unlockCitadelLevel)
            {
                reason = $"{worldDef.name} membutuhkan Citadel Lv {worldDef.unlockCitadelLevel}.";
                return false;
            }

            WorldImportStock stock = FindImportStock(worldId, itemId);
            if (stock == null)
            {
                reason = "Komoditas impor tidak tersedia di dunia ini.";
                return false;
            }

            if (citadelLv < stock.unlockCitadelLevel)
            {
                reason = $"Impor item ini membutuhkan Citadel Lv {stock.unlockCitadelLevel}.";
                return false;
            }

            if (stock.remainingStock < quantity)
            {
                reason = $"Stok pasar habis (sisa {stock.remainingStock}). Tunggu rotasi pasar.";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                int totalCost = stock.importPriceCoins * quantity;
                if (!inv.CanAffordCoins(totalCost))
                {
                    reason = $"Koin tidak cukup (butuh {totalCost}, punya {inv.Coins}).";
                    return false;
                }

                if (!inv.HasSpaceFor(itemId, quantity))
                {
                    reason = $"Gudang {inv.GetStorageType(itemId)} penuh.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Membeli material impor eksklusif dari dunia NPC langsung masuk ke Barn.
        /// </summary>
        public bool TryBuyImport(string worldId, string itemId, int quantity)
        {
            if (!CanBuyImport(worldId, itemId, quantity, out string reason))
            {
                Debug.LogWarning($"[WorldMarket] Gagal impor '{itemId}' dari '{worldId}': {reason}");
                return false;
            }

            WorldImportStock stock = FindImportStock(worldId, itemId);
            int totalCost = stock.importPriceCoins * quantity;
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.TrySpendCoins(totalCost))
                {
                    return false;
                }

                if (!inv.TryAddItem(itemId, quantity))
                {
                    inv.AddCoins(totalCost);
                    return false;
                }
            }

            stock.remainingStock -= quantity;
            OnMarketUpdated?.Invoke();
            Debug.Log($"[WorldMarket] Impor berhasil: +{quantity} {itemId} seharga {totalCost} Koin (sisa stok pasar: {stock.remainingStock}).");
            return true;
        }

        /// <summary>
        /// Memutar harga supply-demand dan menyegarkan stok impor semua dunia (juga bisa dipicu manual untuk tes).
        /// </summary>
        [ContextMenu("Force Rotate World Market")]
        public void ForceRotateMarket()
        {
            RotateAllWorlds(incrementCycle: true);
            _timeUntilNextRotation = _rotationDurationSeconds;
            OnMarketRotated?.Invoke();
            OnMarketUpdated?.Invoke();
            Debug.Log($"[WorldMarket] Harga pasar & stok impor 3 dunia dirotasi (Siklus #{_cycleIndex}).");
        }

        public void AdvanceMarketClock(double elapsedSeconds)
        {
            if (elapsedSeconds <= 0.0 || _rotationDurationSeconds <= 0.0)
            {
                return;
            }

            _timeUntilNextRotation -= elapsedSeconds;
            if (_timeUntilNextRotation <= 0.0)
            {
                int passedCycles = 1 + (int)(Math.Abs(_timeUntilNextRotation) / _rotationDurationSeconds);
                _cycleIndex += passedCycles;
                RotateAllWorlds(incrementCycle: false);
                _timeUntilNextRotation = _rotationDurationSeconds - (Math.Abs(_timeUntilNextRotation) % _rotationDurationSeconds);
                OnMarketRotated?.Invoke();
                OnMarketUpdated?.Invoke();
            }
        }

        private void RotateAllWorlds(bool incrementCycle)
        {
            if (incrementCycle)
            {
                _cycleIndex++;
            }

            EconomyDatabase db = EconomyDatabase.Instance;
            for (int w = 0; w < _worldDefinitions.Count; w++)
            {
                TradingWorldDefinition def = _worldDefinitions[w];
                WorldMarketRuntimeState state = new WorldMarketRuntimeState
                {
                    worldId = def.id
                };

                float bestMult = 0f;
                int hotIndex = -1;

                if (def.demandExports != null)
                {
                    for (int i = 0; i < def.demandExports.Length; i++)
                    {
                        WorldDemandExport exp = def.demandExports[i];
                        float mult = Mathf.Round(UnityEngine.Random.Range(exp.minMultiplier, exp.maxMultiplier) * 20f) / 20f;
                        ItemDefinition itemDef = db.GetItem(exp.itemId);
                        int basePrice = itemDef != null ? itemDef.basePrice : 10;
                        int finalPrice = Mathf.Max(1, Mathf.RoundToInt(basePrice * mult));

                        state.exportQuotes.Add(new WorldExportQuote
                        {
                            itemId = exp.itemId,
                            currentMultiplier = mult,
                            unitPriceCoins = finalPrice,
                            isHotDemand = false
                        });

                        if (mult > bestMult)
                        {
                            bestMult = mult;
                            hotIndex = state.exportQuotes.Count - 1;
                        }
                    }
                }

                if (hotIndex >= 0)
                {
                    state.exportQuotes[hotIndex].isHotDemand = true;
                }

                if (def.availableImports != null)
                {
                    for (int i = 0; i < def.availableImports.Length; i++)
                    {
                        WorldAvailableImport imp = def.availableImports[i];
                        state.importStocks.Add(new WorldImportStock
                        {
                            itemId = imp.itemId,
                            importPriceCoins = imp.importPriceCoins,
                            remainingStock = imp.stockPerCycle,
                            maxStock = imp.stockPerCycle,
                            unlockCitadelLevel = imp.unlockCitadelLevel
                        });
                    }
                }

                _runtimeByWorld[def.id] = state;
            }
        }

        private WorldImportStock FindImportStock(string worldId, string itemId)
        {
            WorldMarketRuntimeState state = GetWorldState(worldId);
            if (state == null)
            {
                return null;
            }

            for (int i = 0; i < state.importStocks.Count; i++)
            {
                if (state.importStocks[i].itemId == itemId)
                {
                    return state.importStocks[i];
                }
            }

            return null;
        }

        #region ISaveableModule

        public string ExportModuleJson()
        {
            WorldMarketSaveData data = new WorldMarketSaveData
            {
                cycleIndex = _cycleIndex,
                timeUntilNextRotationSeconds = _timeUntilNextRotation
            };

            foreach (KeyValuePair<string, WorldMarketRuntimeState> pair in _runtimeByWorld)
            {
                data.worlds.Add(pair.Value);
            }

            return JsonUtility.ToJson(data);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            WorldMarketSaveData data = JsonUtility.FromJson<WorldMarketSaveData>(json);
            if (data == null)
            {
                return;
            }

            _cycleIndex = Mathf.Max(0, data.cycleIndex);
            _timeUntilNextRotation = data.timeUntilNextRotationSeconds > 0.0
                ? data.timeUntilNextRotationSeconds
                : _rotationDurationSeconds;

            if (data.worlds != null && data.worlds.Count > 0)
            {
                _runtimeByWorld.Clear();
                for (int i = 0; i < data.worlds.Count; i++)
                {
                    if (!string.IsNullOrEmpty(data.worlds[i].worldId))
                    {
                        _runtimeByWorld[data.worlds[i].worldId] = data.worlds[i];
                    }
                }
            }

            if (offlineElapsedSeconds > 0.0)
            {
                AdvanceMarketClock(offlineElapsedSeconds);
            }

            OnMarketUpdated?.Invoke();
        }

        #endregion
    }
}
