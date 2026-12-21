using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EnemyDataSO), true)]
public class EnemyDataSOEditor : Editor
{
    private SerializedProperty enemyTypeProperty;
    private SerializedProperty healerHealAmountProperty;
    private SerializedProperty scoutSummonCountProperty;
    private SerializedProperty scoutSummonRadiusProperty;
    private SerializedProperty scoutSummonPoolIdProperty;
    private SerializedProperty armorHealthProperty;
    private SerializedProperty miniBossDamageMultiplierProperty;
    private SerializedProperty bossDamageMultiplierProperty;

    private void OnEnable()
    {
        enemyTypeProperty = serializedObject.FindProperty("enemyType");
        healerHealAmountProperty = serializedObject.FindProperty("healerHealAmount");
        scoutSummonCountProperty = serializedObject.FindProperty("scoutSummonCount");
        scoutSummonRadiusProperty = serializedObject.FindProperty("scoutSummonRadius");
        scoutSummonPoolIdProperty = serializedObject.FindProperty("scoutSummonPoolId");
        armorHealthProperty = serializedObject.FindProperty("armorHealth");
        miniBossDamageMultiplierProperty =
            serializedObject.FindProperty("miniBossDamageMultiplier");
        bossDamageMultiplierProperty =
            serializedObject.FindProperty("bossDamageMultiplier");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(enemyTypeProperty);

        EnemyType enemyType = (EnemyType)enemyTypeProperty.enumValueIndex;
        DrawEnemyTypeSettings(enemyType);

        EditorGUILayout.Space();
        DrawPropertiesExcluding(
            serializedObject,
            "m_Script",
            "enemyType",
            "healerHealAmount",
            "scoutSummonCount",
            "scoutSummonRadius",
            "scoutSummonPoolId",
            "armorHealth",
            "miniBossDamageMultiplier",
            "bossDamageMultiplier");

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
        }
    }
}
