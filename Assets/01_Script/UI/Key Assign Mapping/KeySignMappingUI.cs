using UnityEngine;
using UnityEngine.UI;

public class KeySignMappingUI : MonoBehaviour
{
    [SerializeField] private KeyMappingSO keyboardMappingSO;
    [SerializeField] private KeyMappingSO controllerMappingSO;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Image image;

    private bool hasCachedMapping;
    private bool cachedControllerMode;
    private KeyCode cachedKeyCode;
    private KeyMappingSO cachedMapping;

    private void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        if (image == null)
            image = GetComponent<Image>();
    }

    public void UpdateMapping(bool isUsingController, KeyCode keyCode)
    {
        KeyMappingSO mapping = isUsingController ? controllerMappingSO : keyboardMappingSO;
        if (hasCachedMapping &&
            cachedControllerMode == isUsingController &&
            cachedMapping == mapping &&
            cachedKeyCode == keyCode)
            return;

        Sprite sprite = mapping != null ? mapping.GetSpriteForKey(keyCode) : null;

        if (spriteRenderer != null)
            spriteRenderer.sprite = sprite;
        if (image != null)
            image.sprite = sprite;

        hasCachedMapping = true;
        cachedControllerMode = isUsingController;
        cachedKeyCode = keyCode;
        cachedMapping = mapping;

        if (sprite == null)
        {
            string mappingName = mapping != null ? mapping.name : "not assigned";
            Debug.LogWarning(
                $"Key mapping '{mappingName}' has no sprite for '{keyCode}'.", this);
        }
    }
}