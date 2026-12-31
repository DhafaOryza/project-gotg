using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Otomatis menimpa Navigation (Up/Down/Left/Right) semua Selectable/Button di bawah
/// container ini berdasarkan posisi layar (POV kamera UI).
///
/// Cocok untuk grid seperti Item Loadout: taruh script ini di parent container
/// (mis. Item Content), lalu arah navigasi akan di-assign otomatis tanpa assign manual.
/// Script ini juga berjalan di Edit Mode ([ExecuteAlways]) sehingga hasilnya langsung
/// tersimpan di scene/prefab tanpa perlu menjalankan game.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class AutoSelectableNavigation : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Container yang Selectable-nya akan dipetakan. Kosongkan untuk memakai GameObject ini.")]
    [SerializeField] private Transform navigationRoot;

    [Tooltip("Container lain di luar Navigation Root yang bisa menjadi tujuan navigasi (mis. Item Slots untuk card baris bawah). Arah tetap dihitung otomatis dari POV kamera.")]
    [SerializeField] private List<Transform> externalNavigationRoots = new List<Transform>();

    [Tooltip("Jika true, Selectable yang berada di dalam child bertingkat juga ikut dipetakan.")]
    [SerializeField] private bool includeNestedSelectables = true;

    [Tooltip("Jika true, Selectable yang sedang nonaktif juga dihitung sebagai kandidat.")]
    [SerializeField] private bool includeInactive = false;

    [Tooltip("Hanya petakan Selectable yang bisa di-interact.")]
    [SerializeField] private bool onlyInteractable = true;

    [Header("Kamera / POV")]
    [Tooltip("Kamera fallback jika Canvas tidak memiliki worldCamera (mis. World Space UI).")]
    [SerializeField] private Camera referenceCamera;

    [Header("Mapping")]
    [Tooltip("Batas minimal arah (dot product) agar kandidat dianggap berada di arah tersebut. 1 = lurus, 0.5 = sudut 60 derajat.")]
    [Range(0.01f, 1f)]
    [SerializeField] private float minDirectionDot = 0.5f;

    [Tooltip("Penalti untuk kandidat yang tidak sejajar dengan arah navigasi (offset samping).")]
    [Min(0f)]
    [SerializeField] private float lateralPenalty = 1.5f;

    [Header("Mode")]
    [Tooltip("Aktifkan pemetaan otomatis saat berada di Edit Mode.")]
    [SerializeField] private bool autoMapInEditMode = true;

    [Tooltip("Interval pengecekan layout di Edit Mode (detik). 0 = hanya saat OnEnable/OnValidate/ContextMenu.")]
    [Min(0f)]
    [SerializeField] private float editorAutoRefreshInterval = 0.25f;

    [Tooltip("Aktifkan refresh otomatis saat Play Mode (OnEnable dan perubahan child).")]
    [SerializeField] private bool autoRefreshInPlayMode = true;

    [Tooltip("Tampilkan log jumlah Selectable yang dipetakan.")]
    [SerializeField] private bool logMapping = false;

    private Coroutine runtimeRoutine;

#if UNITY_EDITOR
    private bool editorRebuildScheduled;
    private double nextEditorCheckTime;
#endif

    private void OnEnable()
    {
        if (Application.isPlaying)
        {
            if (autoRefreshInPlayMode)
                ScheduleRuntimeRebuild();
        }
        else
        {
            ScheduleEditorRebuild();
        }
    }

    private void OnDisable()
    {
        if (runtimeRoutine != null)
        {
            StopCoroutine(runtimeRoutine);
            runtimeRoutine = null;
        }

#if UNITY_EDITOR
        if (editorRebuildScheduled)
        {
            EditorApplication.delayCall -= RunScheduledEditorRebuild;
            editorRebuildScheduled = false;
        }
#endif
    }

    private void OnValidate()
    {
        if (Application.isPlaying)
            return;

        ScheduleEditorRebuild();
    }

    private void OnTransformChildrenChanged()
    {
        if (Application.isPlaying)
        {
            if (autoRefreshInPlayMode)
                ScheduleRuntimeRebuild();
        }
        else
        {
            ScheduleEditorRebuild();
        }
    }

    private void LateUpdate()
    {
#if UNITY_EDITOR
        if (Application.isPlaying || !autoMapInEditMode)
            return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;
        if (editorAutoRefreshInterval <= 0f)
            return;
        if (EditorApplication.timeSinceStartup < nextEditorCheckTime)
            return;

        nextEditorCheckTime = EditorApplication.timeSinceStartup + editorAutoRefreshInterval;
        RebuildNavigationInternal(true);
#endif
    }

    /// <summary>
    /// Paksa rebuild navigation sekarang. Bisa dipanggil dari Context Menu komponen
    /// atau dari script lain.
    /// </summary>
    [ContextMenu("Rebuild Navigation Now")]
    public void RebuildNavigation()
    {
        ForceLayout();
        RebuildNavigationInternal(!Application.isPlaying);
    }

    private void ScheduleRuntimeRebuild()
    {
        if (!isActiveAndEnabled)
            return;

        if (runtimeRoutine != null)
            StopCoroutine(runtimeRoutine);

        runtimeRoutine = StartCoroutine(RebuildAfterLayout());
    }

    private IEnumerator RebuildAfterLayout()
    {
        yield return null;
        yield return new WaitForEndOfFrame();

        if (!isActiveAndEnabled)
            yield break;

        ForceLayout();
        RebuildNavigationInternal(false);
        runtimeRoutine = null;
    }

    private void ScheduleEditorRebuild()
    {
#if UNITY_EDITOR
        if (Application.isPlaying || !autoMapInEditMode || editorRebuildScheduled)
            return;

        editorRebuildScheduled = true;
        EditorApplication.delayCall += RunScheduledEditorRebuild;
#endif
    }

