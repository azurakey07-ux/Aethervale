using System;
using System.Collections.Generic;
using UnityEngine;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Grid;

namespace Aethervale.Trading
{
    public enum TradeChannelType
    {
        LandCaravan = 0,
        MaritimeCog = 1,
        AstralPortal = 2
    }

    public enum TaxPolicyTier
    {
        Low = 0,    // 5%
        Normal = 1, // 12%
        High = 2    // 22%
    }

    [Serializable]
    public class CommodityMarketState
    {
        public string itemId;
        public float supplyIndex = 100f; // 20 = sangat langka, 100 = seimbang, 200 = oversupply
        public float lastMultiplier = 1f;
        public float trendDeltaPct;
        public int totalSoldVolume;
        public int totalBoughtVolume;
    }

    [Serializable]
    public class EconomicShockEvent
    {
        public string id;
        public string title;
        public string description;
        public string affectedCategory; // "crop", "food", "ore", "weapon", "armor", "material", "all"
        public float priceMultiplier = 1f;
    }

    [Serializable]
    public class FiscalLedgerSnapshot
    {
        public int citizenTaxIncome;
        public int tradeTariffIncome;
        public int guildBankBonusIncome;
        public int armyWagesExpense;
        public int wallMaintenanceExpense;
        public int netCashflow;
        public int estimatedMoraleDelta;
    }

    [Serializable]
    internal class RealWorldEconomySaveData
    {
        public int taxPolicy;
        public float importTariffRate;
        public int tradeChannel;
        public int activeShockIndex;
        public int fiscalCycleCount;
        public int cumulativeTariffIncome;
        public int lifetimeTradeRevenue;
        public List<CommodityMarketState> commodities = new List<CommodityMarketState>();
    }

    /// <summary>
    /// Fase 3: Mesin Ekonomi Dunia Nyata Aethervale 2.0.
    /// - Harga semua komoditas bergerak secara riil berdasarkan Supply-Demand, 4 Musim, dan Event Pasar.
    /// - Mendukung jual-beli bebas komoditas apa pun + 3 kanal logistik (Kafilah Darat, Kapal Niaga, Astral Portal).
    /// - Mengelola Kas Kerajaan (Pajak Warga, Bea Masuk, Bonus Bank Guild, Gaji Pasukan, Perawatan Tembok) + Save/Load penuh.
    /// </summary>
    public sealed class RealWorldEconomyEngine : MonoBehaviour, ISaveableModule
    {
        public static RealWorldEconomyEngine Instance { get; private set; }

        [Header("Simulation Settings")]
        [SerializeField] private float fiscalCycleSeconds = 60f;
        [SerializeField] private float supplyMeanReversionPerCycle = 10f;

        private readonly Dictionary<string, CommodityMarketState> _statesByItem = new Dictionary<string, CommodityMarketState>();
        private readonly List<CommodityMarketState> _orderedStates = new List<CommodityMarketState>();

        private TaxPolicyTier _taxPolicy = TaxPolicyTier.Normal;
        private float _importTariffRate = 0.10f; // 0%, 10%, 25%
        private TradeChannelType _activeChannel = TradeChannelType.LandCaravan;
        private int _activeShockIndex = 0;
        private int _fiscalCycleCount = 0;
        private int _pendingTariffRevenue = 0;
        private int _lifetimeTradeRevenue = 0;
        private float _fiscalTimer = 0f;

