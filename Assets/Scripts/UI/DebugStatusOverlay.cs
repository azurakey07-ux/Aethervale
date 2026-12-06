using System.Collections.Generic;
using System.Text;
using Aethervale.Army;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Farming;
using Aethervale.Grid;
using Aethervale.Production;
using UnityEngine;

namespace Aethervale.UI
{
    /// <summary>
    /// Overlay status & kontrol sementara untuk menguji Modul 2, 3, 4, 5, dan 6 di Play Mode
    /// sebelum HUD Canvas mobile lengkap dirakit pada Modul 7.
    /// Area panel didaftarkan ke UIInputGuard agar klik tombol tidak tembus ke dunia 3D.
    /// </summary>
    public class DebugStatusOverlay : MonoBehaviour
    {
        private const int TopBarRectKey = 1001;
        private const int ProductionPanelRectKey = 1002;
        private const int RightPanelRectKey = 1003;

        private enum RightPanelTab
        {
            None = 0,
            Civilization = 1,
            ArmyAndExpedition = 2
        }

        [SerializeField] private bool showOverlay = true;

        private RightPanelTab _activeRightPanel = RightPanelTab.None;
        private Vector2 _rightScrollPos;

        private GUIStyle _boxStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _textStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _buttonStyle;

        private void OnEnable()
        {
            BarracksBuilding.OnBarracksClicked += HandleBarracksClicked;
        }

        private void OnDisable()
        {
            BarracksBuilding.OnBarracksClicked -= HandleBarracksClicked;
            UIInputGuard.UnregisterBlockingGuiRect(TopBarRectKey);
            UIInputGuard.UnregisterBlockingGuiRect(ProductionPanelRectKey);
            UIInputGuard.UnregisterBlockingGuiRect(RightPanelRectKey);
        }

        private void HandleBarracksClicked(BarracksBuilding _)
        {
            _activeRightPanel = RightPanelTab.ArmyAndExpedition;
        }

