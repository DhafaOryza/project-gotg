using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class SkillMappingWindow : EditorWindow
{
    private static readonly string[] SkillTypeOptions =
        new[] { "All Types" }.Concat(Enum.GetNames(typeof(SkillType))).ToArray();

    private readonly List<SkillDataSO> skills = new List<SkillDataSO>();
    private SkillDataSO selectedSkill;
    private Editor selectedSkillEditor;
    private string searchText = string.Empty;
    private int skillTypeFilterIndex;
    private Vector2 skillListScroll;
    private Vector2 inspectorScroll;

    [MenuItem("Tools/Skill Mapping")]
    public static void ShowWindow()
    {
        SkillMappingWindow window = GetWindow<SkillMappingWindow>("Skill Mapping");
        window.minSize = new Vector2(760f, 420f);
        window.Show();
    }

    private void OnEnable()
    {
        RefreshSkills();
    }

    private void OnDisable()
    {
        DestroySelectedSkillEditor();
    }

    private void OnGUI()
    {
        DrawToolbar();

        EditorGUILayout.BeginHorizontal();
        DrawSkillList();
        DrawSelectedSkillInspector();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        EditorGUILayout.LabelField("Search", EditorStyles.toolbarButton, GUILayout.Width(48f));
        searchText = EditorGUILayout.TextField(searchText, EditorStyles.toolbarSearchField);

        EditorGUILayout.LabelField("Type", EditorStyles.toolbarButton, GUILayout.Width(38f));
        skillTypeFilterIndex = EditorGUILayout.Popup(
            Mathf.Clamp(skillTypeFilterIndex, 0, SkillTypeOptions.Length - 1),
            SkillTypeOptions,
            EditorStyles.toolbarPopup,
            GUILayout.Width(105f));

        GUILayout.FlexibleSpace();

        EditorGUILayout.LabelField($"{GetFilteredSkills().Count} / {skills.Count}", EditorStyles.miniLabel, GUILayout.Width(55f));

        if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60f)))
            RefreshSkills();

        if (GUILayout.Button("Save All", EditorStyles.toolbarButton, GUILayout.Width(60f)))
        {
            AssetDatabase.SaveAssets();
            ShowNotification(new GUIContent("Skill data saved"));
        }

        EditorGUILayout.EndHorizontal();
    }

    private void DrawSkillList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(250f));
        EditorGUILayout.LabelField("Skill Data", EditorStyles.boldLabel);

        skillListScroll = EditorGUILayout.BeginScrollView(skillListScroll, EditorStyles.helpBox);
        List<SkillDataSO> filteredSkills = GetFilteredSkills();

        if (filteredSkills.Count == 0)
        {
            EditorGUILayout.HelpBox("Tidak ada SkillData yang cocok.", MessageType.Info);
        }
        else
        {
            foreach (SkillDataSO skill in filteredSkills)
            {
                string label = string.IsNullOrWhiteSpace(skill.skillId)
                    ? skill.displayName
                    : $"{skill.skillId}  |  {skill.displayName}";

                GUIStyle style = skill == selectedSkill ? EditorStyles.whiteLabel : EditorStyles.label;
                Color previousColor = GUI.backgroundColor;
                if (skill == selectedSkill)
                    GUI.backgroundColor = new Color(0.25f, 0.55f, 0.85f);

                if (GUILayout.Button(label, style, GUILayout.Height(24f)))
                    SelectSkill(skill);

                GUI.backgroundColor = previousColor;
            }
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawSelectedSkillInspector()
    {
        EditorGUILayout.BeginVertical();

        if (selectedSkill == null)
        {
            EditorGUILayout.HelpBox("Pilih SkillData di daftar untuk mengatur seluruh konfigurasinya.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(selectedSkill.displayName, EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Ping Asset", GUILayout.Width(80f)))
            EditorGUIUtility.PingObject(selectedSkill);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(AssetDatabase.GetAssetPath(selectedSkill), EditorStyles.miniLabel);

        inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll, EditorStyles.helpBox);
        if (selectedSkillEditor != null)
            selectedSkillEditor.OnInspectorGUI();
        EditorGUILayout.EndScrollView();

        EditorGUILayout.EndVertical();
    }

    private List<SkillDataSO> GetFilteredSkills()
    {
        if (string.IsNullOrWhiteSpace(searchText) && skillTypeFilterIndex == 0)
            return skills;

        return skills.Where(skill =>
        {
            bool matchesSearch = string.IsNullOrWhiteSpace(searchText) ||
                (skill.skillId ?? string.Empty).IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (skill.displayName ?? string.Empty).IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0 ||
                skill.name.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0;

            bool matchesType = skillTypeFilterIndex == 0 ||
                skill.skillType == (SkillType)(skillTypeFilterIndex - 1);

            return matchesSearch && matchesType;
        }).ToList();
    }

    private void RefreshSkills()
    {
        SkillDataSO previousSelection = selectedSkill;

        skills.Clear();
        skills.AddRange(AssetDatabase.FindAssets("t:SkillDataSO")
            .Select(guid => AssetDatabase.LoadAssetAtPath<SkillDataSO>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(skill => skill != null)
            .OrderBy(skill => skill.skillId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(skill => skill.displayName, StringComparer.OrdinalIgnoreCase));

        if (previousSelection != null && skills.Contains(previousSelection))
            SelectSkill(previousSelection);
        else
            SelectSkill(skills.FirstOrDefault());

        Repaint();
    }

    private void SelectSkill(SkillDataSO skill)
    {
        if (selectedSkill == skill)
            return;

        DestroySelectedSkillEditor();
        selectedSkill = skill;

        if (selectedSkill != null)
            selectedSkillEditor = Editor.CreateEditor(selectedSkill);

        inspectorScroll = Vector2.zero;
    }

    private void DestroySelectedSkillEditor()
    {
        if (selectedSkillEditor == null)
            return;

        DestroyImmediate(selectedSkillEditor);
        selectedSkillEditor = null;
    }
}
