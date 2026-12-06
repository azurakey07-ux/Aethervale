using System;
using System.Collections.Generic;
using UnityEngine;
using Aethervale.Army;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Grid;
using Aethervale.Trading;

namespace Aethervale.Politics
{
    public enum KingdomEdictType
    {
        FreeTradeCharter = 0,
        MartialConscription = 1,
        GranarySubsidy = 2,
        ArcaneResearchGrant = 3
    }

    [Serializable]
    public class AiFactionState
    {
        public string id;
        public string displayName;
        public string archetype;
        public string realmOrigin; // "Permukaan" / "Underdark (Lapisan 2)"
        public int relationScore;  // -100 .. +100
        public DiplomaticStance stance = DiplomaticStance.Neutral;
        public int militaryStrength = 40;
        public int territoryCount = 3;
        public bool hasTradePact;
        public bool hasNonAggressionPact;
        public bool hasDefensiveAlliance;
        public bool isEmbargoed;
        public int tributePerCycle;
        public string lastCasusBelli;
        public bool requiresUnderdarkGate;
    }

    [Serializable]
    public class InternalCouncilFaction
    {
        public InternalFactionType factionType;
        public string displayName;
        public int approval; // 0..100
        public string mainDesire;
    }

    [Serializable]
    public class PoliticalNarrativeEvent
    {
        public string id;
        public string title;
        public string description;
        public string targetFactionId;
        public string optionALabel;
        public string optionBLabel;
        public string optionCLabel;
    }

    [Serializable]
    internal class DiplomacySavePayload
    {
        public int politicalCycle;
        public int kingdomStability;
        public int activeEventIndex;
        public bool hasActiveEvent;
        public List<int> activeEdicts = new List<int>();
        public List<AiFactionState> factions = new List<AiFactionState>();
    }

    /// <summary>
    /// Fase 4: Mesin Politik & Diplomasi ala Stellaris / Total War untuk Aethervale 2.0.
    /// - 5 Faksi AI Tetangga (4 Permukaan + 1 Underdark) dengan skor relasi transparan,
    ///   Trade Agreement, Non-Aggression Pact, Defensive Alliance, Vassal/Tribute, Embargo, War & Peace Treaty.
    /// - Dewan Politik Internal (4 Golongan Warga) yang bereaksi langsung terhadap Pajak/Tarif Fase 3 & Edict.
    /// - Sistem Hukum Kerajaan (Edicts) dan Event Narasi Bercabang ala Stellaris + Save/Load penuh.
    /// </summary>
    public sealed class DiplomacyAndPoliticsEngine : MonoBehaviour, ISaveableModule
    {
        public static DiplomacyAndPoliticsEngine Instance { get; private set; }

        [Header("Political Cycle")]
        [SerializeField] private float politicalCycleSeconds = 75f;

        private readonly List<AiFactionState> _aiFactions = new List<AiFactionState>();
        private readonly List<InternalCouncilFaction> _council = new List<InternalCouncilFaction>();
        private readonly HashSet<KingdomEdictType> _activeEdicts = new HashSet<KingdomEdictType>();

        private int _politicalCycle;
        private int _kingdomStability = 72;
        private int _activeEventIndex = -1;
        private bool _hasActiveEvent;
        private float _cycleTimer;

