using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ItemSlotUI : MonoBehaviour
{
    [SerializeField] private GameObject _itemCard;
    [SerializeField] private Image _itemIcon;
    [SerializeField] private TextMeshProUGUI _textItemName;
    [SerializeField] private TextMeshProUGUI _stockItem;

    [Header("KeyBind")]
    [SerializeField] private KeySignMappingUI _keySign;

    private ItemDataSO itemData;
    private int currentStack;
    private int slotIndex = -1;

    public int SlotIndex => slotIndex;
    public ItemDataSO ItemData => itemData;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        if (slotIndex >= 0)
            RefreshFromManager();
    }

    /// <summary>
    /// Binds this UI to a loadout slot in ItemManager and refreshes both item data and keybind.
    /// </summary>
    public void BindSlot(int slot)
    {
        slotIndex = slot;
        RefreshFromManager();
    }

    /// <summary>
    /// Pulls the assigned item and keybind for this slot directly from ItemManager.
    /// </summary>
    public void RefreshFromManager()
    {
        if (slotIndex < 0)
            return;

        ItemManager manager = GetItemManager();
        ItemRuntimeData runtime = manager != null ? manager.GetRuntimeSlot(slotIndex) : null;

        itemData = runtime != null && runtime.HasStock ? runtime.data : null;
        currentStack = itemData != null ? runtime.currentStack : 0;

        OnChangeItem();
        SetKeyItem(slotIndex);
    }

    public void OnChangeItem()
    {
        CacheReferences();

        bool hasItem = itemData != null;

        if (_itemCard != null)
            _itemCard.SetActive(hasItem);

        if (!hasItem)
            return;

        if (_itemIcon != null)
        {
            _itemIcon.sprite = itemData.icon;
            _itemIcon.enabled = itemData.icon != null;
        }

        if (_textItemName != null)
        {
            _textItemName.text = !string.IsNullOrWhiteSpace(itemData.displayName)
                ? itemData.displayName
                : itemData.name;
        }

        if (_stockItem != null)
            _stockItem.text = currentStack.ToString();
    }

    /// <summary>
    /// Displays the keybind for the requested ItemManager slot.
    /// </summary>
    public void SetKeyItem(int slot)
    {
        if (_keySign == null)
            _keySign = GetComponent<KeySignMappingUI>();

        if (_keySign == null)
            return;

        ItemManager manager = GetItemManager();
        var playerController = GameManager.Instance?.playerController;

        if (manager != null && playerController != null)
        {
            _keySign.UpdateMapping(playerController.IsUsingController, manager.GetSlotKeyCode(slot));
            return;
        }

        if (playerController != null)
            _keySign.UpdateMapping(playerController.IsUsingController, playerController.GetItemKeyCode(slot));
    }

    private void CacheReferences()
    {
        if (_itemCard == null)
        {
            Transform card = transform.Find("ItemCard");
            if (card != null)
                _itemCard = card.gameObject;
        }

        if (_itemIcon == null)
        {
            Transform icon = transform.Find("ItemCard/Skill Icon Container/Icon");
            if (icon != null)
                _itemIcon = icon.GetComponent<Image>();
        }

        if (_textItemName == null)
        {
            Transform name = transform.Find("ItemCard/Short Info/Skill Name - Text (TMP)");
            if (name != null)
                _textItemName = name.GetComponent<TextMeshProUGUI>();
        }

        if (_stockItem == null)
        {
            Transform stock = transform.Find("ItemCard/Short Info/Skill CD - Text (TMP)");
            if (stock != null)
                _stockItem = stock.GetComponent<TextMeshProUGUI>();
        }

        if (_keySign == null)
            _keySign = GetComponent<KeySignMappingUI>();
    }

    private static ItemManager GetItemManager()
    {
        ItemManager manager = GameManager.Instance?.itemManager;
        if (manager == null)
            manager = UnityEngine.Object.FindAnyObjectByType<ItemManager>();

        return manager;
    }
}
