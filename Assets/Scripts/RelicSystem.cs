using System.Collections.Generic;
using System.Linq;
using UnityEngine;
public enum RelicCategory { RuleChanger, DecayManipulation, ComboEngine, ScalingMultiplier, CardManipulation, RiskChallenge }
public enum RelicType
{
    FourthHand, DuelistsCode, PerfectGamble, ComboMachine, CardCycler, TacticalDelay,
    RotAlchemist, CorrosionEngine, SlowRot, RotBurst, Purifier, NecromancyRelic,
    PairAddict, LowCardGenius, HighRoller, OddCollector, EvenMaster, ComboBank,
    LoneWolf, TurnInvestor, GrindCore, PerfectHand, HighValueInvest, TimeEngine,
    AnchorCard, GoldenCard, DrawReactor, ValueLock,
    GlassCannon, DoubleDecay, InstantRot, PlagueAll,
    // Append new IDs so existing Inspector references retain their values.
    LoadedDice, RerollToken, CoinFlip,
    // Flexible scoring relics: append only to preserve serialized enum IDs.
    SpadeSeal, HeartSeal, DiamondSeal, ClubSeal,
    SmallMult, MediumMult, LargeMult,
    // Rank/parity relics: append to preserve saved enum values.
    MarkedNumbers, FourthBell,
    OddEtchings, EvenEtchings, RoyalCourt, SmallChange, AceInTheHole,
    PokerChip, // appended for save-compatible serialized enum IDs
    PieceOfChalk, BramsForceps, TinCup, BrokenGlass, BrokenMask, BurntMatch, BentRuler, Ledger, FinalImpression,
    // New common relics: append only to preserve serialized enum IDs.
    SootRag, DiscardMult, PlasticSpoon, MetalSpoon, GoldenSpoon, CrackedButton, ThreadbareGloves, RationTicket,
    BarbedThimble, TailorsNeedle,
    CouponStub, LuckyPenny, LooseThread, Scorecard, PennyJar, InterestSlip,
    BrokenVase, PunchedTicket, TinySeesaw, BarbedWire, BrokenGlasses,
    FourLeafClover, RabbitsFoot, Horseshoe, PaintBottle,
    RoyalEcho, RaisedKnuckle, Reliquary, EggTimer, CrushedCan, CommonCoffer, Pacifier, BurningMatch, GoldenEgg, WaxSeal, WornBookmark, GoldPocketwatch, BramsPhoto, Snowball, BrokenWatch, FineChina, Battery, Cerberus, GamblersTouch, RottingFlesh, DeadFly,
}
public enum RelicRarity { Common, Uncommon, Rare, Legendary }

[System.Serializable]
public class Relic
{
    public RelicType     type;
    public RelicCategory category;
    public string        displayName;
    public string        description;
    public string        flavorText;
    public RelicRarity rarity => RelicSystem.GetRarity(type);
    public Relic(RelicType t, RelicCategory cat, string name, string desc, string flavor = "")
    {
        type = t; category = cat; displayName = name; description = desc; flavorText = flavor;
    }
}
public class RelicSystem : MonoBehaviour
{
    public static RelicSystem Instance { get; private set; }
    public List<Relic> activeRelics = new List<Relic>();
    [SerializeField, Min(1)] private int relicCapacity = 5;
    public int RelicCapacity => relicCapacity;
    public bool CanAcquireRelic(RelicType type) => !HasRelic(type) && activeRelics.Count < relicCapacity;
    private int  _maxPlay             = 3;
    private int  _decayCount          = 3;
    private int  _minimumBase         = 0;
    private bool _decayEveryOtherTurn = false;
    private int  _decayTurnCounter    = 0;
    private bool _decayRotOnStack     = false;
    private bool _decayAll            = false;
    public float persistentMult = 1.0f;
    private float _ledgerBonusMult;
    private bool _tinCupPaidThisHand;
    private int _discardCountThisBattle;
    private float _barbedThimbleMultThisBattle;
    private int _cardsDrawnWithCycler;
    private int _crackedAbacusCurrentMult;
    private float _tinySeesawCurrentMultiplier = 1f;
    private int _eggTimerRoundsRemaining;
    private bool _eggTimerJustAdded;
    private int _burningMatchCurrentMult;
    private bool _burningMatchJustAdded;
    private int _goldenEggRoundsRemaining;
    private bool _goldenEggJustAdded;
    private int _snowballPairStreak;
    private bool _gamblerDoublePointsPending;
    private bool _batteryPending;
    private bool _batteryUsedThisBattle;
    private int _batteryStoredPoints;
    private float _batteryStoredMult;
    private RelicType? _lastSoldRelicType;
    private RelicType? _wornBookmarkCopy;
    private readonly Dictionary<(int value, string suit), int> _permanentPointBonus = new();
    private readonly Dictionary<(int value, string suit), int> _brokenWatchPlays = new();
    private readonly HashSet<int> _ranksPlayedThisBattle = new HashSet<int>();
    private readonly Dictionary<(int value, string suit), int> _threadbarePointBonus =
        new Dictionary<(int value, string suit), int>();
    public float LedgerBonusMult => _ledgerBonusMult;

    public void ResetForNewRun()
    {
        if (ShopManager.Instance != null) ShopManager.Instance.luck = 0f;
        _ledgerBonusMult = 0f;
        _tinCupPaidThisHand = false;
        _discardCountThisBattle = 0;
        _barbedThimbleMultThisBattle = 0f;
        _cardsDrawnWithCycler = 0;
        _crackedAbacusCurrentMult = 0;
        RefreshCardCyclerDescription();
        _ranksPlayedThisBattle.Clear();
        _threadbarePointBonus.Clear();
        _permanentPointBonus.Clear();
        _brokenWatchPlays.Clear();
        _lastSoldRelicType = null;
        _wornBookmarkCopy = null;
    }

    public void OnNewHand()
    {
        _tinCupPaidThisHand = false;
        if (HasRelic(RelicType.SmallMult)) RollCrackedAbacus();
    }

    public void OnRoundStarted(int roundNumber)
    {
        OnRoundStart(roundNumber);
        if (HasRelic(RelicType.EggTimer))
        {
            if (_eggTimerJustAdded) _eggTimerJustAdded = false;
            else if (--_eggTimerRoundsRemaining <= 0) HatchEggTimer();
        }
        if (HasRelic(RelicType.BurningMatch))
        {
            if (_burningMatchJustAdded) _burningMatchJustAdded = false;
            else _burningMatchCurrentMult = Mathf.Max(0, _burningMatchCurrentMult - 4);
        }
        if (HasRelic(RelicType.GoldenEgg))
        {
            if (_goldenEggJustAdded) _goldenEggJustAdded = false;
            else if (--_goldenEggRoundsRemaining <= 0) HatchGoldenEgg();
        }
        if (HasRelic(RelicType.CommonCoffer)) AddRandomRelicOfRarity(RelicRarity.Common);
    }

    private bool AddRandomRelicOfRarity(RelicRarity rarity)
    {
        if (activeRelics.Count >= relicCapacity) return false;
        var candidates = System.Enum.GetValues(typeof(RelicType)).Cast<RelicType>()
            .Where(t => !HasRelic(t) && GetRarity(t) == rarity).ToList();
        if (candidates.Count == 0) return false;
        AddRelic(candidates[Random.Range(0, candidates.Count)]);
        return true;
    }

    private void HatchEggTimer()
    {
        RemoveRelic(RelicType.EggTimer);
        AddRandomRelicOfRarity(RelicRarity.Rare);
    }

    private void HatchGoldenEgg()
    {
        RemoveRelic(RelicType.GoldenEgg);
        AddRandomRelicOfRarity(RelicRarity.Legendary);
    }

    private void RollCrackedAbacus()
    {
        int[] options = { 4, 0, 20, 2 };
        _crackedAbacusCurrentMult = options[Random.Range(0, options.Length)];
    }

    public List<(Card card, int faceValue)> PrepareGamblerTouchFaceDouble(List<Card> cards)
    {
        _gamblerDoublePointsPending = false;
        var originals = new List<(Card card, int faceValue)>();
        if (!HasRelic(RelicType.GamblersTouch) || cards == null || ShopManager.Instance == null ||
            Random.value >= ShopManager.Instance.GetLuckAdjustedChance(0.25f))
            return originals;

        foreach (Card card in cards.Where(c => c != null))
        {
            originals.Add((card, card.faceValue));
            card.faceValue = (int)System.Math.Min(int.MaxValue, (long)card.faceValue * 2L);
        }
        _gamblerDoublePointsPending = originals.Count > 0;
        return originals;
    }

    public void RestoreGamblerTouchFaceValues(List<(Card card, int faceValue)> originals)
    {
        if (originals == null) return;
        foreach (var item in originals)
            if (item.card != null) item.card.faceValue = item.faceValue;
    }

    public void OnThreeOfAKindPlayed(ComboType actualCombo)
    {
        if (HasRelic(RelicType.Cerberus) && actualCombo == ComboType.ThreeOfAKind &&
            ShopManager.Instance != null)
            ShopManager.Instance.luck += 1f;
    }

    public int GetStartingDecayStacks(int faceValue)
    {
        return HasRelic(RelicType.RottingFlesh) ? Mathf.FloorToInt(Mathf.Max(0, faceValue) * 0.5f) : 0;
    }

    public void OnCardDrawn()
    {
        if (!HasRelic(RelicType.CardCycler)) return;
        _cardsDrawnWithCycler++;
        if (_cardsDrawnWithCycler % 4 == 0) GainMult(RelicType.CardCycler, 1f);
        RefreshCardCyclerDescription();
    }

    private void RefreshCardCyclerDescription()
    {
        var relic = activeRelics.Find(r => r.type == RelicType.CardCycler);
        if (relic != null) relic.description = MakeRelicStatic(RelicType.CardCycler).description;
    }

    /// <summary>Builds an owned relic description with its live Mult/Mult in red.</summary>
    public string GetRelicDescription(Relic relic)
    {
        if (relic == null) return "";
        string description = HasRelic(relic.type)
            ? MakeRelicStatic(relic.type).description
            : relic.description;
        if (relic.type == RelicType.EggTimer)
            description += $" Hatches in {_eggTimerRoundsRemaining} rounds.";
        if (relic.type == RelicType.GoldenEgg)
            description += $" Hatches in {_goldenEggRoundsRemaining} rounds.";
        if (relic.type == RelicType.WornBookmark && _wornBookmarkCopy.HasValue)
            description += $" Copies {MakeRelicStatic(_wornBookmarkCopy.Value).displayName}.";
        string current = GetCurrentMultiplier(relic.type);
        string color = relic.type == RelicType.Horseshoe ? "#45D37A" : "#FF3333";
        return string.IsNullOrEmpty(current)
            ? description
            : $"{description} <color={color}>{current}</color>";
    }

