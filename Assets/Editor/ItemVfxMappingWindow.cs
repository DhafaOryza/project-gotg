using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor window untuk mapping setiap <see cref="ItemDataSO"/> ke VFX GameObject
/// tanpa harus membuka asset item satu per satu.
///
/// Field yang dipetakan:
/// - healVfxPrefab : VFX yang di-spawn saat item RECOVERY dipakai.
/// - ItemPrefabs   : prefab deployable (trap/defense/explosive) yang di dalamnya berisi VFX.
///
/// Perubahan ditulis langsung ke asset ItemDataSO lewat SerializedObject,
/// jadi tetap mendukung Undo dan tidak perlu Save manual per baris.
/// </summary>
public class ItemVfxMappingWindow : EditorWindow
{
    private enum VfxFilter
    {
        All,
        Mapped,
        Missing,
    }

    private const string VfxFolder = "Assets/10_VFX";

    private static readonly string[] CategoryFilterOptions =
        new[] { "All Categories" }.Concat(Enum.GetNames(typeof(ItemCategory))).ToArray();

    private static readonly string[] TypeFilterOptions =
        new[] { "All Types" }.Concat(Enum.GetNames(typeof(ItemType))).ToArray();

    private static readonly string[] VfxFilterOptions = { "All", "Mapped", "Missing" };

    private static readonly GUIContent VfxFieldLabel = new GUIContent(
        "VFX Prefab",
        "VFX GameObject yang di-spawn di atas user saat item RECOVERY dipakai (ItemDataSO.healVfxPrefab). " +
        "Drag prefab dari folder Assets/10_VFX ke field ini.");

    private static readonly GUIContent ItemPrefabLabel = new GUIContent(
        "Item Prefab",
        "Prefab deployable (ItemDataSO.ItemPrefabs). Untuk item trap/defense/explosive, VFX biasanya ada di dalam prefab ini.");

    private readonly Dictionary<ItemDataSO, SerializedObject> serializedItems =
        new Dictionary<ItemDataSO, SerializedObject>();

    private List<ItemDataSO> allItems = new List<ItemDataSO>();
    private List<ItemDataSO> filteredItems = new List<ItemDataSO>();

    private Vector2 scrollPosition;
    private string searchFilter = string.Empty;
    private int categoryFilterIndex;
    private int typeFilterIndex;
    private VfxFilter vfxFilter = VfxFilter.All;
    private bool showDescriptions = true;
    private GameObject bulkVfx;

    private GUIStyle itemTitleStyle;
    private GUIStyle metaStyle;
    private GUIStyle descriptionStyle;

    [MenuItem("Tools/Item VFX Mapping")]
    public static void ShowWindow()
    {
        ItemVfxMappingWindow window = GetWindow<ItemVfxMappingWindow>("Item VFX Mapping");
        window.minSize = new Vector2(780, 440);
        window.Show();
    }

    private void OnEnable()
    {
        RefreshItemList();
    }

    private void OnFocus()
    {
        RefreshItemList();
    }

    private void RefreshItemList()
    {
        serializedItems.Clear();

        allItems = AssetDatabase.FindAssets("t:ItemDataSO")
            .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDataSO>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(item => item != null)
            .OrderBy(item => item.itemId, StringComparer.OrdinalIgnoreCase)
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
            if (filteredItems.Count == 0)
            {
                EditorGUILayout.HelpBox("Tidak ada item yang cocok dengan filter saat ini.", MessageType.Info);
            }
            else
            {
                foreach (ItemDataSO item in filteredItems)
                    DrawItemRow(item);
            }
        }
        EditorGUILayout.EndScrollView();