        private static readonly EconomicShockEvent[] ShockCatalog =
        {
            new EconomicShockEvent
            {
                id = "shock_balanced",
                title = "Stabilitas Jalur Dagang Lembah",
                description = "Harga regional stabil di seluruh pasar darat, pelabuhan, dan portal.",
                affectedCategory = "none",
                priceMultiplier = 1.0f
            },
            new EconomicShockEvent
            {
                id = "shock_drought",
                title = "Kemarau Kerajaan Tetangga",
                description = "Permintaan gandum, roti & hasil panen melonjak +45% di bursa regional!",
                affectedCategory = "crop",
                priceMultiplier = 1.45f
            },
            new EconomicShockEvent
            {
                id = "shock_border_war",
                title = "Mobilisasi Perang Perbatasan",
                description = "Ksatria asing memborong bijih logam, senjata & zirah (+50% harga jual!).",
                affectedCategory = "metal",
                priceMultiplier = 1.50f
            },
            new EconomicShockEvent
            {
                id = "shock_spice_fleet",
                title = "Armada Kapal Niaga Tiba di Teluk",
                description = "Pasokan kayu & bahan olahan melimpah — harga beli/impor lebih hemat (-18%).",
                affectedCategory = "material",
                priceMultiplier = 0.82f
            },
            new EconomicShockEvent
            {
                id = "shock_festival",
                title = "Festival Panen & Serikat Pedagang",
                description = "Semua komoditas olahan & barang mewah naik +22% di seluruh bursa.",
                affectedCategory = "crafted",
                priceMultiplier = 1.22f
            }
        };

        public string SaveModuleKey => "RealWorldEconomy";
        public TaxPolicyTier CurrentTaxPolicy => _taxPolicy;
        public float ImportTariffRate => _importTariffRate;
        public TradeChannelType ActiveChannel => _activeChannel;
        public EconomicShockEvent ActiveShock => ShockCatalog[Mathf.Clamp(_activeShockIndex, 0, ShockCatalog.Length - 1)];
        public float SecondsUntilNextFiscalTick => Mathf.Max(0f, fiscalCycleSeconds - _fiscalTimer);
        public int LifetimeTradeRevenue => _lifetimeTradeRevenue;
        public IReadOnlyList<CommodityMarketState> Commodities => _orderedStates;

