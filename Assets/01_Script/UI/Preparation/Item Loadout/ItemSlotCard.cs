using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ItemSlotCard : MonoBehaviour
{
    [SerializeField] private Image _itemIcon;
    [SerializeField] private TextMeshProUGUI _nameItem;
    [SerializeField] private TextMeshProUGUI _stackItem;
    [SerializeField] private GameObject _itemCard;

    private Button _button;
    private bool _buttonBound;

    public ItemDataSO ItemData { get; private set; }
    public ItemRuntimeData RuntimeData { get; private set; }
    public int CurrentStack { get; private set; }
    public bool HasItem => ItemData != null && CurrentStack > 0;

    public Selectable Selectable => _button != null ? _button : GetComponent<Selectable>();

    public event Action<ItemSlotCard> OnSelected;

    private void Awake()
    {
        CacheReferences();
        BindButton();
    }

    private void OnDestroy()
    {
        if (_button != null && _buttonBound)
            _button.onClick.RemoveListener(HandleClick);
    }

    public void Initialize(ItemRuntimeData runtimeData)
    {
        RuntimeData = runtimeData;
        ItemDataSO data = runtimeData != null ? runtimeData.data : null;
        int stack = runtimeData != null && runtimeData.HasStock ? runtimeData.currentStack : 0;
        ApplyData(data, stack);
    }

    public void Initialize(ItemDataSO itemData, int currentStack)
    {
        RuntimeData = null;
        ApplyData(itemData, currentStack);
    }

    public void Hide()
    {
        ItemData = null;
        RuntimeData = null;
        CurrentStack = 0;
        SetCardVisible(false);
    }

    private void ApplyData(ItemDataSO itemData, int currentStack)
    {
        CacheReferences();
        BindButton();

        ItemData = itemData;
        CurrentStack = itemData != null ? Mathf.Max(0, currentStack) : 0;

        bool hasItem = HasItem;
        SetCardVisible(hasItem);

        if (!hasItem)
            return;

        if (_itemIcon != null)
        {
            _itemIcon.sprite = ItemData.icon;
            _itemIcon.enabled = ItemData.icon != null;
        }

        if (_nameItem != null)
        {
            _nameItem.text = !string.IsNullOrWhiteSpace(ItemData.displayName)
                ? ItemData.displayName
                : ItemData.name;
        }

        if (_stackItem != null)
            _stackItem.text = $"Stack : {CurrentStack}";
    }

    private void HandleClick()
    {
        if (ItemData == null)
            return;

        OnSelected?.Invoke(this);
    }

    /// <summary>
    /// Shows or hides the visual ItemCard child while keeping the ItemSlotCard root active
    /// so the grid layout keeps the card's place.
    /// </summary>
    private void SetCardVisible(bool visible)
    {
        if (_itemCard == null)
            CacheReferences();

        if (_itemCard != null)
            _itemCard.SetActive(visible);

        if (_button == null)
            _button = GetComponent<Button>();

        Image rootImage = GetComponent<Image>();
        if (rootImage != null)
            rootImage.raycastTarget = visible;
    }

    private void CacheReferences()
    {
        if (_itemCard == null)
        {
            Transform itemCardTransform = transform.Find("ItemCard");
            if (itemCardTransform != null)
                _itemCard = itemCardTransform.gameObject;
        }
        if (_itemIcon == null)
            _itemIcon = FindImageByName("Item Icon");
        if (_nameItem == null)
            _nameItem = FindTextByName("NameItem");
        if (_stackItem == null)
            _stackItem = FindTextByName("Stack Item");
        if (_button == null)
            _button = GetComponent<Button>();

        DisableChildButtons();
    }

    private void BindButton()
    {
        if (_button == null)
            _button = GetComponent<Button>();

        if (_button == null || _buttonBound)
            return;

        // Scene cards were saved with Explicit navigation and no links; use Automatic so
        // keyboard/controller navigation still moves between cards.
        Navigation navigation = _button.navigation;
        if (navigation.mode == Navigation.Mode.Explicit &&
            navigation.selectOnUp == null &&
            navigation.selectOnDown == null &&
            navigation.selectOnLeft == null &&
            navigation.selectOnRight == null)
        {
            navigation.mode = Navigation.Mode.Automatic;
            _button.navigation = navigation;
        }

        _button.onClick.AddListener(HandleClick);
        _buttonBound = true;
    }

    /// <summary>
    /// The decorative ItemCard child also has a Button in the scene. Disable it so it
    /// does not swallow pointer clicks meant for the card root button.
    /// </summary>
    private void DisableChildButtons()
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button child = buttons[i];
            if (child == null || child == _button)
                continue;

            // Disable the component (not just interactable) so it no longer acts as the
            // pointer click handler and lets the event bubble to the card root button.
            child.enabled = false;
            if (child.targetGraphic != null)
                child.targetGraphic.raycastTarget = false;
        }
    }

    private Image FindImageByName(string objectName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] != null && children[i].name == objectName)
                return children[i].GetComponent<Image>();
        }

        return null;
    }

    private TextMeshProUGUI FindTextByName(string objectName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] != null && children[i].name == objectName)
                return children[i].GetComponent<TextMeshProUGUI>();
        }

        return null;
    }
}
