using System.Collections.Generic;
using UnityEngine;

public enum EnemyAttackKind { Decay, Plague, Spread, Fester, Wither, Flank, PointValue, FullRot, HighCardHunt, LowSweep }

[DisallowMultipleComponent]
public sealed class RandomEnemyTelegraph : MonoBehaviour
{
    [SerializeField] private HorizontalCardHolder hand;
    [SerializeField, Range(1, 3)] private int targetsPerAttack = 2;
    [SerializeField, Range(0f, 2f)] private float decayFraction = 0.30f;
    [Tooltip("Reserved for decay mitigation. Applied before rounding down when below one.")]
    [SerializeField, Range(0f, 1f)] private float decayMultiplier = 1f;
    [Header("Attack Selection")]
    [SerializeField] private bool randomAttackKind = true;
    [SerializeField] private EnemyAttackKind attackKind = EnemyAttackKind.Plague;
    [SerializeField, Range(1, 14)] private int pointDamage = 2;

    public EnemyAttackKind CurrentAttack { get; private set; }
    public event System.Action<Card> CardRotted;
    private readonly Dictionary<Card, float> announcedAmounts = new Dictionary<Card, float>();
    private readonly HashSet<Card> targets = new HashSet<Card>();
    private readonly HashSet<Card> stagedBlocks = new HashSet<Card>();
    private readonly HashSet<CardAttackVisuals> activeVisuals = new HashSet<CardAttackVisuals>();

    public void Initialize(HorizontalCardHolder holder) => hand = holder;
    public bool IsTargeted(Card card) => card != null && targets.Contains(card);

    public void RollNextTelegraph()
    {
        RelicSystem.Instance?.OnNewHand();
        ClearTelegraph();
        if (hand == null) return;
        int attackCount = System.Enum.GetValues(typeof(EnemyAttackKind)).Length;
        CurrentAttack = randomAttackKind ? (EnemyAttackKind)Random.Range(0, attackCount) : attackKind;
        var eligible = new List<Card3DInteractable>();
        foreach (var data in hand.cards)
        {
            if (data == null) continue;
            var physical = data.GetComponentInParent<Card3DInteractable>(true);
            if (physical != null && physical.PhysicalState == CardPhysicalState.InHand && physical.SourceCard != null) eligible.Add(physical);
        }
        if (eligible.Count == 0) return;
        var relics = RelicSystem.Instance;
        bool extraTarget = relics != null && relics.HasRelic(RelicType.DoubleDecay);

        // Full Rot remains a single-target attack, even with Double Decay or Plague All.
        if (CurrentAttack == EnemyAttackKind.FullRot)
        {
            var highCards = GetRankCandidates(eligible, 6, 13, true);
            if (highCards.Count == 0) CurrentAttack = EnemyAttackKind.Decay;
            else { AnnounceRandomSubset(highCards, 1); return; }
        }
        if (CurrentAttack == EnemyAttackKind.HighCardHunt && GetRankCandidates(eligible, 6, 13, false).Count == 0) CurrentAttack = EnemyAttackKind.Decay;
        if (CurrentAttack == EnemyAttackKind.LowSweep && GetRankCandidates(eligible, 1, 5, false).Count == 0) CurrentAttack = EnemyAttackKind.Decay;

        int baseCount = CurrentAttack == EnemyAttackKind.Plague ? 3 : CurrentAttack == EnemyAttackKind.HighCardHunt ? 1 : targetsPerAttack;
        int count = Mathf.Min(baseCount + (extraTarget ? 1 : 0), eligible.Count);
        if (CurrentAttack != EnemyAttackKind.PointValue && relics != null && relics.GetDecayAll())
        { foreach (var physical in eligible) Announce(physical); return; }

        if (CurrentAttack == EnemyAttackKind.HighCardHunt)
        { var highCards = GetRankCandidates(eligible, 6, 13, false); AnnounceRandomSubset(highCards, Mathf.Min(count, highCards.Count)); return; }
        if (CurrentAttack == EnemyAttackKind.LowSweep)
        { var lowCards = GetRankCandidates(eligible, 1, 5, false); AnnounceRandomSubset(lowCards, Mathf.Min(2 + (extraTarget ? 1 : 0), lowCards.Count)); return; }
        if (CurrentAttack == EnemyAttackKind.Flank)
        { if (eligible.Count > 0) Announce(eligible[0]); if (eligible.Count > 1) Announce(eligible[eligible.Count - 1]); if (extraTarget) AnnounceOneExtraUntargeted(eligible); return; }

        if (CurrentAttack == EnemyAttackKind.Spread || CurrentAttack == EnemyAttackKind.Fester || CurrentAttack == EnemyAttackKind.Wither)
        {
            for (int i = 0; i < eligible.Count; i++)
            {
                var source = eligible[i].SourceCard;
                if (CurrentAttack == EnemyAttackKind.Wither || (CurrentAttack == EnemyAttackKind.Fester && source.decayLevel > 0)) Announce(eligible[i]);
                if (CurrentAttack != EnemyAttackKind.Spread || source.decayLevel <= 0) continue;
                // Spread only affects the original immediate neighbours.
                if (i > 0) Announce(eligible[i - 1]);
                if (i + 1 < eligible.Count) Announce(eligible[i + 1]);
            }
            if (extraTarget) AnnounceOneExtraUntargeted(eligible);
            return;
        }
        AnnounceRandomSubset(eligible, count);
    }

