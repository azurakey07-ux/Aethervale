using System;
using System.Collections.Generic;
using Aethervale.Army;
using Aethervale.Core;
using Aethervale.Grid;
using Aethervale.UI;
using Aethervale.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aethervale.Production
{
    [Serializable]
    public class SmithingBlueprint
    {
        public string id;
        public string displayName;
        public string outputItemId;
        public bool isArmor;
        public int bonusCombatPower;
        public int coinCost;
        public float craftSeconds;
        public int xpReward;
        public ItemAmount[] requiredOres;
    }

    [Serializable]
    public class EquippedGearEntry
    {
        public string itemId;
        public int equippedCount;
    }

    [Serializable]
    public class MiningSmithingSaveData
    {
        public string activeForgeBlueprintId;
        public float forgeRemainingSeconds;
        public float forgeTotalSeconds;
        public float passiveMineTimer;
        public List<EquippedGearEntry> equippedGear = new List<EquippedGearEntry>();
    }

    /// <summary>
    /// Komponen Node Bijih & Kristal 3D Interaktif di dalam dan sekitar Gua Tambang:
    /// Klik langsung dengan mouse untuk menambang 5 jenis material tambang (Copper, Iron, Silver, Gold, Mythril)!
    /// </summary>
    public class ClickableOreVein : MonoBehaviour
    {
        [SerializeField] private string oreItemId = "item_copper_ore";
        [SerializeField] private string oreDisplayName = "Copper Ore";
        [SerializeField] private int minYield = 1;
        [SerializeField] private int maxYield = 2;
        [SerializeField] private float respawnSeconds = 20f;
        [SerializeField] private Color sparkColor = new Color(1f, 0.72f, 0.32f, 1f);

        private Vector3 _initialScale = Vector3.one;
        private float _respawnTimer;
        private bool _isDepleted;

        public string OreItemId => oreItemId;
        public string OreDisplayName => oreDisplayName;
        public bool IsDepleted => _isDepleted;
        public float RespawnRemaining => _respawnTimer;

        public void ConfigureVein(string itemId, string displayName, int minAmt, int maxAmt, float respawnSec, Color spark)
        {
            oreItemId = itemId;
            oreDisplayName = displayName;
            minYield = minAmt;
            maxYield = maxAmt;
            respawnSeconds = respawnSec;
            sparkColor = spark;
        }

        private void Awake()
        {
            _initialScale = transform.localScale;
            if (_initialScale.sqrMagnitude < 0.001f) _initialScale = Vector3.one;
        }

        private void Update()
        {
            if (!_isDepleted)
            {
                return;
            }

            _respawnTimer -= Time.deltaTime;
            if (_respawnTimer <= 0f)
            {
                _isDepleted = false;
                transform.localScale = _initialScale;
                WorldFeedbackManager.Punch(transform, 0.20f, 0.30f);
                WorldFeedbackManager.SpawnSparkles(transform.position + Vector3.up * 0.5f, sparkColor, 6);
            }
        }

        public bool TryMineNode()
        {
            if (_isDepleted)
            {
                UIManager.Instance?.ShowToast($"Urat {oreDisplayName} sedang beregenerasi ({Mathf.CeilToInt(_respawnTimer)}d)...", 1.6f);
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv == null)
            {
                return false;
            }

            int amount = UnityEngine.Random.Range(minYield, maxYield + 1);
            if (!inv.HasSpaceFor(oreItemId, amount))
            {
                ProceduralSfxManager.Play(SfxType.Error, 0.75f);
                WorldFeedbackManager.SpawnPopup(transform.position + Vector3.up * 1.2f, "Barn Penuh! [I]", new Color(1f, 0.45f, 0.40f));
                UIManager.Instance?.ShowToast("Barn penuh! Jual barang di Gudang [I] atau upgrade Barn di [C].", 2.6f);
                return false;
            }

            inv.TryAddItem(oreItemId, amount);
            ItemDefinition def = EconomyDatabase.Instance.GetItem(oreItemId);
            int xp = (def != null ? def.xpOnCollect : 6) * amount;
            inv.AddXp(xp);
            MiningAndSmithingManager.NotifyOreMined(oreItemId, amount);

            ProceduralSfxManager.Play(SfxType.CraftStart, 0.95f);
            WorldFeedbackManager.Punch(transform, 0.25f, 0.28f);
            WorldFeedbackManager.SpawnSparkles(transform.position + Vector3.up * 0.65f, sparkColor, 14);
            WorldFeedbackManager.SpawnPopup(transform.position + Vector3.up * 1.35f, $"+{amount} {oreDisplayName}  +{xp} XP", sparkColor);

            _isDepleted = true;
            _respawnTimer = respawnSeconds;
            transform.localScale = _initialScale * 0.32f;
            UIManager.Instance?.RefreshTopHud();
            return true;
        }
    }

    /// <summary>
    /// Mengelola 2 sistem baru yang terintegrasi penuh:
    /// 1. Sistem Penambangan 5 Material (Copper, Iron, Silver, Gold, Mythril) — baik klik langsung di Gua Kristal,
    ///    Ekspedisi Tambang Cepat di UI, maupun produksi otomatis dari bangunan Miner's Shaft (2x2) & Deep Quarry (4x3).
    /// 2. Sistem Penempaan Senjata & Armor (5 Senjata + 5 Armor) + Pemasangan ke Garnisun Pasukan (+Combat Power!).
    /// </summary>
    public class MiningAndSmithingManager : MonoBehaviour, ISaveableModule
    {
        public static MiningAndSmithingManager Instance { get; private set; }

        public string SaveModuleKey => "MiningAndSmithing";

        public const string MineShaftBuildingId = "bld_mine_shaft";
        public const string DeepQuarryBuildingId = "bld_deep_quarry";
        public const string OreSmelterBuildingId = "bld_ore_smelter";
        public const string ArmorSmithyBuildingId = "bld_armor_smithy";

        public static readonly string[] FiveMiningOreIds =
        {
            "item_copper_ore",
            "item_iron_ore",
            "item_silver_ore",
            "item_gold_ore",
            "item_mythril_ore"
        };

        public static event Action<string, int> OnOreMined;
        public static event Action<SmithingBlueprint> OnGearForged;

        public static void NotifyOreMined(string oreItemId, int amount)
        {
            if (amount > 0 && !string.IsNullOrEmpty(oreItemId))
            {
                OnOreMined?.Invoke(oreItemId, amount);
            }
        }

        private readonly List<SmithingBlueprint> _blueprints = new List<SmithingBlueprint>();
        private readonly Dictionary<string, int> _equippedCounts = new Dictionary<string, int>();

        private string _activeBlueprintId = string.Empty;
        private float _forgeRemainingSeconds;
        private float _forgeTotalSeconds;
        private float _passiveMineTimer;
        private float _passiveSanctuaryTimer;
        private float _manualMineCooldown;

        private Vector2 _mouseDownPos;
        private bool _trackingClick;

        public IReadOnlyList<SmithingBlueprint> Blueprints => _blueprints;
        public bool IsForging => !string.IsNullOrEmpty(_activeBlueprintId) && _forgeRemainingSeconds > 0f;
        public string ActiveBlueprintId => _activeBlueprintId;
        public float ForgeRemainingSeconds => _forgeRemainingSeconds;
        public float ForgeProgress => (!IsForging || _forgeTotalSeconds <= 0.01f) ? 0f : Mathf.Clamp01(1f - (_forgeRemainingSeconds / _forgeTotalSeconds));
        public float ManualMineCooldown => _manualMineCooldown;
        public float PassiveMineProgress => Mathf.Clamp01(_passiveMineTimer / 22f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            InitSmithingCatalog();
        }

        private void Start()
        {
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.RegisterModule(this);
            }

            RecalculateArmoryPower();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_manualMineCooldown > 0f)
            {
                _manualMineCooldown = Mathf.Max(0f, _manualMineCooldown - dt);
            }

            TickActiveForging(dt);
            TickPassiveMiningStructures(dt);
            HandleDirectCaveOreClick();
        }

        private void InitSmithingCatalog()
        {
            _blueprints.Clear();

            // 5 SENJATA TEMPAAN (Menggunakan 5 Material Tambang)
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_copper_sword", displayName = "Copper Shortsword", outputItemId = "item_copper_sword",
                isArmor = false, bonusCombatPower = 8, coinCost = 20, craftSeconds = 18f, xpReward = 14,
                requiredOres = new[] { new ItemAmount("item_copper_ore", 2) }
            });
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_iron_blade", displayName = "Runic Iron Broadsword", outputItemId = "item_runic_blade",
                isArmor = false, bonusCombatPower = 16, coinCost = 35, craftSeconds = 28f, xpReward = 24,
                requiredOres = new[] { new ItemAmount("item_iron_ore", 2), new ItemAmount("item_copper_ore", 1) }
            });
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_silver_lance", displayName = "Silver Knight Lance", outputItemId = "item_silver_lance",
                isArmor = false, bonusCombatPower = 28, coinCost = 65, craftSeconds = 40f, xpReward = 35,
                requiredOres = new[] { new ItemAmount("item_silver_ore", 2), new ItemAmount("item_iron_ore", 2) }
            });
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_gold_greatsword", displayName = "Golden Royal Greatsword", outputItemId = "item_gold_greatsword",
                isArmor = false, bonusCombatPower = 45, coinCost = 110, craftSeconds = 55f, xpReward = 55,
                requiredOres = new[] { new ItemAmount("item_gold_ore", 3), new ItemAmount("item_silver_ore", 2) }
            });
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_mythril_warblade", displayName = "Mythril Astral Warblade", outputItemId = "item_mythril_warblade",
                isArmor = false, bonusCombatPower = 75, coinCost = 180, craftSeconds = 75f, xpReward = 95,
                requiredOres = new[] { new ItemAmount("item_mythril_ore", 3), new ItemAmount("item_gold_ore", 2) }
            });

            // 5 ZIRAH & ARMOR TEMPAAN (Menggunakan 5 Material Tambang)
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_copper_armor", displayName = "Copper Buckler & Helm", outputItemId = "item_copper_armor",
                isArmor = true, bonusCombatPower = 10, coinCost = 25, craftSeconds = 20f, xpReward = 16,
                requiredOres = new[] { new ItemAmount("item_copper_ore", 2) }
            });
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_iron_chainmail", displayName = "Iron Chainmail Hauberk", outputItemId = "item_iron_chainmail",
                isArmor = true, bonusCombatPower = 22, coinCost = 45, craftSeconds = 32f, xpReward = 28,
                requiredOres = new[] { new ItemAmount("item_iron_ore", 3), new ItemAmount("item_copper_ore", 1) }
            });
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_silver_cuirass", displayName = "Silver Templar Cuirass", outputItemId = "item_silver_cuirass",
                isArmor = true, bonusCombatPower = 36, coinCost = 80, craftSeconds = 45f, xpReward = 42,
                requiredOres = new[] { new ItemAmount("item_silver_ore", 3), new ItemAmount("item_iron_ore", 2) }
            });
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_gold_plate", displayName = "Golden Paladin Plate", outputItemId = "item_gold_plate",
                isArmor = true, bonusCombatPower = 55, coinCost = 130, craftSeconds = 60f, xpReward = 65,
                requiredOres = new[] { new ItemAmount("item_gold_ore", 3), new ItemAmount("item_silver_ore", 2) }
            });
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_mythril_aegis", displayName = "Mythril Dragonscale Aegis", outputItemId = "item_mythril_aegis",
                isArmor = true, bonusCombatPower = 88, coinCost = 210, craftSeconds = 85f, xpReward = 110,
                requiredOres = new[] { new ItemAmount("item_mythril_ore", 4), new ItemAmount("item_gold_ore", 2) }
            });

            // KUNCI RUNE GERBANG RERUNTUHAN (Misi 5: Gabungan 5 Material Tambang + Drop Makhluk Fantasi)
            _blueprints.Add(new SmithingBlueprint
            {
                id = "smith_runic_key", displayName = "Runic Key (Segel Reruntuhan)", outputItemId = "item_runic_key",
                isArmor = false, bonusCombatPower = 25, coinCost = 120, craftSeconds = 30f, xpReward = 120,
                requiredOres = new[]
                {
                    new ItemAmount("item_copper_ore", 1),
                    new ItemAmount("item_iron_ore", 1),
                    new ItemAmount("item_silver_ore", 1),
                    new ItemAmount("item_gold_ore", 1),
                    new ItemAmount("item_mythril_ore", 1),
                    new ItemAmount("item_gryphon_feather", 1),
                    new ItemAmount("item_runic_moss", 1)
                }
            });
        }

        public void CountPlacedIndustryBuildings(out int mineShafts, out int deepQuarries, out int smelters, out int armorSmithies)
        {
            mineShafts = 0;
            deepQuarries = 0;
            smelters = 0;
            armorSmithies = 0;

            PlaceableObject[] all = FindObjectsByType<PlaceableObject>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].IsPreview) continue;
                switch (all[i].ObjectId)
                {
                    case "bld_mine_shaft": mineShafts++; break;
                    case "bld_deep_quarry": deepQuarries++; break;
                    case "bld_ore_smelter": smelters++; break;
                    case "bld_armor_smithy": armorSmithies++; break;
                }
            }
        }

        public int CountPlacedMiningBuildings(string objectId)
        {
            if (string.IsNullOrEmpty(objectId)) return 0;
            int count = 0;
            PlaceableObject[] all = FindObjectsByType<PlaceableObject>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && !all[i].IsPreview && all[i].ObjectId == objectId)
                {
                    count++;
                }
            }

            return count;
        }

        public bool CanForge(SmithingBlueprint bp, out string failReason)
        {
            return CanStartForging(bp, out failReason);
        }

        public bool TryStartForging(string blueprintId, out string failReason)
        {
            SmithingBlueprint bp = GetBlueprint(blueprintId);
            if (!CanStartForging(bp, out failReason))
            {
                return false;
            }

            return TryStartForging(blueprintId);
        }

        public bool TryEquipToGarrison(string outputItemId)
        {
            for (int i = 0; i < _blueprints.Count; i++)
            {
                if (_blueprints[i].outputItemId == outputItemId)
                {
                    return TryEquipToGarrison(_blueprints[i]);
                }
            }

            return false;
        }

        public float GetForgeSpeedMultiplier()
        {
            CountPlacedIndustryBuildings(out _, out _, out int smelters, out int smithies);
            int archives = CountPlacedMiningBuildings("bld_scholars_relic_archive");
            float furnaceBonus = Aethervale.UI.KingdomQuestAndHudWidget.FurnaceUpgradeUnlocked ? 0.20f : 0f;
            float baseMult = 1f + smelters * 0.25f + smithies * 0.40f + furnaceBonus + archives * 0.15f;
            return baseMult * ProductionBuilding.GlobalWorkerSpeedMultiplier;
        }

        public bool TryQuickExcavateCave(out string resultMsg)
        {
            resultMsg = string.Empty;
            if (_manualMineCooldown > 0.05f)
            {
                resultMsg = $"Tim penambang sedang bersiap ({Mathf.CeilToInt(_manualMineCooldown)}d).";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return false;

            CountPlacedIndustryBuildings(out int shafts, out int quarries, out _, out _);
            int maxTier = (quarries > 0 || Aethervale.UI.KingdomQuestAndHudWidget.FurnaceUpgradeUnlocked) ? 5 : (shafts > 0 ? 4 : 3);
            int roll = UnityEngine.Random.Range(0, maxTier);
            string oreId = FiveMiningOreIds[Mathf.Clamp(roll, 0, FiveMiningOreIds.Length - 1)];
            int qty = (roll <= 1) ? 2 : 1;

            if (!inv.HasSpaceFor(oreId, qty))
            {
                resultMsg = "Barn penuh! Kosongkan ruang di Gudang [I].";
                return false;
            }

            inv.TryAddItem(oreId, qty);
            ItemDefinition def = EconomyDatabase.Instance.GetItem(oreId);
            string oreName = def != null ? def.name : oreId;
            int xp = (def != null ? def.xpOnCollect : 6) * qty;
            inv.AddXp(xp);
            NotifyOreMined(oreId, qty);

            _manualMineCooldown = Mathf.Max(2.5f, 6.0f - (shafts + quarries) * 0.8f);
            ProceduralSfxManager.Play(SfxType.CraftStart, 0.9f);
            resultMsg = $"Berhasil menambang +{qty} {oreName} (+{xp} XP) ke Barn!";
            return true;
        }

        private void TickPassiveMiningStructures(float dt)
        {
            if (dt <= 0f) return;
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return;

            if (Aethervale.UI.KingdomQuestAndHudWidget.SanctuaryPassiveDropsUnlocked)
            {
                int sanctuaries = CountPlacedMiningBuildings("bld_aether_beast_sanctuary");
                if (sanctuaries > 0)
                {
                    _passiveSanctuaryTimer += dt;
                    if (_passiveSanctuaryTimer >= 30f)
                    {
                        _passiveSanctuaryTimer = 0f;
                        for (int s = 0; s < sanctuaries; s++)
                        {
                            string dropId = UnityEngine.Random.value < 0.5f ? "item_gryphon_feather" : "item_runic_moss";
                            if (inv.HasSpaceFor(dropId, 1))
                            {
                                inv.TryAddItem(dropId, 1);
                            }
                        }
                    }
                }
            }

            _passiveMineTimer += dt;
            if (_passiveMineTimer < 22f) return;
            _passiveMineTimer = 0f;

            CountPlacedIndustryBuildings(out int shafts, out int quarries, out _, out _);
            for (int i = 0; i < shafts; i++)
            {
                string[] shaftPool = { "item_copper_ore", "item_iron_ore", "item_silver_ore" };
                string ore = shaftPool[UnityEngine.Random.Range(0, shaftPool.Length)];
                if (inv.HasSpaceFor(ore, 1))
                {
                    inv.TryAddItem(ore, 1);
                    NotifyOreMined(ore, 1);
                }
            }

            for (int i = 0; i < quarries; i++)
            {
                string[] quarryPool = { "item_iron_ore", "item_silver_ore", "item_gold_ore", "item_mythril_ore" };
                string ore = quarryPool[UnityEngine.Random.Range(0, quarryPool.Length)];
                if (inv.HasSpaceFor(ore, 1))
                {
                    inv.TryAddItem(ore, 1);
                    NotifyOreMined(ore, 1);
                }
            }
        }

        public bool CanStartForging(SmithingBlueprint bp, out string failReason)
        {
            failReason = string.Empty;
            if (bp == null) return false;
            if (IsForging)
            {
                failReason = "Tungku sedang menempa pesanan lain.";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return false;

            if (!inv.CanAffordCoins(bp.coinCost))
            {
                failReason = $"Butuh {bp.coinCost} Koin";
                return false;
            }

            if (!inv.HasItems(bp.requiredOres))
            {
                failReason = "Bijih tambang di Barn belum cukup";
                return false;
            }

            if (!inv.HasSpaceFor(bp.outputItemId, 1))
            {
                failReason = "Kapasitas Barn penuh";
                return false;
            }

            return true;
        }

        public bool TryStartForging(string blueprintId)
        {
            SmithingBlueprint bp = GetBlueprint(blueprintId);
            if (!CanStartForging(bp, out string reason))
            {
                UIManager.Instance?.ShowToast(reason, 2.2f);
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            inv.TrySpendCoins(bp.coinCost);
            inv.TryConsumeItems(bp.requiredOres);

            float speedMult = GetForgeSpeedMultiplier();
            _activeBlueprintId = bp.id;
            _forgeTotalSeconds = Mathf.Max(3f, bp.craftSeconds / speedMult);
            _forgeRemainingSeconds = _forgeTotalSeconds;

            ProceduralSfxManager.Play(SfxType.CraftStart);
            UIManager.Instance?.ShowToast($"Menempa {bp.displayName} ({Mathf.CeilToInt(_forgeTotalSeconds)}d)!");
            UIManager.Instance?.RefreshTopHud();
            return true;
        }

        private void TickActiveForging(float dt)
        {
            if (!IsForging || dt <= 0f) return;

            _forgeRemainingSeconds -= dt;
            if (_forgeRemainingSeconds > 0f) return;

            SmithingBlueprint bp = GetBlueprint(_activeBlueprintId);
            _activeBlueprintId = string.Empty;
            _forgeRemainingSeconds = 0f;

            if (bp != null && InventoryManager.Instance != null)
            {
                InventoryManager.Instance.TryAddItem(bp.outputItemId, 1);
                InventoryManager.Instance.AddXp(bp.xpReward);
                OnGearForged?.Invoke(bp);
                ProceduralSfxManager.Play(SfxType.UpgradeFanfare, 0.9f);
                UIManager.Instance?.ShowToast($"Tempaan Selesai: +1 {bp.displayName} (+{bp.xpReward} XP) masuk ke Barn!");
                UIManager.Instance?.RefreshTopHud();
            }
        }

        public bool TryEquipToGarrison(SmithingBlueprint bp)
        {
            if (bp == null || InventoryManager.Instance == null) return false;
            if (!InventoryManager.Instance.TryConsumeItem(bp.outputItemId, 1))
            {
                return false;
            }

            _equippedCounts.TryGetValue(bp.outputItemId, out int cur);
            _equippedCounts[bp.outputItemId] = cur + 1;
            RecalculateArmoryPower();

            ProceduralSfxManager.Play(SfxType.UpgradeFanfare, 0.85f);
            UIManager.Instance?.ShowToast($"{bp.displayName} dipasang ke Garnisun! (+{bp.bonusCombatPower} Combat Power)");
            UIManager.Instance?.RefreshTopHud();
            return true;
        }

        public int GetEquippedCount(string itemId)
        {
            return _equippedCounts.TryGetValue(itemId, out int c) ? c : 0;
        }

        public int GetTotalEquippedPower()
        {
            int total = 0;
            for (int i = 0; i < _blueprints.Count; i++)
            {
                SmithingBlueprint bp = _blueprints[i];
                if (_equippedCounts.TryGetValue(bp.outputItemId, out int count) && count > 0)
                {
                    total += bp.bonusCombatPower * count;
                }
            }

            return total;
        }

        private void RecalculateArmoryPower()
        {
            BarracksBuilding.ArmoryBonusCombatPower = GetTotalEquippedPower();
        }

        public SmithingBlueprint GetBlueprint(string id)
        {
            for (int i = 0; i < _blueprints.Count; i++)
            {
                if (_blueprints[i].id == id) return _blueprints[i];
            }

            return null;
        }

        private void HandleDirectCaveOreClick()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            GridManager gm = FindAnyObjectByType<GridManager>();
            if (gm != null && gm.IsPlacing) return;

            Vector2 mp = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                _trackingClick = EventSystem.current == null || !UIInputGuard.IsPointerOverUI(mp);
                _mouseDownPos = mp;
            }
            else if (_trackingClick && mouse.leftButton.wasReleasedThisFrame)
            {
                _trackingClick = false;
                if (Vector2.Distance(_mouseDownPos, mp) > 14f) return;

                Camera cam = Camera.main;
                if (cam == null) return;
                Ray ray = cam.ScreenPointToRay(mp);
                if (Physics.Raycast(ray, out RaycastHit hit, 300f))
                {
                    ClickableOreVein vein = hit.collider.GetComponentInParent<ClickableOreVein>();
                    if (vein != null)
                    {
                        vein.TryMineNode();
                    }
                }
            }
        }

        public string ExportModuleJson()
        {
            MiningSmithingSaveData data = new MiningSmithingSaveData
            {
                activeForgeBlueprintId = _activeBlueprintId,
                forgeRemainingSeconds = _forgeRemainingSeconds,
                forgeTotalSeconds = _forgeTotalSeconds,
                passiveMineTimer = _passiveMineTimer
            };

            foreach (KeyValuePair<string, int> kv in _equippedCounts)
            {
                if (kv.Value > 0)
                {
                    data.equippedGear.Add(new EquippedGearEntry { itemId = kv.Key, equippedCount = kv.Value });
                }
            }

            return JsonUtility.ToJson(data);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json)) return;
            MiningSmithingSaveData data = JsonUtility.FromJson<MiningSmithingSaveData>(json);
            if (data == null) return;

            _activeBlueprintId = data.activeForgeBlueprintId ?? string.Empty;
            _forgeTotalSeconds = Mathf.Max(0f, data.forgeTotalSeconds);
            _forgeRemainingSeconds = Mathf.Max(0f, data.forgeRemainingSeconds - (float)offlineElapsedSeconds);
            _passiveMineTimer = Mathf.Max(0f, data.passiveMineTimer);

            _equippedCounts.Clear();
            if (data.equippedGear != null)
            {
                for (int i = 0; i < data.equippedGear.Count; i++)
                {
                    EquippedGearEntry e = data.equippedGear[i];
                    if (!string.IsNullOrEmpty(e.itemId) && e.equippedCount > 0)
                    {
                        _equippedCounts[e.itemId] = e.equippedCount;
                    }
                }
            }

            if (!string.IsNullOrEmpty(_activeBlueprintId) && _forgeRemainingSeconds <= 0f)
            {
                SmithingBlueprint bp = GetBlueprint(_activeBlueprintId);
                _activeBlueprintId = string.Empty;
                if (bp != null && InventoryManager.Instance != null)
                {
                    InventoryManager.Instance.TryAddItem(bp.outputItemId, 1);
                    InventoryManager.Instance.AddXp(bp.xpReward);
                }
            }

            RecalculateArmoryPower();
        }
    }
}
