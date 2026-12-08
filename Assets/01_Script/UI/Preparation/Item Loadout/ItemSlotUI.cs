using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ItemSlotUI : MonoBehaviour, IDropHandler
{
    [Header("References")]
    [SerializeField] private Image _itemIcon;
    [SerializeField] private TextMeshProUGUI _itemNameText;
    [SerializeField] private TextMeshProUGUI _txtCurrentStack;
    [SerializeField] private KeySignMappingUI _keyBind;
    [SerializeField] private GameObject _info;
    [SerializeField] private GameObject _none;
    [SerializeField] private Button _btnRemove;

    private ItemDataSO _currentData;
    private int _loadoutSlotIndex = -1;

    private void Awake()
    {
        if (_btnRemove != null)
            _btnRemove.onClick.AddListener(RemoveFromLoadout);
    }

    private void OnDestroy()
    {
        if (_btnRemove != null)
            _btnRemove.onClick.RemoveListener(RemoveFromLoadout);
    }

    /// <summary>
    /// Sets up the loadout slot with its key binding, item data, and stack amount.
    /// </summary>
    public void SetupLoadoutSlot(int slotIndex, string keyBindLabel, ItemDataSO data, int currentStack)
    {
        _loadoutSlotIndex = slotIndex;
        _currentData = data;
        gameObject.SetActive(true);

        if (_keyBind != null)
        {
            bool hasKey = !string.IsNullOrEmpty(keyBindLabel);
            _keyBind.gameObject.SetActive(hasKey);

            if (_keyBind.transform.parent != null && _keyBind.transform.parent != transform)
                _keyBind.transform.parent.gameObject.SetActive(hasKey);

            var playerController = GameManager.Instance?.playerController;
            if (hasKey && playerController != null)
                _keyBind.UpdateMapping(
                    playerController.IsUsingController,
                    playerController.GetItemKeyCode(slotIndex));
        }

        bool hasItem = data != null;

        if (hasItem)
        {
            if (_info != null) _info.SetActive(true);
            if (_none != null) _none.SetActive(false);

            if (_itemIcon != null)
                _itemIcon.sprite = data.icon;

            if (_itemNameText != null)
                _itemNameText.text = data.displayName;

            UpdateStackText(currentStack);
        }
        else
        {
            if (_info != null) _info.SetActive(false);
            if (_none != null) _none.SetActive(true);

            UpdateStackText(0);
        }
    }

    /// <summary>
    /// Handles item drop event onto the loadout slot.
    /// </summary>
    public void OnDrop(PointerEventData eventData)
    {
        if (_loadoutSlotIndex < 0 || eventData.pointerDrag == null) return;

        var card = eventData.pointerDrag.GetComponent<ItemCardUI>();
        if (card == null || card.Data == null) return;

        var manager = GameManager.Instance?.itemManager;
        manager?.EquipItems(_loadoutSlotIndex, card.Data);
    }

    /// <summary>
    /// Removes the item from the current loadout slot.
    /// </summary>
    private void RemoveFromLoadout()
    {
        if (_loadoutSlotIndex < 0 || _currentData == null) return;

        GameManager.Instance?.itemManager?.RemoveItemsAt(_loadoutSlotIndex);
    }

    /// <summary>
    /// Updates the stack count display on the slot.
    /// </summary>
    public void UpdateStackText(int stackAmount)
    {
        if (_txtCurrentStack != null)
        {
            _txtCurrentStack.text = stackAmount > 0 ? stackAmount.ToString() : string.Empty;
            _txtCurrentStack.gameObject.SetActive(stackAmount > 0);
        }
    }
}