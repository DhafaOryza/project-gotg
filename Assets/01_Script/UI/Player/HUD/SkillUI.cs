using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SkillUI : MonoBehaviour
{
    [SerializeField] private Image skillIcon;
    [SerializeField] private KeySignMappingUI keyBind;

    [SerializeField] private GameObject none;

    [SerializeField] private Image CooldownImage;
    [SerializeField] private TextMeshProUGUI txtCooldownTime;

    private int slotIndex;
    private PlayerBaseEntity playerentity;
    private SkillDataSO currentSkillData;

    public void Setup(int slot, string keyBindLabel, SkillDataSO currentSkill = null)
    {
        slotIndex = slot;
        currentSkillData = currentSkill;

        if (keyBind != null)
        {
            bool hasKey = !string.IsNullOrEmpty(keyBindLabel);
            keyBind.gameObject.SetActive(hasKey);

            if (keyBind.transform.parent != null && keyBind.transform.parent != transform)
                keyBind.transform.parent.gameObject.SetActive(hasKey);

            var playerController = GameManager.Instance?.playerController;
            if (hasKey && playerController != null)
                keyBind.UpdateMapping(
                    playerController.IsUsingController,
                    playerController.GetSkillKeyCode(slot));
        }

        if (playerentity == null)
            playerentity = GameManager.Instance?.levelSpawnerManager?.GetCurrentPlayer();

        if (currentSkill == null)
        {
            skillIcon.gameObject.SetActive(false);
            none.SetActive(true);
            HideCooldown();
            return;
        }

        skillIcon.sprite = currentSkill.icon;

        skillIcon.gameObject.SetActive(true);
        none.SetActive(false);

        HideCooldown();
    }

    private void Update()
    {
        if (currentSkillData == null || currentSkillData is SkillPassiveSO) return;
        if (playerentity == null)
        {
            playerentity = GameManager.Instance?.levelSpawnerManager?.GetCurrentPlayer();
            if (playerentity == null) return;
        }

        float remainingCD = playerentity.GetSkillCooldownRemaining(slotIndex);

        if (remainingCD > 0f)
        {
            if (CooldownImage != null && !CooldownImage.gameObject.activeSelf)
                CooldownImage.gameObject.SetActive(true);

            float totalCD = GameSessionData.Instance != null
                    ? GameSessionData.Instance.GetSkillCooldownTotal(currentSkillData)
                    : Mathf.Max(0f, currentSkillData.cooldown);

            if (CooldownImage != null && totalCD > 0f)
                CooldownImage.fillAmount = remainingCD / totalCD;

            if (txtCooldownTime != null)
                txtCooldownTime.text = remainingCD > 1f ? Mathf.CeilToInt(remainingCD).ToString(): remainingCD.ToString("F1");
        }
        else
        {
            HideCooldown();
        }
    }

    private void HideCooldown()
    {
        if (CooldownImage != null && CooldownImage.gameObject.activeSelf)
            CooldownImage.gameObject.SetActive(false);
    }
}