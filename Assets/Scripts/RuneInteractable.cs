using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// A physical number rune that can be discovered in Exploration and solved
/// by offering its card values in the card game.
/// </summary>
public class RuneInteractable : WorldInteractable
{
    private const string FlagPrefix = "RunePuzzle.";

    [Header("Rune Puzzle")]
    [SerializeField] private string runeId = "cell_rune_01";
    [SerializeField] private int[] cardValues = { 2, 4, 7 };
    [SerializeField] private bool orderSensitive = true;
    [SerializeField] private bool allowMouseClick = true;

    [Header("Optional Display")]
    [SerializeField] private TMP_Text numberText;
    [SerializeField] private bool writeValuesToText;

    [Header("Feedback")]
    [SerializeField] private string discoveredMessage = "You memorize the rune.";
    [SerializeField] private string alreadySolvedMessage = "The rune's secret is already known.";
    [SerializeField] private string solvedMessage = "The rune answers your offering.";
    [SerializeField] private UnityEvent onRuneSolved;

    private int lastInteractFrame = -1;
    private string DiscoveredKey => FlagPrefix + runeId + ".discovered";
    private string SolvedKey => FlagPrefix + runeId + ".solved";

    public string RuneId => runeId;
    public bool IsDiscovered => GetFlag(DiscoveredKey);
    public bool IsSolved => GetFlag(SolvedKey);

    protected override void Start()
    {
        base.Start();
        if (writeValuesToText && numberText != null)
            numberText.text = string.Join("", cardValues);
    }

    protected override void Update()
    {
        base.Update();

        if (!allowMouseClick || GameStateManager.Instance == null ||
            GameStateManager.Instance.CurrentState != GameState.Exploration ||
            Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;

        Vector2 pointer = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
            : Mouse.current.position.ReadValue();

        Ray ray = _cam.ScreenPointToRay(pointer);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance) &&
            (hit.transform == transform || hit.transform.IsChildOf(transform)))
            InteractOnce();
    }

    protected override void OnInteract() => InteractOnce();

    private void InteractOnce()
    {
        if (lastInteractFrame == Time.frameCount) return;
        lastInteractFrame = Time.frameCount;

        if (IsSolved)
        {
            ShowMessage(alreadySolvedMessage);
            return;
        }

        SetFlag(DiscoveredKey, true);
        ShowMessage(discoveredMessage);
    }

    /// <summary>Called after an offering has resolved. Cards are in staged order.</summary>
    public bool TryResolveOffer(IReadOnlyList<Card> offeredCards)
    {
        if (!IsDiscovered || IsSolved || offeredCards == null ||
            offeredCards.Count != cardValues.Length)
            return false;

        if (orderSensitive)
        {
            for (int i = 0; i < cardValues.Length; i++)
            {
                if (offeredCards[i] == null || offeredCards[i].cardValue != cardValues[i])
                    return false;
            }
        }
        else if (!MatchesUnordered(offeredCards))
        {
            return false;
        }

        SetFlag(SolvedKey, true);
        onRuneSolved?.Invoke();
        ShowMessage(solvedMessage);
        Debug.Log($"[RunePuzzle] Solved rune '{runeId}'.");
        return true;
    }

    private bool MatchesUnordered(IReadOnlyList<Card> offeredCards)
    {
        var remaining = new List<int>(cardValues);
        foreach (Card card in offeredCards)
        {
            if (card == null) return false;
            int index = remaining.IndexOf(card.cardValue);
            if (index < 0) return false;
            remaining.RemoveAt(index);
        }
        return remaining.Count == 0;
    }

    private static bool GetFlag(string key)
    {
        return PuzzleManager.Instance != null
            ? PuzzleManager.Instance.GetFlag(key)
            : PlayerPrefs.GetInt(key, 0) == 1;
    }

    private static void SetFlag(string key, bool value)
    {
        if (PuzzleManager.Instance != null) PuzzleManager.Instance.SetFlag(key, value);
        else
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(runeId))
            runeId = gameObject.name.ToLowerInvariant().Replace(" ", "_");

        if (cardValues == null) return;
        for (int i = 0; i < cardValues.Length; i++)
            cardValues[i] = Mathf.Clamp(cardValues[i], 1, 13);
    }
#endif
}