        DrawBulkFooter();
    }

    private void EnsureStyles()
    {
        if (itemTitleStyle != null) return;

        itemTitleStyle = new GUIStyle(EditorStyles.boldLabel)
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

            string newSearch = EditorGUILayout.TextField(searchFilter, EditorStyles.toolbarSearchField, GUILayout.MinWidth(110));
            if (newSearch != searchFilter)
            {
                searchFilter = newSearch;
                RebuildFilteredList();
            }

            GUILayout.Space(4);

            int newCategoryIndex = EditorGUILayout.Popup(categoryFilterIndex, CategoryFilterOptions, EditorStyles.toolbarPopup, GUILayout.Width(110));
            if (newCategoryIndex != categoryFilterIndex)
            {
                categoryFilterIndex = newCategoryIndex;
                RebuildFilteredList();
            }

            int newTypeIndex = EditorGUILayout.Popup(typeFilterIndex, TypeFilterOptions, EditorStyles.toolbarPopup, GUILayout.Width(90));
            if (newTypeIndex != typeFilterIndex)
            {
                typeFilterIndex = newTypeIndex;
                RebuildFilteredList();
            }

            VfxFilter newVfxFilter = (VfxFilter)EditorGUILayout.Popup((int)vfxFilter, VfxFilterOptions, EditorStyles.toolbarPopup, GUILayout.Width(80));
            if (newVfxFilter != vfxFilter)
            {
                vfxFilter = newVfxFilter;
                RebuildFilteredList();
            }

            GUILayout.FlexibleSpace();

            showDescriptions = GUILayout.Toggle(showDescriptions, "Desc", EditorStyles.toolbarButton, GUILayout.Width(50));

            if (GUILayout.Button("VFX Folder", EditorStyles.toolbarButton, GUILayout.Width(80)))
                PingVfxFolder();

            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60)))
                RefreshItemList();

            if (GUILayout.Button("Save All", EditorStyles.toolbarButton, GUILayout.Width(60)))
                SaveAll();
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawSummary()
    {
        int total = allItems.Count;
        int mapped = allItems.Count(HasMapping);
        float ratio = total > 0 ? (float)mapped / total : 0f;

        Rect rect = GUILayoutUtility.GetRect(0f, 18f, GUILayout.ExpandWidth(true));
        rect = EditorGUI.IndentedRect(rect);
        EditorGUI.ProgressBar(rect, ratio, $"Mapped {mapped}/{total} items  •  Missing {total - mapped}");

        EditorGUILayout.LabelField($"Menampilkan {filteredItems.Count} dari {total} item", EditorStyles.miniLabel);
    }

    private void DrawHelpBox()
    {
        EditorGUILayout.HelpBox(
            "Mapping VFX per item. Drag prefab VFX dari Project (mis. Assets/10_VFX) ke field \"VFX Prefab\", " +
            "atau pakai \"Bulk Assign\" di bawah untuk menerapkan satu VFX ke semua item RECOVERY yang sedang tampil.",
            MessageType.None);
    }

    private void DrawItemRow(ItemDataSO item)
    {
        SerializedObject serializedItem = GetSerializedItem(item);
        serializedItem.Update();

        SerializedProperty vfxProperty = serializedItem.FindProperty("healVfxPrefab");
        SerializedProperty itemPrefabProperty = serializedItem.FindProperty("ItemPrefabs");

        if (vfxProperty == null || itemPrefabProperty == null)
        {
            EditorGUILayout.HelpBox($"Field VFX tidak ditemukan pada {item.name}.", MessageType.Error);
            return;
        }

        bool hasMapping = HasMapping(item);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        {
            EditorGUILayout.BeginHorizontal();
            {
                DrawItemIcon(item.icon);

                EditorGUILayout.BeginVertical(GUILayout.MinWidth(160), GUILayout.ExpandWidth(true));
                {
                    EditorGUILayout.BeginHorizontal();
                    {
                        if (!hasMapping)
                        {
                            GUIContent warning = EditorGUIUtility.IconContent("console.warnicon.sml", "Item ini belum punya VFX/prefab.");
                            GUILayout.Label(warning, GUILayout.Width(18), GUILayout.Height(18));
                        }

                        EditorGUILayout.LabelField(
                            new GUIContent($"{item.itemId}  •  {item.displayName}", item.description),
                            itemTitleStyle);
                    }
                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.LabelField(
                        $"{item.category}  |  {item.itemType}  |  Stack {item.maxStack}  |  Price {item.price}",
                        metaStyle);

                    if (showDescriptions && !string.IsNullOrWhiteSpace(item.description))
                    {
                        EditorGUILayout.LabelField(item.description, descriptionStyle);
                    }
                }
                EditorGUILayout.EndVertical();

                EditorGUILayout.BeginVertical(GUILayout.Width(290));
                {
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(vfxProperty, VfxFieldLabel);
                    EditorGUILayout.PropertyField(itemPrefabProperty, ItemPrefabLabel);
                    bool changed = EditorGUI.EndChangeCheck();
                    bool applied = serializedItem.ApplyModifiedProperties();

                    if (changed || applied)
                        EditorUtility.SetDirty(item);
                }
                EditorGUILayout.EndVertical();

                EditorGUILayout.BeginVertical(GUILayout.Width(54));
                {
                    UnityEngine.Object pingTarget = item.healVfxPrefab != null
                        ? (UnityEngine.Object)item.healVfxPrefab
                        : item;

                    if (GUILayout.Button(new GUIContent("Ping", "Ping VFX prefab (atau asset item bila VFX kosong)."), EditorStyles.miniButton))
                        PingObject(pingTarget);

                    if (GUILayout.Button(new GUIContent("Open", "Buka asset ItemDataSO ini."), EditorStyles.miniButton))
                    {
                        Selection.activeObject = item;
                        EditorGUIUtility.PingObject(item);
                    }

                    using (new EditorGUI.DisabledScope(vfxProperty.objectReferenceValue == null))
                    {
                        if (GUILayout.Button(new GUIContent("Clear", "Kosongkan VFX prefab item ini."), EditorStyles.miniButton))
                        {
                            vfxProperty.objectReferenceValue = null;
                            serializedItem.ApplyModifiedProperties();
                            EditorUtility.SetDirty(item);
                        }
                    }
                }
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(2f);
    }

    private SerializedObject GetSerializedItem(ItemDataSO item)
    {
        if (serializedItems.TryGetValue(item, out SerializedObject serializedItem) &&
            serializedItem.targetObject == item)
        {
            return serializedItem;
        }

        serializedItem = new SerializedObject(item);
        serializedItems[item] = serializedItem;
        return serializedItem;
    }

    private static void DrawItemIcon(Sprite icon)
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
                new GUIContent("Bulk Assign", "Pilih satu VFX prefab, lalu terapkan ke semua item RECOVERY yang sedang tampil (hasil filter)."),
                bulkVfx,
                typeof(GameObject),
                false);

            using (new EditorGUI.DisabledScope(bulkVfx == null || filteredItems.Count == 0))
            {
                if (GUILayout.Button($"Apply ke {filteredItems.Count} Item", GUILayout.Width(150)))
                    BulkAssignVfx();
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    private void BulkAssignVfx()
    {
        if (bulkVfx == null) return;

        List<ItemDataSO> targets = filteredItems
            .Where(item => item.itemType == ItemType.RECOVERY)
            .ToList();

        if (targets.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "Bulk Assign VFX",
                "Tidak ada item RECOVERY pada filter saat ini. healVfxPrefab hanya dipakai oleh item RECOVERY.",
                "OK");
            return;
        }

        bool confirm = EditorUtility.DisplayDialog(
            "Bulk Assign VFX",
            $"Terapkan VFX \"{bulkVfx.name}\" ke {targets.Count} item RECOVERY yang sedang tampil?\n\n" +
            "Item dengan tipe lain akan dilewati.",
            "Apply",
            "Cancel");

        if (!confirm) return;

        foreach (ItemDataSO item in targets)
        {
            Undo.RecordObject(item, "Bulk Assign Item VFX");
            item.healVfxPrefab = bulkVfx;
            EditorUtility.SetDirty(item);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[ItemVfxMappingWindow] Bulk assign VFX \"{bulkVfx.name}\" ke {targets.Count} item.");
        ShowNotification(new GUIContent($"Assigned to {targets.Count} items"));
        Repaint();
    }

    private void SaveAll()
    {
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemVfxMappingWindow] Semua perubahan mapping VFX item disimpan.");
        ShowNotification(new GUIContent("Saved!"));
    }

    private void RebuildFilteredList()
    {
        filteredItems = allItems
            .Where(item =>
            {
                if (item == null) return false;

                if (!string.IsNullOrEmpty(searchFilter))
                {
                    bool matchId = (item.itemId ?? string.Empty).IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchName = (item.displayName ?? string.Empty).IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0;

                    if (!matchId && !matchName) return false;
                }

                if (categoryFilterIndex > 0 && item.category != (ItemCategory)(categoryFilterIndex - 1))
                    return false;

                if (typeFilterIndex > 0 && item.itemType != (ItemType)(typeFilterIndex - 1))
                    return false;

                bool mapped = HasMapping(item);

                if (vfxFilter == VfxFilter.Mapped && !mapped) return false;
                if (vfxFilter == VfxFilter.Missing && mapped) return false;

                return true;
            })
            .ToList();
    }

    private static bool HasMapping(ItemDataSO item)
    {
        // Item RECOVERY memakai healVfxPrefab; tipe lain memakai prefab deployable.
        return item.itemType == ItemType.RECOVERY
            ? item.healVfxPrefab != null
            : item.ItemPrefabs != null;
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
            Debug.LogWarning($"[ItemVfxMappingWindow] Folder VFX tidak ditemukan: {VfxFolder}");
            return;
        }

        PingObject(folder);
    }
}