        private void EnsureStyles()
        {
            if (_boxStyle != null)
            {
                return;
            }

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 8, 8)
            };

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                richText = true
            };
            _titleStyle.normal.textColor = new Color(1f, 0.92f, 0.55f, 1f);

            _textStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                richText = true
            };
            _textStyle.normal.textColor = Color.white;

            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                richText = true,
                wordWrap = true
            };
            _smallStyle.normal.textColor = new Color(0.9f, 0.95f, 1f, 1f);

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
        }

        private void OnGUI()
        {
            if (!showOverlay)
            {
                UIInputGuard.UnregisterBlockingGuiRect(TopBarRectKey);
                UIInputGuard.UnregisterBlockingGuiRect(ProductionPanelRectKey);
                UIInputGuard.UnregisterBlockingGuiRect(RightPanelRectKey);
                return;
            }

            EnsureStyles();
            DrawTopStatusBar();
            DrawSelectedProductionPanel();
            DrawRightPanel();
        }

        private void DrawTopStatusBar()
        {
            InventoryManager inv = InventoryManager.Instance;
            CivilizationManager civ = CivilizationManager.Instance;
            BarracksBuilding barracks = BarracksBuilding.Instance;
            SaveSystem save = SaveSystem.Instance;
            GridManager grid = FindAnyObjectByType<GridManager>();

            string coinsText = inv != null ? inv.Coins.ToString() : "-";
            string gemsText = inv != null ? inv.Gems.ToString() : "-";
            string xpText = inv != null ? inv.TotalXp.ToString() : "-";
            string siloText = inv != null ? $"{inv.SiloUsed}/{inv.SiloCapacity}" : "-";
            string barnText = inv != null ? $"{inv.BarnUsed}/{inv.BarnCapacity}" : "-";
            string citadelText = civ != null ? $"Lv {civ.CitadelLevel}" : "Lv 1";
            string popText = civ != null ? $"{civ.UsedPopulation}/{civ.MaxPopulation}" : "-";
            string powerText = barracks != null ? $"{barracks.GetAvailableCombatPower()}/{barracks.GetTotalCombatPower()}" : "-";

            CropDefinition selectedCrop = EconomyDatabase.Instance.GetCrop(CropPlot.SelectedCropId);
            string seedLabel = selectedCrop != null
                ? $"{selectedCrop.name} ({selectedCrop.seedCostCoins}K, {selectedCrop.growTimeSeconds}d)"
                : CropPlot.SelectedCropId;

            int growingCount = 0;
            int readyCount = 0;
            double shortestRemaining = double.MaxValue;
            var plots = CropPlot.AllPlots;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i] == null)
                {
                    continue;
                }

                if (plots[i].State == CropPlotState.Growing)
                {
                    growingCount++;
                    if (plots[i].RemainingSeconds < shortestRemaining)
                    {
                        shortestRemaining = plots[i].RemainingSeconds;
                    }
                }
                else if (plots[i].State == CropPlotState.ReadyToHarvest)
                {
                    readyCount++;
                }
            }

            string maxPlotCap = civ != null ? $"/{civ.MaxCropPlots}" : string.Empty;
            string farmStatus = $"Petak: {plots.Count}{maxPlotCap} | Tumbuh: {growingCount}" +
                                (growingCount > 0 ? $" ({Mathf.CeilToInt((float)shortestRemaining)}d)" : "") +
                                $" | Siap: {readyCount}";

            string modeStatus = (grid != null && grid.IsPlacing)
                ? "<color=#7CFF7C>MODE PASANG: Klik Kiri = Taruh | R = Putar | Klik Kanan/Esc = Batal</color>"
                : "Drag rumput = Pan | Scroll = Zoom | Swipe petak = Tanam/Panen | Klik Mesin/Barak = Buka Panel";

            string offlineInfo = (save != null && save.LastOfflineElapsedSeconds > 0.5)
                ? $" | Offline: {save.LastOfflineElapsedSeconds:F0}d"
                : string.Empty;

            float topWidth = Mathf.Min(Screen.width - 28f, 1080f);
            Rect topRect = new Rect(14, 14, topWidth, 126);
            UIInputGuard.RegisterBlockingGuiRect(TopBarRectKey, topRect);

            GUILayout.BeginArea(topRect, _boxStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Citadel: <color=#80D8FF>{citadelText}</color> | Pop: <color=#FFAB91>{popText}</color> | Power: <color=#FF8A80>{powerText}</color> | Koin: <color=#FFD74D>{coinsText}</color> | Gems: <color=#7BE3FF>{gemsText}</color> | XP: <color=#A6FF96>{xpText}</color> | Silo: <color=#FFE082>{siloText}</color> | Barn: <color=#FFCC80>{barnText}</color>", _textStyle);

            GUI.backgroundColor = _activeRightPanel == RightPanelTab.Civilization ? new Color(0.55f, 0.85f, 1f, 1f) : Color.white;
            if (GUILayout.Button("Peradaban", _buttonStyle, GUILayout.Width(96), GUILayout.Height(24)))
            {
                _activeRightPanel = _activeRightPanel == RightPanelTab.Civilization ? RightPanelTab.None : RightPanelTab.Civilization;
            }

            GUI.backgroundColor = _activeRightPanel == RightPanelTab.ArmyAndExpedition ? new Color(1f, 0.55f, 0.50f, 1f) : Color.white;
            if (GUILayout.Button("Army & Ekspedisi", _buttonStyle, GUILayout.Width(134), GUILayout.Height(24)))
            {
                _activeRightPanel = _activeRightPanel == RightPanelTab.ArmyAndExpedition ? RightPanelTab.None : RightPanelTab.ArmyAndExpedition;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Label($"Bibit Aktif: <color=#9EFFA1>{seedLabel}</color>  |  {farmStatus}{offlineInfo}", _smallStyle);
            GUILayout.Label(modeStatus, _smallStyle);
            GUILayout.Label("Tombol: [1] Petak  [2] Mana Bakery  [3] Runic Forge  [4] Cottage  [F1-F4] Bibit  [F5] Save  [F12] Reset Save", _smallStyle);
            GUILayout.EndArea();
        }

        private void DrawSelectedProductionPanel()
        {
            ProductionBuilding building = ProductionBuilding.SelectedBuilding;
            if (building == null)
            {
                UIInputGuard.UnregisterBlockingGuiRect(ProductionPanelRectKey);
                return;
            }

            Rect panelRect = new Rect(14, 150, 390f, 385f);
            UIInputGuard.RegisterBlockingGuiRect(ProductionPanelRectKey, panelRect);

            InventoryManager inv = InventoryManager.Instance;

            GUILayout.BeginArea(panelRect, _boxStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"{building.DisplayName}  (Slot {building.ActiveQueueCount}/{building.UnlockedQueueSlots})", _titleStyle);
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(28)))
            {
                ProductionBuilding.SelectBuilding(null);
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }
            GUILayout.EndHorizontal();

            if (building.ActiveQueueCount == 0)
            {
                GUILayout.Label("Antrean: <color=#CCCCCC>Kosong (Idle)</color>", _smallStyle);
            }
            else
            {
                for (int i = 0; i < building.Queue.Count; i++)
                {
                    ProductionQueueJob job = building.Queue[i];
                    RecipeData r = RecipeCatalog.GetRecipe(job.recipeId);
                    string rName = r != null ? r.displayName : job.recipeId;
                    string prefix = i == 0 ? "<color=#FFD74D>[Proses]</color>" : $"<color=#AAAAAA>[Antre #{i + 1}]</color>";
                    string timeInfo = i == 0
                        ? $"sisa {Mathf.CeilToInt((float)job.remainingSeconds)}d ({Mathf.RoundToInt(job.Progress * 100f)}%)"
                        : $"{Mathf.CeilToInt((float)job.totalDurationSeconds)}d";
                    GUILayout.Label($"{prefix} {rName} — {timeInfo}", _smallStyle);
                }
            }

            GUILayout.Space(4);

            if (building.CompletedCount > 0)
            {
                GUI.backgroundColor = new Color(0.45f, 0.95f, 0.45f, 1f);
                if (GUILayout.Button($"Ambil Semua Produk Jadi ({building.CompletedCount}) -> Barn", _buttonStyle, GUILayout.Height(30)))
                {
                    building.TryCollectAllCompleted();
                }
                GUI.backgroundColor = Color.white;
                GUILayout.Space(4);
            }

            GUILayout.Label("<b>Resep Tersedia:</b>", _smallStyle);
            var recipes = building.AvailableRecipes;
            for (int i = 0; i < recipes.Count; i++)
            {
                RecipeData recipe = recipes[i];
                bool canCraft = building.CanEnqueueRecipe(recipe.recipeId, out string _);

                GUILayout.BeginHorizontal(GUI.skin.box);
                GUILayout.BeginVertical();
                GUILayout.Label($"<b>{recipe.displayName}</b>  ({recipe.craftTimeSeconds}d, Lv {recipe.unlockCitadelLevel}+)", _smallStyle);
                GUILayout.Label(FormatItemCosts(recipe.ingredients, inv), _smallStyle);
                GUILayout.EndVertical();

                GUI.enabled = canCraft;
                if (GUILayout.Button("Buat", _buttonStyle, GUILayout.Width(64), GUILayout.Height(36)))
                {
                    building.TryEnqueueRecipe(recipe.recipeId);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            GUILayout.FlexibleSpace();

            if (building.CanUpgradeQueueSlot)
            {
                int gemCost = building.GetNextSlotUpgradeGemCost();
                bool canAffordGems = inv == null || inv.CanAffordGems(gemCost);
                GUI.enabled = canAffordGems;
                if (GUILayout.Button($"+1 Slot Antrean ({gemCost} Gems) [{building.UnlockedQueueSlots}/{building.MaxQueueSlots}]", _buttonStyle, GUILayout.Height(28)))
                {
                    building.TryUpgradeQueueSlot();
                }
                GUI.enabled = true;
            }
            else
            {
                GUILayout.Label($"<color=#9EFFA1>Slot antrean maksimal ({building.MaxQueueSlots}/{building.MaxQueueSlots})</color>", _smallStyle);
            }

            GUILayout.EndArea();
        }

        private void DrawRightPanel()
        {
            if (_activeRightPanel == RightPanelTab.None)
            {
                UIInputGuard.UnregisterBlockingGuiRect(RightPanelRectKey);
                return;
            }

            float panelW = 450f;
            float panelH = Mathf.Min(Screen.height - 165f, 540f);
            float panelX = Mathf.Max(14f, Screen.width - panelW - 14f);
            Rect panelRect = new Rect(panelX, 150f, panelW, panelH);
            UIInputGuard.RegisterBlockingGuiRect(RightPanelRectKey, panelRect);

            GUILayout.BeginArea(panelRect, _boxStyle);
            GUILayout.BeginHorizontal();
            string header = _activeRightPanel == RightPanelTab.Civilization
                ? "Peradaban, Upgrade & Ekspansi Lahan"
                : "Warriors' Barracks & Ekspedisi PvE";
            GUILayout.Label(header, _titleStyle);
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(28)))
            {
                _activeRightPanel = RightPanelTab.None;
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }
            GUILayout.EndHorizontal();

            _rightScrollPos = GUILayout.BeginScrollView(_rightScrollPos);

            if (_activeRightPanel == RightPanelTab.Civilization)
            {
                DrawCivilizationContent();
            }
            else if (_activeRightPanel == RightPanelTab.ArmyAndExpedition)
            {
                DrawArmyAndExpeditionContent();
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawCivilizationContent()
        {
            CivilizationManager civ = CivilizationManager.Instance;
            LandExpansion expansion = LandExpansion.Instance;
            InventoryManager inv = InventoryManager.Instance;
            GridManager grid = FindAnyObjectByType<GridManager>();

            if (civ != null)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"<b>Citadel Lv {civ.CitadelLevel}/{civ.MaxCitadelLevel}</b>  |  Populasi: <b>{civ.UsedPopulation}/{civ.MaxPopulation}</b> (Pekerja {civ.WorkerPopulationUsed} + Army {civ.ArmyPopulationUsed})", _smallStyle);
                GUILayout.Label($"Peasant Cottage: {civ.CottageCount}/{civ.MaxCottages} (+{civ.PopulationPerCottage} Pop/rumah)  |  Max Petak: {civ.MaxCropPlots}", _smallStyle);

                if (civ.NextLevelDef != null)
                {
                    CivilizationLevelDefinition next = civ.NextLevelDef;
                    bool canUp = civ.CanUpgradeCitadel(out string _);
                    GUILayout.Label($"Syarat Lv {next.level}: XP {civ.CurrentXp}/{next.requiredXp} | {next.upgradeCostCoins} Koin | {FormatItemCosts(next.upgradeMaterials, inv)}", _smallStyle);
                    GUI.enabled = canUp;
                    if (GUILayout.Button($"Upgrade Citadel -> Lv {next.level}", _buttonStyle, GUILayout.Height(26)))
                    {
                        civ.TryUpgradeCitadel();
                    }
                    GUI.enabled = true;
                }
                else
                {
                    GUILayout.Label("<color=#9EFFA1>Citadel sudah level maksimal.</color>", _smallStyle);
                }

                if (grid != null)
                {
                    PlaceableObject cottagePrefab = grid.FindPrefabByObjectId(CivilizationManager.CottageObjectId);
                    if (cottagePrefab != null && GUILayout.Button($"Bangun Peasant Cottage ({civ.CottageBuildCoins} Koin + 2 Skywood)", _buttonStyle, GUILayout.Height(24)))
                    {
                        grid.StartPlacement(cottagePrefab);
                    }
                }
                GUILayout.EndVertical();

                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label("<b>Upgrade Bangunan (Koin + Barn + Min Citadel):</b>", _smallStyle);
                DrawBuildingUpgradeRow(civ, inv, CivilizationManager.SiloBuildingKey, "+25 Silo");
                DrawBuildingUpgradeRow(civ, inv, CivilizationManager.BarnBuildingKey, "+30 Barn");
                DrawBuildingUpgradeRow(civ, inv, CivilizationManager.BarracksBuildingKey, "+1 Slot Barak");
                GUILayout.EndVertical();
            }

            if (expansion != null)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label("<b>Ekspansi Lahan Terkunci (Grid):</b>", _smallStyle);
                var zones = expansion.Zones;
                for (int i = 0; i < zones.Count; i++)
                {
                    ExpansionZoneConfig z = zones[i];
                    GUILayout.BeginHorizontal(GUI.skin.box);
                    GUILayout.BeginVertical();
                    GUILayout.Label($"<b>{z.displayName}</b> ({z.gridSize.x}x{z.gridSize.y} tile, Citadel Lv {z.unlockCitadelLevel}+)", _smallStyle);
                    if (z.isUnlocked)
                    {
                        GUILayout.Label("<color=#9EFFA1>TERBUKA</color>", _smallStyle);
                    }
                    else
                    {
                        GUILayout.Label($"{z.unlockCostCoins} Koin | {FormatItemCosts(z.requiredMaterials, inv)}", _smallStyle);
                    }
                    GUILayout.EndVertical();

                    if (!z.isUnlocked)
                    {
                        bool canUnlock = expansion.CanUnlockZone(z.zoneId, out string _);
                        GUI.enabled = canUnlock;
                        if (GUILayout.Button("Buka", _buttonStyle, GUILayout.Width(60), GUILayout.Height(34)))
                        {
                            expansion.TryUnlockZone(z.zoneId);
                        }
                        GUI.enabled = true;
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }

            if (inv != null)
            {
                GUILayout.Space(4);
                GUI.backgroundColor = new Color(0.85f, 0.75f, 0.35f, 1f);
                if (GUILayout.Button("[Dev Test] +600 Koin, +300 XP, +Material Upgrade & Deed", _buttonStyle, GUILayout.Height(26)))
                {
                    inv.AddCoins(600);
                    inv.AddXp(300);
                    inv.TryAddItem("item_iron_ore", 4);
                    inv.TryAddItem("item_skywood_timber", 6);
                    inv.TryAddItem("item_frost_crystal", 4);
                    inv.TryAddItem("item_astral_deed", 2);
                }
                GUI.backgroundColor = Color.white;
            }
        }

        private void DrawArmyAndExpeditionContent()
        {
            BarracksBuilding barracks = BarracksBuilding.Instance;
            ExpeditionManager expMgr = ExpeditionManager.Instance;
            InventoryManager inv = InventoryManager.Instance;
            CivilizationManager civ = CivilizationManager.Instance;

            if (barracks == null)
            {
                GUILayout.Label("<color=#FF8A80>Warriors' Barracks belum ditemukan di Scene.</color>", _smallStyle);
                return;
            }

            // 1. Roster Pasukan
            GUILayout.BeginVertical(GUI.skin.box);
            string popInfo = civ != null ? $"Populasi Tersisa: {civ.FreePopulation}" : "";
            GUILayout.Label($"<b>Garrison Army</b>  |  Power Siap: <color=#FF8A80>{barracks.GetAvailableCombatPower()}</color> (Total {barracks.GetTotalCombatPower()})  |  {popInfo}", _smallStyle);

            IReadOnlyList<UnitData> units = UnitCatalog.GetAllUnits();
            for (int i = 0; i < units.Count; i++)
            {
                UnitData u = units[i];
                GUILayout.Label($"• <b>{u.displayName}</b> (Pwr {u.combatPower}, Pop {u.populationCost}): Siap <b>{barracks.GetAvailableCount(u.unitId)}</b> | Tugas {barracks.GetDeployedCount(u.unitId)} | Cedera {barracks.GetWoundedCount(u.unitId)}", _smallStyle);
            }

            if (barracks.WoundedUnits.Count > 0)
            {
                if (GUILayout.Button($"Sembuhkan {barracks.WoundedUnits.Count} Pasukan Cedera (1x Salve / Mana Potion)", _buttonStyle, GUILayout.Height(24)))
                {
                    barracks.TryHealAllWoundedWithPotion();
                }
            }
            GUILayout.EndVertical();

            // 2. Antrean & Rekrut Pasukan
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"<b>Rekrut Pasukan (Antrean Barak {barracks.ActiveQueueCount}/{barracks.UnlockedQueueSlots}):</b>", _smallStyle);

            for (int i = 0; i < barracks.TrainingQueue.Count; i++)
            {
                UnitTrainingJob job = barracks.TrainingQueue[i];
                UnitData u = UnitCatalog.GetUnit(job.unitId);
                string uName = u != null ? u.displayName : job.unitId;
                string info = i == 0
                    ? $"<color=#FFD74D>[Latih]</color> {uName} — sisa {Mathf.CeilToInt((float)job.remainingSeconds)}d ({Mathf.RoundToInt(job.Progress * 100f)}%)"
                    : $"<color=#AAAAAA>[Antre #{i + 1}]</color> {uName} ({Mathf.CeilToInt((float)job.totalDurationSeconds)}d)";
                GUILayout.Label(info, _smallStyle);
            }

            for (int i = 0; i < units.Count; i++)
            {
                UnitData u = units[i];
                bool canTrain = barracks.CanTrainUnit(u.unitId, out string _);

                GUILayout.BeginHorizontal(GUI.skin.box);
                GUILayout.BeginVertical();
                GUILayout.Label($"<b>{u.displayName}</b> (Pwr {u.combatPower}, Pop {u.populationCost}, {u.trainTimeSeconds}d, Lv {u.unlockCitadelLevel}+)", _smallStyle);
                GUILayout.Label($"{u.trainCostCoins} Koin | {FormatItemCosts(u.logisticsCost, inv)}", _smallStyle);
                GUILayout.EndVertical();

                GUI.enabled = canTrain;
                if (GUILayout.Button("Latih", _buttonStyle, GUILayout.Width(60), GUILayout.Height(36)))
                {
                    barracks.TryEnqueueTraining(u.unitId);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            // 3. Misi Ekspedisi PvE
            if (expMgr != null)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"<b>Ekspedisi PvE ({expMgr.ActiveRuns.Count}/{expMgr.MaxConcurrentExpeditions} aktif):</b>", _smallStyle);

                for (int i = 0; i < expMgr.ActiveRuns.Count; i++)
                {
                    ActiveExpeditionRun run = expMgr.ActiveRuns[i];
                    ExpeditionDefinition def = expMgr.GetExpeditionDefinition(run.expeditionId);
                    string expName = def != null ? def.name : run.expeditionId;

                    GUILayout.BeginHorizontal(GUI.skin.box);
                    if (run.ParsedState == ExpeditionRunState.InProgress)
                    {
                        GUILayout.Label($"<color=#80D8FF>[Jalan]</color> <b>{expName}</b> (Pwr {run.squadPower}, {Mathf.RoundToInt(run.successChance * 100f)}%) — sisa {Mathf.CeilToInt((float)run.remainingSeconds)}d", _smallStyle);
                    }
                    else
                    {
                        string resLabel = run.rolledSuccess ? "<color=#9EFFA1>MENANG</color>" : "<color=#FF8A80>GAGAL</color>";
                        GUILayout.Label($"[{resLabel}] <b>{expName}</b> selesai!", _smallStyle);
                        GUI.backgroundColor = new Color(0.45f, 0.95f, 0.45f, 1f);
                        if (GUILayout.Button("Klaim", _buttonStyle, GUILayout.Width(66), GUILayout.Height(26)))
                        {
                            expMgr.TryClaimExpedition(run.runId);
                        }
                        GUI.backgroundColor = Color.white;
                    }
                    GUILayout.EndHorizontal();
                }

                int availablePower = barracks.GetAvailableCombatPower();
                var missions = expMgr.AvailableExpeditions;
                for (int i = 0; i < missions.Count; i++)
                {
                    ExpeditionDefinition m = missions[i];
                    List<UnitAmount> autoSquad = barracks.BuildAutoSquad(m.recommendedPower);
                    int squadPower = barracks.CalculateSquadPower(autoSquad);
                    float chance = expMgr.CalculateSuccessChance(squadPower, m.recommendedPower);
                    bool canLaunch = expMgr.CanStartExpedition(m.id, autoSquad, out string _);

                    GUILayout.BeginHorizontal(GUI.skin.box);
                    GUILayout.BeginVertical();
                    GUILayout.Label($"<b>{m.name}</b> (Lv {m.unlockCitadelLevel}+, {m.durationSeconds}d, Rek. Pwr {m.recommendedPower})", _smallStyle);
                    string chanceColor = chance >= 0.99f ? "#9EFFA1" : (chance >= 0.6f ? "#FFD74D" : "#FF8A80");
                    GUILayout.Label($"Skuad Siap: Pwr {squadPower}/{availablePower} -> Sukses <color={chanceColor}>{Mathf.RoundToInt(chance * 100f)}%</color> | Hadiah: {m.rewardCoins}K, +{m.rewardXp}XP", _smallStyle);
                    GUILayout.EndVertical();

                    GUI.enabled = canLaunch;
                    if (GUILayout.Button("Kirim", _buttonStyle, GUILayout.Width(60), GUILayout.Height(36)))
                    {
                        expMgr.TryStartExpedition(m.id, autoSquad);
                    }
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }

            // 4. Tombol Tes Cepat Logistik Militer
            if (inv != null)
            {
                GUILayout.Space(4);
                GUI.backgroundColor = new Color(0.85f, 0.75f, 0.35f, 1f);
                if (GUILayout.Button("[Dev Test] +Logistik Militer (Ransum, Pedang, Busur, Ramuan)", _buttonStyle, GUILayout.Height(26)))
                {
                    inv.AddCoins(400);
                    inv.TryAddItem("item_combat_ration", 2);
                    inv.TryAddItem("item_runic_blade", 2);
                    inv.TryAddItem("item_aether_bow", 1);
                    inv.TryAddItem("item_mana_potion", 2);
                }
                GUI.backgroundColor = Color.white;
            }
        }

        private void DrawBuildingUpgradeRow(CivilizationManager civ, InventoryManager inv, string buildingKey, string bonusLabel)
        {
            bool canUp = civ.CanUpgradeBuilding(buildingKey, out BuildingUpgradeRequirement req, out string _);
            if (req == null)
            {
                GUILayout.Label($"{buildingKey}: <color=#9EFFA1>Level Maksimal</color>", _smallStyle);
                return;
            }

            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.BeginVertical();
            GUILayout.Label($"<b>{req.displayName}</b> Lv {req.currentLevel} -> {req.nextLevel} ({bonusLabel}, Min Citadel Lv {req.minCitadelLevel})", _smallStyle);
            GUILayout.Label($"{req.coinCost} Koin | {FormatItemCosts(req.materialCosts, inv)}", _smallStyle);
            GUILayout.EndVertical();

            GUI.enabled = canUp;
            if (GUILayout.Button("Upgrade", _buttonStyle, GUILayout.Width(72), GUILayout.Height(34)))
            {
                civ.TryUpgradeBuilding(buildingKey);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private static string FormatItemCosts(IReadOnlyList<ItemAmount> costs, InventoryManager inv)
        {
            if (costs == null || costs.Count == 0)
            {
                return "Tanpa material";
            }

            StringBuilder sb = new StringBuilder();
            EconomyDatabase db = EconomyDatabase.Instance;
            for (int i = 0; i < costs.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(" | ");
                }

                ItemAmount req = costs[i];
                ItemDefinition itemDef = db.GetItem(req.itemId);
                string itemName = itemDef != null ? itemDef.name : req.itemId;
                int owned = inv != null ? inv.GetItemCount(req.itemId) : 0;
                string color = owned >= req.quantity ? "#A6FF96" : "#FF8A80";
                sb.Append($"<color={color}>{itemName} {owned}/{req.quantity}</color>");
            }

            return sb.ToString();
        }
    }
}
