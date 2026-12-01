using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Reads live game data and writes it into the SaveManager JSON file.
/// </summary>
public static class SaveDataCollector
{
    /// <summary>
    /// Collects every tracked value from the active gameplay managers and saves it.
    /// </summary>
    public static void CollectAndSave()
    {
        var saveManager = SaveManager.Instance;
        if (saveManager == null) return;

        var gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            saveManager.Save();
            return;
        }

        saveManager.SetLastScene(SceneManager.GetActiveScene().name);

        CollectProgress(saveManager, gameManager);
        CollectPlayer(saveManager, gameManager);
        CollectEconomy(saveManager, gameManager);
        CollectSkills(saveManager, gameManager);
        CollectItems(saveManager, gameManager);
        CollectQuests(saveManager, gameManager);
        CollectGranary(saveManager, gameManager);

        saveManager.Save();
    }

    private static void CollectProgress(SaveManager saveManager, GameManager gameManager)
    {
        int state = (int)gameManager.gameState;
        int nightIndex = gameManager.nightController != null ? gameManager.nightController.CurrentNightIndex : 0;
        int waveIndex = gameManager.waveController != null ? gameManager.waveController.GetCurrentWaveIndex() : 0;

        saveManager.SetProgress(state, nightIndex, waveIndex);
    }

    private static void CollectPlayer(SaveManager saveManager, GameManager gameManager)
    {
        var player = gameManager.levelSpawnerManager != null
            ? gameManager.levelSpawnerManager.GetCurrentPlayer()
            : null;

        if (player == null)
        {
            saveManager.SetPlayer(0, 1, Array.Empty<float>());
            return;
        }

        Vector3 position = player.transform.position;
        float[] savedPosition = { position.x, position.y, position.z };

        saveManager.SetPlayer(player.CurrentHealth, player.CharacterLevel, savedPosition);
    }

    private static void CollectEconomy(SaveManager saveManager, GameManager gameManager)
    {
        int money = gameManager.currencyManager != null ? gameManager.currencyManager.Money : 0;
        saveManager.SetEconomy(money);
    }

    private static void CollectSkills(SaveManager saveManager, GameManager gameManager)
    {
        var skillIds = new List<string>();
        var skillLevels = new List<int>();
        var skillPurchased = new List<bool>();
        var skillCooldownRemaining = new List<float>();
        var skillCooldownTotal = new List<float>();

        GameSessionData session = GameSessionData.GetOrCreate();
        IReadOnlyList<SkillDataSO> allSkills = session != null ? session.skills : null;

        if (allSkills != null)
        {
            foreach (var skill in allSkills)
            {
                if (skill == null) continue;

                var runtime = session.GetSkillRuntime(skill);

                skillIds.Add(GetAssetId(skill));
                skillLevels.Add(runtime != null
                    ? runtime.CurrentLevel
                    : Mathf.Clamp(skill.currentLevel, 1, Mathf.Max(1, skill.maxLevel)));
                skillPurchased.Add(runtime != null ? runtime.IsPurchased : !skill.locked);
                skillCooldownRemaining.Add(runtime != null ? runtime.RemainingCooldown : 0f);
                skillCooldownTotal.Add(runtime != null ? runtime.TotalCooldown : Mathf.Max(0f, skill.cooldown));
            }
        }

        var equippedSkillIds = new List<string>();
        IReadOnlyList<SkillDataSO> equippedSkills = gameManager.skillsManager != null
            ? gameManager.skillsManager.ChosenSkills
            : null;

        if (equippedSkills != null)
        {
            foreach (var skill in equippedSkills)
            {
                if (skill == null) continue;
                equippedSkillIds.Add(GetAssetId(skill));
            }
        }

        saveManager.SetSkills(
            skillIds,
            skillLevels,
            skillPurchased,
            skillCooldownRemaining,
            skillCooldownTotal,
            equippedSkillIds);
    }

    private static void CollectItems(SaveManager saveManager, GameManager gameManager)
    {
        var itemIds = new List<string>();
        var itemStock = new List<int>();
        var equippedItemIds = new List<string>();

        var itemManager = gameManager.itemManager;
        if (itemManager != null)
        {
            IReadOnlyList<ItemRuntimeData> inventory = itemManager.Inventory;
            if (inventory != null)
            {
                foreach (var owned in inventory)
                {
                    if (owned == null || owned.data == null) continue;

                    itemIds.Add(GetAssetId(owned.data));
                    itemStock.Add(owned.currentStack);
                }
            }

            IReadOnlyList<ItemDataSO> equippedItems = itemManager.ChosenItems;
            if (equippedItems != null)
            {
                foreach (var item in equippedItems)
                {
                    if (item == null) continue;
                    equippedItemIds.Add(GetAssetId(item));
                }
            }
        }

        saveManager.SetItems(itemIds, itemStock, equippedItemIds);
    }

    private static void CollectQuests(SaveManager saveManager, GameManager gameManager)
    {
        var questIds = new List<string>();

        var questManager = gameManager.questManager;
        IReadOnlyList<QuestDataSO> activeQuests = questManager != null ? questManager.ActiveQuests : null;

        if (activeQuests != null)
        {
            foreach (var quest in activeQuests)
            {
                if (quest == null) continue;
                questIds.Add(GetAssetId(quest));
            }
        }

        saveManager.SetQuests(questIds);
    }

    private static void CollectGranary(SaveManager saveManager, GameManager gameManager)
    {
        var granary = gameManager.levelSpawnerManager != null
            ? gameManager.levelSpawnerManager.GetCurrentGranary()
            : null;

        int health = granary != null ? granary.CurrentHealth : 0;
        saveManager.SetGranary(health);
    }

    private static string GetAssetId(UnityEngine.Object asset)
    {
        if (asset == null) return string.Empty;

        if (asset is SkillDataSO skill && !string.IsNullOrWhiteSpace(skill.skillId))
            return skill.skillId;

        if (asset is ItemDataSO item && !string.IsNullOrWhiteSpace(item.itemId))
            return item.itemId;

        if (asset is QuestDataSO quest && !string.IsNullOrWhiteSpace(quest.questId))
            return quest.questId;

        return asset.name;
    }
}
