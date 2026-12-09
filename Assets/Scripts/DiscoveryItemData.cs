using UnityEngine;

/// <summary>Inspector-authored content for an item discovery splash.</summary>
public sealed class DiscoveryItemData : MonoBehaviour
{
    [Header("Splash content")]
    [SerializeField] private string itemName = "New Item";
    [SerializeField] private DiscoveryItemCategory itemType = DiscoveryItemCategory.Collectible;
    [SerializeField, TextArea(2, 5)] private string description;
    [SerializeField, TextArea(2, 4)] private string effect;

    [Header("Optional 2D fallback")]
    [SerializeField] private Sprite previewSprite;

    [Header("3D discovery preview")]
    [SerializeField] private GameObject previewModel;
    [SerializeField] private Vector3 previewRotation = new Vector3(90f, 0f, 0f);

    public string ItemName => itemName;
    public DiscoveryItemCategory ItemType => itemType;
    public string Description => description;
    public string Effect => effect;
    public Sprite PreviewSprite => previewSprite;
    public GameObject PreviewModel => previewModel;
    public Vector3 PreviewRotation => previewRotation;

    public bool ShowOn(ItemDiscoveryScreen screen)
    {
        if (screen == null) return false;

        string body = description?.Trim() ?? string.Empty;
        string effectText = effect?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(effectText))
            body = string.IsNullOrEmpty(body)
                ? "EFFECT: " + effectText
                : body + "\n\nEFFECT: " + effectText;

        return screen.Show(previewSprite, itemName, body, itemType, previewModel, previewRotation);
    }
}