        public event Action OnEconomyUpdated;
        public event Action<TradeChannelType, string, int, bool> OnTradeExecuted; // channel, itemId, qty, isSell
        public event Action<FiscalLedgerSnapshot> OnFiscalCycleSettled;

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
            EnsureInitializedFromDatabase();
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.RegisterModule(this);
            }
            if (AethervaleWorldState.Instance != null)
            {
                AethervaleWorldState.Instance.OnSeasonChanged += HandleSeasonChanged;
            }
        }

        private void OnDestroy()
        {
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.UnregisterModule(this);
            }
            if (AethervaleWorldState.Instance != null)
            {
                AethervaleWorldState.Instance.OnSeasonChanged -= HandleSeasonChanged;
            }
        }

        private void Update()
        {
            if (_orderedStates.Count == 0)
            {
                EnsureInitializedFromDatabase();
            }

            _fiscalTimer += Time.deltaTime;
            if (_fiscalTimer >= fiscalCycleSeconds)
            {
                _fiscalTimer -= fiscalCycleSeconds;
                RunFiscalAndMarketCycle();
            }
        }

        private void HandleSeasonChanged(WorldSeason _)
        {
            RecalculateAllMultipliers();
            OnEconomyUpdated?.Invoke();
        }

        public void EnsureInitializedFromDatabase()
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            if (db == null || !db.IsLoaded || db.Root == null || db.Root.items == null) return;

            for (int i = 0; i < db.Root.items.Length; i++)
            {
                ItemDefinition item = db.Root.items[i];
                if (item == null || string.IsNullOrEmpty(item.id)) continue;
                if (!_statesByItem.ContainsKey(item.id))
                {
                    CommodityMarketState st = new CommodityMarketState
                    {
                        itemId = item.id,
                        supplyIndex = 100f,
                        lastMultiplier = 1f,
                        trendDeltaPct = 0f
                    };
                    _statesByItem[item.id] = st;
                    _orderedStates.Add(st);
                }
            }
            RecalculateAllMultipliers();
        }

        public void SetTaxPolicy(TaxPolicyTier tier)
        {
            _taxPolicy = tier;
            OnEconomyUpdated?.Invoke();
        }

        public void SetImportTariff(float rate)
        {
            _importTariffRate = Mathf.Clamp(rate, 0f, 0.35f);
            OnEconomyUpdated?.Invoke();
        }

        public void SetTradeChannel(TradeChannelType channel)
        {
            _activeChannel = channel;
            OnEconomyUpdated?.Invoke();
        }

        public float GetChannelFeeRate(TradeChannelType channel)
        {
            switch (channel)
            {
                case TradeChannelType.MaritimeCog:
                    return HasBuiltStructure("bld_stone_dock") ? 0.02f : 0.06f;
                case TradeChannelType.AstralPortal:
                    return 0.16f;
                case TradeChannelType.LandCaravan:
                default:
                    return 0.05f;
            }
        }

        public float GetChannelBonusMultiplier(TradeChannelType channel)
        {
            if (channel == TradeChannelType.MaritimeCog && HasBuiltStructure("bld_stone_dock"))
            {
                return 1.12f; // Bonus kapasitas & rute pelabuhan batu!
            }
            if (channel == TradeChannelType.AstralPortal)
            {
                return 1.18f; // Pasar antar-dunia bayar premium, tapi biaya mana portal lebih tinggi
            }
            return 1.0f;
        }

        public CommodityMarketState GetCommodityState(string itemId)
        {
            EnsureInitializedFromDatabase();
            return !string.IsNullOrEmpty(itemId) && _statesByItem.TryGetValue(itemId, out CommodityMarketState st) ? st : null;
        }

        public float ComputeMarketMultiplier(ItemDefinition item, CommodityMarketState state)
        {
            if (item == null || state == null) return 1f;

            // Kurva Supply-Demand: supply 20 -> 2.10x, supply 100 -> 1.00x, supply 200 -> 0.52x
            float supplyFactor = Mathf.Clamp(100f / Mathf.Max(22f, state.supplyIndex), 0.50f, 2.15f);
            float seasonFactor = GetSeasonItemMultiplier(item);
            float shockFactor = GetShockItemMultiplier(item);
            return Mathf.Clamp(supplyFactor * seasonFactor * shockFactor, 0.45f, 2.50f);
        }

        public int GetSellUnitPrice(string itemId)
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            ItemDefinition item = db != null ? db.GetItem(itemId) : null;
            CommodityMarketState st = GetCommodityState(itemId);
            if (item == null || st == null) return 1;

            float mult = ComputeMarketMultiplier(item, st);
            float channelNet = GetChannelBonusMultiplier(_activeChannel) * (1f - GetChannelFeeRate(_activeChannel));
            return Mathf.Max(1, Mathf.RoundToInt(item.basePrice * mult * channelNet));
        }

        public int GetBuyUnitPrice(string itemId)
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            ItemDefinition item = db != null ? db.GetItem(itemId) : null;
            CommodityMarketState st = GetCommodityState(itemId);
            if (item == null || st == null) return 2;

            float mult = ComputeMarketMultiplier(item, st);
            float spreadAndTariff = 1.18f + _importTariffRate;
            return Mathf.Max(2, Mathf.RoundToInt(item.basePrice * mult * spreadAndTariff));
        }

        public bool TrySellCommodity(string itemId, int quantity, out int netCoinsEarned, out string feedback)
        {
            netCoinsEarned = 0;
            feedback = string.Empty;
            if (quantity <= 0)
            {
                feedback = "Jumlah jual harus lebih dari 0.";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            EconomyDatabase db = EconomyDatabase.Instance;
            if (inv == null || db == null)
            {
                feedback = "Sistem gudang belum siap.";
                return false;
            }

            ItemDefinition item = db.GetItem(itemId);
            CommodityMarketState st = GetCommodityState(itemId);
            if (item == null || st == null)
            {
                feedback = "Komoditas tidak ditemukan di bursa.";
                return false;
            }

            int owned = inv.GetItemCount(itemId);
            int actualQty = Mathf.Min(quantity, owned);
            if (actualQty <= 0)
            {
                feedback = $"Stok {item.name} kosong di gudang.";
                return false;
            }

            float prevMult = st.lastMultiplier;
            int unitPrice = GetSellUnitPrice(itemId);
            if (!inv.TryConsumeItem(itemId, actualQty))
            {
                feedback = $"Gagal mengambil {item.name} dari gudang.";
                return false;
            }

            netCoinsEarned = unitPrice * actualQty;
            inv.AddCoins(netCoinsEarned);
            _lifetimeTradeRevenue += netCoinsEarned;

            // Hukum Supply-Demand: menjual banyak barang menambah pasokan pasar -> harga perlahan turun
            st.supplyIndex = Mathf.Clamp(st.supplyIndex + actualQty * 3.8f, 20f, 200f);
            st.totalSoldVolume += actualQty;
            UpdateCommodityTrend(item, st, prevMult);

            feedback = $"Terjual {actualQty}× {item.name} via {GetChannelLabel(_activeChannel)} (+{netCoinsEarned} Koin)";
            OnTradeExecuted?.Invoke(_activeChannel, itemId, actualQty, true);
            OnEconomyUpdated?.Invoke();
            return true;
        }

        public bool TryBuyCommodity(string itemId, int quantity, out int totalCoinsSpent, out string feedback)
        {
            totalCoinsSpent = 0;
            feedback = string.Empty;
            if (quantity <= 0)
            {
                feedback = "Jumlah beli harus lebih dari 0.";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            EconomyDatabase db = EconomyDatabase.Instance;
            if (inv == null || db == null)
            {
                feedback = "Sistem gudang belum siap.";
                return false;
            }

            ItemDefinition item = db.GetItem(itemId);
            CommodityMarketState st = GetCommodityState(itemId);
            if (item == null || st == null)
            {
                feedback = "Komoditas tidak tersedia di bursa.";
                return false;
            }

            if (!inv.HasSpaceFor(itemId, quantity))
            {
                feedback = $"Gudang ({item.ParsedStorageType}) penuh! Upgrade kapasitas dulu.";
                return false;
            }

            int unitPrice = GetBuyUnitPrice(itemId);
            totalCoinsSpent = unitPrice * quantity;
            if (!inv.CanAffordCoins(totalCoinsSpent))
            {
                feedback = $"Koin tidak cukup (butuh {totalCoinsSpent} Koin untuk {quantity}× {item.name}).";
                return false;
            }

            float prevMult = st.lastMultiplier;
            if (!inv.TrySpendCoins(totalCoinsSpent))
            {
                feedback = "Transaksi koin gagal.";
                return false;
            }

            inv.TryAddItem(itemId, quantity);
            int tariffCut = Mathf.RoundToInt(totalCoinsSpent * _importTariffRate * 0.65f);
            _pendingTariffRevenue += tariffCut;

            // Hukum Supply-Demand: membeli dari bursa menyedot pasokan -> harga naik
            st.supplyIndex = Mathf.Clamp(st.supplyIndex - quantity * 4.5f, 20f, 200f);
            st.totalBoughtVolume += quantity;
            UpdateCommodityTrend(item, st, prevMult);

            feedback = $"Dibeli {quantity}× {item.name} (-{totalCoinsSpent} Koin | Bea masuk +{tariffCut} Koin)";
            OnTradeExecuted?.Invoke(_activeChannel, itemId, quantity, false);
            OnEconomyUpdated?.Invoke();
            return true;
        }

        public FiscalLedgerSnapshot EstimateCurrentFiscalLedger()
        {
            CivilizationManager civ = CivilizationManager.Instance;
            ModularWallBuilder walls = ModularWallBuilder.Instance;

            int pop = civ != null ? Mathf.Max(6, civ.MaxPopulation) : 8;
            int armyPop = civ != null ? civ.ArmyPopulationUsed : 0;
            int wallSegs = walls != null ? walls.BuiltSegmentCount : 0;

            float taxRateMult;
            int moraleDelta;
            switch (_taxPolicy)
            {
                case TaxPolicyTier.Low:
                    taxRateMult = 1.6f;
                    moraleDelta = +8;
                    break;
                case TaxPolicyTier.High:
                    taxRateMult = 4.2f;
                    moraleDelta = -10;
                    break;
                case TaxPolicyTier.Normal:
                default:
                    taxRateMult = 2.8f;
                    moraleDelta = +2;
                    break;
            }

            int taxIncome = Mathf.RoundToInt(pop * taxRateMult);
            int tariffIncome = _pendingTariffRevenue;
            int bankBonus = HasBuiltStructure("bld_guild_bank") ? Mathf.RoundToInt((taxIncome + tariffIncome) * 0.20f) + 25 : 0;
            int armyExpense = armyPop * 2;
            int wallExpense = wallSegs * 1;
            int net = taxIncome + tariffIncome + bankBonus - armyExpense - wallExpense;

            return new FiscalLedgerSnapshot
            {
                citizenTaxIncome = taxIncome,
                tradeTariffIncome = tariffIncome,
                guildBankBonusIncome = bankBonus,
                armyWagesExpense = armyExpense,
                wallMaintenanceExpense = wallExpense,
                netCashflow = net,
                estimatedMoraleDelta = moraleDelta
            };
        }

        public void RunFiscalAndMarketCycle()
        {
            _fiscalCycleCount++;
            FiscalLedgerSnapshot ledger = EstimateCurrentFiscalLedger();
            _pendingTariffRevenue = 0;

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (ledger.netCashflow > 0)
                {
                    inv.AddCoins(ledger.netCashflow);
                }
                else if (ledger.netCashflow < 0)
                {
                    int deficit = Mathf.Min(inv.Coins, -ledger.netCashflow);
                    if (deficit > 0) inv.TrySpendCoins(deficit);
                }
            }

            // Kembalikan pasokan perlahan ke keseimbangan 100 + rotasi event ekonomi setiap 3 siklus
            EconomyDatabase db = EconomyDatabase.Instance;
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                CommodityMarketState st = _orderedStates[i];
                float prev = st.lastMultiplier;
                st.supplyIndex = Mathf.MoveTowards(st.supplyIndex, 100f, supplyMeanReversionPerCycle);
                ItemDefinition item = db != null ? db.GetItem(st.itemId) : null;
                if (item != null) UpdateCommodityTrend(item, st, prev);
            }

            if (_fiscalCycleCount % 3 == 0)
            {
                _activeShockIndex = (_activeShockIndex + 1 + UnityEngine.Random.Range(0, ShockCatalog.Length - 1)) % ShockCatalog.Length;
                RecalculateAllMultipliers();
            }

            OnFiscalCycleSettled?.Invoke(ledger);
            OnEconomyUpdated?.Invoke();
        }

        public static string GetSupplyStatusLabel(float supplyIndex)
        {
            if (supplyIndex <= 62f) return "<color=#B83228><b>Sangat Langka</b></color>";
            if (supplyIndex <= 85f) return "<color=#C77812><b>Langka</b></color>";
            if (supplyIndex >= 145f) return "<color=#1D5B8C><b>Melimpah</b></color>";
            return "<color=#1F7A28><b>Seimbang</b></color>";
        }

        public static string GetChannelLabel(TradeChannelType channel)
        {
            switch (channel)
            {
                case TradeChannelType.MaritimeCog: return "Kapal Niaga";
                case TradeChannelType.AstralPortal: return "Astral Portal";
                case TradeChannelType.LandCaravan:
                default: return "Kafilah Darat";
            }
        }

        private float GetSeasonItemMultiplier(ItemDefinition item)
        {
            WorldSeason season = AethervaleWorldState.Instance != null
                ? AethervaleWorldState.Instance.CurrentSeason
                : WorldSeason.Spring;

            string cat = (item.category ?? string.Empty).ToLowerInvariant();
            string id = (item.id ?? string.Empty).ToLowerInvariant();
            bool isFood = cat.Contains("crop") || cat.Contains("food") || id.Contains("wheat") || id.Contains("bread") || id.Contains("berry");
            bool isFuel = id.Contains("wood") || id.Contains("timber") || id.Contains("coal");

            switch (season)
            {
                case WorldSeason.Winter:
                    if (isFood) return 1.55f;
                    if (isFuel) return 1.40f;
                    return 1.05f;
                case WorldSeason.Autumn:
                    return isFood ? 0.94f : 1.15f;
                case WorldSeason.Summer:
                    return isFood ? 0.88f : 1.08f;
                case WorldSeason.Spring:
                default:
                    return 1.0f;
            }
        }

        private float GetShockItemMultiplier(ItemDefinition item)
        {
            EconomicShockEvent ev = ActiveShock;
            if (ev == null || ev.affectedCategory == "none") return 1f;

            string cat = (item.category ?? string.Empty).ToLowerInvariant();
            string id = (item.id ?? string.Empty).ToLowerInvariant();

            if (ev.affectedCategory == "crop" && (cat.Contains("crop") || cat.Contains("food") || id.Contains("wheat") || id.Contains("bread")))
                return ev.priceMultiplier;
            if (ev.affectedCategory == "metal" && (cat.Contains("ore") || cat.Contains("weapon") || cat.Contains("armor") || id.Contains("iron") || id.Contains("sword") || id.Contains("shield")))
                return ev.priceMultiplier;
            if (ev.affectedCategory == "material" && (cat.Contains("material") || id.Contains("wood") || id.Contains("stone") || id.Contains("ore")))
                return ev.priceMultiplier;
            if (ev.affectedCategory == "crafted" && (cat.Contains("craft") || cat.Contains("potion") || cat.Contains("weapon") || cat.Contains("armor") || cat.Contains("food")))
                return ev.priceMultiplier;

            return 1f;
        }

        private void RecalculateAllMultipliers()
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            if (db == null) return;
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                CommodityMarketState st = _orderedStates[i];
                ItemDefinition item = db.GetItem(st.itemId);
                if (item == null) continue;
                UpdateCommodityTrend(item, st, st.lastMultiplier);
            }
        }

        private void UpdateCommodityTrend(ItemDefinition item, CommodityMarketState st, float previousMultiplier)
        {
            float nextMult = ComputeMarketMultiplier(item, st);
            float basePrev = Mathf.Max(0.1f, previousMultiplier);
            st.trendDeltaPct = ((nextMult - basePrev) / basePrev) * 100f;
            st.lastMultiplier = nextMult;
        }

        private static bool HasBuiltStructure(string objectId)
        {
            PlaceableObject[] all = FindObjectsByType<PlaceableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && !all[i].IsPreview && all[i].ObjectId == objectId)
                {
                    return true;
                }
            }
            return false;
        }

        #region ISaveableModule

        public string ExportModuleJson()
        {
            RealWorldEconomySaveData data = new RealWorldEconomySaveData
            {
                taxPolicy = (int)_taxPolicy,
                importTariffRate = _importTariffRate,
                tradeChannel = (int)_activeChannel,
                activeShockIndex = _activeShockIndex,
                fiscalCycleCount = _fiscalCycleCount,
                cumulativeTariffIncome = _pendingTariffRevenue,
                lifetimeTradeRevenue = _lifetimeTradeRevenue
            };
            data.commodities.AddRange(_orderedStates);
            return JsonUtility.ToJson(data);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json)) return;
            RealWorldEconomySaveData data = JsonUtility.FromJson<RealWorldEconomySaveData>(json);
            if (data == null) return;

            EnsureInitializedFromDatabase();
            _taxPolicy = (TaxPolicyTier)Mathf.Clamp(data.taxPolicy, 0, 2);
            _importTariffRate = Mathf.Clamp(data.importTariffRate, 0f, 0.35f);
            _activeChannel = (TradeChannelType)Mathf.Clamp(data.tradeChannel, 0, 2);
            _activeShockIndex = Mathf.Clamp(data.activeShockIndex, 0, ShockCatalog.Length - 1);
            _fiscalCycleCount = Mathf.Max(0, data.fiscalCycleCount);
            _pendingTariffRevenue = Mathf.Max(0, data.cumulativeTariffIncome);
            _lifetimeTradeRevenue = Mathf.Max(0, data.lifetimeTradeRevenue);

            if (data.commodities != null)
            {
                for (int i = 0; i < data.commodities.Count; i++)
                {
                    CommodityMarketState saved = data.commodities[i];
                    if (saved == null || string.IsNullOrEmpty(saved.itemId)) continue;
                    if (_statesByItem.TryGetValue(saved.itemId, out CommodityMarketState live))
                    {
                        live.supplyIndex = Mathf.Clamp(saved.supplyIndex, 20f, 200f);
                        live.totalSoldVolume = saved.totalSoldVolume;
                        live.totalBoughtVolume = saved.totalBoughtVolume;
                    }
                }
            }

            RecalculateAllMultipliers();
            OnEconomyUpdated?.Invoke();
        }

        #endregion
    }
}
