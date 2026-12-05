using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Prototype wall-poster rune. Uses the existing WorldInteractable proximity prompt
/// and Read interaction, then remembers the discovered rune between runs.
/// </summary>
public class RunePosterInteractable : WorldInteractable
{
    [Header("Rune")]
    [SerializeField] private string runeId = "cell_wall_247";
    [SerializeField] private string runeCode = "247";
    [SerializeField] private UnityEvent<string> onRuneRead = new UnityEvent<string>();

    private string DiscoveryKey => $"Purgatory.RuneDiscovered.{runeId}";

    protected override void Awake()
    {
        base.Awake();
        interactionType = InteractionType.Read;
    }

    protected override void OnInteract()
    {
        PlayerPrefs.SetInt(DiscoveryKey, 1);
        PlayerPrefs.Save();
        onRuneRead?.Invoke(runeCode);
        Debug.Log($"Rune discovered: {runeCode}", this);
    }

    public static bool IsRuneDiscovered(string id)
    {
        return PlayerPrefs.GetInt($"Purgatory.RuneDiscovered.{id}", 0) == 1;
    }
}
