using UnityEngine;

/// <summary>
/// One-time permanent pickup for the coin hidden in the switch alcove.
/// The discovery persists between runs; ShopManager applies its +2 gold
/// at the beginning of each new run.
/// </summary>
public sealed class StartingGoldCoinInteractable : WorldInteractable
{
    [Header("Discovery Screen")]
    [SerializeField] private ItemDiscoveryScreen discoveryScreen;
    [SerializeField] private Sprite previewSprite;
    [SerializeField] private string itemDisplayName = "Prison Coin";
    [SerializeField, TextArea(2, 4)] private string itemDescription =
        "Gain +2 gold at the start of each run.";

    protected override void Start()
    {
        interactionType = InteractionType.Take;
        clickToInteract = true;
        interactKeyLabel = "LMB";

        // Hide the world coin on later visits once it has been permanently found.
        if (ShopManager.Instance != null &&
            ShopManager.Instance.HasCollectible(ShopManager.StartingGoldCoinCollectible))
        {
            gameObject.SetActive(false);
            return;
        }

        base.Start();
    }

    protected override void OnInteract()
    {
        ShopManager shop = ShopManager.Instance;
        if (shop == null)
        {
            Debug.LogWarning("[StartingGoldCoin] ShopManager is missing; coin was not collected.", this);
            return;
        }

        ItemDiscoveryScreen screen = discoveryScreen != null
            ? discoveryScreen : ItemDiscoveryScreen.Instance;
                DiscoveryItemData itemData = GetComponent<DiscoveryItemData>();
        bool shown = screen != null && (itemData != null
            ? itemData.ShowOn(screen)
            : screen.Show(previewSprite, itemDisplayName, itemDescription, DiscoveryItemCategory.Collectible));
        if (!shown)
        {
            Debug.LogWarning("[StartingGoldCoin] Assign an active ItemDiscoveryScreen before collecting this coin.", this);
            return;
        }

        if (!shop.HasCollectible(ShopManager.StartingGoldCoinCollectible))
        {
            shop.AddCollectible(ShopManager.StartingGoldCoinCollectible);
            Debug.Log("[StartingGoldCoin] Permanently unlocked: +2 starting gold on future runs.", this);
        }

        gameObject.SetActive(false);
    }
}
