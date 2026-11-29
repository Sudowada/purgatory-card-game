using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bridges confirmed card offers to the physical runes in the exploration room.
/// Put this beside the scene's CardOfferingController.
/// </summary>
[RequireComponent(typeof(CardOfferingController))]
public class RuneOfferingListener : MonoBehaviour
{
    private CardOfferingController offeringController;

    private void Awake()
    {
        offeringController = GetComponent<CardOfferingController>();
    }

    private void OnEnable()
    {
        if (offeringController == null)
            offeringController = GetComponent<CardOfferingController>();

        if (offeringController != null)
            offeringController.OfferingResolved += HandleOfferingResolved;
    }

    private void OnDisable()
    {
        if (offeringController != null)
            offeringController.OfferingResolved -= HandleOfferingResolved;
    }

    private void HandleOfferingResolved(IReadOnlyList<Card> cards)
    {
        RuneInteractable[] runes = FindObjectsByType<RuneInteractable>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (RuneInteractable rune in runes)
        {
            if (rune != null)
                rune.TryResolveOffer(cards);
        }
    }
}
