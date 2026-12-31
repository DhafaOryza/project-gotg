using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menampilkan sprite keybind sesuai device yang sedang aktif (Keyboard/Controller).
/// Sprite otomatis diperbarui ketika PlayerController berpindah device: komponen ini
/// mengingat aksi yang sedang ditampilkan lalu me-resolve ulang KeyCode-nya untuk device baru.
/// </summary>
public class KeySignMappingUI : MonoBehaviour
{
    [SerializeField] private KeyMappingSO keyboardMappingSO;
    [SerializeField] private KeyMappingSO controllerMappingSO;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Image image;

    private enum BindingTarget
    {
        Unknown,
        Interact,
        Skill,
        Item
    }

    private bool hasCachedMapping;
    private bool cachedControllerMode;
    private KeyCode cachedKeyCode;
    private KeyMappingSO cachedMapping;

    // Aksi yang sedang ditampilkan; dipakai untuk me-resolve ulang KeyCode saat device berubah.
    private BindingTarget cachedTarget = BindingTarget.Unknown;
    private int cachedTargetSlot = -1;

    private void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        if (image == null)
            image = GetComponent<Image>();
    }

    private void Update()
    {
        if (!hasCachedMapping)
            return;

        PlayerController playerController = GetPlayerController();
        if (playerController == null)
            return;

        // Coba identifikasi ulang bila sebelumnya PlayerController belum tersedia.
        if (cachedTarget == BindingTarget.Unknown)
        {
            if (!TryIdentifyBindingTarget(playerController, cachedKeyCode, out cachedTarget, out cachedTargetSlot))
            {
                cachedTarget = BindingTarget.Unknown;
                cachedTargetSlot = -1;
                return;
            }
        }

        if (playerController.IsUsingController == cachedControllerMode)
            return;

        // Device aktif berubah (Keyboard <-> Controller): resolve ulang KeyCode untuk aksi yang sama.
        ApplyMapping(playerController.IsUsingController, ResolveKeyCode(playerController));
    }

    public void UpdateMapping(bool isUsingController, KeyCode keyCode)
    {
        RememberBindingTarget(keyCode);
        ApplyMapping(isUsingController, keyCode);
    }

    private void ApplyMapping(bool isUsingController, KeyCode keyCode)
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

    /// <summary>
    /// Mengingat aksi (Interact / Skill slot / Item slot) yang direpresentasikan oleh keyCode,
    /// supaya saat device berganti KeyCode baru bisa diambil dari PlayerController.
    /// </summary>
    private void RememberBindingTarget(KeyCode keyCode)
    {
        cachedTarget = BindingTarget.Unknown;
        cachedTargetSlot = -1;

        PlayerController playerController = GetPlayerController();
        if (playerController == null)
            return;

        if (!TryIdentifyBindingTarget(playerController, keyCode, out cachedTarget, out cachedTargetSlot))
        {
            cachedTarget = BindingTarget.Unknown;
            cachedTargetSlot = -1;
        }
    }

    private static bool TryIdentifyBindingTarget(
        PlayerController playerController, KeyCode keyCode, out BindingTarget target, out int slot)
    {
        target = BindingTarget.Unknown;
        slot = -1;

        if (playerController == null || keyCode == KeyCode.None)
            return false;

        if (playerController.GetInteractKeyCode() == keyCode)
        {
            target = BindingTarget.Interact;
            return true;
        }

        for (int i = 0; i < WeaponDataSO.SkillSlotCount; i++)
        {
            if (playerController.GetSkillKeyCode(i) == keyCode)
            {
                target = BindingTarget.Skill;
                slot = i;
                return true;
            }
        }

        for (int i = 0; i < WeaponDataSO.SkillSlotCount; i++)
        {
            if (playerController.GetItemKeyCode(i) == keyCode)
            {
                target = BindingTarget.Item;
                slot = i;
                return true;
            }
        }

        return false;
    }

    private KeyCode ResolveKeyCode(PlayerController playerController)
    {
        switch (cachedTarget)
        {
            case BindingTarget.Interact:
                return playerController.GetInteractKeyCode();
            case BindingTarget.Skill:
                return playerController.GetSkillKeyCode(cachedTargetSlot);
            case BindingTarget.Item:
                return playerController.GetItemKeyCode(cachedTargetSlot);
            default:
                return cachedKeyCode;
        }
    }

    private static PlayerController GetPlayerController()
    {
        return GameManager.Instance != null ? GameManager.Instance.playerController : null;
    }
}
