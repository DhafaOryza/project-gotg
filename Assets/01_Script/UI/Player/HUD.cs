using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class HUD : MonoBehaviour
{
    [Header("Player Health")]
    [SerializeField] private HealthBar playerHealthBar;

    [Header("Granary Health")]
    [SerializeField] private HealthBar granaryHealthBar;

    [Header("Skill HUD")]
    [SerializeField] private Transform skillContainer;
    [SerializeField] private SkillUI skillUIPrefab;

    [Header("Items HUD")]
    [SerializeField] private Transform itemContainer;
    [SerializeField] private ItemRadialUI itemRadialUI;

    [Header("Wave Meter")]
    [SerializeField] private WaveMeterUI waveMeter;

    [Header("Notification")]
    [SerializeField] private Notification notification;

    [Header("Threat Indicator")]
    [SerializeField] private ThreatIndicator threatIndicator;

    [Header("Pause")]
    [SerializeField] private Button _pauseButton;

    private PlayerBaseEntity currentPlayer;
    private GranaryBase currentGranary;

    public Notification Notification => notification;


    public void Initialize()
    {
        if (currentPlayer == null || currentGranary == null)
        {
            var spawnerManager = GameManager.Instance?.levelSpawnerManager;
            currentPlayer = spawnerManager.GetCurrentPlayer();
            currentGranary = spawnerManager.GetCurrentGranary();
        }

        if (playerHealthBar == null ||
            granaryHealthBar == null ||
            skillContainer == null ||
            skillUIPrefab == null ||
            itemContainer == null ||
            itemRadialUI == null ||
            waveMeter == null ||
            notification == null ||
            threatIndicator == null
        )
        {
            Debug.LogError("[HUD] Something References is Null!");
            return;
        }

        if (playerHealthBar != null) playerHealthBar.Initialize(currentPlayer);
        if (granaryHealthBar != null) granaryHealthBar.Initialize(currentGranary);

        // Indikator dibuat otomatis jika belum di-assign di scene/prefab.
        if (threatIndicator == null)
            threatIndicator = GetComponent<ThreatIndicator>();

        if (threatIndicator == null)
            threatIndicator = gameObject.AddComponent<ThreatIndicator>();

        if (threatIndicator != null)
            threatIndicator.gameObject.SetActive(true);

        threatIndicator.Initialize(currentPlayer, currentGranary);

        if (_pauseButton != null)
            _pauseButton.onClick.AddListener(OnPauseButtonClicked);
    }

    public void ActivateSelf() => gameObject.SetActive(true);
    public void DeactivateSelf() => gameObject.SetActive(false);

    public void ActivatePlayerHealthBar() => playerHealthBar.gameObject.SetActive(true);
    public void DeactivatePlayerHealthBar() => playerHealthBar.gameObject.SetActive(false);

    public void ActivateGranaryHealthBar() => granaryHealthBar.gameObject.SetActive(true);
    public void DeactivateGranaryHealthBar() => granaryHealthBar.gameObject.SetActive(false);

    public void ActivateSkillHUD()
    {
        skillContainer.gameObject.SetActive(true);
        GenerateSkillHUD();
    }
    public void DeactivateSkillHUD() => skillContainer.gameObject.SetActive(false);

    public void ActivateItemsHUD()
    {
        if (itemContainer != null)
            itemContainer.gameObject.SetActive(true);

        if (itemRadialUI == null)
        {
            Debug.LogWarning("ItemRadialUI belum di-assign pada HUD.", this);
            return;
        }

        itemRadialUI.gameObject.SetActive(true);
        itemRadialUI.SyncWithManager();
    }

    public void DeactivateItemsHUD()
    {
        if (itemRadialUI != null)
            itemRadialUI.gameObject.SetActive(false);

        if (itemContainer != null)
            itemContainer.gameObject.SetActive(false);
    }

    public void ActivateWaveMeter() => waveMeter.gameObject.SetActive(true);
    public void DeactivateWaveMeter() => waveMeter.gameObject.SetActive(false);

    #region Helper

    private void GenerateSkillHUD()
    {
        var skillsManager = GameManager.Instance?.skillsManager;
        var controller = GameManager.Instance?.playerController;

        if (skillsManager == null || controller == null || skillUIPrefab == null || skillContainer == null)
            return;

        ClearSkillContainer();

        var skills = skillsManager.choosenSkills;
        var keys = new List<string>
        {
          controller.GetSkillDisplayName(0),
          controller.GetSkillDisplayName(1),
          controller.GetSkillDisplayName(2),
          controller.GetSkillDisplayName(3),
        };

        for (int i = 0; i < skills.Count && i < keys.Count; i++)
        {
            SkillUI currentSkill = Instantiate(skillUIPrefab, skillContainer);
            currentSkill.Setup(i, keys[i], skills[i]);
        }

        if (skills.Count > SkillsManager.PassiveSlotIndex)
        {
            var passiveSkillData = skills[SkillsManager.PassiveSlotIndex];
            SkillUI passiveSkillUI = Instantiate(skillUIPrefab, skillContainer);

            passiveSkillUI.Setup(SkillsManager.PassiveSlotIndex, "", passiveSkillData);
        }
    }

    private void ClearSkillContainer()
    {
        // Hapus semua child dari belakang. Detach dulu supaya langsung hilang dari layout
        // (Destroy baru dieksekusi di akhir frame), lalu destroy GameObject-nya.
        for (int i = skillContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = skillContainer.GetChild(i);
            child.SetParent(null);
            Destroy(child.gameObject);
        }
    }

    private void OnPauseButtonClicked()
    {
        SettingsManager settingsManager = SettingsManager.Instance;
        if (settingsManager == null) return;

        GameObject settingsPanel = settingsManager.SettingsPanel;
        if (settingsPanel != null && settingsPanel.activeInHierarchy)
            settingsManager.CloseSettings();
        else
            settingsManager.OpenSettings();
    }

    #endregion
}