#if UNITY_EDITOR
    private void RunScheduledEditorRebuild()
    {
        editorRebuildScheduled = false;

        if (this == null || !isActiveAndEnabled)
            return;
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;
        if (!autoMapInEditMode)
            return;

        ForceLayout();
        RebuildNavigationInternal(true);
    }
#endif

    private void ForceLayout()
    {
        Transform root = ResolveRoot();
        if (root == null)
            return;

        Canvas canvas = root.GetComponentInParent<Canvas>();
        if (canvas != null)
            Canvas.ForceUpdateCanvases();

        if (root is RectTransform rootRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);

        if (canvas != null)
            Canvas.ForceUpdateCanvases();
    }

    private void RebuildNavigationInternal(bool editorUndo)
    {
        Transform root = ResolveRoot();
        if (root == null)
            return;

        List<Selectable> localSelectables = CollectSelectables(root);
        if (localSelectables.Count == 0)
            return;

        // External selectables are only navigation targets. Their own navigation is
        // handled by the AutoSelectableNavigation component on their container.
        List<Selectable> candidates = new List<Selectable>(localSelectables);
        HashSet<Selectable> seenCandidates = new HashSet<Selectable>(localSelectables);
        CollectExternalSelectables(seenCandidates, candidates);

        Dictionary<Selectable, Vector2> screenPositions = new Dictionary<Selectable, Vector2>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            Selectable selectable = candidates[i];
            screenPositions[selectable] = GetScreenPosition(selectable, referenceCamera);
        }

        for (int i = 0; i < localSelectables.Count; i++)
        {
            Selectable source = localSelectables[i];
            Vector2 sourcePosition = screenPositions[source];

            Navigation navigation = source.navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnUp = FindBestCandidate(source, sourcePosition, Vector2.up, candidates, screenPositions);
            navigation.selectOnDown = FindBestCandidate(source, sourcePosition, Vector2.down, candidates, screenPositions);
            navigation.selectOnLeft = FindBestCandidate(source, sourcePosition, Vector2.left, candidates, screenPositions);
            navigation.selectOnRight = FindBestCandidate(source, sourcePosition, Vector2.right, candidates, screenPositions);

            ApplyNavigation(source, navigation, editorUndo);
        }

        if (logMapping)
            Debug.Log($"[AutoSelectableNavigation] Mapped {localSelectables.Count} selectables under '{root.name}' " +
                      $"({candidates.Count - localSelectables.Count} external targets).", this);
    }

    private Transform ResolveRoot()
    {
        return navigationRoot != null ? navigationRoot : transform;
    }

    private List<Selectable> CollectSelectables(Transform root)
    {
        List<Selectable> result = new List<Selectable>();
        if (root == null)
            return result;

        Selectable[] found = root.GetComponentsInChildren<Selectable>(includeInactive);
        HashSet<Selectable> seen = new HashSet<Selectable>();

        for (int i = 0; i < found.Length; i++)
        {
            Selectable selectable = found[i];
            if (selectable == null || !seen.Add(selectable))
                continue;

            if (!IsUsable(selectable, root))
                continue;

            result.Add(selectable);
        }

        return result;
    }

    private void CollectExternalSelectables(HashSet<Selectable> seen, List<Selectable> result)
    {
        if (externalNavigationRoots == null)
            return;

        for (int i = 0; i < externalNavigationRoots.Count; i++)
        {
            Transform externalRoot = externalNavigationRoots[i];
            if (externalRoot == null)
                continue;

            List<Selectable> externalSelectables = CollectSelectables(externalRoot);
            for (int j = 0; j < externalSelectables.Count; j++)
            {
                Selectable external = externalSelectables[j];
                if (external != null && seen.Add(external))
                    result.Add(external);
            }
        }
    }

    private bool IsUsable(Selectable selectable, Transform root)
    {
        if (selectable == null)
            return false;

        if (!includeNestedSelectables &&
            selectable.transform != root &&
            selectable.transform.parent != root)
        {
            return false;
        }

        // If a nested Selectable sits under another Selectable (e.g. a decorative child
        // button inside a card), prefer the topmost one so it is not mapped twice.
        if (includeNestedSelectables && selectable.transform != root && HasSelectableAncestor(selectable, root))
            return false;

        if (!includeInactive && !selectable.gameObject.activeInHierarchy)
            return false;

        if (!selectable.enabled)
            return false;

        if (!includeInactive && !selectable.isActiveAndEnabled)
            return false;

        if (onlyInteractable && !selectable.IsInteractable())
            return false;

        return true;
    }

    private static bool HasSelectableAncestor(Selectable selectable, Transform root)
    {
        Transform current = selectable.transform.parent;
        while (current != null)
        {
            Selectable ancestor = current.GetComponent<Selectable>();
            if (ancestor != null &&
                ancestor != selectable &&
                ancestor.enabled &&
                ancestor.gameObject.activeInHierarchy)
            {
                return true;
            }

            if (current == root)
                break;

            current = current.parent;
        }

        return false;
    }

    private Selectable FindBestCandidate(
        Selectable source,
        Vector2 sourcePosition,
        Vector2 direction,
        List<Selectable> selectables,
        Dictionary<Selectable, Vector2> screenPositions)
    {
        Selectable best = null;
        float bestScore = float.PositiveInfinity;
        Vector2 perpendicularDirection = new Vector2(-direction.y, direction.x);

        for (int i = 0; i < selectables.Count; i++)
        {
            Selectable candidate = selectables[i];
            if (candidate == null || candidate == source)
                continue;

            Vector2 offset = screenPositions[candidate] - sourcePosition;
            float distance = offset.magnitude;
            if (distance <= 0.01f)
                continue;

            float projection = Vector2.Dot(offset, direction);
            if (projection <= 0f)
                continue;

            float directionDot = projection / distance;
            if (directionDot < minDirectionDot)
                continue;

            float perpendicularOffset = Mathf.Abs(Vector2.Dot(offset, perpendicularDirection));
            float score = projection + perpendicularOffset * lateralPenalty;

            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private static Vector2 GetScreenPosition(Selectable selectable, Camera fallbackCamera)
    {
        RectTransform rect = selectable.transform as RectTransform;
        Vector3 worldPoint = rect != null
            ? rect.TransformPoint(rect.rect.center)
            : selectable.transform.position;

        Camera camera = ResolveCamera(selectable, fallbackCamera);
        return RectTransformUtility.WorldToScreenPoint(camera, worldPoint);
    }

    private static Camera ResolveCamera(Selectable selectable, Camera fallbackCamera)
    {
        Canvas canvas = selectable.GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            Canvas rootCanvas = canvas.rootCanvas;
            if (rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                return null;

            if (rootCanvas.worldCamera != null)
                return rootCanvas.worldCamera;

            if (canvas.worldCamera != null)
                return canvas.worldCamera;
        }

        if (fallbackCamera != null)
            return fallbackCamera;

        return Camera.main;
    }

    private static void ApplyNavigation(Selectable selectable, Navigation navigation, bool editorUndo)
    {
        if (IsSameNavigation(selectable.navigation, navigation))
            return;

#if UNITY_EDITOR
        if (editorUndo)
        {
            Undo.RecordObject(selectable, "Auto Assign Navigation");
            selectable.navigation = navigation;
            EditorUtility.SetDirty(selectable);

            if (PrefabUtility.IsPartOfPrefabInstance(selectable))
                PrefabUtility.RecordPrefabInstancePropertyModifications(selectable);

            return;
        }
#endif

        selectable.navigation = navigation;
    }

    private static bool IsSameNavigation(Navigation a, Navigation b)
    {
        return a.mode == b.mode &&
               a.wrapAround == b.wrapAround &&
               a.selectOnUp == b.selectOnUp &&
               a.selectOnDown == b.selectOnDown &&
               a.selectOnLeft == b.selectOnLeft &&
               a.selectOnRight == b.selectOnRight;
    }
}
