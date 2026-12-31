using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DetailItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _itemName;
    [SerializeField] private Image _itemIcon;
    [SerializeField] private TextMeshProUGUI _description;

    private void Awake()
    {
        CacheReferences();
    }

    public void Show(ItemDataSO item)
    {
        if (item == null)
        {
            Clear();
            return;
        }

        CacheReferences();

        if (_itemName != null)
        {
            _itemName.text = !string.IsNullOrWhiteSpace(item.displayName)
                ? item.displayName
                : item.name;
        }

        if (_itemIcon != null)
        {
            _itemIcon.sprite = item.icon;
            _itemIcon.enabled = item.icon != null;
        }

        if (_description != null)
            _description.text = item.description;
    }

    public void Clear()
    {
        CacheReferences();

        if (_itemName != null)
            _itemName.text = string.Empty;

        if (_itemIcon != null)
        {
            _itemIcon.sprite = null;
            _itemIcon.enabled = false;
        }

        if (_description != null)
            _description.text = string.Empty;
    }

    private void CacheReferences()
    {
        if (_itemName == null)
            _itemName = FindTextByName("Item Name - Text (TMP)");
        if (_itemIcon == null)
            _itemIcon = FindImageByName("Item Icon");
        if (_description == null)
            _description = FindTextByName("Description - Text (TMP)");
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
}
