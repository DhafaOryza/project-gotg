using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EnemyDataSO), true)]
public class EnemyDataSOEditor : Editor
{
    private SerializedProperty enemyTypeProperty;
    private SerializedProperty targetPriorityProperty;

    // Healer properties
    private SerializedProperty healerHealAmountProperty;
    private SerializedProperty healerHealRadiusProperty;
    private SerializedProperty healerHealIntervalProperty;
    private SerializedProperty healerStopFollowDistanceProperty;

    // Scout properties
    private SerializedProperty scoutSummonCountProperty;
    private SerializedProperty scoutSummonRadiusProperty;
    private SerializedProperty scoutSummonPoolIdProperty;
    private SerializedProperty scoutSafeDistanceFromGranaryProperty;
    private SerializedProperty scoutInitialSummonCountProperty;
    private SerializedProperty scoutRepeatSummonCountProperty;
    private SerializedProperty scoutRespawnCooldownSecondsProperty;
    private SerializedProperty scoutMinionAheadDistanceProperty;
    private SerializedProperty scoutSideResolveFallbackDistanceProperty;

    // Armored / Boss properties
    private SerializedProperty armorHealthProperty;
    private SerializedProperty miniBossDamageMultiplierProperty;
    private SerializedProperty bossDamageMultiplierProperty;
    private SerializedProperty bossTitleProperty;
    private SerializedProperty isImmuneToKnockbackProperty;

    // Gold properties
    private SerializedProperty killBonusMoneyProperty;
    private SerializedProperty goldStealAttackCountProperty;
    private SerializedProperty goldMoneyPerStealProperty;
    private SerializedProperty goldStealAttackRangeProperty;
    private SerializedProperty goldRetreatArriveDistanceProperty;

    // Patrol settings (for NONE priority)
    private SerializedProperty granaryPatrolRadiusProperty;
    private SerializedProperty patrolWaitTimeProperty;

