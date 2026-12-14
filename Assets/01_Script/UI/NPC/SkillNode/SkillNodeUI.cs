using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SkillNodeUI : MonoBehaviour
{
    [Header("Main Panel Reference")]
    [SerializeField] private GameObject _skillTreeMainPanel;

    [Header("Prefabs & Container")]
    [SerializeField] private SkillNodeSlot _skillSlotPrefab;
    [SerializeField] private GameObject _tierHeaderPrefab;
    [SerializeField] private Transform _skillListContentContainer;

    [Header("Detail Panel UI")]
    [SerializeField] private Image _detailIcon;
    [SerializeField] private TextMeshProUGUI _detailNameText;
    [SerializeField] private TextMeshProUGUI _detailDescText;
    [SerializeField] private TextMeshProUGUI _detailCurrentStatText;
    [SerializeField] private TextMeshProUGUI _detailNextStatText;
    [SerializeField] private TextMeshProUGUI _upgradeButtonCostText;

    [Header("Currency Display")]
    [SerializeField] private TextMeshProUGUI _currencyText;

    [Header("UI Controls")]
    [SerializeField] private Button _exitButton;
    [SerializeField] private Button _upgradeButton;

    [Header("Cost Color")]
    [SerializeField] private Color _insufficientMoneyColor = Color.red;

    [Header("Navigation")]
    [SerializeField] private Selectable firstSelectedButton;

    public Selectable FirstSelectedButton => firstSelectedButton;

    private readonly List<GameObject> _spawnedUIElements = new List<GameObject>();
    private readonly List<SkillNodeSlot> _spawnedSlots = new List<SkillNodeSlot>();

    private SkillDataSO _selectedSkillData;
    private SkillNodeSlot _selectedSlot;
    private NPCDataSO _npcData;
    private CurrencyManager _currencyManager;

    private GameObject _upgradeWrapper;
    private TextMeshProUGUI _upgradeButtonLabel;
    private Color _upgradePriceOriginalColor;

    public GameObject SkillTreeMainPanel => _skillTreeMainPanel;

    /// <summary>
    /// Initializes the UI. Called by PlayerUI when the NPC panel opens.
    /// </summary>
    public void Initialize(NPCDataSO npcData)
    {
        _npcData = npcData;

        if (_skillTreeMainPanel != null)
            _skillTreeMainPanel.SetActive(true);

        // Subscribe to currency changes so all slot buttons update in real time.
        UnsubscribeCurrency();
        _currencyManager = GameManager.Instance?.currencyManager;
        if (_currencyManager != null)
            _currencyManager.OnChange += HandleCurrencyChanged;

        var skillSession = GameSessionData.GetOrCreate();
        if (skillSession != null)
            skillSession.OnSkillRuntimeChanged += HandleSkillRuntimeChanged;

        SetupButtons();
        CacheUpgradeReferences();
        GenerateSkillsByTier();
        RefreshCurrencyText();

        PlayerUI.Instance?.SetSelectedObject(firstSelectedButton);
    }

    private void OnDisable()
    {
        UnsubscribeCurrency();
        UnsubscribeSkillRuntime();
    }

    private void UnsubscribeCurrency()
    {
        if (_currencyManager != null)
            _currencyManager.OnChange -= HandleCurrencyChanged;
    }

private void UnsubscribeSkillRuntime()
    {
        var session = GameSessionData.Instance;
        if (session != null)
            session.OnSkillRuntimeChanged -= HandleSkillRuntimeChanged;
    }


    // Runs every time the player's money changes (purchase, reward, etc.).
    private void HandleCurrencyChanged()
    {
        RefreshCurrencyText();
        RefreshAllSlots();

        if (_selectedSkillData != null)
        {
            UpdateDetailPanel(_selectedSkillData);
            RefreshUpgradeButton();
        }
    }

private void HandleSkillRuntimeChanged(SkillDataSO skill)
    {
        RefreshAllSlots();

        if (skill != null && skill == _selectedSkillData)
        {
            UpdateDetailPanel(skill);
            RefreshUpgradeButton();
        }
    }

private bool IsPurchased(SkillDataSO skill)
    {
        if (skill == null) return false;

        var session = GameSessionData.Instance;
        if (session == null) return !skill.locked;

        var runtime = session.GetSkillRuntime(skill);
        return runtime != null ? runtime.IsPurchased : !skill.locked;
    }



    private void RefreshCurrencyText()
    {
        if (_currencyText == null) return;

        int money = _currencyManager != null ? _currencyManager.Money : 0;
        _currencyText.text = $"{money}";
    }

    // ── Slot refresh ─────────────────────────────────────────────────────

    private void RefreshAllSlots()
    {
        foreach (var slot in _spawnedSlots)
        {
            if (slot != null) slot.Refresh();
        }
    }

    // ── Buttons ───────────────────────────────────────────────────────────

    private void SetupButtons()
    {
        if (_upgradeButton != null)
        {
            _upgradeButton.onClick.RemoveAllListeners();
            _upgradeButton.onClick.AddListener(OnUpgradeClicked);
        }

        if (_exitButton != null)
        {
            _exitButton.onClick.RemoveAllListeners();
            _exitButton.onClick.AddListener(CloseUI);
        }
    }

    // ── Generation ────────────────────────────────────────────────────────

    /// <summary>
    /// Generates tier headers and skill nodes from GameSessionData.
    /// </summary>
    public void GenerateSkillsByTier()
    {
        ClearList();

        GameSessionData sessionData = GameSessionData.GetOrCreate();
        if (sessionData == null || sessionData.skills == null || sessionData.skills.Count == 0)
        {
            Debug.LogWarning("[SkillTreeUI] GameSessionData or skill list is empty!");
            return;
        }

        bool isFirstSkillSelected = false;

        for (int tier = 1; tier <= 4; tier++)
        {
            // Show every skill the player can currently reach, including already bought
            // ones (their slots display the lock/purchased state and cannot be bought twice).
            var skillsInTier = sessionData.skills.FindAll(s => s != null
                                                             && s.tier == tier
                                                             && s.CanUnlock(sessionData));
            if (skillsInTier.Count == 0) continue;

            if (_tierHeaderPrefab != null)
            {
                GameObject headerObj = Instantiate(_tierHeaderPrefab, _skillListContentContainer);
                var headerText = headerObj.GetComponentInChildren<TextMeshProUGUI>();
                if (headerText != null) headerText.text = $"Tier - {tier}";
                _spawnedUIElements.Add(headerObj);
            }

            foreach (var skillData in skillsInTier)
            {
                SkillNodeSlot newSlot = Instantiate(_skillSlotPrefab, _skillListContentContainer);
                newSlot.SetupSlot(skillData, OnSkillSelected);
                _spawnedUIElements.Add(newSlot.gameObject);
                _spawnedSlots.Add(newSlot);

                if (!isFirstSkillSelected)
                {
                    OnSkillSelected(skillData, newSlot);
                    isFirstSkillSelected = true;
                }
            }
        }
    }

    // ── Selection ─────────────────────────────────────────────────────────

    private void OnSkillSelected(SkillDataSO skillData, SkillNodeSlot slot)
    {
        _selectedSlot = slot;
        _selectedSkillData = skillData;
        UpdateDetailPanel(skillData);
        RefreshUpgradeButton();

        if (_skillListContentContainer != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(_skillListContentContainer as RectTransform);
    }

    private void UpdateDetailPanel(SkillDataSO skill)
    {
        if (skill == null) return;

        if (_detailIcon != null && skill.icon != null)
            _detailIcon.sprite = skill.icon;

        if (_detailNameText != null)
            _detailNameText.text = skill.displayName;

        if (_detailDescText != null)
            _detailDescText.text = skill.description;

        if (_detailCurrentStatText != null)
            _detailCurrentStatText.text = $"Damage : {skill.baseValue}";

        if (_detailNextStatText != null)
            _detailNextStatText.text = $"Tier: {skill.tier}";

        if (_upgradeButtonCostText != null)
            _upgradeButtonCostText.text = IsPurchased(skill) ? "PURCHASED" : skill.price.ToString();
    }

    /// <summary>
    /// Caches the upgrade wrapper and button label from the detail panel hierarchy.
    /// </summary>
    private void CacheUpgradeReferences()
    {
        if (_upgradeButton != null)
        {
            // Price and the button live inside the "Upgrade Wraper" object.
            if (_upgradeWrapper == null && _upgradeButton.transform.parent != null)
                _upgradeWrapper = _upgradeButton.transform.parent.gameObject;

            if (_upgradeButtonLabel == null)
                _upgradeButtonLabel = _upgradeButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (_upgradeButtonCostText != null)
            _upgradePriceOriginalColor = _upgradeButtonCostText.color;
    }

    private void RefreshUpgradeButton()
    {
        if (_upgradeButton == null || _selectedSkillData == null) return;

        bool purchased = IsPurchased(_selectedSkillData);

        // Hide the whole upgrade area once the skill has been bought.
        if (_upgradeWrapper != null)
            _upgradeWrapper.SetActive(!purchased);

        // Not-yet-owned skills use "Learn" instead of "Upgrade".
        if (_upgradeButtonLabel != null)
            _upgradeButtonLabel.text = "Learn";

        bool canAfford = _currencyManager != null
                         && _currencyManager.Money >= _selectedSkillData.price;

        // Price turns red when the player cannot afford the skill.
        if (_upgradeButtonCostText != null)
            _upgradeButtonCostText.color = canAfford
                ? _upgradePriceOriginalColor
                : _insufficientMoneyColor;

        // locked == true means the skill has not been bought yet.
        _upgradeButton.interactable = !purchased && canAfford;
    }

    // ── Purchase ──────────────────────────────────────────────────────────

    private void OnUpgradeClicked()
    {
        if (_selectedSkillData == null || _currencyManager == null) return;

        if (_selectedSkillData.IsPurchased)
        {
            Debug.Log($"[SkillTreeUI] {_selectedSkillData.displayName} sudah dibeli.");
            return;
        }

        if (!_currencyManager.SpendMoney(_selectedSkillData.price))
        {
            Debug.Log("[SkillTreeUI] Uang tidak cukup.");
            return;
        }

        SkillDataSO purchasedSkill = _selectedSkillData;
        var skillSession = GameSessionData.GetOrCreate();
        if (skillSession != null) skillSession.Purchase(purchasedSkill.skillId);

        Debug.Log($"[SkillTreeUI] Berhasil membeli: {purchasedSkill.displayName}");

        // Rebuild so newly reachable tiers appear, then keep the purchased skill selected.
        GenerateSkillsByTier();
        var purchasedSlot = _spawnedSlots.Find(s => s != null && s.SkillData == purchasedSkill);
        if (purchasedSlot != null)
            OnSkillSelected(purchasedSkill, purchasedSlot);

        // Currency change already refreshes the other slots via HandleCurrencyChanged.
    }

    // ── Cleanup ───────────────────────────────────────────────────────────

    private void ClearList()
    {
        foreach (var obj in _spawnedUIElements)
        {
            if (obj != null) Destroy(obj);
        }

        _spawnedUIElements.Clear();
        _spawnedSlots.Clear();
        _selectedSlot = null;
        _selectedSkillData = null;
    }

    private void CloseUI()
    {
        if (PlayerUI.Instance != null)
            PlayerUI.Instance.CloseAllRolePanels();
        else
            gameObject.SetActive(false);
    }
}