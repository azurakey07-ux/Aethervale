using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aethervale.Core
{
    [Serializable]
    public class InventorySaveData
    {
        public int coins;
        public int gems;
        public int totalXp;
        public int siloCapacity;
        public int barnCapacity;
        public List<ItemAmount> items = new List<ItemAmount>();
    }

    /// <summary>
    /// Mengelola penyimpanan terpisah antara Silo (hasil panen mentah) dan Barn
    /// (produk ternak, olahan, ramuan, senjata, material upgrade), beserta koin, permata, dan XP.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class InventoryManager : MonoBehaviour
    {
        public static InventoryManager Instance { get; private set; }

        [Header("Default Fallback Capacities (Override oleh economy_data.json jika tersedia)")]
        [SerializeField] private int defaultSiloCapacity = 50;
        [SerializeField] private int defaultBarnCapacity = 60;
        [SerializeField] private int defaultStartingCoins = 200;
        [SerializeField] private int defaultStartingGems = 20;

        [Header("Debug Logging")]
        [SerializeField] private bool logTransactions = true;

        private readonly Dictionary<string, int> _itemCounts = new Dictionary<string, int>();
        private bool _initialized;

        public int SiloCapacity { get; private set; }
        public int BarnCapacity { get; private set; }
        public int SiloUsed { get; private set; }
        public int BarnUsed { get; private set; }
        public int SiloFreeSpace => Mathf.Max(0, SiloCapacity - SiloUsed);
        public int BarnFreeSpace => Mathf.Max(0, BarnCapacity - BarnUsed);

        public int Coins { get; private set; }
        public int Gems { get; private set; }
        public int TotalXp { get; private set; }

        public event Action<string, int, int> OnItemChanged;
        public event Action<StorageType, int, int> OnStorageUpdated;
        public event Action<StorageType> OnStorageFull;
        public event Action<int> OnCoinsChanged;
        public event Action<int> OnGemsChanged;
        public event Action<int, int> OnXpChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            ResetToStarterState();
        }

        /// <summary>
        /// Mengisi ulang kapasitas dan item awal sesuai starterConfig pada economy_data.json.
        /// </summary>
        public void ResetToStarterState()
        {
            _itemCounts.Clear();
            SiloUsed = 0;
            BarnUsed = 0;
            TotalXp = 0;

            EconomyDatabase db = EconomyDatabase.Instance;
            StarterConfigData starter = db != null && db.IsLoaded ? db.Root.starterConfig : null;

            SiloCapacity = starter != null && starter.startingSiloCapacity > 0
                ? starter.startingSiloCapacity
                : defaultSiloCapacity;
            BarnCapacity = starter != null && starter.startingBarnCapacity > 0
                ? starter.startingBarnCapacity
                : defaultBarnCapacity;
            Coins = starter != null ? starter.startingCoins : defaultStartingCoins;
            Gems = starter != null ? starter.startingGems : defaultStartingGems;

            if (starter != null && starter.starterItems != null)
            {
                for (int i = 0; i < starter.starterItems.Length; i++)
                {
                    ItemAmount entry = starter.starterItems[i];
                    if (!string.IsNullOrEmpty(entry.itemId) && entry.quantity > 0)
                    {
                        TryAddItem(entry.itemId, entry.quantity, silent: true);
                    }
                }
            }

            NotifyAllListeners();
        }

        #region Storage Queries & Capacity Management

        public StorageType GetStorageType(string itemId)
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            return db != null && db.IsLoaded ? db.GetStorageType(itemId) : StorageType.Barn;
        }

        public int GetCapacity(StorageType storage)
        {
            return storage == StorageType.Silo ? SiloCapacity : BarnCapacity;
        }

        public int GetUsedSpace(StorageType storage)
        {
            return storage == StorageType.Silo ? SiloUsed : BarnUsed;
        }

        public int GetFreeSpace(StorageType storage)
        {
            return Mathf.Max(0, GetCapacity(storage) - GetUsedSpace(storage));
        }

        public bool HasSpaceFor(StorageType storage, int quantity)
        {
            if (quantity <= 0)
            {
                return true;
            }

            return GetFreeSpace(storage) >= quantity;
        }

        public bool HasSpaceFor(string itemId, int quantity)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                return false;
            }

            return HasSpaceFor(GetStorageType(itemId), quantity);
        }

        /// <summary>
        /// Mengecek apakah Silo dan Barn cukup untuk menerima seluruh paket item sekaligus.
        /// </summary>
        public bool HasSpaceForBatch(IReadOnlyList<ItemAmount> items)
        {
            if (items == null || items.Count == 0)
            {
                return true;
            }

            int neededSilo = 0;
            int neededBarn = 0;

            for (int i = 0; i < items.Count; i++)
            {
                if (string.IsNullOrEmpty(items[i].itemId) || items[i].quantity <= 0)
                {
                    continue;
                }

                if (GetStorageType(items[i].itemId) == StorageType.Silo)
                {
                    neededSilo += items[i].quantity;
                }
                else
                {
                    neededBarn += items[i].quantity;
                }
            }

            return SiloFreeSpace >= neededSilo && BarnFreeSpace >= neededBarn;
        }

        /// <summary>
        /// Menambah kapasitas maksimal Silo atau Barn.
        /// </summary>
        public void ExpandCapacity(StorageType storage, int additionalSlots)
        {
            if (additionalSlots <= 0)
            {
                return;
            }

            if (storage == StorageType.Silo)
            {
                SiloCapacity += additionalSlots;
                OnStorageUpdated?.Invoke(StorageType.Silo, SiloUsed, SiloCapacity);
            }
            else
            {
                BarnCapacity += additionalSlots;
                OnStorageUpdated?.Invoke(StorageType.Barn, BarnUsed, BarnCapacity);
            }

            if (logTransactions)
            {
                Debug.Log($"[Inventory] Kapasitas {storage} bertambah +{additionalSlots} -> {GetUsedSpace(storage)}/{GetCapacity(storage)}");
            }
        }

        /// <summary>
        /// Upgrade kapasitas Silo atau Barn dengan validasi koin dan material Barn secara atomik.
        /// </summary>
        public bool TryUpgradeCapacity(StorageType storage, int additionalSlots, int coinCost, IReadOnlyList<ItemAmount> materialCosts = null)
        {
            if (additionalSlots <= 0 || !CanAffordCoins(coinCost))
            {
                return false;
            }

            if (materialCosts != null && !HasItems(materialCosts))
            {
                return false;
            }

            if (coinCost > 0 && !TrySpendCoins(coinCost))
            {
                return false;
            }

            if (materialCosts != null && materialCosts.Count > 0 && !TryConsumeItems(materialCosts))
            {
                AddCoins(coinCost);
                return false;
            }

            ExpandCapacity(storage, additionalSlots);
            return true;
        }

        #endregion

        #region Item Operations

        public int GetItemCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return 0;
            }

            return _itemCounts.TryGetValue(itemId, out int count) ? count : 0;
        }

        public bool HasItem(string itemId, int quantity)
        {
            return quantity >= 0 && GetItemCount(itemId) >= quantity;
        }

        public bool HasItems(IReadOnlyList<ItemAmount> requiredItems)
        {
            if (requiredItems == null || requiredItems.Count == 0)
            {
                return true;
            }

            // Agregasi kebutuhan jika ada itemId duplikat di daftar.
            Dictionary<string, int> totals = new Dictionary<string, int>();
            for (int i = 0; i < requiredItems.Count; i++)
            {
                ItemAmount req = requiredItems[i];
                if (string.IsNullOrEmpty(req.itemId) || req.quantity <= 0)
                {
                    continue;
                }

                if (totals.TryGetValue(req.itemId, out int existing))
                {
                    totals[req.itemId] = existing + req.quantity;
                }
                else
                {
                    totals[req.itemId] = req.quantity;
                }
            }

            foreach (KeyValuePair<string, int> pair in totals)
            {
                if (!HasItem(pair.Key, pair.Value))
                {
                    return false;
                }
            }

            return true;
        }

        public bool TryAddItem(string itemId, int quantity)
        {
            return TryAddItem(itemId, quantity, silent: false);
        }

        private bool TryAddItem(string itemId, int quantity, bool silent)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                return false;
            }

            StorageType storage = GetStorageType(itemId);
            if (!HasSpaceFor(storage, quantity))
            {
                if (!silent)
                {
                    OnStorageFull?.Invoke(storage);
                    if (logTransactions)
                    {
                        Debug.LogWarning($"[Inventory] {storage} penuh ({GetUsedSpace(storage)}/{GetCapacity(storage)}). Gagal menambah {quantity}x {itemId}.");
                    }
                }

                return false;
            }

            int current = GetItemCount(itemId);
            int next = current + quantity;
            _itemCounts[itemId] = next;

            if (storage == StorageType.Silo)
            {
                SiloUsed += quantity;
            }
            else
            {
                BarnUsed += quantity;
            }

            if (!silent)
            {
                OnItemChanged?.Invoke(itemId, next, quantity);
                OnStorageUpdated?.Invoke(storage, GetUsedSpace(storage), GetCapacity(storage));
                if (logTransactions)
                {
                    Debug.Log($"[Inventory] +{quantity} {itemId} -> Total: {next} ({storage}: {GetUsedSpace(storage)}/{GetCapacity(storage)})");
                }
            }

            return true;
        }

        public bool TryConsumeItem(string itemId, int quantity)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                return false;
            }

            if (!HasItem(itemId, quantity))
            {
                return false;
            }

            int next = _itemCounts[itemId] - quantity;
            if (next <= 0)
            {
                _itemCounts.Remove(itemId);
                next = 0;
            }
            else
            {
                _itemCounts[itemId] = next;
            }

            StorageType storage = GetStorageType(itemId);
            if (storage == StorageType.Silo)
            {
                SiloUsed = Mathf.Max(0, SiloUsed - quantity);
            }
            else
            {
                BarnUsed = Mathf.Max(0, BarnUsed - quantity);
            }

            OnItemChanged?.Invoke(itemId, next, -quantity);
            OnStorageUpdated?.Invoke(storage, GetUsedSpace(storage), GetCapacity(storage));
            return true;
        }

        /// <summary>
        /// Mengurangi banyak item sekaligus secara atomik (validasi penuh sebelum memotong).
        /// </summary>
        public bool TryConsumeItems(IReadOnlyList<ItemAmount> requiredItems)
        {
            if (requiredItems == null || requiredItems.Count == 0)
            {
                return true;
            }

            if (!HasItems(requiredItems))
            {
                return false;
            }

            for (int i = 0; i < requiredItems.Count; i++)
            {
                ItemAmount req = requiredItems[i];
                if (!string.IsNullOrEmpty(req.itemId) && req.quantity > 0)
                {
                    TryConsumeItem(req.itemId, req.quantity);
                }
            }

            return true;
        }

        public IReadOnlyDictionary<string, int> GetAllItemsSnapshot()
        {
            return _itemCounts;
        }

        #endregion

        #region Currencies & XP

        public bool CanAffordCoins(int amount) => amount >= 0 && Coins >= amount;

        public bool TrySpendCoins(int amount)
        {
            if (amount < 0 || Coins < amount)
            {
                return false;
            }

            if (amount == 0)
            {
                return true;
            }

            Coins -= amount;
            OnCoinsChanged?.Invoke(Coins);
            return true;
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Coins += amount;
            OnCoinsChanged?.Invoke(Coins);
        }

        public bool CanAffordGems(int amount) => amount >= 0 && Gems >= amount;

        public bool TrySpendGems(int amount)
        {
            if (amount < 0 || Gems < amount)
            {
                return false;
            }

            if (amount == 0)
            {
                return true;
            }

            Gems -= amount;
            OnGemsChanged?.Invoke(Gems);
            return true;
        }

        public void AddGems(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Gems += amount;
            OnGemsChanged?.Invoke(Gems);
        }

        public void AddXp(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            TotalXp += amount;
            OnXpChanged?.Invoke(TotalXp, amount);
        }

        #endregion

        #region Save / Load Serialization

        public InventorySaveData ExportSaveData()
        {
            InventorySaveData data = new InventorySaveData
            {
                coins = Coins,
                gems = Gems,
                totalXp = TotalXp,
                siloCapacity = SiloCapacity,
                barnCapacity = BarnCapacity,
                items = new List<ItemAmount>(_itemCounts.Count)
            };

            foreach (KeyValuePair<string, int> pair in _itemCounts)
            {
                if (pair.Value > 0)
                {
                    data.items.Add(new ItemAmount(pair.Key, pair.Value));
                }
            }

            return data;
        }

        public void ImportSaveData(InventorySaveData data)
        {
            if (data == null)
            {
                ResetToStarterState();
                return;
            }

            _initialized = true;
            _itemCounts.Clear();
            SiloUsed = 0;
            BarnUsed = 0;

            SiloCapacity = Mathf.Max(1, data.siloCapacity > 0 ? data.siloCapacity : defaultSiloCapacity);
            BarnCapacity = Mathf.Max(1, data.barnCapacity > 0 ? data.barnCapacity : defaultBarnCapacity);
            Coins = Mathf.Max(0, data.coins);
            Gems = Mathf.Max(0, data.gems);
            TotalXp = Mathf.Max(0, data.totalXp);

            if (data.items != null)
            {
                for (int i = 0; i < data.items.Count; i++)
                {
                    ItemAmount entry = data.items[i];
                    if (string.IsNullOrEmpty(entry.itemId) || entry.quantity <= 0)
                    {
                        continue;
                    }

                    _itemCounts[entry.itemId] = entry.quantity;
                    if (GetStorageType(entry.itemId) == StorageType.Silo)
                    {
                        SiloUsed += entry.quantity;
                    }
                    else
                    {
                        BarnUsed += entry.quantity;
                    }
                }
            }

            NotifyAllListeners();
        }

        private void NotifyAllListeners()
        {
            OnStorageUpdated?.Invoke(StorageType.Silo, SiloUsed, SiloCapacity);
            OnStorageUpdated?.Invoke(StorageType.Barn, BarnUsed, BarnCapacity);
            OnCoinsChanged?.Invoke(Coins);
            OnGemsChanged?.Invoke(Gems);
            OnXpChanged?.Invoke(TotalXp, 0);
        }

        #endregion
    }
}