    private List<Card3DInteractable> GetRankCandidates(List<Card3DInteractable> source, int minRank, int maxRank, bool excludeRotted)
    {
        var result = new List<Card3DInteractable>();
        foreach (var physical in source)
        {
            if (physical == null || physical.SourceCard == null) continue;
            var card = physical.SourceCard;
            if (card.cardValue < minRank || card.cardValue > maxRank || (excludeRotted && card.isDecayed)) continue;
            if (RelicSystem.Instance != null && RelicSystem.Instance.IsDecayProtected(card, hand.cards)) continue;
            result.Add(physical);
        }
        return result;
    }

    private void AnnounceRandomSubset(List<Card3DInteractable> eligible, int count)
    {
        count = Mathf.Clamp(count, 0, eligible.Count);
        for (int i = 0; i < count; i++) { int pick = Random.Range(i, eligible.Count); (eligible[i], eligible[pick]) = (eligible[pick], eligible[i]); Announce(eligible[i]); }
    }

    private void AnnounceOneExtraUntargeted(List<Card3DInteractable> eligible)
    {
        var options = new List<Card3DInteractable>();
        foreach (var physical in eligible) if (physical != null && physical.SourceCard != null && !targets.Contains(physical.SourceCard)) options.Add(physical);
        if (options.Count > 0) Announce(options[Random.Range(0, options.Count)], true);
    }

    private void Announce(Card3DInteractable physical, bool bonusTarget = false)
    {
        var card = physical.SourceCard;
        if (card == null || !targets.Add(card)) return;
        float amount;
        if (CurrentAttack == EnemyAttackKind.PointValue) amount = pointDamage;
        else if (CurrentAttack == EnemyAttackKind.FullRot) amount = 0f;
        else if (CurrentAttack == EnemyAttackKind.Fester) amount = bonusTarget ? Mathf.Max(1, card.decayLevel) : card.decayLevel;
        else if (CurrentAttack == EnemyAttackKind.Wither || CurrentAttack == EnemyAttackKind.Spread || CurrentAttack == EnemyAttackKind.LowSweep) amount = 1f;
        else if (CurrentAttack == EnemyAttackKind.HighCardHunt) amount = Mathf.Max(0, card.faceValue) * 0.5f;
        else { float fraction = CurrentAttack == EnemyAttackKind.Plague ? 0.30f : CurrentAttack == EnemyAttackKind.Flank ? 0.50f : decayFraction; amount = Mathf.Max(0, card.faceValue) * fraction; }

        announcedAmounts[card] = amount;
        var visuals = physical.GetComponent<CardAttackVisuals>();
        if (visuals == null) visuals = physical.gameObject.AddComponent<CardAttackVisuals>();
        visuals.SetPresentationVisible(hand.IsCardVisible(card)); activeVisuals.Add(visuals); visuals.SetTargeted(true);
        int displayed = decayMultiplier < 1f && CurrentAttack != EnemyAttackKind.PointValue && CurrentAttack != EnemyAttackKind.FullRot ? Mathf.FloorToInt(amount * decayMultiplier) : Mathf.CeilToInt(amount);
        bool doubleDecay = CurrentAttack != EnemyAttackKind.PointValue && CurrentAttack != EnemyAttackKind.FullRot && RelicSystem.Instance != null && RelicSystem.Instance.HasRelic(RelicType.DoubleDecay);
        if (doubleDecay) displayed *= 2;
        string intent = CurrentAttack == EnemyAttackKind.FullRot ? "FULL ROT" : CurrentAttack == EnemyAttackKind.PointValue ? CurrentAttack + " " + displayed + " pts" : CurrentAttack + " " + displayed + " rot";
        visuals.SetIntent(intent);
    }