        private static readonly PoliticalNarrativeEvent[] NarrativeCatalog =
        {
            new PoliticalNarrativeEvent
            {
                id = "evt_valenwood_border",
                title = "Sengketa Kafilah Perbatasan Valenwood",
                description = "Pengawal Kerajaan Agraria Valenwood menahan kafilah dagang kita di perbatasan utara dan menuntut bea lintas tambahan.",
                targetFactionId = "fac_valenwood",
                optionALabel = "Bayar Kompensasi Diplomatik (-90 Koin, +16 Relasi Valenwood, +8 Pedagang)",
                optionBLabel = "Kirim Pengawal Ksatria Menekan Perbatasan (+12 Ordo Ksatria, -14 Valenwood)",
                optionCLabel = "Ajukan Arbitrase Dewan Bebas (+6 Stabilitas, +4 Valenwood)"
            },
            new PoliticalNarrativeEvent
            {
                id = "evt_veridian_charter",
                title = "Utusan Republik Dagang Teluk Veridian",
                description = "Dewan Pedagang Veridian menawarkan pembukaan kantor konsulat maritim di pelabuhan kita dengan imbalan pemotongan bea.",
                targetFactionId = "fac_veridian",
                optionALabel = "Sambut Konsulat (+160 Koin, +18 Veridian, +10 Serikat Pedagang)",
                optionBLabel = "Minta Hak Monopoli Lokal (+75 Koin, +8 Dewan Tani, -6 Veridian)",
                optionCLabel = "Tukar dengan Manuskrip Riset (+120 XP, +12 Lingkar Aether, +8 Veridian)"
            },
            new PoliticalNarrativeEvent
            {
                id = "evt_drakenspire_iron",
                title = "Ujian Kehormatan Klan Besi Drakenspire",
                description = "Utusan Klan Pegunungan Drakenspire menantang kesiapan benteng kita sambil menawarkan kontrak suplai baja.",
                targetFactionId = "fac_drakenspire",
                optionALabel = "Gelar Parade Ksatria (+14 Ordo Ksatria, +15 Drakenspire, -60 Koin)",
                optionBLabel = "Beli Baja Pegunungan (-110 Koin, +5 Iron Ore, +12 Drakenspire)",
                optionCLabel = "Tolak Campur Tangan (-10 Drakenspire, +10 Stabilitas Nasional)"
            },
            new PoliticalNarrativeEvent
            {
                id = "evt_underdark_echo",
                title = "Gema Kristal dari Lapisan Gua Underdark",
                description = "Penambang mendengar sinyal dagang kuno dari Konklaf Gua Bawah Tanah di utara lembah.",
                targetFactionId = "fac_underdark",
                optionALabel = "Danai Ekspedisi Riset Lingkar Aether (-100 Koin, +150 XP, +16 Underdark)",
                optionBLabel = "Perkuat Pos Jaga Gua (+12 Ordo Ksatria, +8 Stabilitas, -8 Underdark)",
                optionCLabel = "Kirim Paket Pangan Persahabatan (+12 Underdark, +6 Dewan Tani)"
            }
        };

        public string SaveModuleKey => "DiplomacyAndPolitics";
        public IReadOnlyList<AiFactionState> AiFactions => _aiFactions;
        public IReadOnlyList<InternalCouncilFaction> Council => _council;
        public int KingdomStability => _kingdomStability;
        public int PoliticalCycle => _politicalCycle;
        public bool HasActiveEvent => _hasActiveEvent && _activeEventIndex >= 0 && _activeEventIndex < NarrativeCatalog.Length;
        public PoliticalNarrativeEvent ActiveEvent => HasActiveEvent ? NarrativeCatalog[_activeEventIndex] : null;
        public float SecondsUntilNextCycle => Mathf.Max(0f, politicalCycleSeconds - _cycleTimer);

        public event Action OnPoliticsUpdated;
        public event Action<PoliticalNarrativeEvent> OnNarrativeEventTriggered;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeDefaultsIfEmpty();
        }

