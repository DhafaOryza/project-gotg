using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor window untuk mapping setiap <see cref="SkillDataSO"/> ke VFX GameObject
/// tanpa harus membuka asset skill satu per satu.
///
/// Field yang dipetakan:
/// - meleeVfxPrefab : VFX yang di-spawn saat skill melee dipakai.
/// - skillPrefab    : prefab gameplay skill (projectile / wrapper hitbox).
///
/// Perubahan ditulis langsung ke asset SkillDataSO lewat SerializedObject,
/// jadi tetap mendukung Undo dan tidak perlu Save manual per baris.
/// </summary>
public class SkillVfxMappingWindow : EditorWindow
{
    private enum VfxFilter
    {
        All,
        Mapped,
        Missing,
    }

    private const string VfxFolder = "Assets/10_VFX";

    private static readonly string[] TypeFilterOptions =
        new[] { "All Types" }.Concat(Enum.GetNames(typeof(SkillType))).ToArray();

    private static readonly string[] VfxFilterOptions = { "All", "Mapped", "Missing" };

    private static readonly GUIContent VfxFieldLabel = new GUIContent(
        "VFX Prefab",
        "VFX GameObject yang di-spawn saat skill melee dipakai (SkillDataSO.meleeVfxPrefab). " +
        "Drag prefab dari folder Assets/10_VFX ke field ini.");

    private static readonly GUIContent SkillPrefabLabel = new GUIContent(
        "Skill Prefab",
        "Prefab gameplay skill, dipakai untuk projectile / hitbox (SkillDataSO.skillPrefab).");

    private static readonly GUIContent OffsetLabel = new GUIContent(
        "Spawn Offset",
        "Offset world-space untuk posisi spawn VFX melee (SkillDataSO.meleeVfxSpawnOffset).");

    private static readonly GUIContent ForwardLabel = new GUIContent(
        "Forward Distance",
        "Jarak dorong tambahan ke depan agar VFX tidak menempel ke player (SkillDataSO.meleeVfxForwardDistance).");

    private readonly Dictionary<SkillDataSO, SerializedObject> serializedSkills =
        new Dictionary<SkillDataSO, SerializedObject>();

    private List<SkillDataSO> allSkills = new List<SkillDataSO>();
    private List<SkillDataSO> filteredSkills = new List<SkillDataSO>();

    private Vector2 scrollPosition;
    private string searchFilter = string.Empty;
    private int typeFilterIndex;
    private VfxFilter vfxFilter = VfxFilter.All;
    private bool showOffsets = true;
    private bool showDescriptions = true;
    private GameObject bulkVfx;

    private GUIStyle skillTitleStyle;
    private GUIStyle metaStyle;
    private GUIStyle descriptionStyle;