    public void ResolveOfferedCard(Card3DInteractable card)
    { if (card == null || !IsTargeted(card.SourceCard) || !stagedBlocks.Add(card.SourceCard)) return; card.GetComponent<CardAttackVisuals>()?.PlayShieldBlock(); }
    public void UndoStagedCard(Card3DInteractable card)
    { if (card == null || card.SourceCard == null || !stagedBlocks.Remove(card.SourceCard)) return; var visuals = card.GetComponent<CardAttackVisuals>(); if (visuals != null) { visuals.CancelShieldBlock(); visuals.SetTargeted(true); } }
    public void ConfirmStagedBlocks()
    {
        int blockedCount = stagedBlocks.Count;
        int totalAttackCount = targets.Count;
        foreach (var card in stagedBlocks) targets.Remove(card);
        stagedBlocks.Clear();
        RelicSystem.Instance?.OnConfirmedAttackBlocks(blockedCount, totalAttackCount, hand != null ? hand.cards : null);
    }

    /// <summary>Resolve announced targets before card slots are reused. No implicit adjacency spread.</summary>
    public void ResolveAttack(List<Card> played, bool frozen)
    {
        var relics = RelicSystem.Instance;
        bool pointAttack = CurrentAttack == EnemyAttackKind.PointValue;
        bool fullRotAttack = CurrentAttack == EnemyAttackKind.FullRot;
        bool apply = pointAttack || (!frozen && (relics == null || relics.ShouldDecayThisTurn()));
        if (apply && hand != null)
        {
            var victims = new List<Card>(targets);
            foreach (var card in victims)
            {
                if (card == null || (played != null && played.Contains(card)) || stagedBlocks.Contains(card) || !hand.cards.Contains(card)) continue;
                float baseAmount = announcedAmounts.TryGetValue(card, out var announced) ? announced : Mathf.Max(0, card.faceValue) * decayFraction;
                if (pointAttack) { card.ApplyPointDamage(Mathf.CeilToInt(baseAmount)); continue; }
                if (relics != null && relics.IsDecayProtected(card, hand.cards)) continue;
                bool rotted;
                if (fullRotAttack) { if (card.cardValue < 6 || card.isDecayed) continue; rotted = card.ForceFullDecay(); }
                else
                {
                    float raw = baseAmount * decayMultiplier;
                    int amount = decayMultiplier < 1f ? Mathf.FloorToInt(raw) : Mathf.CeilToInt(raw);
                    if (relics != null && relics.HasRelic(RelicType.DoubleDecay)) amount *= 2;
                    if (amount <= 0) continue;
                    rotted = relics != null && relics.GetDecayRotOnStack() ? card.ForceFullDecay() : card.ApplyDecay(amount);
                }
                if (rotted) CardRotted?.Invoke(card);
            }
            if (!pointAttack) relics?.OnDecayPhaseEnd(hand.cards);
        }
        ClearTelegraph();
    }

    public void ClearTelegraph()
    { foreach (var visual in activeVisuals) if (visual != null) visual.SetTargeted(false); activeVisuals.Clear(); targets.Clear(); announcedAmounts.Clear(); stagedBlocks.Clear(); }
    private void OnDisable() => ClearTelegraph();
}