    public void SetTinySeesawCurrentMultiplier(float multiplier)
    {
        if (HasRelic(RelicType.TinySeesaw))
            _tinySeesawCurrentMultiplier = Mathf.Max(0f, multiplier);
    }

    private string GetCurrentMultiplier(RelicType type)
    {
        float earned = earnedMult.TryGetValue(type, out float value) ? value : 0f;
        return type switch
        {
            RelicType.CardCycler => $"Current: +{_cardsDrawnWithCycler / 4} Mult",
            RelicType.LoadedDice => $"Current: +{LoadedDiceMult:0.##} Mult",
            RelicType.LuckyPenny => $"Current: +{(ShopManager.Instance != null ? ShopManager.Instance.luck * 60f : 0f):0.##} Points",
            RelicType.Ledger => $"Current: +{_ledgerBonusMult:0.##} Mult",
            RelicType.SmallMult => $"Current: +{_crackedAbacusCurrentMult} Mult",
            RelicType.DiscardMult => $"Current: +{_discardCountThisBattle * 6} Mult",
            RelicType.CrackedButton => $"Current: +{_ranksPlayedThisBattle.Count * 2} Mult",
            RelicType.BarbedThimble => $"Current: +{_barbedThimbleMultThisBattle:0.##} Mult",
            RelicType.TurnInvestor => $"Current: +{(ShopManager.Instance != null ? ShopManager.Instance.playerGold / 5 * 2 : 0)} Mult",
            RelicType.BentRuler => $"Current: x{1f + earned:0.00} Mult",
            RelicType.BrokenVase => $"Current: +{earned:0.##} Mult",
            RelicType.TinySeesaw => $"Current: x{_tinySeesawCurrentMultiplier:0.00} Mult",
            RelicType.Horseshoe => $"Current: +{(ShopManager.Instance != null ? ShopManager.Instance.luck * 10f : 0f):0.##} Mult",
            RelicType.Reliquary => $"Current: +{activeRelics.Count * 3} Mult",
            RelicType.BurningMatch => $"Current: +{_burningMatchCurrentMult} Mult",
            RelicType.LoneWolf => $"Current: +{earned:0.##} Mult",
            RelicType.GrindCore => $"Current: +{earned:0.##} Mult",
            RelicType.HighValueInvest => $"Current: +{earned:0.##} Mult",
            RelicType.TimeEngine => $"Current: +{earned:0.##} Mult",
            RelicType.ComboBank => $"Current: +{_comboBankBonus:0.##} Mult",
            _ => ""
        };
    }

    public void OnConfirmedAttackBlocks(int blockedCount, int totalAttackCount, List<Card> handCards)
    {
        if (blockedCount <= 0) return;
        if (HasRelic(RelicType.TinCup) && !_tinCupPaidThisHand)
        {
            ShopManager.Instance?.AddGold(1);
            _tinCupPaidThisHand = true;
            Debug.Log("[Relics] Tin Cup: +1 gold for blocking an attack.");
        }
        if (HasRelic(RelicType.ThreadbareGloves) && totalAttackCount > 0 && blockedCount == totalAttackCount && handCards != null)
        {
            foreach (Card card in handCards)
            {
                if (card == null) continue;
                var key = (card.cardValue, card.cardSuit);
                _threadbarePointBonus[key] = (_threadbarePointBonus.TryGetValue(key, out int old) ? old : 0) + 10;
            }
        }
        if (HasRelic(RelicType.BarbedThimble))
        {
            _barbedThimbleMultThisBattle += blockedCount;
            if (totalAttackCount > 0 && blockedCount == totalAttackCount)
                _barbedThimbleMultThisBattle += 6f;
        }
    }

    public void OnDiscardUsed()
    {
        if (HasRelic(RelicType.DiscardMult)) _discardCountThisBattle++;
    }
    public float LoadedDiceMult { get; private set; }
    // Commit-only result: 2 on heads, 0 on tails, 1 without a Poker Chip roll.
    // Score previews must NEVER roll the coin or change this value.
    public int LastPokerChipMultiplier { get; private set; } = 1;

    public void OnShopRerolled()
    {
        if (HasRelic(RelicType.LoadedDice))
        {
            LoadedDiceMult += 6f;
            Debug.Log($"[Relics] Loaded Dice now gives +{LoadedDiceMult:0} Mult.");
        }
        if (HasRelic(RelicType.PennyJar)) ShopManager.Instance?.AddGold(1);
    }

    public static RelicRarity GetRarity(RelicType type)
    {
        switch (type)
        {
            // Mult is intentionally rare: the difference tier remains the
            // reliable source of multiplicative power for every build.
            case RelicType.DuelistsCode:
            case RelicType.LoneWolf:
            case RelicType.GrindCore:
            case RelicType.HighValueInvest:
            case RelicType.TimeEngine:
            case RelicType.ComboBank:
            case RelicType.GoldenCard:
            case RelicType.PokerChip:
            case RelicType.GlassCannon:
            case RelicType.DoubleDecay:
            case RelicType.BentRuler:
            case RelicType.FinalImpression:
            case RelicType.BrokenVase:
            case RelicType.TinySeesaw:
            case RelicType.BarbedWire:
                return RelicRarity.Rare;
            // Loaded Dice and Turn Investor give +Mult, not Mult.
            case RelicType.LoadedDice:
            case RelicType.TurnInvestor:
            case RelicType.RerollToken: return RelicRarity.Uncommon;
            case RelicType.PennyJar:
            case RelicType.InterestSlip:
            case RelicType.PunchedTicket: return RelicRarity.Common;
            case RelicType.BrokenGlasses:
            case RelicType.Horseshoe:
            case RelicType.RaisedKnuckle:
            case RelicType.Reliquary:
            case RelicType.EggTimer:
            case RelicType.CommonCoffer: return RelicRarity.Uncommon;
            case RelicType.RoyalEcho:
            case RelicType.BurningMatch: return RelicRarity.Common;
            case RelicType.CrushedCan:
            case RelicType.Pacifier:
            case RelicType.GoldenEgg:
            case RelicType.GoldPocketwatch:
            case RelicType.Battery: return RelicRarity.Rare;
            case RelicType.WornBookmark: return RelicRarity.Legendary;
            case RelicType.WaxSeal:
            case RelicType.Snowball:
            case RelicType.FineChina: return RelicRarity.Common;
            case RelicType.BramsPhoto:
            case RelicType.BrokenWatch:
            case RelicType.Cerberus:
            case RelicType.DeadFly: return RelicRarity.Uncommon;
            case RelicType.GamblersTouch: return RelicRarity.Rare;
            case RelicType.RottingFlesh: return RelicRarity.Legendary;
            case RelicType.FourLeafClover:
            case RelicType.RabbitsFoot: return RelicRarity.Common;
            case RelicType.PaintBottle: return RelicRarity.Rare;
            case RelicType.CoinFlip:
            case RelicType.BrokenGlass: return RelicRarity.Uncommon;
            case RelicType.TinCup:
            case RelicType.BurntMatch:
            case RelicType.SootRag:
            case RelicType.DiscardMult:
            case RelicType.PlasticSpoon:
            case RelicType.MetalSpoon:
            case RelicType.ThreadbareGloves:
            case RelicType.RationTicket:
            case RelicType.TailorsNeedle:
            case RelicType.CouponStub:
            case RelicType.LuckyPenny:
            case RelicType.LooseThread:
            case RelicType.Scorecard: return RelicRarity.Common;
            case RelicType.GoldenSpoon:
            case RelicType.CrackedButton:
            case RelicType.BarbedThimble: return RelicRarity.Uncommon;
            case RelicType.BramsForceps: return RelicRarity.Uncommon;
            // Suit-scoring relics are versatile but still reward deckbuilding.
            case RelicType.SpadeSeal:
            case RelicType.HeartSeal:
            case RelicType.DiamondSeal:
            case RelicType.ClubSeal:
            case RelicType.MediumMult: return RelicRarity.Uncommon;
            case RelicType.SmallMult: return RelicRarity.Common;
            case RelicType.LargeMult: return RelicRarity.Rare;
            // Parity point boosts are accessible, focused ranks take planning.
            case RelicType.PieceOfChalk:
                        case RelicType.OddEtchings:
            case RelicType.EvenEtchings: return RelicRarity.Common;
            case RelicType.MarkedNumbers:
            case RelicType.FourthBell:
                        case RelicType.BrokenMask:
            case RelicType.Ledger:
            case RelicType.RoyalCourt:
            case RelicType.SmallChange: return RelicRarity.Uncommon;
            case RelicType.AceInTheHole: return RelicRarity.Rare;
        }
        // Preserve the old shop's category buckets for legacy relics until
        // individual rarities are assigned during the catalogue overhaul.
        var category = MakeRelicStatic(type).category;
        if (category == RelicCategory.RuleChanger || category == RelicCategory.DecayManipulation)
            return RelicRarity.Common;
        if (category == RelicCategory.ComboEngine || category == RelicCategory.ScalingMultiplier)
            return RelicRarity.Uncommon;
        return RelicRarity.Rare;
    }

