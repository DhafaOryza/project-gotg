using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class SkillAnimationMappingWindow : EditorWindow
{
    private Vector2 scrollPosition;
    private List<SkillDataSO> allSkills = new List<SkillDataSO>();
    private string searchFilter = "";
    private SkillType? skillTypeFilter = null;
    private GUIStyle headerStyle;
    private GUIStyle variantStyle;

    [MenuItem("Tools/Skill Animation Mapping")]
    public static void ShowWindow()
    {
        var window = GetWindow<SkillAnimationMappingWindow>("Skill Animation Mapping");
        window.minSize = new Vector2(500, 400);
        window.Show();
    }

    private void OnEnable()
    {
        RefreshSkillList();
    }

    private void OnFocus()
    {
        RefreshSkillList();
    }

    private void RefreshSkillList()
    {
        var guids = AssetDatabase.FindAssets("t:SkillDataSO");
        allSkills = guids
            .Select(guid => AssetDatabase.LoadAssetAtPath<SkillDataSO>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(s => s != null)
            .OrderBy(s => s.skillId)
            .ToList();
    }

    private void OnGUI()
    {
        if (headerStyle == null)
        {
            headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12,
                margin = new RectOffset(5, 5, 5, 5)
            };
        }

        if (variantStyle == null)
        {
            variantStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.2f, 0.6f, 1f) }
            };
        }

        DrawToolbar();
        EditorGUILayout.Space(5);
        DrawSkillList();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        {
            EditorGUILayout.LabelField("Search:", EditorStyles.toolbarButton, GUILayout.Width(50));
            var newFilter = EditorGUILayout.TextField(searchFilter, EditorStyles.toolbarSearchField);
            if (newFilter != searchFilter)
            {
                searchFilter = newFilter;
            }

            GUILayout.FlexibleSpace();

            // Skill Type Filter Dropdown
            EditorGUILayout.LabelField("Type:", EditorStyles.toolbarButton, GUILayout.Width(40));
            
            // Handle "All" option (null) - use a special first item
            var options = new List<SkillType> { SkillType.PHYSICAL, SkillType.MAGIC, SkillType.NATURE, SkillType.SUPPORT, SkillType.DEFENSE, SkillType.SUMMON, SkillType.BUFF, SkillType.TRAP, SkillType.RECOVERY, SkillType.PASSIVE };
            int selectedIndex = skillTypeFilter.HasValue ? options.IndexOf(skillTypeFilter.Value) + 1 : 0;
            
            // Use a popup with "All" as first option
            string[] displayOptions = new string[] { "All" }.Concat(options.Select(o => o.ToString())).ToArray();
            int newIndex = EditorGUILayout.Popup(selectedIndex, displayOptions, EditorStyles.toolbarPopup, GUILayout.Width(100));
            
            if (newIndex != selectedIndex)
            {
                skillTypeFilter = newIndex == 0 ? null : (SkillType?)options[newIndex - 1];
            }

            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60)))
            {
                RefreshSkillList();
            }

            if (GUILayout.Button("Save All", EditorStyles.toolbarButton, GUILayout.Width(60)))
            {
                SaveAllChanges();
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawSkillList()
    {
        var filteredSkills = allSkills.Where(s =>
            (string.IsNullOrEmpty(searchFilter) ||
             s.skillId.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0 ||
             s.displayName.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0) &&
            (!skillTypeFilter.HasValue || s.skillType == skillTypeFilter.Value)
        ).ToList();

        if (filteredSkills.Count == 0)
        {
            EditorGUILayout.HelpBox("No skills found matching filter.", MessageType.Info);
            return;
        }

        string filterText = skillTypeFilter.HasValue ? $" ({skillTypeFilter.Value})" : " (All Types)";
        EditorGUILayout.LabelField($"Showing {filteredSkills.Count} of {allSkills.Count} skills{filterText}", EditorStyles.miniLabel);

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        {
            foreach (var skill in filteredSkills)
            {
                DrawSkillRow(skill);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawSkillRow(SkillDataSO skill)
    {
        // Use SerializedObject for proper Unity Editor serialization support
        var serializedObject = new SerializedObject(skill);
        var attackVariantProp = serializedObject.FindProperty("attackVariant");
        var animationTypeProp = serializedObject.FindProperty("animationType");

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        {
            EditorGUILayout.BeginHorizontal();
            {
                // Skill Icon
                if (skill.icon != null)
                {
                    var iconRect = GUILayoutUtility.GetRect(32, 32, GUILayout.Width(32), GUILayout.Height(32));
                    EditorGUI.DrawPreviewTexture(iconRect, skill.icon.texture);
                }
                else
                {
                    GUILayout.Space(32);
                }

                // Skill Info
                EditorGUILayout.BeginVertical();
                {
                    EditorGUILayout.LabelField($"{skill.skillId} - {skill.displayName}", headerStyle);
                    EditorGUILayout.LabelField($"Type: {skill.skillType} | Tier: {skill.tier} | Range: {skill.typeRange}", EditorStyles.miniLabel);
                }
                EditorGUILayout.EndVertical();

                GUILayout.FlexibleSpace();

                // Animation Type Selector (Attack / Skill)
                EditorGUILayout.BeginVertical(GUILayout.Width(100));
                {
                    EditorGUILayout.LabelField("Anim Type", EditorStyles.miniBoldLabel);

                    serializedObject.Update();

                    EditorGUI.BeginChangeCheck();
                    var animType = (AnimationType)animationTypeProp.enumValueIndex;
                    animType = (AnimationType)EditorGUILayout.EnumPopup(animType, GUILayout.Width(80));
                    if (EditorGUI.EndChangeCheck())
                    {
                        animationTypeProp.enumValueIndex = (int)animType;
                        serializedObject.ApplyModifiedProperties();
                    }
                }
                EditorGUILayout.EndVertical();

                // Variant Selector
                EditorGUILayout.BeginVertical(GUILayout.Width(120));
                {
                    EditorGUILayout.LabelField("Variant", EditorStyles.miniBoldLabel);

                    serializedObject.Update();

                    EditorGUI.BeginChangeCheck();
                    int newVariant = EditorGUILayout.IntField(
                        attackVariantProp.intValue,
                        new GUILayoutOption[] { GUILayout.Width(50) }
                    );
                    if (EditorGUI.EndChangeCheck())
                    {
                        attackVariantProp.intValue = Mathf.Clamp(newVariant, 1, 4);
                        serializedObject.ApplyModifiedProperties();
                    }

                    string variantName = GetVariantName(animationTypeProp.enumValueIndex, attackVariantProp.intValue);
                    EditorGUILayout.LabelField(variantName, variantStyle);
                }
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndHorizontal();

            // Description preview
            if (!string.IsNullOrEmpty(skill.description))
            {
                EditorGUILayout.LabelField(skill.description, EditorStyles.wordWrappedMiniLabel);
            }
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(3);
    }

    private string GetVariantName(int animationTypeIndex, int variant)
    {
        var animType = (AnimationType)animationTypeIndex;
        string prefix = animType == AnimationType.Attack ? "Attack" : "Skill";
        return variant switch
        {
            1 => $"{prefix}_001 (Variant 1)",
            2 => $"{prefix}_002 (Variant 2)",
            3 => $"{prefix}_003 (Variant 3)",
            4 => $"{prefix}_004 (Variant 4)",
            _ => $"Variant {variant} (Unknown)"
        };
    }

    private void SaveAllChanges()
    {
        // Force apply any pending serialized object changes
        foreach (var skill in allSkills)
        {
            var so = new SerializedObject(skill);
            so.ApplyModifiedProperties();
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SkillAnimationMappingWindow] All changes saved.");
        ShowNotification(new GUIContent("Changes saved!"));
    }
}