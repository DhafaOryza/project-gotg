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

    // Armored / Boss properties
    private SerializedProperty armorHealthProperty;
    private SerializedProperty miniBossDamageMultiplierProperty;
    private SerializedProperty bossDamageMultiplierProperty;
    private SerializedProperty bossTitleProperty;
    private SerializedProperty isImmuneToKnockbackProperty;

    // Gold properties
    private SerializedProperty killBonusMoneyProperty;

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

        armorHealthProperty = serializedObject.FindProperty("armorHealth");
        miniBossDamageMultiplierProperty = serializedObject.FindProperty("miniBossDamageMultiplier");
        bossDamageMultiplierProperty = serializedObject.FindProperty("bossDamageMultiplier");
        bossTitleProperty = serializedObject.FindProperty("bossTitle");
        isImmuneToKnockbackProperty = serializedObject.FindProperty("isImmuneToKnockback");

        killBonusMoneyProperty = serializedObject.FindProperty("killBonusMoney");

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
            "armorHealth",
            "miniBossDamageMultiplier",
            "bossDamageMultiplier",
            "bossTitle",
            "isImmuneToKnockback",
            "killBonusMoney",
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
                EditorGUILayout.PropertyField(scoutSummonCountProperty);
                EditorGUILayout.PropertyField(scoutSummonRadiusProperty);
                EditorGUILayout.PropertyField(scoutSummonPoolIdProperty);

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