    private readonly Dictionary<RelicType, float> earnedMult = new Dictionary<RelicType, float>();
    private void GainMult(RelicType type, float amount)
    {
        earnedMult[type] = (earnedMult.TryGetValue(type, out float old) ? old : 0f) + amount;
        persistentMult += amount;
    }
    private int  _winStreak     = 0;
    private int  _turnsSurvived = 0;
    private HashSet<ComboType> _combosSeenThisRun = new HashSet<ComboType>();
    private float _comboBankBonus = 0f;
    public bool gamblerDiscardAvailable = false;
    public bool CanUsePerfectGamble => HasRelic(RelicType.PerfectGamble) && gamblerDiscardAvailable;
    public int  goldenCardIndex         = -1;
    private bool _goldenCardInPlay      = false;
    // Tactical Delay alternates on committed offers: half Points, then +2 Mult.
    // Kept across encounters, but reset if the relic is unequipped or reacquired.
    private bool _tacticalBonusNextHand = false;
    public bool TacticalDelayBonusNextHand => HasRelic(RelicType.TacticalDelay) && _tacticalBonusNextHand;
    public void MarkGoldenCardInPlay() => _goldenCardInPlay = true;
    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(this); return; }
    }
    public void AddRelic(RelicType type)
    {
        if (HasRelic(type)) return;
        activeRelics.Add(MakeRelicStatic(type));
        OnRelicAdded(type);
        Recalculate();
    }
    public void RemoveRelic(RelicType type)
    {
        activeRelics.RemoveAll(r => r.type == type);
        if (type == RelicType.LoadedDice) LoadedDiceMult = 0f;
        if (type == RelicType.CardCycler) { _cardsDrawnWithCycler = 0; RefreshCardCyclerDescription(); }
        if (type == RelicType.SmallMult) _crackedAbacusCurrentMult = 0;
        if (type == RelicType.EggTimer) { _eggTimerRoundsRemaining = 0; _eggTimerJustAdded = false; }
        if (type == RelicType.GoldenEgg) { _goldenEggRoundsRemaining = 0; _goldenEggJustAdded = false; }
        if (type == RelicType.Battery) { _batteryPending = false; _batteryUsedThisBattle = false; _batteryStoredPoints = 0; _batteryStoredMult = 0f; }
        if (type == RelicType.WornBookmark && _wornBookmarkCopy.HasValue)
        {
            RelicType copy = _wornBookmarkCopy.Value;
            _wornBookmarkCopy = null;
            RemoveRelic(copy);
        }
        if (type == RelicType.FourLeafClover && ShopManager.Instance != null)
            ShopManager.Instance.luck = Mathf.Max(0f, ShopManager.Instance.luck - 4f);
        if (type == RelicType.GamblersTouch && ShopManager.Instance != null)
            ShopManager.Instance.luck = Mathf.Max(0f, ShopManager.Instance.luck - 1f);
        if (type == RelicType.BurningMatch) { _burningMatchCurrentMult = 0; _burningMatchJustAdded = false; }
        ShopManager.Instance?.OnEconomyRelicRemoved(type);
        if (earnedMult.TryGetValue(type, out float earned))
        { persistentMult = Mathf.Max(1f, persistentMult - earned); earnedMult.Remove(type); }
        if (type == RelicType.ComboBank) _comboBankBonus = 0f;
        if (type == RelicType.Ledger) _ledgerBonusMult = 0f;
        if (type == RelicType.PerfectGamble) gamblerDiscardAvailable = false;
        if (type == RelicType.TacticalDelay) _tacticalBonusNextHand = false;
        if (type == RelicType.GoldenCard) { goldenCardIndex = -1; _goldenCardInPlay = false; }
        Recalculate();
    }
    public bool HasRelic(RelicType type)
    {
        if (activeRelics.Exists(r => r.type == type)) return true;
        return type != RelicType.WornBookmark && _wornBookmarkCopy == type
            && activeRelics.Exists(r => r.type == RelicType.WornBookmark);
    }

    public void OnRelicSold(RelicType type)
    {
        _lastSoldRelicType = type;
        if (!activeRelics.Exists(r => r.type == RelicType.WornBookmark) || type == RelicType.WornBookmark)
            return;
        if (_wornBookmarkCopy.HasValue)
        {
            RelicType previous = _wornBookmarkCopy.Value;
            _wornBookmarkCopy = null;
            RemoveRelic(previous);
        }
        _wornBookmarkCopy = type;
        OnRelicAdded(type);
        Recalculate();
    }

    public int GetPermanentPointBonus(int value, string suit) =>
        _permanentPointBonus.TryGetValue((value, suit), out int bonus) ? bonus : 0;

    public void OnCardsCommittedForScoring(List<Card> cards)
    {
        if (!HasRelic(RelicType.BrokenWatch) || cards == null) return;
        foreach (Card card in cards.Where(c => c != null))
        {
            var key = (card.cardValue, card.cardSuit);
            _brokenWatchPlays[key] = (_brokenWatchPlays.TryGetValue(key, out int old) ? old : 0) + 1;
        }
    }

    /// <summary>
    /// Add points only; never alter face value, identity, combos, or difference.
    /// Called by Card.PointValue, so the on-card value and final Points agree.
    /// </summary>
    public int GetSuitPointBonus(string suit)
    {
        switch (suit)
        {
            case "♠": return HasRelic(RelicType.SpadeSeal) ? 20 : 0;
            case "♥": return HasRelic(RelicType.HeartSeal) ? 20 : 0;
            case "♦": return HasRelic(RelicType.DiamondSeal) ? 20 : 0;
            case "♣": return HasRelic(RelicType.ClubSeal) ? 20 : 0;
            default: return 0;
        }
    }
    /// <summary>
    /// Point relics stack per card, using card identity (A=1, J=11, Q=12, K=13).
    /// Only changes raw Points; never alters face-value differences or combos.
    /// </summary>
    public int GetRankPointBonus(int rank)
    {
        if (rank < 1 || rank > 13) return 0;
        int bonus = 0;
        if ((rank & 1) == 1 && HasRelic(RelicType.OddEtchings)) bonus += 10;
        if ((rank & 1) == 0 && HasRelic(RelicType.EvenEtchings)) bonus += 10;
        if (rank >= 11 && HasRelic(RelicType.RoyalCourt)) bonus += 15;
        if (rank >= 2 && rank <= 4 && HasRelic(RelicType.SmallChange)) bonus += 10;
        if (rank == 1 && HasRelic(RelicType.AceInTheHole)) bonus += 30;
        if (HasRelic(RelicType.BrokenGlasses)) bonus += 20;
        return bonus;
    }

    private void OnRelicAdded(RelicType type)
    {
        ShopManager.Instance?.OnEconomyRelicAcquired(type);
        if (type == RelicType.PerfectGamble)
            gamblerDiscardAvailable = true;
        if (type == RelicType.BentRuler)
            GainMult(RelicType.BentRuler, 0.1f); // starts at x1.1 Mult
        if (type == RelicType.TacticalDelay)
            _tacticalBonusNextHand = false; // first played hand is the half-Points hand
        if (type == RelicType.EggTimer) { _eggTimerRoundsRemaining = 5; _eggTimerJustAdded = true; }
        if (type == RelicType.GoldenEgg) { _goldenEggRoundsRemaining = 3; _goldenEggJustAdded = true; }
        if (type == RelicType.WornBookmark && _lastSoldRelicType.HasValue && _lastSoldRelicType.Value != RelicType.WornBookmark)
        {
            _wornBookmarkCopy = _lastSoldRelicType.Value;
            OnRelicAdded(_wornBookmarkCopy.Value);
        }
        if (type == RelicType.FourLeafClover && ShopManager.Instance != null)
            ShopManager.Instance.luck += 4f;
        if (type == RelicType.GamblersTouch && ShopManager.Instance != null)
            ShopManager.Instance.luck += 1f;
        if (type == RelicType.BurningMatch) { _burningMatchCurrentMult = 20; _burningMatchJustAdded = true; }
        if (type == RelicType.SmallMult) RollCrackedAbacus();
        if (type == RelicType.CardCycler) RefreshCardCyclerDescription();
    }
    public bool TryConsumePerfectGamble()
    {
        if (!CanUsePerfectGamble) return false;
        gamblerDiscardAvailable = false;
        return true;
    }
    private void Recalculate()
    {
        _maxPlay = 3; _decayCount = 3; _minimumBase = 0;
        _decayEveryOtherTurn = false; _decayRotOnStack = false; _decayAll = false;
        foreach (RelicType type in activeRelics.Select(r => r.type).Concat(_wornBookmarkCopy.HasValue ? new[] { _wornBookmarkCopy.Value } : System.Array.Empty<RelicType>()))
        {
            switch (type)
            {
                case RelicType.FourthHand:   _maxPlay = Mathf.Max(_maxPlay, 4); break;
                case RelicType.DuelistsCode: _maxPlay = 1; break;
                case RelicType.SlowRot:      _decayEveryOtherTurn = true; break;
                case RelicType.DoubleDecay:  _decayCount *= 2; break;
                case RelicType.InstantRot:   _decayRotOnStack = true; break;
                case RelicType.PlagueAll:    _decayAll = true; break;
            }
        }
    }
    public int  GetMaxPlay()         => _maxPlay;
    public int  GetDecayCount()      => _decayCount;
    public bool GetDecayRotOnStack() => _decayRotOnStack;
    public bool GetDecayAll()        => _decayAll;
    public int  GetMinimumBase()     => _minimumBase;
    public bool ShouldDecayThisTurn()
    {
        _decayTurnCounter++;
        if (!_decayEveryOtherTurn) return true;
        return (_decayTurnCounter % 2 == 0);
    }
    public void OnRoundStart(int roundNumber)
    {
        _snowballPairStreak = 0;
        _batteryPending = false;
        _batteryUsedThisBattle = false;
        _batteryStoredPoints = 0;
        _batteryStoredMult = 0f;
        _discardCountThisBattle = 0;
        _barbedThimbleMultThisBattle = 0f;
        _ranksPlayedThisBattle.Clear();
        _threadbarePointBonus.Clear();
        if (HasRelic(RelicType.PerfectGamble))
            gamblerDiscardAvailable = true;
        if (HasRelic(RelicType.GoldenCard))
            goldenCardIndex = Random.Range(0, 7);
        else
            goldenCardIndex = -1;
        if (HasRelic(RelicType.TimeEngine))
            GainMult(RelicType.TimeEngine, 0.08f * (roundNumber - 1));
        if (HasRelic(RelicType.ComboBank))
        {
            int unusedCount = System.Enum.GetValues(typeof(ComboType)).Length - _combosSeenThisRun.Count;
            _comboBankBonus += unusedCount * 0.1f;
        }
    }
    /// <summary>
    /// Award the Lone Wolf stack once for a committed single-card play.
    /// Called after score calculation so this stack affects subsequent hands.
    /// Kept separate from OnHandPlayed until the other scaling relic hooks are
    /// intentionally connected; don't activate unrelated relic effects here.
    /// </summary>
    public void OnSingleCardPlayed(int cardCount)
    {
        if (cardCount == 1 && HasRelic(RelicType.LoneWolf))
            GainMult(RelicType.LoneWolf, 0.2f);
    }

    public void OnCardsPlayed(List<Card> cards)
    {
        if (cards == null) return;
        int clubsPlayed = cards.Count(c => c != null && c.cardSuit == "♣");
        if (HasRelic(RelicType.RabbitsFoot) && clubsPlayed > 0 && ShopManager.Instance != null)
            ShopManager.Instance.luck += clubsPlayed * 0.1f;

        if (!HasRelic(RelicType.PaintBottle) || ShopManager.Instance == null) return;
        foreach (Card card in cards)
        {
            if (card == null || card.hasPermanentEffect) continue;
            if (Random.value < ShopManager.Instance.GetLuckAdjustedChance(0.02f, 1f))
            {
                card.hasPermanentEffect = true;
                Debug.Log($"[Relics] Paint Bottle marked {card.GetDisplayValue()} of {card.cardSuit} for a permanent card effect.");
            }
        }
    }

    public void OnHandPlayed(ComboResult result, bool playerWon)
    {
        _turnsSurvived++;
        if (HasRelic(RelicType.HighValueInvest) && result.scoringCards != null)
            foreach (var c in result.scoringCards)
                if (c.cardValue >= 10) GainMult(RelicType.HighValueInvest, 0.05f);
        if (playerWon)
        {
            _winStreak++;
            if (HasRelic(RelicType.GrindCore))
                GainMult(RelicType.GrindCore, 0.1f * _winStreak);
        }
        else _winStreak = 0;
        _combosSeenThisRun.Add(result.combo);
        if (HasRelic(RelicType.SmallMult)) RollCrackedAbacus();
    }
    public bool IsDecayProtected(Card card, List<Card> allCards)
    {
        if (HasRelic(RelicType.AnchorCard))
        {
            int minVal = allCards.Min(c => c.cardValue);
            if (card.cardValue == minVal) return true;
        }
        if (HasRelic(RelicType.ValueLock))
        {
            int maxVal = allCards.Max(c => c.cardValue);
            if (card.cardValue == maxVal) return true;
        }
        return false;
    }
    public int GetEffectiveCardValue(Card card, List<Card> allCards)
    {
        int val = card.cardValue;
        if (HasRelic(RelicType.CorrosionEngine) && card.decayLevel > 0)
            val += card.decayLevel * 2;
        if (HasRelic(RelicType.NecromancyRelic) && card.isDecayed)
            val += 8;
        return val;
    }
    public int GetEffectiveFaceValue(Card card, List<Card> heldCards = null, List<Card> playedCards = null)
    {
        if (card == null) return 0;
        int value = card.faceValue - (HasRelic(RelicType.BrokenGlasses) ? 1 : 0)
            - (HasRelic(RelicType.CrushedCan) ? 2 : 0);
        if (HasRelic(RelicType.FinalImpression) && card.isDecayed) value += 20;
        if (HasRelic(RelicType.RoyalEcho) && card.cardValue >= 11 && heldCards != null)
        {
            var unplayed = heldCards.Where(c => c != null && (playedCards == null || !playedCards.Contains(c))).ToList();
            if (unplayed.Count > 0)
                value += unplayed.Min(c => Mathf.Max(0, c.faceValue
                    - (HasRelic(RelicType.BrokenGlasses) ? 1 : 0)
                    - (HasRelic(RelicType.CrushedCan) ? 2 : 0)));
        }
        return Mathf.Max(0, value);
    }
    public int OnCardFullyRotted(Card card)
    {
        if (HasRelic(RelicType.RotBurst))
        {
            AudioManager.Instance?.Play("combo_big");
            return 30;
        }
        return 0;
    }
    public void OnDecayPhaseEnd(List<Card> handCards)
    {
        if (!HasRelic(RelicType.Purifier)) return;
        var mostDecayed = handCards
            .Where(c => c.decayLevel > 0 && !c.isDecayed)
            .OrderByDescending(c => c.decayLevel)
            .FirstOrDefault();
        if (mostDecayed != null && mostDecayed.decayLevel > 0)
        {
            mostDecayed.decayLevel--;
            AudioManager.Instance?.Play("ui_click");
        }
    }
    // ─────────────────────────────────────────────────────────────────────────
    // SCORE MODIFIERS — NEW Points × AdditiveMult × MultiplicativeMult × TierMult
    // ─────────────────────────────────────────────────────────────────────────
    private static bool HasThreeConsecutiveRanks(List<Card> cards)
    {
        if (cards == null || cards.Count < 3) return false;
        var ranks = cards.Where(c => c != null).Select(c => c.cardValue).Distinct().OrderBy(v => v).ToList();
        int run = 1;
        for (int i = 1; i < ranks.Count; i++)
        {
            run = ranks[i] == ranks[i - 1] + 1 ? run + 1 : 1;
            if (run >= 3) return true;
        }
        return false;
    }

    public int ApplyRelicModifiers(ComboResult result, bool consumeOneShotEffects = true, List<Card> heldCards = null)
    {
        if (consumeOneShotEffects && HasRelic(RelicType.CrackedButton) && result.scoringCards != null)
            foreach (Card card in result.scoringCards.Where(c => c != null))
                _ranksPlayedThisBattle.Add(card.cardValue);

        int snowballPoints = 0;
        if (HasRelic(RelicType.Snowball))
        {
            bool hasPair = result.combo == ComboType.Pair || result.combo == ComboType.TwoPair ||
                result.combo == ComboType.ThreeOfAKind || result.combo == ComboType.FullHouse ||
                result.combo == ComboType.FourOfAKind || result.combo == ComboType.FiveOfAKind;
            if (hasPair) snowballPoints = (_snowballPairStreak + 1) * 40;
            if (consumeOneShotEffects) _snowballPairStreak = hasPair ? _snowballPairStreak + 1 : 0;
        }

        // Tactical Delay's preview is deterministic. Only a *committed* offer
        // advances the phase. Apply half Points before +Mult, Mult and tier Mult,
        // never by halving the final score or changing individual card identities.
        bool tacticalActive = HasRelic(RelicType.TacticalDelay);
        bool tacticalBonusThisHand = tacticalActive && _tacticalBonusNextHand;
        if (tacticalActive && !tacticalBonusThisHand && !result.isPenalty)
            result.points = Mathf.FloorToInt(result.points * 0.5f);
        if (tacticalActive && consumeOneShotEffects)
            _tacticalBonusNextHand = !tacticalBonusThisHand;

        // Previewing must never roll or alter the last committed payout.
        if (consumeOneShotEffects) LastPokerChipMultiplier = 1;
        // Negative-score offers are also a risk: a heads doubles the penalty,
        // while tails removes it. This prevents poker-chip free immunity.
        bool lostToEnemy = result.difference < 0;
        if (consumeOneShotEffects && lostToEnemy && HasRelic(RelicType.BrokenVase))
            GainMult(RelicType.BrokenVase, 0.1f);
        if (consumeOneShotEffects && lostToEnemy && HasRelic(RelicType.PunchedTicket))
            ShopManager.Instance?.AddGold(2);

        if (result.isPenalty)
        {
            int penalty = result.penaltyAmount;
            if (HasRelic(RelicType.GlassCannon)) penalty = Mathf.RoundToInt(penalty * 2f);
            result.penaltyAmount = penalty;
            int score = -penalty;
            if (consumeOneShotEffects && HasRelic(RelicType.PokerChip))
            {
                float chance = ShopManager.Instance != null
                    ? ShopManager.Instance.PokerChipWinChance : 0.5f;
                bool heads = Random.value < chance;
                LastPokerChipMultiplier = heads ? 2 : 0;
                score = heads
                    ? (int)System.Math.Max(-int.MaxValue, (long)score * 2L) : 0;
                result.multiplicativeMult = LastPokerChipMultiplier;
                result.description += heads
                    ? " | POKER CHIP: HEADS x2 PENALTY"
                    : " | POKER CHIP: TAILS 0 PENALTY";
            }
            result.finalScore = score;
            _gamblerDoublePointsPending = false;
            return score;
        }
        if (consumeOneShotEffects && HasRelic(RelicType.GamblersTouch) && ShopManager.Instance != null &&
            Random.value < ShopManager.Instance.GetLuckAdjustedChance(0.25f))
        {
            ComboType[] rolls = System.Enum.GetValues(typeof(ComboType)).Cast<ComboType>()
                .Where(c => c != ComboType.HighCard).ToArray();
            ComboType rolledCombo = rolls[Random.Range(0, rolls.Length)];
            result.combo = rolledCombo;
            result.additiveMult += rolledCombo switch
            {
                ComboType.Pair => 2f,
                ComboType.TwoPair => 2.8f,
                ComboType.ThreeOfAKind => 6f,
                ComboType.AscendingRun => 4f,
                ComboType.AllRoyals => 1.5f,
                ComboType.FullHouse => 2f,
                ComboType.FourOfAKind => 2.5f,
                ComboType.FiveOfAKind => 4f,
                _ => 0f
            };
            result.description += $" | GAMBLER’S TOUCH: {rolledCombo}";
        }

        bool bentRulerStackThisHand = HasRelic(RelicType.BentRuler) && result.difference >= 1 && result.difference <= 3;
        if (bentRulerStackThisHand && consumeOneShotEffects)
            GainMult(RelicType.BentRuler, 0.1f);
        var   cards   = result.scoringCards;
        float addMult = result.additiveMult;

        if (cards != null && cards.Count > 0 && HasRelic(RelicType.HighRoller))
            result.points += cards.Count(c => c != null && GetEffectiveFaceValue(c) >= 10) * 15;

        if (cards != null)
        {
            if (HasRelic(RelicType.Scorecard) && result.difference >= 1 && result.difference <= 3)
            {
                foreach (Card card in cards.Where(c => c != null))
                {
                    result.points += 10;
                    if (consumeOneShotEffects)
                    {
                        var key = (card.cardValue, card.cardSuit);
                        _permanentPointBonus[key] = (_permanentPointBonus.TryGetValue(key, out int old) ? old : 0) + 10;
                    }
                }
            }
            if (HasRelic(RelicType.WaxSeal) && cards.Count > 0)
                result.points += 30;
            if (HasRelic(RelicType.DeadFly))
                addMult += cards.Sum(c => c != null ? c.decayLevel * 4f : 0f);
            if (HasRelic(RelicType.RottingFlesh))
                addMult += cards.Sum(c => c == null ? 0f : c.isDecayed ? 60f : c.decayLevel > 0 ? 30f : 0f);
            if (HasRelic(RelicType.BramsPhoto) && cards.Any(c => c != null && c.cardValue == 13) &&
                cards.Any(c => c != null && c.cardValue == 12)) result.points += 60;
            if (HasRelic(RelicType.FineChina))
                result.points += cards.Count(c => c != null && c.cardValue == 12) * 40;
            if (HasRelic(RelicType.BrokenWatch))
                result.points += cards.Where(c => c != null).Sum(c =>
                    (_brokenWatchPlays.TryGetValue((c.cardValue, c.cardSuit), out int plays) ? plays : 0) * 10);
            result.points += snowballPoints;
            if (HasRelic(RelicType.SootRag))
                result.points += cards.Sum(c => c != null ? c.decayLevel * 10 : 0);
            if (HasRelic(RelicType.PlasticSpoon)) result.points += 10;
            if (cards.Count == 2 && HasRelic(RelicType.MetalSpoon)) result.points += 20;
            if (cards.Count == 1 && HasRelic(RelicType.GoldenSpoon)) result.points += 30;
            result.points += cards.Sum(c => c != null && _threadbarePointBonus.TryGetValue((c.cardValue, c.cardSuit), out int bonus) ? bonus : 0);
            int distinctRanks = _ranksPlayedThisBattle
                .Union(cards.Where(c => c != null).Select(c => c.cardValue)).Distinct().Count();
            if (HasRelic(RelicType.CrackedButton)) addMult += distinctRanks * 2f;
            if (HasRelic(RelicType.LooseThread) && cards.Where(c => c != null).GroupBy(c => c.cardSuit).Any(g => g.Count() >= 2))
                addMult += 2f;
        }
        if (HasRelic(RelicType.LuckyPenny) && ShopManager.Instance != null)
            result.points += Mathf.RoundToInt(ShopManager.Instance.luck * 60f);
        if (HasRelic(RelicType.DiscardMult)) addMult += _discardCountThisBattle * 6f;
        if (consumeOneShotEffects && HasRelic(RelicType.RationTicket) &&
            result.difference >= 1 && result.difference <= 2)
            ShopManager.Instance?.AddGold(1);

        if (HasRelic(RelicType.CrushedCan) && heldCards != null)
            result.points += heldCards.Where(c => c != null && (cards == null || !cards.Contains(c)))
                .Sum(c => c.PointValue);

        if (HasRelic(RelicType.Battery) && _batteryPending)
        {
            result.points += _batteryStoredPoints;
            addMult += _batteryStoredMult;
            if (consumeOneShotEffects) _batteryPending = false;
        }

        if (cards != null && cards.Count > 0 && HasRelic(RelicType.BramsForceps))
            result.points += Mathf.Max(0, cards[0].PointValue); // first staged card scores twice

        int rottedPlayed = cards?.Count(c => c != null && c.isDecayed) ?? 0;
        float ledgerThisPlay = HasRelic(RelicType.Ledger) ? rottedPlayed * 6f : 0f;
        if (consumeOneShotEffects) _ledgerBonusMult += ledgerThisPlay;
        addMult += _ledgerBonusMult + (consumeOneShotEffects ? 0f : ledgerThisPlay);

        if (HasRelic(RelicType.PieceOfChalk) && HasThreeConsecutiveRanks(cards))
            addMult += 5f;

        if (HasRelic(RelicType.BrokenGlass) && heldCards != null)
        {
            var rankCounts = heldCards.Concat(cards ?? new List<Card>()).Where(c => c != null).Distinct()
                .GroupBy(c => c.cardValue).Select(g => g.Count()).ToList();
            if (rankCounts.Count > 0)
            {
                int largestGroup = rankCounts.Max();
                addMult += rankCounts.Where(count => count == largestGroup).Sum() * 4f;
            }
        }

        if (cards != null && cards.Count >= 2)
        {
            if (HasRelic(RelicType.BrokenMask) && cards.Select(c => c.cardSuit).Distinct().Count() == cards.Count)
                addMult += 5f;
            if (HasRelic(RelicType.BurntMatch) && cards.Select(c => c.cardSuit).Distinct().Count() == 1)
                result.points += 40;
        }
        if (tacticalBonusThisHand) addMult += 2f;
        if (HasRelic(RelicType.LoadedDice)) addMult += LoadedDiceMult;
        // General-purpose additive Mult: compatible with any combo and suit.
        if (HasRelic(RelicType.SmallMult)) addMult += _crackedAbacusCurrentMult;
        if (HasRelic(RelicType.MediumMult)) addMult += 4f;
        if (HasRelic(RelicType.LargeMult)) addMult += 9f;
        // All of these are additive, per-card (not once per offer).
        if (cards != null)
        {
            if (HasRelic(RelicType.OddCollector))
                addMult += cards.Count(c => (c.cardValue & 1) == 1) * 2f;
            if (HasRelic(RelicType.EvenMaster))
                addMult += cards.Count(c => (c.cardValue & 1) == 0) * 2f;
            if (HasRelic(RelicType.MarkedNumbers))
                addMult += cards.Count(c => c.cardValue == 1 || c.cardValue == 4 ||
                                            c.cardValue == 7 || c.cardValue == 9) * 3f;
            if (HasRelic(RelicType.FourthBell))
                addMult += cards.Count(c => c.cardValue == 4) * 4f;

        }
        if (HasRelic(RelicType.BarbedThimble)) addMult += _barbedThimbleMultThisBattle;
        if (HasRelic(RelicType.RaisedKnuckle) && heldCards != null)
        {
            var unplayed = heldCards.Where(c => c != null && (cards == null || !cards.Contains(c))).ToList();
            if (unplayed.Count > 0)
                addMult += 2f * unplayed.Min(c => GetEffectiveFaceValue(c));
        }
        if (HasRelic(RelicType.Reliquary)) addMult += activeRelics.Count * 3f;
        if (HasRelic(RelicType.BurningMatch)) addMult += _burningMatchCurrentMult;
        if (HasRelic(RelicType.EggTimer)) addMult -= 10f;
        if (HasRelic(RelicType.Horseshoe) && ShopManager.Instance != null)
            addMult += ShopManager.Instance.luck * 10f;
        if (HasRelic(RelicType.GoldenEgg)) addMult -= 100f;
        // Turn Investor: dynamic +Mult from gold HELD, not spent or earned
        // lifetime gold. Uncapped, recalculated for both preview and scoring.
        if (HasRelic(RelicType.TurnInvestor) && ShopManager.Instance != null)
            addMult += (ShopManager.Instance.playerGold / 5) * 2f;
        // Starts with base 1 + combo bonus.
        float mulMult = 1f;                    // relic multiplicative stack
        // Bent Ruler starts at x1.1; a qualifying committed offer adds a stack.
        // Previews include the stack that the committed hand will earn.
        mulMult *= persistentMult + (bentRulerStackThisHand && !consumeOneShotEffects ? 0.1f : 0f);
        // ── Persistent Mult: harder-to-find, run-scaling relics ─────────────
        // ── ComboBank ─────────────────────────────────────────────────────────
        if (HasRelic(RelicType.ComboBank) && _comboBankBonus > 0)
            mulMult *= (1f + _comboBankBonus);
        // ── DuelistsCode: ×3 multiplicative if 1 card ────────────────────────
        if (HasRelic(RelicType.DuelistsCode) && cards?.Count == 1)
            mulMult *= 3f;
        // ── GlassCannon: ×3 multiplicative ───────────────────────────────────
        if (HasRelic(RelicType.GlassCannon))
            mulMult *= 3f;
        // ── DoubleDecay: ×2 multiplicative ───────────────────────────────────
        if (HasRelic(RelicType.DoubleDecay))
            mulMult *= 2f;
        if (HasRelic(RelicType.BarbedWire))
            mulMult *= 3f;
        if (HasRelic(RelicType.Pacifier)) result.tierMult *= 1.5f;
        // ── RotAlchemist: each decay stack adds +1 additive Mult ─────────────
        if (HasRelic(RelicType.RotAlchemist) && cards != null)
            addMult += cards.Sum(c => c != null ? c.decayLevel : 0);
        // ── PairAddict: triples additive mult for pairs ───────────────────────
        if (HasRelic(RelicType.PairAddict) &&
            (result.combo == ComboType.Pair || result.combo == ComboType.TwoPair))
            addMult += result.additiveMult * 2f;
        // ── ComboMachine: pair → three-of-a-kind additive bridge ─────────────
        if (HasRelic(RelicType.ComboMachine) && result.combo == ComboType.Pair)
            addMult += 0.7f;
        // ── LowCardGenius: all cards ≤4 → double additive mult ───────────────
        if (HasRelic(RelicType.LowCardGenius) && cards != null)
            if (cards.All(c => c.cardValue <= 4))
                addMult *= 2f;
        // ── PerfectHand: no decayed cards → +10 flat after formula ───────────
        int flatBonus = 0;
        if (HasRelic(RelicType.PerfectHand) && cards != null && !cards.Any(c => c.isDecayed))
            flatBonus += 30;
        // ── GoldenCard: ×10 multiplicative ───────────────────────────────────
        if (HasRelic(RelicType.GoldenCard) && _goldenCardInPlay)
        {
            mulMult *= 10f;
            if (consumeOneShotEffects) _goldenCardInPlay = false;
        }
        // ── Store back for HUD display ────────────────────────────────────────
        if (_gamblerDoublePointsPending)
        {
            result.points = (int)System.Math.Min(int.MaxValue, (long)result.points * 2L);
            result.description += " | GAMBLER’S TOUCH: DOUBLE POINTS";
            _gamblerDoublePointsPending = false;
        }
        if (HasRelic(RelicType.Battery) && consumeOneShotEffects && !_batteryUsedThisBattle)
        {
            _batteryStoredPoints = result.points;
            _batteryStoredMult = addMult;
            _batteryPending = true;
            _batteryUsedThisBattle = true;
        }
        result.additiveMult       = addMult;
        result.multiplicativeMult = mulMult;
        result.flatBonus = flatBonus;
        // ── FINAL: Points × +Mult × Mult × Difference Mult + flat ──────────
        int finalScore = Mathf.Max(0,
            Mathf.RoundToInt(result.points * addMult * mulMult * result.tierMult) + flatBonus);
        string pokerChipMessage = "";
        if (consumeOneShotEffects && HasRelic(RelicType.PokerChip))
        {
            float chance = ShopManager.Instance != null
                ? ShopManager.Instance.PokerChipWinChance : 0.5f;
            bool heads = Random.value < chance;
            LastPokerChipMultiplier = heads ? 2 : 0;
            // The chip acts LAST on the complete hand score (including flat
            // bonuses), not just on one scoring ingredient. 0 truly means 0.
            finalScore = heads
                ? (int)System.Math.Min(int.MaxValue, (long)finalScore * 2L) : 0;
            mulMult *= LastPokerChipMultiplier; // Show the outcome in the HUD.
            result.multiplicativeMult = mulMult;
            pokerChipMessage = heads
                ? " | POKER CHIP: HEADS x2"
                : " | POKER CHIP: TAILS 0";
        }
        result.finalScore = finalScore;
        // Keep the in-world OFFER result message aligned with the four
        // distinct scoring ingredients shown in ScoreHUD.
        result.description =
            $"{result.comboName} | DIFF +{result.difference} | " +
            $"{result.points:N0} POINTS · +{addMult:0.##} +MULT · " +
            $"x{mulMult:0.##} xMULT · x{result.tierMult:0.##} DIFF xMULT" +
            (tacticalActive ? (tacticalBonusThisHand
                ? " | TACTICAL DELAY: +2 MULT"
                : " | TACTICAL DELAY: HALF POINTS") : "") +
            pokerChipMessage;
        return finalScore;
    }
    // ── Rot threshold modifier (called from Card.InitCardStats) ───────────────
    public int GetRotThreshold(int baseThreshold)
    {
        // Future relics that buff rot threshold go here
        // e.g. if (HasRelic(RelicType.ThickBark)) return baseThreshold + 2;
        return Mathf.Max(1, baseThreshold);
    }
    public int GetExtraDrawCount(ComboResult result)
    {
        int extra = 0;
        if (HasRelic(RelicType.DrawReactor) && result.combo >= ComboType.Pair)
            extra += 1;
        return extra;
    }
    public int ModifyEnemyValue(int baseVal)
    {
        int modified = baseVal;
        if (HasRelic(RelicType.BarbedWire)) modified += 20;
        if (HasRelic(RelicType.Pacifier)) modified = Mathf.Max(0, modified - 5);
        if (HasRelic(RelicType.GlassCannon)) modified *= 2;
        return modified;
    }
    public static Relic MakeRelicStatic(RelicType type) => type switch
    {
        RelicType.LoadedDice => new Relic(type, RelicCategory.ScalingMultiplier,
            "Loaded Dice", "+6 Mult per shop reroll, including free ones.",
            "Every second chance carries a weight."),
        RelicType.RerollToken => new Relic(type, RelicCategory.RuleChanger,
            "Reroll Token", "One free reroll per shop visit. Expires when you leave.",
            "Present this for another chance."),
        RelicType.CoinFlip => new Relic(type, RelicCategory.RuleChanger,
            "Coin Flip", "After each battle: 50% chance for 2 free rerolls; +2% per <color=#45D37A>Luck</color>.",
            "Heads, you get another chance."),
        RelicType.FourLeafClover => new Relic(type, RelicCategory.ScalingMultiplier,
            "Four-Leaf Clover", "+4 <color=#45D37A>Luck</color>."),
        RelicType.RabbitsFoot => new Relic(type, RelicCategory.ScalingMultiplier,
            "Rabbit’s Foot", "+0.1 <color=#45D37A>Luck</color> per Club played."),
        RelicType.Horseshoe => new Relic(type, RelicCategory.ScalingMultiplier,
            "Horseshoe", "+10 Mult per <color=#45D37A>Luck</color>."),
        RelicType.PaintBottle => new Relic(type, RelicCategory.RiskChallenge,
            "Paint Bottle", "1 in 50 chance to paint a played card; +2% per <color=#45D37A>Luck</color>."),
        RelicType.RoyalEcho => new Relic(type, RelicCategory.CardManipulation,
            "Royal Echo", "Face cards gain your lowest held face value."),
        RelicType.RaisedKnuckle => new Relic(type, RelicCategory.ScalingMultiplier,
            "Raised Knuckle", "2× lowest held face value as Mult."),
        RelicType.Reliquary => new Relic(type, RelicCategory.ScalingMultiplier,
            "Reliquary", "+3 Mult per relic owned."),
        RelicType.EggTimer => new Relic(type, RelicCategory.RiskChallenge,
            "Egg Timer", "−10 Mult; hatches into a Rare relic."),
        RelicType.CrushedCan => new Relic(type, RelicCategory.RiskChallenge,
            "Crushed Can", "Held cards score; all cards −2 face value."),
        RelicType.CommonCoffer => new Relic(type, RelicCategory.CardManipulation,
            "Common Coffer", "Start each round: random Common relic if room."),
        RelicType.Pacifier => new Relic(type, RelicCategory.RiskChallenge,
            "Pacifier", "Enemy −5 face value; x1.5 Diff Mult."),
        RelicType.BurningMatch => new Relic(type, RelicCategory.ScalingMultiplier,
            "Burning Match", "+20 Mult; −4 per round."),
        RelicType.GoldenEgg => new Relic(type, RelicCategory.RiskChallenge,
            "Golden Egg", "−100 Mult; hatches into a Legendary relic."),
        RelicType.WaxSeal => new Relic(type, RelicCategory.ComboEngine,
            "Wax Seal", "Lowest card played: +30 Points."),
        RelicType.WornBookmark => new Relic(type, RelicCategory.CardManipulation,
            "Worn Bookmark", "Copies your last sold relic."),
        RelicType.GoldPocketwatch => new Relic(type, RelicCategory.CardManipulation,
            "Gold Pocketwatch", "Once per battle: replay your last hand; discard 3 cards."),
        RelicType.BramsPhoto => new Relic(type, RelicCategory.ComboEngine,
            "Bram’s Photo", "+60 Points with a King and Queen."),
        RelicType.Snowball => new Relic(type, RelicCategory.ScalingMultiplier,
            "Snowball", "+40 Points per consecutive hand with a Pair."),
        RelicType.BrokenWatch => new Relic(type, RelicCategory.ScalingMultiplier,
            "Broken Watch", "+10 Points per time each card is played this run."),
        RelicType.FineChina => new Relic(type, RelicCategory.ComboEngine,
            "Fine China", "+40 Points per Queen played."),
        RelicType.Battery => new Relic(type, RelicCategory.CardManipulation,
            "Battery", "Once per battle: bank a hand’s Points and Mult for the next hand."),
        RelicType.Cerberus => new Relic(type, RelicCategory.ScalingMultiplier,
            "Cerberus", "+1 <color=#45D37A>Luck</color> per Three of a Kind played."),
        RelicType.GamblersTouch => new Relic(type, RelicCategory.RiskChallenge,
            "Gambler’s Touch", "+1 <color=#45D37A>Luck</color>. 25%: random combo; 25%: double face and Points. Luck boosts odds."),
        RelicType.RottingFlesh => new Relic(type, RelicCategory.RiskChallenge,
            "Rotting Flesh", "Cards start half-rotted. Partially decayed: +30 Mult; fully rotted: +60 Mult."),
        RelicType.DeadFly => new Relic(type, RelicCategory.DecayManipulation,
            "Dead Fly", "+4 Mult per decay stack played."),
        RelicType.PokerChip => new Relic(type, RelicCategory.RiskChallenge,
            "Poker Chip",
            "50% chance: x2 score or 0. +2% per <color=#45D37A>Luck</color> (max 95%).",
            "Gamblers always quit before hitting it big"),
        RelicType.PieceOfChalk => new Relic(type, RelicCategory.ComboEngine,
            "Piece of Chalk", "+5 Mult with 3 consecutive ranks.",
            "Bram marked the wall, then kept counting."),
        RelicType.BramsForceps => new Relic(type, RelicCategory.ComboEngine,
            "Bram's Forceps", "First played card scores twice.",
            "A careful hand, even at the end."),
        RelicType.TinCup => new Relic(type, RelicCategory.ScalingMultiplier,
            "Tin Cup", "First block each hand: +1 gold.",
            "It catches more than water."),
        RelicType.BrokenGlass => new Relic(type, RelicCategory.ComboEngine,
            "Broken Glass", "+4 Mult per card in your largest matching-rank group. Ties count.",
            "Every shard remembers the same face."),
        RelicType.BrokenMask => new Relic(type, RelicCategory.ComboEngine,
            "Broken Mask", "+5 Mult if all played cards have different suits.",
            "No two faces fit the same lie."),
        RelicType.BurntMatch => new Relic(type, RelicCategory.ComboEngine,
            "Burnt Match", "+40 Points if all played cards share a suit.",
            "One flare in the dark."),
        RelicType.BentRuler => new Relic(type, RelicCategory.ComboEngine,
            "Bent Ruler", "Starts at x1.1 Mult. Win by 1–3: +0.1 Mult. Stacks.",
            "The measure was never straight."),
        RelicType.FinalImpression => new Relic(type, RelicCategory.DecayManipulation,
            "Final Impression", "+20 face value per fully rotted card played.",
            "Bram's final impression never fades."),
        RelicType.Ledger => new Relic(type, RelicCategory.ScalingMultiplier,
            "Ledger", "+6 Mult per fully rotted card played. Stacks.",
            "Bram recorded every loss."),
        RelicType.SpadeSeal => new Relic(type, RelicCategory.ComboEngine,
            "Spade Seal", "+20 Points per Spade card.",
            "Steel remembers every cut."),
        RelicType.HeartSeal => new Relic(type, RelicCategory.ComboEngine,
            "Heart Seal", "+20 Points per Heart card.",
            "Even sacrifice has a pulse."),
        RelicType.DiamondSeal => new Relic(type, RelicCategory.ComboEngine,
            "Diamond Seal", "+20 Points per Diamond card.",
            "Harder than the cell walls."),
        RelicType.ClubSeal => new Relic(type, RelicCategory.ComboEngine,
            "Club Seal", "+20 Points per Club card.",
            "The mark of a survivor."),
        RelicType.SmallMult => new Relic(type, RelicCategory.ComboEngine,
            "Cracked Abacus", "Each hand: +4, +0, +20 or +2 Mult.",
            "A little more than before."),
        RelicType.MediumMult => new Relic(type, RelicCategory.ComboEngine,
            "Brass Ledger", "+4 Mult.",
            "The figures never lie."),
        RelicType.LargeMult => new Relic(type, RelicCategory.ComboEngine,
            "Gilded Ledger", "+9 Mult.",
            "Every debt comes due."),
        RelicType.MarkedNumbers => new Relic(type, RelicCategory.ComboEngine,
            "Marked Numbers", "+3 Mult per Ace, 4, 7, or 9 played.",
            "Some numbers refuse to stay buried."),
        RelicType.FourthBell => new Relic(type, RelicCategory.ComboEngine,
            "Fourth Bell", "+4 Mult per 4 played.",
            "Four knocks. Then silence."),
        RelicType.OddEtchings => new Relic(type, RelicCategory.ComboEngine,
            "Odd Etchings", "+10 Points per odd card.",
            "The marks never come in pairs."),
        RelicType.EvenEtchings => new Relic(type, RelicCategory.ComboEngine,
            "Even Etchings", "+10 Points per even card.",
            "Every score has its twin."),
        RelicType.RoyalCourt => new Relic(type, RelicCategory.ComboEngine,
            "Royal Court", "+15 Points per Jack, Queen, or King.",
            "They ruled long before the cell was built."),
        RelicType.SmallChange => new Relic(type, RelicCategory.ComboEngine,
            "Small Change", "+10 Points per 2, 3, or 4.",
            "The smallest scraps still matter."),
        RelicType.AceInTheHole => new Relic(type, RelicCategory.ComboEngine,
            "Ace in the Hole", "+30 Points per Ace.",
            "One last card kept from the guards."),
        RelicType.FourthHand      => new Relic(type, RelicCategory.RuleChanger,       "Extra Finger",     "Play up to 4 cards.",                                        "More hands, more suffering."),
        RelicType.DuelistsCode    => new Relic(type, RelicCategory.RuleChanger,       "Duelist's Code",   "Play 1 card per hand; x3 Mult.",                        "One blow, decisive."),
        RelicType.PerfectGamble   => new Relic(type, RelicCategory.RuleChanger,       "Perfect Gamble",   "Once per round, discard and redraw your hand.",                "Burn it all. Start clean."),
        RelicType.ComboMachine    => new Relic(type, RelicCategory.RuleChanger,       "Combo Machine",    "Pairs count as Three of a Kind.",                                     "Two becomes three in purgatory."),
        RelicType.CardCycler      => new Relic(type, RelicCategory.RuleChanger,       "Card Cycler",      "+1 Mult per 4 cards drawn.",                           "Motion is survival."),
        RelicType.TacticalDelay   => new Relic(type, RelicCategory.RuleChanger,       "Tactical Delay",   "Alternate hands: half Points, then +2 Mult.",                                "Patience sharpens the blade."),
        RelicType.RotAlchemist    => new Relic(type, RelicCategory.DecayManipulation, "Rot Alchemist",    "+1 Mult per decay stack played.",           "Ruin is a resource."),
        RelicType.CorrosionEngine => new Relic(type, RelicCategory.DecayManipulation, "Corrosion Engine", "Decay adds face value instead of lowering it.",           "Corruption breeds power."),
        RelicType.SlowRot         => new Relic(type, RelicCategory.DecayManipulation, "Slow Rot",         "Decay every other turn.",                                   "Time moves differently here."),
        RelicType.RotBurst        => new Relic(type, RelicCategory.DecayManipulation, "Rot Burst",        "Fully rotted card: +30 score.",                        "Death is an offering."),
        RelicType.Purifier        => new Relic(type, RelicCategory.DecayManipulation, "Purifier",         "Each turn, remove 1 decay from your most-decayed card.",        "Something resists the rot."),
        RelicType.NecromancyRelic => new Relic(type, RelicCategory.DecayManipulation, "Necromancy",       "+20 Point Value per fully rotten card played.",                 "The dead serve willingly."),
        RelicType.PairAddict      => new Relic(type, RelicCategory.ComboEngine,       "Pair Addict",      "Pairs and Two Pair: triple base Mult.",                                "Symmetry is sacred."),
        RelicType.LowCardGenius   => new Relic(type, RelicCategory.ComboEngine,       "Low Card Genius",  "If all played cards are ≤4, double Mult.",         "Weakness weaponised."),
        RelicType.HighRoller      => new Relic(type, RelicCategory.ComboEngine,       "High Roller",      "+15 Points per card with face value ≥10.",          "Only royalty survives."),
        RelicType.OddCollector    => new Relic(type, RelicCategory.ComboEngine,       "Odd Collector",    "+2 Mult per odd card played.",                    "The odd ones hold the power."),
        RelicType.EvenMaster      => new Relic(type, RelicCategory.ComboEngine,       "Even Master",      "+2 Mult per even card played.",                   "Balance is strength."),
        RelicType.ComboBank       => new Relic(type, RelicCategory.ComboEngine,       "Combo Bank",       "+0.1 Mult per unused combo each round.",          "Patience compounds interest."),
        RelicType.LoneWolf        => new Relic(type, RelicCategory.ScalingMultiplier, "Lone Wolf",        "Single-card play: +0.2 persistent Mult.", "Alone, unbowed."),
        RelicType.TurnInvestor    => new Relic(type, RelicCategory.ScalingMultiplier, "Turn Investor",    "+2 Mult per 5 gold held.",                     "Every breath is compounding interest."),
        RelicType.GrindCore       => new Relic(type, RelicCategory.ScalingMultiplier, "Grind Core",       "Win streak: +0.1 persistent Mult per win.",            "Momentum is everything."),
        RelicType.PerfectHand     => new Relic(type, RelicCategory.ScalingMultiplier, "Perfect Hand",     "No decayed cards played: +30 score.",                 "Purity has its rewards."),
        RelicType.HighValueInvest => new Relic(type, RelicCategory.ScalingMultiplier, "High Value Fund",  "+0.05 persistent Mult per rank 10+ card played.",       "Invest in excellence."),
        RelicType.TimeEngine      => new Relic(type, RelicCategory.ScalingMultiplier, "Time Engine",      "+0.08 Mult per elapsed round.",                               "Purgatory is patient."),
        RelicType.AnchorCard      => new Relic(type, RelicCategory.CardManipulation,  "Anchor Card",      "Lowest-value card is immune to decay.",                           "One thing holds."),
        RelicType.GoldenCard      => new Relic(type, RelicCategory.CardManipulation,  "Golden Card",      "One random card each round: x10 Mult when played.",     "Fortune favours the desperate."),
        RelicType.DrawReactor     => new Relic(type, RelicCategory.CardManipulation,  "Draw Reactor",     "Pair or better: draw 1 card.",                        "Momentum feeds momentum."),
        RelicType.ValueLock       => new Relic(type, RelicCategory.CardManipulation,  "Value Lock",       "Your highest-value card cannot decay.",                                "The crown is protected."),
        RelicType.GlassCannon     => new Relic(type, RelicCategory.RiskChallenge,     "Glass Cannon",     "Enemy face value doubles each round; x3 Mult.",         "Everything to gain. Everything to lose."),
        RelicType.DoubleDecay     => new Relic(type, RelicCategory.RiskChallenge,     "Double Decay",     "Enemy attacks: +1 target, double decay; x2 Mult.",            "Rot faster. Score harder."),
        RelicType.SootRag          => new Relic(type, RelicCategory.DecayManipulation, "Soot Rag",          "+10 Points per decay stack on played cards.", "The ash clings to everything."),
        RelicType.DiscardMult      => new Relic(type, RelicCategory.ScalingMultiplier, "Discard Counter",   "+6 Mult per discard used this battle.", "Every lost card leaves a mark."),
        RelicType.PlasticSpoon     => new Relic(type, RelicCategory.ComboEngine,       "Plastic Spoon",     "+10 Points per hand played.", "Cheap, but still useful."),
        RelicType.MetalSpoon       => new Relic(type, RelicCategory.ComboEngine,       "Metal Spoon",       "+20 Points per hand played with exactly 2 cards.", "It survived the kitchen."),
        RelicType.GoldenSpoon      => new Relic(type, RelicCategory.ComboEngine,       "Golden Spoon",      "+30 Points per hand played with exactly 1 card.", "A little luxury in a small cell."),
        RelicType.CrackedButton    => new Relic(type, RelicCategory.ScalingMultiplier, "Cracked Button", "+2 Mult per distinct rank played this battle.", "It came loose one by one."),
        RelicType.ThreadbareGloves => new Relic(type, RelicCategory.DecayManipulation, "Threadbare Gloves", "Perfect block: +10 Points to cards in hand.", "The last layer still holds."),
        RelicType.RationTicket     => new Relic(type, RelicCategory.RuleChanger,       "Ration Ticket",     "Win by 1–2: +1 gold.", "A narrow victory still earns a meal."),
        RelicType.InstantRot       => new Relic(type, RelicCategory.DecayManipulation, "Instant Rot",       "Decay affects face value above 50% of its value."),
        RelicType.PlagueAll        => new Relic(type, RelicCategory.DecayManipulation, "Plague All",        "Decay attacks hit all cards."),
        RelicType.BarbedThimble    => new Relic(type, RelicCategory.ScalingMultiplier, "Barbed Thimble",  "+1 Mult per attack blocked. Perfect block: +6 Mult.", "The thorns remember."),
        RelicType.TailorsNeedle    => new Relic(type, RelicCategory.ComboEngine,       "Tailor's Needle",  "+4 Mult if all played cards share a suit.", "A stitch in time."),
        RelicType.CouponStub       => new Relic(type, RelicCategory.RuleChanger,       "Coupon Stub",      "First paid reroll each shop: -1 gold (min 1).", "One more pull, for less."),
        RelicType.LuckyPenny       => new Relic(type, RelicCategory.RuleChanger,       "Lucky Penny",      "+60 Points per <color=#45D37A>Luck</color>.", "Luck turns into score."),
        RelicType.LooseThread      => new Relic(type, RelicCategory.ComboEngine,       "Loose Thread",     "+2 Mult if 2+ played cards share a suit.", "The pattern is coming apart."),
        RelicType.Scorecard        => new Relic(type, RelicCategory.ComboEngine,       "Scorecard",        "Win by 1–3: +10 Points permanently to played cards.", "Every narrow win counts."),
        RelicType.PennyJar        => new Relic(type, RelicCategory.ScalingMultiplier, "Penny Jar", "+1 gold per reroll.", "It never stays empty."),
        RelicType.InterestSlip    => new Relic(type, RelicCategory.ScalingMultiplier, "Interest Slip", "Battle reward: +1 gold per 10 held.", "Small sums grow."),
        RelicType.BrokenVase    => new Relic(type, RelicCategory.ScalingMultiplier, "Broken Vase", "Each loss: +0.1 Mult. Stacks.", "A crack for every defeat."),
        RelicType.PunchedTicket => new Relic(type, RelicCategory.RuleChanger, "Punched Ticket", "Each loss: +2 gold.", "A poor hand still buys supper."),
        RelicType.TinySeesaw => new Relic(type, RelicCategory.ScalingMultiplier, "Tiny Seesaw", "Losses use the tier matching the shortfall.", "The lower side rises."),
        RelicType.BarbedWire => new Relic(type, RelicCategory.RiskChallenge, "Barbed Wire", "Enemy face value +20; x3 Mult.", "Every strand bites."),
        RelicType.BrokenGlasses => new Relic(type, RelicCategory.ComboEngine, "Broken Glasses", "Your cards: −1 face value, +20 Points.", "The world looks closer."),
        _ => new Relic(type, RelicCategory.RuleChanger, "Unknown", "???")
    };
    public string GetSynergyHint(RelicType type)
    {
        bool has(RelicType t) => HasRelic(t);
        return type switch
        {
            RelicType.RotAlchemist    => has(RelicType.DoubleDecay)    ? "Synergy: Double Decay!" :
                                         has(RelicType.SlowRot)        ? "Synergy: Slow Rot steady income" : "",
            RelicType.CorrosionEngine => has(RelicType.RotAlchemist)   ? "Synergy: Rot Alchemist" : "",
            RelicType.PairAddict      => has(RelicType.ComboMachine)   ? "Synergy: Combo Machine pairs!" :
                                         has(RelicType.DrawReactor)    ? "Synergy: Draw on every pair" : "",
            RelicType.DrawReactor     => has(RelicType.PairAddict)     ? "Synergy: Pair Addict" : "",
            RelicType.LoneWolf        => has(RelicType.DuelistsCode)   ? "Synergy: Duelist stacks fast!" : "",
            RelicType.DuelistsCode    => has(RelicType.LoneWolf)       ? "Synergy: Lone Wolf" :
                                         has(RelicType.GoldenCard)     ? "Synergy: Golden Card x10!" : "",
            RelicType.GoldenCard      => has(RelicType.DuelistsCode)   ? "Synergy: Duelist triple!" : "",
            RelicType.GlassCannon     => has(RelicType.PerfectHand)    ? "Synergy: Keep cards clean!" :
                                         has(RelicType.LoneWolf)       ? "Synergy: Solo wolf slays" : "",
            RelicType.DoubleDecay     => has(RelicType.BarbedThimble) ? "Synergy: More targets to block" :
                                         has(RelicType.RotAlchemist)   ? "Synergy: Rot Alchemist" :
                                         has(RelicType.NecromancyRelic)? "Synergy: Necromancy scores rot" : "",
            RelicType.BarbedThimble   => has(RelicType.DoubleDecay)    ? "Synergy: More targets to block" :
                                         has(RelicType.ThreadbareGloves)? "Synergy: Block for Points and Mult" :
                                         has(RelicType.TinCup)         ? "Synergy: Block for gold and Mult" : "",
            RelicType.TailorsNeedle   => has(RelicType.BurntMatch)     ? "Synergy: Same-suit Points and Mult" :
                                         has(RelicType.SpadeSeal)      ? "Synergy: Spade Points and Mult" :
                                         has(RelicType.HeartSeal)      ? "Synergy: Heart Points and Mult" :
                                         has(RelicType.DiamondSeal)    ? "Synergy: Diamond Points and Mult" :
                                         has(RelicType.ClubSeal)       ? "Synergy: Club Points and Mult" : "",
            RelicType.NecromancyRelic => has(RelicType.DoubleDecay)    ? "Synergy: Double Decay" : "",
            RelicType.ComboBank       => has(RelicType.TurnInvestor)   ? "Synergy: Gold-backed +Mult with scaling Mult" : "",
            RelicType.TimeEngine      => has(RelicType.TurnInvestor)   ? "Synergy: +Mult from gold, Mult from time" :
                                         has(RelicType.GrindCore)      ? "Synergy: Win streak + time" : "",
            RelicType.HighRoller      => has(RelicType.PairAddict)     ? "Note: Royals are low-pt cards" : "",
            RelicType.AnchorCard      => has(RelicType.ValueLock)      ? "Synergy: Double protection!" : "",
            RelicType.ValueLock       => has(RelicType.AnchorCard)     ? "Synergy: Anchor + Lock!" : "",
            RelicType.BurntMatch      => has(RelicType.TailorsNeedle)  ? "Synergy: Same-suit Points and Mult" :
                                         has(RelicType.LooseThread)    ? "Synergy: Same-suit Points and Mult" : "",
            RelicType.LoadedDice      => has(RelicType.CouponStub)     ? "Synergy: Cheaper rerolls still stack Mult" :
                                         has(RelicType.LuckyPenny)     ? "Synergy: Rerolls add Mult; Luck adds Points" : "",
            RelicType.RerollToken     => has(RelicType.CouponStub)     ? "Synergy: Free rerolls, cheaper paid rerolls" :
                                         has(RelicType.LoadedDice)     ? "Synergy: Free rerolls add Mult" : "",
            RelicType.CoinFlip        => has(RelicType.LuckyPenny)     ? "Synergy: Luck boosts free rerolls and Points" : "",
            RelicType.PennyJar        => has(RelicType.LoadedDice)     ? "Synergy: +Gold and +Mult per reroll" :
                                         has(RelicType.LuckyPenny)     ? "Synergy: Rerolls pay; Luck adds Points" :
                                         has(RelicType.CouponStub)     ? "Synergy: Cheaper rerolls pay gold" :
                                         has(RelicType.CoinFlip)        ? "Synergy: Coin Flip rerolls pay gold" : "",
            RelicType.InterestSlip    => has(RelicType.TurnInvestor)   ? "Synergy: Gold adds interest and +Mult" : "",
            RelicType.BrokenVase       => has(RelicType.PunchedTicket)  ? "Synergy: Losses add Mult and gold" : "",
            RelicType.PunchedTicket    => has(RelicType.BrokenVase)     ? "Synergy: Losses add gold and Mult" :
                                         has(RelicType.TinySeesaw)     ? "Synergy: Losses score and pay gold" : "",
            RelicType.TinySeesaw       => has(RelicType.BrokenVase) && has(RelicType.PunchedTicket)
                                         ? "Synergy: Loss scores, pays gold, stacks Mult" :
                                         has(RelicType.BrokenVase)      ? "Synergy: Losses score and stack Mult" :
                                         has(RelicType.PunchedTicket)   ? "Synergy: Losses score and pay gold" : "",
            RelicType.BarbedWire => has(RelicType.GlassCannon)   ? "Synergy: Enemy +20 then doubles; x9 Mult" : "",
            RelicType.CouponStub      => has(RelicType.LoadedDice)     ? "Synergy: Cheaper rerolls still stack Mult" :
                                         has(RelicType.RerollToken)    ? "Synergy: Free rerolls plus a paid discount" : "",
            RelicType.LuckyPenny      => has(RelicType.Cerberus)       ? "Synergy: Three of a Kind builds Luck and Points" :
                                         has(RelicType.GamblersTouch) ? "Synergy: Luck boosts gambles and Points" :
                                         has(RelicType.FourLeafClover) ? "Synergy: Luck boosts odds and Points" :
                                         has(RelicType.RabbitsFoot)    ? "Synergy: Clubs add Luck and Points" :
                                         has(RelicType.LoadedDice)     ? "Synergy: Rerolls add Mult; Luck adds Points" :
                                         has(RelicType.CoinFlip)       ? "Synergy: Luck boosts free rerolls and Points" : "",
            RelicType.LooseThread     => has(RelicType.TailorsNeedle)  ? "Synergy: Same-suit Mult stacks" :
                                         has(RelicType.BurntMatch)     ? "Synergy: Suit Points and Mult" : "",
            RelicType.Scorecard       => has(RelicType.BentRuler)      ? "Synergy: Narrow wins stack Mult and Points" :
                                         has(RelicType.RationTicket)   ? "Synergy: Narrow wins pay gold and Points" : "",
            RelicType.BentRuler       => has(RelicType.Scorecard)      ? "Synergy: Narrow wins stack Mult and Points" :
                                         has(RelicType.RationTicket)   ? "Synergy: Narrow wins pay gold" : "",
            RelicType.RationTicket    => has(RelicType.Scorecard)      ? "Synergy: Narrow wins pay gold and Points" :
                                         has(RelicType.BentRuler)      ? "Synergy: Narrow wins stack Mult" : "",
            RelicType.Cerberus => has(RelicType.Horseshoe) ? "Synergy: Three of a Kind builds Mult" :
                                        has(RelicType.LuckyPenny) ? "Synergy: Three of a Kind builds Luck and Points" : "",
            RelicType.GamblersTouch => has(RelicType.PokerChip) ? "Synergy: Luck boosts both gambles" :
                                           has(RelicType.Horseshoe) ? "Synergy: +Mult and better odds from Luck" :
                                           has(RelicType.LuckyPenny) ? "Synergy: Luck boosts gambles and Points" : "",
            RelicType.RottingFlesh => has(RelicType.DeadFly) ? "Synergy: Decay adds Points and Mult" :
                                          has(RelicType.SootRag) ? "Synergy: Decay adds Points and Mult" :
                                          has(RelicType.Ledger) ? "Synergy: Rot adds +Mult and Mult" :
                                          has(RelicType.DoubleDecay) ? "Synergy: More decay, more Mult" : "",
            RelicType.DeadFly => has(RelicType.RottingFlesh) ? "Synergy: Decay adds Points and Mult" :
                                    has(RelicType.SootRag) ? "Synergy: Decay adds Points and Mult" :
                                    has(RelicType.DoubleDecay) ? "Synergy: More decay, more Mult" : "",
            _ => ""
        };
    }
}