        private void Start()
        {
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.RegisterModule(this);
            }
            if (RealWorldEconomyEngine.Instance != null)
            {
                RealWorldEconomyEngine.Instance.OnEconomyUpdated += RecalculateCouncilAndStability;
            }
            RecalculateCouncilAndStability();
        }

        private void OnDestroy()
        {
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.UnregisterModule(this);
            }
            if (RealWorldEconomyEngine.Instance != null)
            {
                RealWorldEconomyEngine.Instance.OnEconomyUpdated -= RecalculateCouncilAndStability;
            }
        }

        private void Update()
        {
            _cycleTimer += Time.deltaTime;
            if (_cycleTimer >= politicalCycleSeconds)
            {
                _cycleTimer -= politicalCycleSeconds;
                AdvancePoliticalCycle();
            }
        }

        private void InitializeDefaultsIfEmpty()
        {
            if (_aiFactions.Count == 0)
            {
                _aiFactions.Add(new AiFactionState
                {
                    id = "fac_valenwood",
                    displayName = "Kerajaan Agraria Valenwood",
                    archetype = "Kerajaan Agraris (Lembah Utara)",
                    realmOrigin = "Permukaan",
                    relationScore = 18,
                    stance = DiplomaticStance.Friendly,
                    militaryStrength = 48,
                    territoryCount = 4
                });
                _aiFactions.Add(new AiFactionState
                {
                    id = "fac_veridian",
                    displayName = "Republik Dagang Teluk Veridian",
                    archetype = "Republik Maritim & Bursa Pesisir",
                    realmOrigin = "Permukaan",
                    relationScore = 24,
                    stance = DiplomaticStance.Friendly,
                    militaryStrength = 42,
                    territoryCount = 3,
                    hasTradePact = true
                });
                _aiFactions.Add(new AiFactionState
                {
                    id = "fac_drakenspire",
                    displayName = "Klan Besi Puncak Drakenspire",
                    archetype = "Benteng Pegunungan & Metalurgi",
                    realmOrigin = "Permukaan",
                    relationScore = -8,
                    stance = DiplomaticStance.Neutral,
                    militaryStrength = 75,
                    territoryCount = 4
                });
                _aiFactions.Add(new AiFactionState
                {
                    id = "fac_sylvanglade",
                    displayName = "Persekutuan Rimba Sylvanglade",
                    archetype = "Penjaga Hutan & Pengintai Elit",
                    realmOrigin = "Permukaan",
                    relationScore = 6,
                    stance = DiplomaticStance.Neutral,
                    militaryStrength = 55,
                    territoryCount = 3
                });
                _aiFactions.Add(new AiFactionState
                {
                    id = "fac_underdark",
                    displayName = "Konklaf Gua Bawah Tanah (Underdark)",
                    archetype = "Peradaban Kristal Lapisan 2",
                    realmOrigin = "Underdark (Lapisan 2)",
                    relationScore = 0,
                    stance = DiplomaticStance.Neutral,
                    militaryStrength = 85,
                    territoryCount = 5,
                    requiresUnderdarkGate = true
                });
            }

            if (_council.Count == 0)
            {
                _council.Add(new InternalCouncilFaction
                {
                    factionType = InternalFactionType.MerchantGuild,
                    displayName = "Serikat Pedagang",
                    approval = 68,
                    mainDesire = "Bea impor rendah (0–10%), Perjanjian Dagang & Piagam Dagang Bebas"
                });
                _council.Add(new InternalCouncilFaction
                {
                    factionType = InternalFactionType.KnightlyOrder,
                    displayName = "Ordo Ksatria",
                    approval = 64,
                    mainDesire = "Tembok benteng kuat, pasukan aktif & Wajib Militer"
                });
                _council.Add(new InternalCouncilFaction
                {
                    factionType = InternalFactionType.PeasantCouncil,
                    displayName = "Dewan Tani",
                    approval = 70,
                    mainDesire = "Pajak rendah/normal, perdamaian & Subsidi Lumbung Rakyat"
                });
                _council.Add(new InternalCouncilFaction
                {
                    factionType = InternalFactionType.AetherCircle,
                    displayName = "Lingkar Aether",
                    approval = 66,
                    mainDesire = "Menara riset/alkimia & Patronase Riset Aether"
                });
            }
        }

        public AiFactionState GetFaction(string factionId)
        {
            for (int i = 0; i < _aiFactions.Count; i++)
            {
                if (_aiFactions[i].id == factionId) return _aiFactions[i];
            }
            return null;
        }

        public bool IsFactionContacted(AiFactionState f)
        {
            if (f == null) return false;
            if (!f.requiresUnderdarkGate) return true;
            return HasBuiltStructure("bld_dwarven_gate");
        }

        public bool IsEdictActive(KingdomEdictType edict) => _activeEdicts.Contains(edict);

        public void ToggleEdict(KingdomEdictType edict, out string msg)
        {
            if (_activeEdicts.Contains(edict))
            {
                _activeEdicts.Remove(edict);
                msg = $"Hukum dicabut: {GetEdictLabel(edict)}.";
            }
            else
            {
                _activeEdicts.Add(edict);
                msg = $"Hukum disahkan: {GetEdictLabel(edict)}!";
            }
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
        }

        public int GetPlayerDiplomaticPower()
        {
            CivilizationManager civ = CivilizationManager.Instance;
            ModularWallBuilder walls = ModularWallBuilder.Instance;
            int pop = civ != null ? civ.MaxPopulation : 12;
            int army = BarracksBuilding.Instance != null ? BarracksBuilding.Instance.GetTotalCombatPower() : 30;
            int wallBonus = walls != null ? walls.BuiltSegmentCount * 3 : 0;
            int edictBonus = IsEdictActive(KingdomEdictType.MartialConscription) ? 20 : 0;
            return Mathf.Max(20, army + pop + wallBonus + edictBonus);
        }

        public string GetRelationBreakdown(AiFactionState f)
        {
            if (f == null) return string.Empty;
            List<string> parts = new List<string>();
            if (f.hasTradePact) parts.Add("Dagang +20");
            if (f.hasNonAggressionPact) parts.Add("Non-Agresi +15");
            if (f.hasDefensiveAlliance) parts.Add("Aliansi +30");
            if (f.stance == DiplomaticStance.Vassal) parts.Add($"Vassal (+{f.tributePerCycle} Koin)");
            if (f.isEmbargoed) parts.Add("Embargo -25");
            if (f.stance == DiplomaticStance.AtWar) parts.Add($"PERANG ({f.lastCasusBelli})");
            if (RealWorldEconomyEngine.Instance != null)
            {
                if (RealWorldEconomyEngine.Instance.ImportTariffRate <= 0.01f) parts.Add("Bea 0% +8");
                else if (RealWorldEconomyEngine.Instance.ImportTariffRate >= 0.24f) parts.Add("Bea 25% -8");
            }
            return parts.Count > 0 ? string.Join("  •  ", parts) : "Hubungan dasar netral";
        }

        public bool SendDiplomaticGift(string factionId, out string msg)
        {
            AiFactionState f = GetFaction(factionId);
            if (f == null || !IsFactionContacted(f)) { msg = "Faksi belum dijangkau."; return false; }
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null || !inv.CanAffordCoins(120)) { msg = "Butuh 120 Koin untuk mengirim Hadiah Diplomatik."; return false; }

            inv.TrySpendCoins(120);
            AdjustRelation(f, +18);
            msg = $"Hadiah diplomatik dikirim ke {f.displayName} (+18 Relasi, -120 Koin).";
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
            return true;
        }

        public bool ToggleTradeAgreement(string factionId, out string msg)
        {
            AiFactionState f = GetFaction(factionId);
            if (f == null || !IsFactionContacted(f)) { msg = "Faksi belum dijangkau."; return false; }
            if (f.stance == DiplomaticStance.AtWar) { msg = "Tidak bisa berdagang saat sedang berperang!"; return false; }

            if (f.hasTradePact)
            {
                f.hasTradePact = false;
                AdjustRelation(f, -15);
                msg = $"Perjanjian Dagang dengan {f.displayName} diakhiri (-15 Relasi).";
            }
            else
            {
                if (f.relationScore < 10)
                {
                    msg = $"Relasi dengan {f.displayName} minimal +10 (sekarang {f.relationScore}) untuk Perjanjian Dagang.";
                    return false;
                }
                f.hasTradePact = true;
                f.isEmbargoed = false;
                AdjustRelation(f, +20);
                msg = $"Perjanjian Dagang disepakati dengan {f.displayName}! (+35 Koin/siklus, +20 Relasi)";
            }
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
            return true;
        }

        public bool ToggleNonAggressionPact(string factionId, out string msg)
        {
            AiFactionState f = GetFaction(factionId);
            if (f == null || !IsFactionContacted(f)) { msg = "Faksi belum dijangkau."; return false; }
            if (f.stance == DiplomaticStance.AtWar) { msg = "Damai dulu sebelum Pakta Non-Agresi."; return false; }

            if (f.hasNonAggressionPact)
            {
                f.hasNonAggressionPact = false;
                AdjustRelation(f, -12);
                msg = $"Pakta Non-Agresi dengan {f.displayName} dibatalkan.";
            }
            else
            {
                if (f.relationScore < 20)
                {
                    msg = $"Relasi minimal +20 (sekarang {f.relationScore}) untuk Pakta Non-Agresi.";
                    return false;
                }
                f.hasNonAggressionPact = true;
                AdjustRelation(f, +15);
                msg = $"Pakta Non-Agresi diteken bersama {f.displayName} (+15 Relasi).";
            }
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
            return true;
        }

        public bool ProposeDefensiveAlliance(string factionId, out string msg)
        {
            AiFactionState f = GetFaction(factionId);
            if (f == null || !IsFactionContacted(f)) { msg = "Faksi belum dijangkau."; return false; }
            if (f.stance == DiplomaticStance.AtWar) { msg = "Sedang berperang dengan faksi ini."; return false; }
            if (f.hasDefensiveAlliance) { msg = $"{f.displayName} sudah menjadi Sekutu Pertahanan kita!"; return false; }
            if (f.relationScore < 50)
            {
                msg = $"Relasi minimal +50 (sekarang {f.relationScore}) untuk Aliansi Pertahanan.";
                return false;
            }
            f.hasDefensiveAlliance = true;
            f.hasNonAggressionPact = true;
            AdjustRelation(f, +25);
            f.stance = DiplomaticStance.Allied;
            msg = $"ALIANSI PERTAHANAN terbentuk bersama {f.displayName}!";
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
            return true;
        }

        public bool DemandVassalization(string factionId, out string msg)
        {
            AiFactionState f = GetFaction(factionId);
            if (f == null || !IsFactionContacted(f)) { msg = "Faksi belum dijangkau."; return false; }
            if (f.stance == DiplomaticStance.Vassal) { msg = $"{f.displayName} sudah menjadi Vassal pembayar upeti kita."; return false; }

            int myPower = GetPlayerDiplomaticPower();
            bool overwhelming = myPower >= Mathf.RoundToInt(f.militaryStrength * 1.4f);
            bool diplomatic = f.relationScore >= 72;
            if (!overwhelming && !diplomatic)
            {
                msg = $"Gagal menuntut Vassal: butuh Kekuatan >= {Mathf.RoundToInt(f.militaryStrength * 1.4f)} (kamu {myPower}) ATAU Relasi >= +72.";
                return false;
            }

            f.stance = DiplomaticStance.Vassal;
            f.hasTradePact = true;
            f.hasNonAggressionPact = true;
            f.isEmbargoed = false;
            f.tributePerCycle = 60;
            msg = $"{f.displayName} tunduk sebagai VASSAL Kerajaan Aethervale (+60 Koin upeti/siklus)!";
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
            return true;
        }

        public bool ToggleTradeEmbargo(string factionId, out string msg)
        {
            AiFactionState f = GetFaction(factionId);
            if (f == null || !IsFactionContacted(f)) { msg = "Faksi belum dijangkau."; return false; }

            if (f.isEmbargoed)
            {
                f.isEmbargoed = false;
                AdjustRelation(f, +10);
                msg = $"Embargo dagang terhadap {f.displayName} dicabut.";
            }
            else
            {
                f.isEmbargoed = true;
                f.hasTradePact = false;
                f.militaryStrength = Mathf.Max(20, f.militaryStrength - 6);
                AdjustRelation(f, -25);
                msg = $"EMBARGO DAGANG dijatuhkan ke {f.displayName} (-25 Relasi, kekuatan musuh melemah)!";
            }
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
            return true;
        }

        public bool DeclareWar(string factionId, string casusBelli, out string msg)
        {
            AiFactionState f = GetFaction(factionId);
            if (f == null || !IsFactionContacted(f)) { msg = "Faksi belum dijangkau."; return false; }
            if (f.stance == DiplomaticStance.AtWar) { msg = $"Kita sudah berperang melawan {f.displayName}."; return false; }

            f.stance = DiplomaticStance.AtWar;
            f.hasTradePact = false;
            f.hasNonAggressionPact = false;
            f.hasDefensiveAlliance = false;
            f.tributePerCycle = 0;
            f.lastCasusBelli = string.IsNullOrEmpty(casusBelli) ? "Klaim Perbatasan" : casusBelli;
            f.relationScore = Mathf.Min(f.relationScore - 60, -75);

            msg = $"PERANG DIDEKLARASIKAN melawan {f.displayName} (Casus Belli: {f.lastCasusBelli})!";
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
            return true;
        }

        public bool NegotiatePeaceTreaty(string factionId, out string msg)
        {
            AiFactionState f = GetFaction(factionId);
            if (f == null || f.stance != DiplomaticStance.AtWar) { msg = "Tidak sedang berperang dengan faksi ini."; return false; }

            int myPower = GetPlayerDiplomaticPower();
            int cost = myPower >= f.militaryStrength ? 0 : 180;
            InventoryManager inv = InventoryManager.Instance;
            if (cost > 0 && (inv == null || !inv.CanAffordCoins(cost)))
            {
                msg = $"Musuh lebih kuat — butuh {cost} Koin reparasi untuk Perjanjian Damai.";
                return false;
            }
            if (cost > 0) inv.TrySpendCoins(cost);

            f.stance = DiplomaticStance.Neutral;
            f.relationScore = -15;
            msg = cost > 0
                ? $"Perjanjian Damai diteken dengan {f.displayName} (-{cost} Koin reparasi)."
                : $"Perjanjian Damai terhormat diteken dengan {f.displayName} (gratis karena militer kita unggul)!";
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
            return true;
        }

        public void TriggerNextNarrativeEvent()
        {
            _activeEventIndex = (_activeEventIndex + 1) % NarrativeCatalog.Length;
            _hasActiveEvent = true;
            OnNarrativeEventTriggered?.Invoke(ActiveEvent);
            OnPoliticsUpdated?.Invoke();
        }

        public void ResolveActiveEvent(int choiceIndex, out string outcomeMsg)
        {
            outcomeMsg = "Tidak ada event politik aktif.";
            if (!HasActiveEvent) return;

            PoliticalNarrativeEvent ev = ActiveEvent;
            AiFactionState target = GetFaction(ev.targetFactionId);
            InventoryManager inv = InventoryManager.Instance;

            switch (ev.id)
            {
                case "evt_valenwood_border":
                    if (choiceIndex == 0) { if (inv != null) inv.TrySpendCoins(Mathf.Min(inv.Coins, 90)); AdjustRelation(target, +16); _kingdomStability = Mathf.Clamp(_kingdomStability + 4, 0, 100); outcomeMsg = "Kompensasi dibayar: relasi Valenwood & pedagang membaik."; }
                    else if (choiceIndex == 1) { AdjustRelation(target, -14); _kingdomStability = Mathf.Clamp(_kingdomStability + 2, 0, 100); outcomeMsg = "Ordo Ksatria mengamankan perbatasan dengan tegas!"; }
                    else { AdjustRelation(target, +4); _kingdomStability = Mathf.Clamp(_kingdomStability + 6, 0, 100); outcomeMsg = "Arbitrase Dewan berhasil menenangkan kedua pihak."; }
                    break;
                case "evt_veridian_charter":
                    if (choiceIndex == 0) { inv?.AddCoins(160); AdjustRelation(target, +18); outcomeMsg = "Konsulat Veridian dibuka (+160 Koin, +18 Relasi)!"; }
                    else if (choiceIndex == 1) { inv?.AddCoins(75); AdjustRelation(target, -6); _kingdomStability = Mathf.Clamp(_kingdomStability + 4, 0, 100); outcomeMsg = "Hak dagang lokal dilindungi (+75 Koin)."; }
                    else { inv?.AddXp(120); AdjustRelation(target, +8); outcomeMsg = "Lingkar Aether menerima manuskrip riset (+120 XP)!"; }
                    break;
                case "evt_drakenspire_iron":
                    if (choiceIndex == 0) { if (inv != null) inv.TrySpendCoins(Mathf.Min(inv.Coins, 60)); AdjustRelation(target, +15); outcomeMsg = "Parade Ksatria membuat Klan Drakenspire hormat (+15 Relasi)!"; }
                    else if (choiceIndex == 1) { if (inv != null) { inv.TrySpendCoins(Mathf.Min(inv.Coins, 110)); inv.TryAddItem("item_iron_ore", 5); } AdjustRelation(target, +12); outcomeMsg = "Kontrak baja selesai (+5 Iron Ore, +12 Relasi)!"; }
                    else { AdjustRelation(target, -10); _kingdomStability = Mathf.Clamp(_kingdomStability + 10, 0, 100); outcomeMsg = "Kedaulatan kerajaan ditegaskan (+10 Stabilitas)."; }
                    break;
                default:
                    if (choiceIndex == 0) { if (inv != null) { inv.TrySpendCoins(Mathf.Min(inv.Coins, 100)); inv.AddXp(150); } AdjustRelation(target, +16); outcomeMsg = "Ekspedisi Aether menjalin kontak ramah dengan Underdark (+150 XP)!"; }
                    else if (choiceIndex == 1) { AdjustRelation(target, -8); _kingdomStability = Mathf.Clamp(_kingdomStability + 8, 0, 100); outcomeMsg = "Pos jaga gua diperkuat (+8 Stabilitas)."; }
                    else { AdjustRelation(target, +12); outcomeMsg = "Paket pangan diterima hangat oleh penghuni Underdark (+12 Relasi)."; }
                    break;
            }

            _hasActiveEvent = false;
            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
        }

        public void AdvancePoliticalCycle()
        {
            _politicalCycle++;
            InventoryManager inv = InventoryManager.Instance;

            int diploIncome = 0;
            for (int i = 0; i < _aiFactions.Count; i++)
            {
                AiFactionState f = _aiFactions[i];
                if (f.hasTradePact && f.stance != DiplomaticStance.AtWar) diploIncome += 35;
                if (f.stance == DiplomaticStance.Vassal) diploIncome += f.tributePerCycle;
            }

            int edictCost = 0;
            if (IsEdictActive(KingdomEdictType.GranarySubsidy)) edictCost += 25;
            if (IsEdictActive(KingdomEdictType.ArcaneResearchGrant))
            {
                edictCost += 20;
                inv?.AddXp(25);
            }

            int net = diploIncome - edictCost;
            if (inv != null)
            {
                if (net > 0) inv.AddCoins(net);
                else if (net < 0) inv.TrySpendCoins(Mathf.Min(inv.Coins, -net));
            }

            if (!_hasActiveEvent && _politicalCycle % 2 == 0)
            {
                TriggerNextNarrativeEvent();
            }

            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
        }

        public void RecalculateCouncilAndStability()
        {
            RealWorldEconomyEngine econ = RealWorldEconomyEngine.Instance;
            int tradePacts = 0;
            int wars = 0;
            int embargoes = 0;
            for (int i = 0; i < _aiFactions.Count; i++)
            {
                if (_aiFactions[i].hasTradePact) tradePacts++;
                if (_aiFactions[i].stance == DiplomaticStance.AtWar) wars++;
                if (_aiFactions[i].isEmbargoed) embargoes++;
            }

            int sumApproval = 0;
            for (int i = 0; i < _council.Count; i++)
            {
                InternalCouncilFaction c = _council[i];
                int score = 62;
                switch (c.factionType)
                {
                    case InternalFactionType.MerchantGuild:
                        score += tradePacts * 8 - embargoes * 10;
                        if (econ != null) score += econ.ImportTariffRate <= 0.01f ? 10 : (econ.ImportTariffRate >= 0.24f ? -12 : 2);
                        if (IsEdictActive(KingdomEdictType.FreeTradeCharter)) score += 12;
                        if (HasBuiltStructure("bld_guild_bank")) score += 8;
                        break;
                    case InternalFactionType.KnightlyOrder:
                        score += Mathf.Min(18, GetPlayerDiplomaticPower() / 10);
                        if (IsEdictActive(KingdomEdictType.MartialConscription)) score += 15;
                        if (wars > 0) score += 6;
                        break;
                    case InternalFactionType.PeasantCouncil:
                        if (econ != null)
                        {
                            if (econ.CurrentTaxPolicy == TaxPolicyTier.Low) score += 14;
                            else if (econ.CurrentTaxPolicy == TaxPolicyTier.High) score -= 18;
                        }
                        if (IsEdictActive(KingdomEdictType.GranarySubsidy)) score += 16;
                        if (IsEdictActive(KingdomEdictType.MartialConscription)) score -= 10;
                        score -= wars * 12;
                        break;
                    case InternalFactionType.AetherCircle:
                        if (IsEdictActive(KingdomEdictType.ArcaneResearchGrant)) score += 16;
                        if (HasBuiltStructure("bld_scholars_relic_archive")) score += 12;
                        if (HasBuiltStructure("bld_apothecary_conservatory")) score += 8;
                        break;
                }
                c.approval = Mathf.Clamp(score, 10, 100);
                sumApproval += c.approval;
            }

            int avgCouncil = _council.Count > 0 ? sumApproval / _council.Count : 65;
            int subsidyBonus = IsEdictActive(KingdomEdictType.GranarySubsidy) ? 8 : 0;
            _kingdomStability = Mathf.Clamp(avgCouncil + subsidyBonus - wars * 8, 15, 100);
        }

        private static void AdjustRelation(AiFactionState f, int delta)
        {
            if (f == null) return;
            f.relationScore = Mathf.Clamp(f.relationScore + delta, -100, 100);
            if (f.stance == DiplomaticStance.AtWar || f.stance == DiplomaticStance.Vassal) return;

            if (f.hasDefensiveAlliance || f.relationScore >= 60) f.stance = DiplomaticStance.Allied;
            else if (f.relationScore >= 18) f.stance = DiplomaticStance.Friendly;
            else if (f.relationScore <= -25) f.stance = DiplomaticStance.Rival;
            else f.stance = DiplomaticStance.Neutral;
        }

        public static string GetStanceLabel(DiplomaticStance stance)
        {
            switch (stance)
            {
                case DiplomaticStance.Allied: return "<color=#1F7A28><b>Sekutu</b></color>";
                case DiplomaticStance.Friendly: return "<color=#1D5B8C><b>Bersahabat</b></color>";
                case DiplomaticStance.Rival: return "<color=#C77812><b>Rival</b></color>";
                case DiplomaticStance.AtWar: return "<color=#B83228><b>PERANG</b></color>";
                case DiplomaticStance.Vassal: return "<color=#6A359C><b>Vassal (Upeti)</b></color>";
                default: return "<b>Netral</b>";
            }
        }

        public static string GetEdictLabel(KingdomEdictType edict)
        {
            switch (edict)
            {
                case KingdomEdictType.FreeTradeCharter: return "Piagam Dagang Bebas (+Pedagang)";
                case KingdomEdictType.MartialConscription: return "Wajib Militer (+20 Power, +Ksatria, -Tani)";
                case KingdomEdictType.GranarySubsidy: return "Subsidi Lumbung (-25 Koin/siklus, +Tani & Stabilitas)";
                case KingdomEdictType.ArcaneResearchGrant: return "Patronase Riset Aether (-20 Koin, +25 XP/siklus)";
                default: return edict.ToString();
            }
        }

        private static bool HasBuiltStructure(string objectId)
        {
            PlaceableObject[] all = FindObjectsByType<PlaceableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && !all[i].IsPreview && all[i].ObjectId == objectId) return true;
            }
            return false;
        }

        #region ISaveableModule

        public string ExportModuleJson()
        {
            DiplomacySavePayload p = new DiplomacySavePayload
            {
                politicalCycle = _politicalCycle,
                kingdomStability = _kingdomStability,
                activeEventIndex = _activeEventIndex,
                hasActiveEvent = _hasActiveEvent
            };
            foreach (KingdomEdictType e in _activeEdicts) p.activeEdicts.Add((int)e);
            p.factions.AddRange(_aiFactions);
            return JsonUtility.ToJson(p);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json)) return;
            DiplomacySavePayload p = JsonUtility.FromJson<DiplomacySavePayload>(json);
            if (p == null) return;

            _politicalCycle = Mathf.Max(0, p.politicalCycle);
            _kingdomStability = Mathf.Clamp(p.kingdomStability, 15, 100);
            _activeEventIndex = p.activeEventIndex;
            _hasActiveEvent = p.hasActiveEvent;

            _activeEdicts.Clear();
            if (p.activeEdicts != null)
            {
                for (int i = 0; i < p.activeEdicts.Count; i++)
                {
                    _activeEdicts.Add((KingdomEdictType)p.activeEdicts[i]);
                }
            }

            if (p.factions != null && p.factions.Count > 0)
            {
                _aiFactions.Clear();
                _aiFactions.AddRange(p.factions);
            }

            RecalculateCouncilAndStability();
            OnPoliticsUpdated?.Invoke();
        }

        #endregion
    }
}
