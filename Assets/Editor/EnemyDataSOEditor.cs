using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EnemyDataSO), true)]
public class EnemyDataSOEditor : Editor
{
    private SerializedProperty enemyTypeProperty;
    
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

    // Gold properties
    private SerializedProperty killBonusMoneyProperty;

    private void OnEnable()
    {
        enemyTypeProperty = serializedObject.FindProperty("enemyType");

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

        killBonusMoneyProperty = serializedObject.FindProperty("killBonusMoney");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(enemyTypeProperty);

        EnemyType enemyType = (EnemyType)enemyTypeProperty.enumValueIndex;
        DrawEnemyTypeSettings(enemyType);

        EditorGUILayout.Space();

        // Kecualikan properti spesifik agar tidak ter-render dua kali atau muncul di tipe lain
        DrawPropertiesExcluding(
            serializedObject,
            "m_Script",
            "enemyType",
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
            "killBonusMoney");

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
                break;

            case EnemyType.Boss:
                EditorGUILayout.PropertyField(armorHealthProperty);
                EditorGUILayout.PropertyField(bossDamageMultiplierProperty);
                break;

            case EnemyType.Gold:
                // Hanya dimunculkan saat tipe musuh bernilai Gold
                EditorGUILayout.PropertyField(killBonusMoneyProperty);
                break;
        }
    }
}