    private void OnEnable()
    {
        enemyTypeProperty = serializedObject.FindProperty("enemyType");
        targetPriorityProperty = serializedObject.FindProperty("targetPriority");

        healerHealAmountProperty = serializedObject.FindProperty("healerHealAmount");
        healerHealRadiusProperty = serializedObject.FindProperty("healerHealRadius");
        healerHealIntervalProperty = serializedObject.FindProperty("healerHealInterval");
        healerStopFollowDistanceProperty = serializedObject.FindProperty("healerStopFollowDistance");

        scoutSummonCountProperty = serializedObject.FindProperty("scoutSummonCount");
        scoutSummonRadiusProperty = serializedObject.FindProperty("scoutSummonRadius");
        scoutSummonPoolIdProperty = serializedObject.FindProperty("scoutSummonPoolId");
        scoutSafeDistanceFromGranaryProperty = serializedObject.FindProperty("scoutSafeDistanceFromGranary");
        scoutInitialSummonCountProperty = serializedObject.FindProperty("scoutInitialSummonCount");
        scoutRepeatSummonCountProperty = serializedObject.FindProperty("scoutRepeatSummonCount");
        scoutRespawnCooldownSecondsProperty = serializedObject.FindProperty("scoutRespawnCooldownSeconds");
        scoutMinionAheadDistanceProperty = serializedObject.FindProperty("scoutMinionAheadDistance");
        scoutSideResolveFallbackDistanceProperty = serializedObject.FindProperty("scoutSideResolveFallbackDistance");

        armorHealthProperty = serializedObject.FindProperty("armorHealth");
        miniBossDamageMultiplierProperty = serializedObject.FindProperty("miniBossDamageMultiplier");
        bossDamageMultiplierProperty = serializedObject.FindProperty("bossDamageMultiplier");
        bossTitleProperty = serializedObject.FindProperty("bossTitle");
        isImmuneToKnockbackProperty = serializedObject.FindProperty("isImmuneToKnockback");

        killBonusMoneyProperty = serializedObject.FindProperty("killBonusMoney");
        goldStealAttackCountProperty = serializedObject.FindProperty("goldStealAttackCount");
        goldMoneyPerStealProperty = serializedObject.FindProperty("goldMoneyPerSteal");
        goldStealAttackRangeProperty = serializedObject.FindProperty("goldStealAttackRange");
        goldRetreatArriveDistanceProperty = serializedObject.FindProperty("goldRetreatArriveDistance");

        granaryPatrolRadiusProperty = serializedObject.FindProperty("granaryPatrolRadius");
        patrolWaitTimeProperty = serializedObject.FindProperty("patrolWaitTime");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(enemyTypeProperty);
        EditorGUILayout.PropertyField(targetPriorityProperty);

        EnemyType enemyType = (EnemyType)enemyTypeProperty.enumValueIndex;
        DrawEnemyTypeSettings(enemyType);

        DrawPatrolSettings();

        EditorGUILayout.Space();

        // Kecualikan properti spesifik agar tidak ter-render dua kali atau muncul di tipe lain
        DrawPropertiesExcluding(
            serializedObject,
            "m_Script",
            "enemyType",
            "targetPriority",
            "healerHealAmount",
            "healerHealRadius",
            "healerHealInterval",
            "healerStopFollowDistance",
            "scoutSummonCount",
            "scoutSummonRadius",
            "scoutSummonPoolId",
            "scoutSafeDistanceFromGranary",
            "scoutInitialSummonCount",
            "scoutRepeatSummonCount",
            "scoutRespawnCooldownSeconds",
            "scoutMinionAheadDistance",
            "scoutSideResolveFallbackDistance",
            "armorHealth",
            "miniBossDamageMultiplier",
            "bossDamageMultiplier",
            "bossTitle",
            "isImmuneToKnockback",
            "killBonusMoney",
            "goldStealAttackCount",
            "goldMoneyPerSteal",
            "goldStealAttackRange",
            "goldRetreatArriveDistance",
            "granaryPatrolRadius",
            "patrolWaitTime");

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawEnemyTypeSettings(EnemyType enemyType)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Enemy Type Settings", EditorStyles.boldLabel);

        switch (enemyType)
        {
            case EnemyType.Basic:
                EditorGUILayout.HelpBox(
                    "Basic menggunakan damage, range, dan cooldown default.",
                    MessageType.Info);
                break;

            case EnemyType.Healer:
                EditorGUILayout.PropertyField(healerHealAmountProperty);
                if (healerHealRadiusProperty != null) EditorGUILayout.PropertyField(healerHealRadiusProperty);
                if (healerHealIntervalProperty != null) EditorGUILayout.PropertyField(healerHealIntervalProperty);
                if (healerStopFollowDistanceProperty != null) EditorGUILayout.PropertyField(healerStopFollowDistanceProperty);
                break;

            case EnemyType.Scout:
                EditorGUILayout.LabelField("Scout Summon", EditorStyles.miniBoldLabel);
                EditorGUILayout.PropertyField(scoutSummonCountProperty);
                EditorGUILayout.PropertyField(scoutSummonRadiusProperty);
                EditorGUILayout.PropertyField(scoutSummonPoolIdProperty);

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Scout Behavior", EditorStyles.miniBoldLabel);
                if (scoutSafeDistanceFromGranaryProperty != null) EditorGUILayout.PropertyField(scoutSafeDistanceFromGranaryProperty);
                if (scoutInitialSummonCountProperty != null) EditorGUILayout.PropertyField(scoutInitialSummonCountProperty);
                if (scoutRepeatSummonCountProperty != null) EditorGUILayout.PropertyField(scoutRepeatSummonCountProperty);
                if (scoutRespawnCooldownSecondsProperty != null) EditorGUILayout.PropertyField(scoutRespawnCooldownSecondsProperty);
                if (scoutMinionAheadDistanceProperty != null) EditorGUILayout.PropertyField(scoutMinionAheadDistanceProperty);
                if (scoutSideResolveFallbackDistanceProperty != null) EditorGUILayout.PropertyField(scoutSideResolveFallbackDistanceProperty);

                if (scoutSummonPoolIdProperty.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox(
                        "Scout memerlukan Pool ID yang berisi EnemyType.Basic.",
                        MessageType.Warning);
                }
                break;

            case EnemyType.Tanker:
                EditorGUILayout.PropertyField(armorHealthProperty);
                break;

            case EnemyType.MiniBoss:
                EditorGUILayout.PropertyField(armorHealthProperty);
                EditorGUILayout.PropertyField(miniBossDamageMultiplierProperty);
                DrawBossSettings(enemyType);
                break;

            case EnemyType.Boss:
                EditorGUILayout.PropertyField(armorHealthProperty);
                EditorGUILayout.PropertyField(bossDamageMultiplierProperty);
                DrawBossSettings(enemyType);
                break;

            case EnemyType.Gold:
                // Hanya dimunculkan saat tipe musuh bernilai Gold
                EditorGUILayout.PropertyField(killBonusMoneyProperty);
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Gold Steal Behavior", EditorStyles.miniBoldLabel);
                if (goldStealAttackCountProperty != null) EditorGUILayout.PropertyField(goldStealAttackCountProperty);
                if (goldMoneyPerStealProperty != null) EditorGUILayout.PropertyField(goldMoneyPerStealProperty);
                if (goldStealAttackRangeProperty != null) EditorGUILayout.PropertyField(goldStealAttackRangeProperty);
                if (goldRetreatArriveDistanceProperty != null) EditorGUILayout.PropertyField(goldRetreatArriveDistanceProperty);
                break;
        }
    }

    private void DrawPatrolSettings()
    {
        if (targetPriorityProperty == null)
            return;

        EnemyTargetPriority targetPriority = (EnemyTargetPriority)targetPriorityProperty.enumValueIndex;

        if (targetPriority == EnemyTargetPriority.NONE)
        {
            // EditorGUILayout.Space();
            // EditorGUILayout.LabelField("Patrol Settings (For NONE Priority)", EditorStyles.boldLabel);
            if (granaryPatrolRadiusProperty != null)
                EditorGUILayout.PropertyField(granaryPatrolRadiusProperty);
            if (patrolWaitTimeProperty != null)
                EditorGUILayout.PropertyField(patrolWaitTimeProperty);
        }
    }

    private void DrawBossSettings(EnemyType enemyType)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Boss Settings", EditorStyles.boldLabel);
        if (bossTitleProperty != null)
            EditorGUILayout.PropertyField(bossTitleProperty);
        if (isImmuneToKnockbackProperty != null)
            EditorGUILayout.PropertyField(isImmuneToKnockbackProperty);

        if (enemyType == EnemyType.MiniBoss)
        {
            EditorGUILayout.HelpBox(
                "MiniBoss: anti-knockback aktif saat armor belum habis. Setelah armor habis, mengikuti toggle Is Immune To Knockback.",
                MessageType.Info);
        }
        else if (enemyType == EnemyType.Boss)
        {
            EditorGUILayout.HelpBox(
                "Boss: knockback sepenuhnya dikontrol oleh toggle Is Immune To Knockback (armor tidak memengaruhi knockback).",
                MessageType.Info);
        }
    }
}