    [MenuItem("Tools/Skill VFX Mapping")]
    public static void ShowWindow()
    {
        SkillVfxMappingWindow window = GetWindow<SkillVfxMappingWindow>("Skill VFX Mapping");
        window.minSize = new Vector2(680, 440);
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
        serializedSkills.Clear();

        allSkills = AssetDatabase.FindAssets("t:SkillDataSO")
            .Select(guid => AssetDatabase.LoadAssetAtPath<SkillDataSO>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(skill => skill != null)
            .OrderBy(skill => skill.skillId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        RebuildFilteredList();
        Repaint();
    }

    private void OnGUI()
    {
        EnsureStyles();

        DrawToolbar();
        DrawSummary();
        DrawHelpBox();

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        {
            if (filteredSkills.Count == 0)
            {
                EditorGUILayout.HelpBox("Tidak ada skill yang cocok dengan filter saat ini.", MessageType.Info);
            }
            else
            {
                foreach (SkillDataSO skill in filteredSkills)
                    DrawSkillRow(skill);
            }
        }
        EditorGUILayout.EndScrollView();

        DrawBulkFooter();
    }

    private void EnsureStyles()
    {
        if (skillTitleStyle != null) return;

        skillTitleStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 12,
            margin = new RectOffset(0, 0, 0, 0),
        };

        metaStyle = new GUIStyle(EditorStyles.miniLabel);

        descriptionStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel)
        {
            fontStyle = FontStyle.Italic,
        };
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        {
            EditorGUILayout.LabelField("Search", EditorStyles.toolbarButton, GUILayout.Width(48));

            string newSearch = EditorGUILayout.TextField(searchFilter, EditorStyles.toolbarSearchField, GUILayout.MinWidth(120));
            if (newSearch != searchFilter)
            {
                searchFilter = newSearch;
                RebuildFilteredList();
            }

            GUILayout.Space(4);

            int newTypeIndex = EditorGUILayout.Popup(typeFilterIndex, TypeFilterOptions, EditorStyles.toolbarPopup, GUILayout.Width(100));
            if (newTypeIndex != typeFilterIndex)
            {
                typeFilterIndex = newTypeIndex;
                RebuildFilteredList();
            }

            VfxFilter newVfxFilter = (VfxFilter)EditorGUILayout.Popup((int)vfxFilter, VfxFilterOptions, EditorStyles.toolbarPopup, GUILayout.Width(90));
            if (newVfxFilter != vfxFilter)
            {
                vfxFilter = newVfxFilter;
                RebuildFilteredList();
            }

            GUILayout.FlexibleSpace();

            showOffsets = GUILayout.Toggle(showOffsets, "Offsets", EditorStyles.toolbarButton, GUILayout.Width(60));
            showDescriptions = GUILayout.Toggle(showDescriptions, "Desc", EditorStyles.toolbarButton, GUILayout.Width(50));

            if (GUILayout.Button("VFX Folder", EditorStyles.toolbarButton, GUILayout.Width(80)))
                PingVfxFolder();

            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60)))
                RefreshSkillList();

            if (GUILayout.Button("Save All", EditorStyles.toolbarButton, GUILayout.Width(60)))
                SaveAll();
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawSummary()
    {
        int total = allSkills.Count;
        int mapped = allSkills.Count(HasMapping);
        float ratio = total > 0 ? (float)mapped / total : 0f;

        Rect rect = GUILayoutUtility.GetRect(0f, 18f, GUILayout.ExpandWidth(true));
        rect = EditorGUI.IndentedRect(rect);
        EditorGUI.ProgressBar(rect, ratio, $"Mapped {mapped}/{total} skills  •  Missing {total - mapped}");

        EditorGUILayout.LabelField($"Menampilkan {filteredSkills.Count} dari {total} skill", EditorStyles.miniLabel);
    }

    private void DrawHelpBox()
    {
        EditorGUILayout.HelpBox(
            "Mapping VFX per skill. Drag prefab VFX dari Project (mis. Assets/10_VFX) ke field \"VFX Prefab\", " +
            "atau pakai \"Bulk Assign\" di bawah untuk menerapkan satu VFX ke semua skill yang sedang tampil.",
            MessageType.None);
    }

    private void DrawSkillRow(SkillDataSO skill)
    {
        SerializedObject serializedSkill = GetSerializedSkill(skill);
        serializedSkill.Update();

        SerializedProperty vfxProperty = serializedSkill.FindProperty("meleeVfxPrefab");
        SerializedProperty skillPrefabProperty = serializedSkill.FindProperty("skillPrefab");
        SerializedProperty offsetProperty = serializedSkill.FindProperty("meleeVfxSpawnOffset");
        SerializedProperty forwardProperty = serializedSkill.FindProperty("meleeVfxForwardDistance");

        if (vfxProperty == null || skillPrefabProperty == null)
        {
            EditorGUILayout.HelpBox($"Field VFX tidak ditemukan pada {skill.name}.", MessageType.Error);
            return;
        }

        bool hasMapping = HasMapping(skill);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        {
            EditorGUILayout.BeginHorizontal();
            {
                DrawSkillIcon(skill.icon);

                EditorGUILayout.BeginVertical(GUILayout.MinWidth(160), GUILayout.ExpandWidth(true));
                {
                    EditorGUILayout.BeginHorizontal();
                    {
                        if (!hasMapping)
                        {
                            GUIContent warning = EditorGUIUtility.IconContent("console.warnicon.sml", "Skill ini belum punya VFX.");
                            GUILayout.Label(warning, GUILayout.Width(18), GUILayout.Height(18));
                        }

                        EditorGUILayout.LabelField(
                            new GUIContent($"{skill.skillId}  •  {skill.displayName}", skill.description),
                            skillTitleStyle);
                    }
                    EditorGUILayout.EndHorizontal();

                    string mode = skill.isProjectile ? "Projectile" : "Melee";
                    EditorGUILayout.LabelField(
                        $"{skill.skillType}  |  Tier {skill.tier}  |  {skill.typeRange}  |  {skill.targetMode}  |  {mode}",
                        metaStyle);

                    if (showDescriptions && !string.IsNullOrWhiteSpace(skill.description))
                    {
                        EditorGUILayout.LabelField(skill.description, descriptionStyle);
                    }
                }
                EditorGUILayout.EndVertical();

                EditorGUILayout.BeginVertical(GUILayout.Width(290));
                {
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(vfxProperty, VfxFieldLabel);
                    EditorGUILayout.PropertyField(skillPrefabProperty, SkillPrefabLabel);
                    bool changed = EditorGUI.EndChangeCheck();
                    bool applied = serializedSkill.ApplyModifiedProperties();

                    if (changed || applied)
                        EditorUtility.SetDirty(skill);
                }
                EditorGUILayout.EndVertical();

                EditorGUILayout.BeginVertical(GUILayout.Width(54));
                {
                    UnityEngine.Object pingTarget = skill.meleeVfxPrefab != null
                        ? (UnityEngine.Object)skill.meleeVfxPrefab
                        : skill;

                    if (GUILayout.Button(new GUIContent("Ping", "Ping VFX prefab (atau asset skill bila VFX kosong)."), EditorStyles.miniButton))
                        PingObject(pingTarget);

                    if (GUILayout.Button(new GUIContent("Open", "Buka asset SkillDataSO ini."), EditorStyles.miniButton))
                    {
                        Selection.activeObject = skill;
                        EditorGUIUtility.PingObject(skill);
                    }

                    using (new EditorGUI.DisabledScope(vfxProperty.objectReferenceValue == null))
                    {
                        if (GUILayout.Button(new GUIContent("Clear", "Kosongkan VFX prefab skill ini."), EditorStyles.miniButton))
                        {
                            vfxProperty.objectReferenceValue = null;
                            serializedSkill.ApplyModifiedProperties();
                            EditorUtility.SetDirty(skill);
                        }
                    }
                }
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndHorizontal();

            if (showOffsets && vfxProperty.objectReferenceValue != null)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.BeginHorizontal();
                {
                    EditorGUILayout.PropertyField(offsetProperty, OffsetLabel, GUILayout.MinWidth(220));
                    EditorGUILayout.PropertyField(forwardProperty, ForwardLabel, GUILayout.Width(200));
                }
                EditorGUILayout.EndHorizontal();

                if (serializedSkill.ApplyModifiedProperties())
                    EditorUtility.SetDirty(skill);

                EditorGUI.indentLevel--;
            }
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(2f);
    }

    private SerializedObject GetSerializedSkill(SkillDataSO skill)
    {
        if (serializedSkills.TryGetValue(skill, out SerializedObject serializedSkill) &&
            serializedSkill.targetObject == skill)
        {
            return serializedSkill;
        }

        serializedSkill = new SerializedObject(skill);
        serializedSkills[skill] = serializedSkill;
        return serializedSkill;
    }

    private static void DrawSkillIcon(Sprite icon)
    {
        Rect rect = GUILayoutUtility.GetRect(44f, 44f, GUILayout.Width(44f), GUILayout.Height(44f));
        EditorGUI.DrawRect(rect, new Color(0f, 0f, 0f, 0.08f));

        if (icon == null || icon.texture == null) return;

        Rect inner = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f);
        EditorGUI.DrawPreviewTexture(inner, icon.texture, null, ScaleMode.ScaleToFit);
    }

    private void DrawBulkFooter()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        {
            bulkVfx = (GameObject)EditorGUILayout.ObjectField(
                new GUIContent("Bulk Assign", "Pilih satu VFX prefab, lalu terapkan ke semua skill yang sedang tampil (hasil filter)."),
                bulkVfx,
                typeof(GameObject),
                false);

            using (new EditorGUI.DisabledScope(bulkVfx == null || filteredSkills.Count == 0))
            {
                if (GUILayout.Button($"Apply ke {filteredSkills.Count} Skill", GUILayout.Width(150)))
                    BulkAssignVfx();
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    private void BulkAssignVfx()
    {
        if (bulkVfx == null) return;

        List<SkillDataSO> targets = filteredSkills.Where(skill => !skill.isProjectile).ToList();

        if (targets.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "Bulk Assign VFX",
                "Semua skill yang tampil adalah projectile. Bulk assign hanya mengisi meleeVfxPrefab untuk skill melee.",
                "OK");
            return;
        }

        bool confirm = EditorUtility.DisplayDialog(
            "Bulk Assign VFX",
            $"Terapkan VFX \"{bulkVfx.name}\" ke {targets.Count} skill melee yang sedang tampil?\n\n" +
            "Skill projectile akan dilewati.",
            "Apply",
            "Cancel");

        if (!confirm) return;

        foreach (SkillDataSO skill in targets)
        {
            Undo.RecordObject(skill, "Bulk Assign Skill VFX");
            skill.meleeVfxPrefab = bulkVfx;
            EditorUtility.SetDirty(skill);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[SkillVfxMappingWindow] Bulk assign VFX \"{bulkVfx.name}\" ke {targets.Count} skill.");
        ShowNotification(new GUIContent($"Assigned to {targets.Count} skills"));
        Repaint();
    }

    private void SaveAll()
    {
        AssetDatabase.SaveAssets();
        Debug.Log("[SkillVfxMappingWindow] Semua perubahan mapping VFX disimpan.");
        ShowNotification(new GUIContent("Saved!"));
    }

    private void RebuildFilteredList()
    {
        filteredSkills = allSkills
            .Where(skill =>
            {
                if (skill == null) return false;

                if (!string.IsNullOrEmpty(searchFilter))
                {
                    bool matchId = (skill.skillId ?? string.Empty).IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchName = (skill.displayName ?? string.Empty).IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0;

                    if (!matchId && !matchName) return false;
                }

                if (typeFilterIndex > 0 && skill.skillType != (SkillType)(typeFilterIndex - 1))
                    return false;

                bool mapped = HasMapping(skill);

                if (vfxFilter == VfxFilter.Mapped && !mapped) return false;
                if (vfxFilter == VfxFilter.Missing && mapped) return false;

                return true;
            })
            .ToList();
    }

    private static bool HasMapping(SkillDataSO skill)
    {
        // Projectile memakai skillPrefab; skill melee memakai VFX prefab.
        return skill.isProjectile ? skill.skillPrefab != null : skill.meleeVfxPrefab != null;
    }

    private static void PingObject(UnityEngine.Object target)
    {
        if (target == null) return;

        Selection.activeObject = target;
        EditorGUIUtility.PingObject(target);
    }

    private static void PingVfxFolder()
    {
        UnityEngine.Object folder = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(VfxFolder);

        if (folder == null)
        {
            Debug.LogWarning($"[SkillVfxMappingWindow] Folder VFX tidak ditemukan: {VfxFolder}");
            return;
        }

        PingObject(folder);
    }
}
