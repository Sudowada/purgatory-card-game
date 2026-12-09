using UnityEngine;

/// <summary>
/// Reusable click-to-discover interaction for objects whose splash content is stored in DiscoveryItemData.
/// Add this to a discoverable object alongside its DiscoveryItemData component.
/// </summary>
public sealed class DiscoverableItemInteractable : WorldInteractable
{
    [SerializeField] private DiscoveryItemData itemData;
    [SerializeField] private ItemDiscoveryScreen discoveryScreen;
    [SerializeField] private bool hideAfterDiscovery = true;

    protected override void Start()
    {
        interactionType = InteractionType.Take;
        clickToInteract = true;
        interactKeyLabel = "LMB";

        if (itemData == null)
            itemData = GetComponent<DiscoveryItemData>();

        base.Start();
    }

    protected override void OnInteract()
    {
        if (itemData == null)
            itemData = GetComponent<DiscoveryItemData>();

        ItemDiscoveryScreen screen = discoveryScreen != null
            ? discoveryScreen
            : ItemDiscoveryScreen.Instance;

        if (itemData == null)
        {
            Debug.LogWarning($"{name}: Add a DiscoveryItemData component before interacting.", this);
            return;
        }

        if (!itemData.ShowOn(screen))
        {
            Debug.LogWarning($"{name}: Could not open the item discovery screen.", this);
            return;
        }

        if (hideAfterDiscovery)
            gameObject.SetActive(false);
    }
}
