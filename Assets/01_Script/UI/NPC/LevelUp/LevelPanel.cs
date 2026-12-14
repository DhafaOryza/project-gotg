using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LevelPanel : MonoBehaviour
{
    private const string MaxLabel = "MAX";

    [Header("Current Level Preview")]
    [SerializeField] private TextMeshProUGUI _txtCurrentLevel;
    [SerializeField] private TextMeshProUGUI _txtCurrentLevelHealth;
    [SerializeField] private SliderBar _currentLevelHealthBar;
    [SerializeField] private TextMeshProUGUI _txtCurrentSkillCooldown;

    [Header("Next Level Preview")]
    [SerializeField] private TextMeshProUGUI _txtNextLevel;
    [SerializeField] private TextMeshProUGUI _txtNextLevelHealth;
    [SerializeField] private SliderBar _nextLevelHealthBar;
    [SerializeField] private TextMeshProUGUI _txtNextSkillCooldown;

    [Header("Level Up")]
    [SerializeField] private TextMeshProUGUI _txtLevelUpCost;
    [SerializeField] private Button _btnLevelUp;

    [Header("Heal Wound")]
    [SerializeField] private TextMeshProUGUI _txtHealCost;
    [SerializeField] private Button _btnHeal;

    [Header("Cost Color")]
    [SerializeField] private Color _insufficientMoneyColor = Color.red;


    private PlayerBaseEntity currentPlayer;
    private CurrencyManager currencyManager;
    private Color _levelUpCostOriginalColor;
    private Color _healCostOriginalColor;

    public void ActivateSelf() => gameObject.SetActive(true);
    public void DeactivateSelf() => gameObject.SetActive(false);

    void Awake()
    {
        if (_txtLevelUpCost != null)
            _levelUpCostOriginalColor = _txtLevelUpCost.color;

        if (_txtHealCost != null)
            _healCostOriginalColor = _txtHealCost.color;
    }

    void OnEnable()
    {
        Initialize();
    }

    void OnDisable()
    {
        Unsubscribe();
    }

    public void Initialize()
    {
        Unsubscribe();

        currentPlayer = GameManager.Instance?.levelSpawnerManager?.GetCurrentPlayer();

        // OnHealthChanged ikut terpanggil saat level up / stat berubah (RecalculateMaxHealth),
        // jadi preview otomatis ter-update tanpa perlu dipanggil manual dari tombol Level Up.
        if (currentPlayer != null)
            currentPlayer.OnHealthChanged += HandleHealthChanged;

        if (_btnLevelUp != null)
            _btnLevelUp.onClick.AddListener(HandleLevelUpButton);

        if (_btnHeal != null)
            _btnHeal.onClick.AddListener(HandleHealButton);

        SubscribeCurrency();

        Refresh();
    }

    /// <summary>Perbarui seluruh preview (level sekarang, level berikutnya, dan harga level up).</summary>
    public void Refresh()
    {
        if (currentPlayer == null) return;

        UpdateCurrentLevel();
        UpdateNextLevel();
        UpdateLevelUpCost();
        UpdateHealCost();
    }

    #region Helper

    private void Unsubscribe()
    {
        if (currentPlayer != null)
            currentPlayer.OnHealthChanged -= HandleHealthChanged;

        if (_btnLevelUp != null)
            _btnLevelUp.onClick.RemoveListener(HandleLevelUpButton);

        if (_btnHeal != null)
            _btnHeal.onClick.RemoveListener(HandleHealButton);

        if (currencyManager != null)
        {
            currencyManager.OnChange -= HandleCurrencyChanged;
            currencyManager = null;
        }
    }

    private void SubscribeCurrency()
    {
        var manager = GameManager.Instance?.currencyManager;
        if (currencyManager == manager) return;

        if (currencyManager != null)
            currencyManager.OnChange -= HandleCurrencyChanged;

        currencyManager = manager;

        if (currencyManager != null)
            currencyManager.OnChange += HandleCurrencyChanged;
    }

    private void HandleCurrencyChanged()
    {
        Refresh();
    }

    private void HandleHealthChanged(int current, int max)
    {
        Refresh();
    }

    private void UpdateCurrentLevel()
    {
        int level = currentPlayer.CharacterLevel;

        // Teks "Level" sudah ada sebagai label terpisah di bawah angka, jadi di sini cukup angkanya.
        SetText(_txtCurrentLevel, level.ToString());
        SetHealth(_currentLevelHealthBar, _txtCurrentLevelHealth, currentPlayer.CurrentHealth, currentPlayer.MaxHealth);
        SetText(_txtCurrentSkillCooldown, FormatCooldown(currentPlayer.GetCharacterCooldownMultiplierAtLevel(level)));
    }

    private void UpdateNextLevel()
    {
        int level = currentPlayer.CharacterLevel;

        // Sudah level maksimal: tidak ada level berikutnya, tampilkan kondisi sekarang.
        if (!currentPlayer.CanLevelUpCharacter)
        {
            SetText(_txtNextLevel, MaxLabel);
            SetHealth(_nextLevelHealthBar, _txtNextLevelHealth, currentPlayer.CurrentHealth, currentPlayer.MaxHealth);
            SetText(_txtNextSkillCooldown, FormatCooldown(currentPlayer.GetCharacterCooldownMultiplierAtLevel(level)));
            return;
        }

        int nextLevel = level + 1;

        // Meniru BaseEntity.RecalculateMaxHealth: kalau max HP naik, HP sekarang ikut naik
        // sebesar selisihnya (kecuali player sedang mati).
        int maxHealthGain = currentPlayer.GetCharacterMaxHealthAtLevel(nextLevel)
                          - currentPlayer.GetCharacterMaxHealthAtLevel(level);

        int nextMaxHealth = Mathf.Max(1, currentPlayer.MaxHealth + maxHealthGain);
        int nextCurrentHealth = currentPlayer.CurrentHealth;

        if (maxHealthGain > 0 && !currentPlayer.IsDead)
            nextCurrentHealth += maxHealthGain;

        nextCurrentHealth = Mathf.Min(nextCurrentHealth, nextMaxHealth);

        SetText(_txtNextLevel, nextLevel.ToString());
        SetHealth(_nextLevelHealthBar, _txtNextLevelHealth, nextCurrentHealth, nextMaxHealth);
        SetText(_txtNextSkillCooldown, FormatCooldown(currentPlayer.GetCharacterCooldownMultiplierAtLevel(nextLevel)));
    }

    private void UpdateLevelUpCost()
    {
        bool canLevelUp = currentPlayer.CanLevelUpCharacter;
        int price = canLevelUp ? currentPlayer.GetCharacterLevelUpPrice() : 0;

        bool canAfford = currencyManager != null && currencyManager.Money >= price;

        SetText(_txtLevelUpCost, canLevelUp ? price.ToString() : MaxLabel);

        // Harga jadi merah kalau uang tidak cukup. Saat MAX tetap warna original.
        if (_txtLevelUpCost != null)
        {
            _txtLevelUpCost.color = (canLevelUp && !canAfford)
                ? _insufficientMoneyColor
                : _levelUpCostOriginalColor;
        }

        // Tombol hanya bisa dipakai kalau masih bisa level up dan uangnya cukup.
        if (_btnLevelUp != null)
            _btnLevelUp.interactable = canLevelUp && canAfford;
    }

    private void UpdateHealCost()
    {
        if (currentPlayer == null || _txtHealCost == null) return;

        int missingHealth = currentPlayer.MaxHealth - currentPlayer.CurrentHealth;
        int price = missingHealth; // base harga 1 x health yang hilang

        bool canHeal = missingHealth > 0;
        bool canAfford = currencyManager != null && currencyManager.Money >= price;

        SetText(_txtHealCost, canHeal ? price.ToString() : "FULL");

        // Harga jadi merah kalau uang tidak cukup. Saat FULL (hp penuh) tetap warna original.
        if (_txtHealCost != null)
        {
            _txtHealCost.color = (canHeal && !canAfford)
                ? _insufficientMoneyColor
                : _healCostOriginalColor;
        }

        // Tombol hanya bisa dipakai kalau hp tidak penuh dan uangnya cukup.
        if (_btnHeal != null)
            _btnHeal.interactable = canHeal && canAfford;
    }

    private void HandleHealButton()
    {
        if (currentPlayer == null) return;

        int missingHealth = currentPlayer.MaxHealth - currentPlayer.CurrentHealth;
        if (missingHealth <= 0)
        {
            Debug.LogWarning("LevelPanel: Player already at full health.");
            return;
        }

        int price = missingHealth;

        var manager = currencyManager != null ? currencyManager : GameManager.Instance?.currencyManager;
        if (manager == null || manager.Money < price)
        {
            Debug.LogWarning("LevelPanel: Not enough currency to heal.");
            Refresh();
            return;
        }

        // Kurangi uang pemain
        manager.SpendMoney(price);

        // Heal player ke full health
        currentPlayer.Heal(missingHealth);

        // Perbarui preview
        Refresh();
    }

    private void HandleLevelUpButton()
    {
        if (currentPlayer == null) return;

        if (!currentPlayer.CanLevelUpCharacter)
        {
            Debug.LogWarning("LevelPanel: Player is already at max level. Cannot level up.");
            return;
        }

        int price = currentPlayer.GetCharacterLevelUpPrice();

        var manager = currencyManager != null ? currencyManager : GameManager.Instance?.currencyManager;
        if (manager == null || manager.Money < price)
        {
            Debug.LogWarning("LevelPanel: Not enough currency to level up.");
            Refresh();
            return;
        }

        // Kurangi uang pemain
        manager.SpendMoney(price);

        // Level up karakter
        currentPlayer.LevelUpCharacter();

        // Perbarui preview
        Refresh();
    }

    private static void SetHealth(SliderBar bar, TextMeshProUGUI label, int current, int max)
    {
        if (bar != null) bar.SetHP(current, max);
        SetText(label, $"{current}/{max}");
    }

    private static void SetText(TextMeshProUGUI target, string value)
    {
        if (target != null) target.text = value;
    }

    // GetCharacterCooldownMultiplierAtLevel mengembalikan PENGALI cooldown (mis. 0.98), bukan detik.
    private static string FormatCooldown(float multiplier)
    {
        return $"Cooldown: {multiplier.ToString("0.##", CultureInfo.InvariantCulture)}s";
    }

    #endregion
}