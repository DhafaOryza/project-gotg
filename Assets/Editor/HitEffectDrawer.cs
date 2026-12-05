using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector drawer untuk setiap entry <see cref="HitEffect"/> di list <see cref="HitEffectHook"/>.
/// Hanya field yang relevan dengan <see cref="EffectType"/> terpilih yang ditampilkan,
/// sehingga inspector tidak menampilkan data yang tidak dipakai.
/// </summary>
[CustomPropertyDrawer(typeof(HitEffect))]
public class HitEffectDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        SerializedProperty typeProperty = property.FindPropertyRelative("type");

        Rect typeRect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        EditorGUI.PropertyField(typeRect, typeProperty, label);

        SerializedProperty[] conditionalFields = GetConditionalFields(property);

        if (conditionalFields.Length > 0)
        {
            EditorGUI.indentLevel++;

            float y = typeRect.yMax;

            foreach (SerializedProperty field in conditionalFields)
            {
                y += EditorGUIUtility.standardVerticalSpacing;

                float height = EditorGUI.GetPropertyHeight(field, true);
                Rect fieldRect = new Rect(position.x, y, position.width, height);

                EditorGUI.PropertyField(fieldRect, field, true);
                y += height;
            }

            EditorGUI.indentLevel--;
        }

        EditorGUI.EndProperty();
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float height = EditorGUIUtility.singleLineHeight;

        foreach (SerializedProperty field in GetConditionalFields(property))
        {
            height += EditorGUIUtility.standardVerticalSpacing;
            height += EditorGUI.GetPropertyHeight(field, true);
        }

        return height;
    }

    /// <summary>
    /// Mengembalikan field yang hanya boleh tampil untuk type yang sedang dipilih.
    /// Tambahkan case baru di sini kalau suatu EffectType butuh field inspector sendiri.
    /// </summary>
    private static SerializedProperty[] GetConditionalFields(SerializedProperty property)
    {
        SerializedProperty typeProperty = property.FindPropertyRelative("type");
        EffectType type = (EffectType)typeProperty.enumValueIndex;

        switch (type)
        {
            case EffectType.HitStop:
                return new[]
                {
                    property.FindPropertyRelative("hitStopDuration"),
                };

            case EffectType.HitShake:
                return new[]
                {
                    property.FindPropertyRelative("cameraEffectsManager"),
                };

            case EffectType.HitFlash:
                return new[]
                {
                    property.FindPropertyRelative("currentMeshRenderer"),
                    property.FindPropertyRelative("hitFlashDuration"),
                };

            case EffectType.HitImpact:
                return new[]
                {
                    property.FindPropertyRelative("prefab"),
                    property.FindPropertyRelative("spawnPoint"),
                    property.FindPropertyRelative("delay"),
                };

            // None, HitStop, dan HitFlash belum punya field tambahan.
            default:
                return System.Array.Empty<SerializedProperty>();
        }
    }
}
