using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ItemLoadout : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform itemContent;
    [SerializeField] private Transform itemSlotContent;
    [SerializeField] private List<ItemSlotCard> itemSlotCards = new List<ItemSlotCard>();
    [SerializeField] private List<ItemSlotUI> itemSlotUIs = new List<ItemSlotUI>();
    [SerializeField] private TextMeshProUGUI _itemCountText;
    [SerializeField] private DetailItem _detailItem;

    [Header("Navigation")]
    [SerializeField] private Button firstNavigation;

    private ItemManager itemManager;
    private bool isSubscribed;
    private bool cardEventsBound;

    public event Action OnChangeItem;

    private void OnEnable()
    {
        Initialize();
    }

    private void Start()
    {
        EnsureItemManager();
        SubscribeToManager();
        RefreshUI();
    }

    private void OnDisable()
    {
        Deinitialize();
    }

    public void Initialize()
    {
        CacheReferences();
        EnsureItemManager();
        SubscribeToManager();
        BindCardEvents();

        if (_detailItem != null)
            _detailItem.Clear();

        RefreshUI();
    }

    public void Deinitialize()
    {
        UnsubscribeFromManager();
        UnbindCardEvents();
    }

    /// <summary>
    /// Rebuilds the card list from owned inventory items and refreshes every loadout slot.
    /// Items already assigned in ItemManager are skipped from the card list.
    /// </summary>
    public void RefreshUI()
    {
        EnsureItemManager();

        List<ItemRuntimeData> ownedItems = CollectOwnedItems();

        for (int i = 0; i < itemSlotCards.Count; i++)
        {
            ItemSlotCard card = itemSlotCards[i];
            if (card == null)
                continue;

            if (i < ownedItems.Count)
                card.Initialize(ownedItems[i]);
            else
                card.Hide();
        }

        for (int i = 0; i < itemSlotUIs.Count; i++)
        {
            ItemSlotUI slotUI = itemSlotUIs[i];
            if (slotUI != null)
                slotUI.BindSlot(i);
        }

        if (_itemCountText != null)
            _itemCountText.text = $"{ownedItems.Count}/{itemSlotCards.Count}";

        OnChangeItem?.Invoke();
    }

    private List<ItemRuntimeData> CollectOwnedItems()
    {
        List<ItemRuntimeData> result = new List<ItemRuntimeData>();
        if (itemManager == null)
            return result;

        IReadOnlyList<ItemRuntimeData> inventory = itemManager.Inventory;
        if (inventory == null)
            return result;

        for (int i = 0; i < inventory.Count; i++)
        {
            ItemRuntimeData runtime = inventory[i];
            if (runtime == null || runtime.data == null || !runtime.HasStock)
                continue;

            if (itemManager.IsEquipped(runtime.data))
                continue;

            result.Add(runtime);
        }

        return result;
    }

    private void HandleCardSelected(ItemSlotCard card)
    {
        if (card == null || card.ItemData == null)
            return;

        EnsureItemManager();
        if (itemManager == null)
            return;

        int cardIndex = itemSlotCards.IndexOf(card);
        ItemDataSO item = card.ItemData;

        if (!itemManager.EquipToFirstEmptySlot(item))
        {
            Debug.LogWarning("[ItemLoadout] Semua slot loadout sudah penuh atau item tidak bisa dipasang.");
            return;
        }

        if (_detailItem != null)
            _detailItem.Show(item);

        FocusNextCard(cardIndex);
    }

    private void FocusNextCard(int removedIndex)
    {
        if (!isActiveAndEnabled)
            return;

        StartCoroutine(FocusNextCardRoutine(removedIndex));
    }

    private IEnumerator FocusNextCardRoutine(int removedIndex)
    {
        yield return null;

        Selectable target = null;
        int count = itemSlotCards.Count;

        if (count > 0)
        {
            int start = Mathf.Clamp(removedIndex, 0, count - 1);
            for (int offset = 1; offset <= count; offset++)
            {
                int index = (start + offset) % count;
                ItemSlotCard card = itemSlotCards[index];

                if (card == null || !card.HasItem || !card.gameObject.activeInHierarchy)
                    continue;

                Selectable selectable = card.Selectable;
                if (selectable != null && selectable.interactable)
                {
                    target = selectable;
                    break;
                }
            }
        }

        if (target != null)
            PlayerUI.Instance?.SetSelectedObject(target);
    }

    private void CacheReferences()
    {
        if (itemContent != null && (itemSlotCards == null || itemSlotCards.Count == 0))
        {
            itemSlotCards = new List<ItemSlotCard>(itemContent.GetComponentsInChildren<ItemSlotCard>(true));
        }
        else if (itemSlotCards != null)
        {
            itemSlotCards.RemoveAll(card => card == null);
        }

        if (itemSlotContent != null && (itemSlotUIs == null || itemSlotUIs.Count == 0))
        {
            itemSlotUIs = new List<ItemSlotUI>(itemSlotContent.GetComponentsInChildren<ItemSlotUI>(true));
        }
        else if (itemSlotUIs != null)
        {
            itemSlotUIs.RemoveAll(slot => slot == null);
        }

        if (itemSlotUIs == null || itemSlotUIs.Count == 0)
        {
            itemSlotUIs = new List<ItemSlotUI>(GetComponentsInChildren<ItemSlotUI>(true));
        }

        SortByHierarchy(itemSlotCards);
        SortByHierarchy(itemSlotUIs);

        if (_detailItem == null)
            _detailItem = GetComponentInChildren<DetailItem>(true);
    }

    private static void SortByHierarchy<T>(List<T> list) where T : Component
    {
        if (list == null || list.Count <= 1)
            return;

        list.Sort((a, b) =>
        {
            if (a == null && b == null) return 0;
            if (a == null) return 1;
            if (b == null) return -1;
            return a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex());
        });
    }

    private void BindCardEvents()
    {
        if (itemSlotCards == null)
            return;

        for (int i = 0; i < itemSlotCards.Count; i++)
        {
            ItemSlotCard card = itemSlotCards[i];
            if (card == null)
                continue;

            card.OnSelected -= HandleCardSelected;
            card.OnSelected += HandleCardSelected;
        }

        cardEventsBound = true;
    }

    private void UnbindCardEvents()
    {
        if (!cardEventsBound || itemSlotCards == null)
            return;

        for (int i = 0; i < itemSlotCards.Count; i++)
        {
            ItemSlotCard card = itemSlotCards[i];
            if (card != null)
                card.OnSelected -= HandleCardSelected;
        }

        cardEventsBound = false;
    }

    private void EnsureItemManager()
    {
        ItemManager manager = GameManager.Instance?.itemManager;
        if (manager == null)
            manager = UnityEngine.Object.FindAnyObjectByType<ItemManager>();

        if (itemManager == manager)
            return;

        UnsubscribeFromManager();
        itemManager = manager;

        if (isActiveAndEnabled)
            SubscribeToManager();
    }

    private void SubscribeToManager()
    {
        if (itemManager == null || isSubscribed)
            return;

        itemManager.OnChosenItemsChanged += HandleItemsChanged;
        isSubscribed = true;
    }

    private void UnsubscribeFromManager()
    {
        if (itemManager == null || !isSubscribed)
            return;

        itemManager.OnChosenItemsChanged -= HandleItemsChanged;
        isSubscribed = false;
    }

    private void HandleItemsChanged()
    {
        RefreshUI();
    }
}
