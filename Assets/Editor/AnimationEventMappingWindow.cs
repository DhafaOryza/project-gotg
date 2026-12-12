using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor window untuk melihat dan mengubah Animation Event pada semua Animation Clip
/// yang dipakai oleh sebuah <see cref="Animator"/>.
///
/// Alur pemakaian:
/// 1. Isi field "Animator" dengan Animator dari Hierarchy atau prefab.
/// 2. Window menampilkan semua Animation Clip dari Runtime Animator Controller.
/// 3. Klik salah satu clip (mis. Idle) untuk melihat seluruh Animation Event-nya,
///    lengkap dengan waktu (detik) dan frame.
/// 4. Function tiap event bisa diganti lewat text field atau tombol dropdown
///    yang berisi method valid pada GameObject Animator tersebut.
///
/// Perubahan langsung ditulis ke asset clip (mendukung Undo) dan bisa disimpan
/// sekaligus lewat tombol "Save All".
/// </summary>
public class AnimationEventMappingWindow : EditorWindow
{
    private enum EventParameterType
    {
        None,
        Float,
        Int,
        String,
        Object,
    }

    private const float LeftPanelWidth = 280f;
    private const float TimeColumnWidth = 62f;
    private const float FrameColumnWidth = 54f;
    private const float FunctionMenuWidth = 22f;
    private const float ParameterTypeWidth = 66f;
    private const float ParameterValueWidth = 132f;
    private const float RemoveButtonWidth = 24f;
    private const float DefaultFrameRate = 30f;

    private static readonly HashSet<Type> StopBaseTypes = new HashSet<Type>
    {
        typeof(MonoBehaviour),
        typeof(Behaviour),
        typeof(Component),
        typeof(UnityEngine.Object),
    };

    [SerializeField] private Animator animator;
    [SerializeField] private AnimationClip selectedClip;
    [SerializeField] private string searchText = string.Empty;
    [SerializeField] private bool onlyClipsWithEvents;
    [SerializeField] private bool showClipPath = true;

    private readonly List<AnimationClip> clips = new List<AnimationClip>();
    private readonly List<AnimationClip> filteredClips = new List<AnimationClip>();
    private readonly Dictionary<AnimationClip, int> eventCounts = new Dictionary<AnimationClip, int>();
    private readonly List<AnimationEvent> events = new List<AnimationEvent>();
    private readonly Dictionary<AnimationEvent, EventParameterType> parameterTypes =
        new Dictionary<AnimationEvent, EventParameterType>();
    private readonly List<FunctionEntry> functionEntries = new List<FunctionEntry>();

    private RuntimeAnimatorController cachedController;
    private Vector2 clipScroll;
    private Vector2 eventScroll;

    private GUIStyle clipTitleStyle;
    private GUIStyle sectionHeaderStyle;
    private GUIStyle clipButtonStyle;
    private GUIStyle selectedClipButtonStyle;
    private GUIStyle columnHeaderStyle;
    private bool stylesReady;

    private struct FunctionEntry
    {
        public string Name;
        public string DisplayName;
        public string Tooltip;
        public EventParameterType ParameterType;
    }

    [MenuItem("Tools/Animation Event Mapping")]
    public static void ShowWindow()
    {
        AnimationEventMappingWindow window = GetWindow<AnimationEventMappingWindow>();
        window.titleContent = new GUIContent("Animation Event Mapping");
        window.minSize = new Vector2(900f, 540f);
        window.Show();
    }

    private void OnEnable()
    {
        Undo.undoRedoPerformed -= HandleUndoRedo;
        Undo.undoRedoPerformed += HandleUndoRedo;

        RefreshClipList(reloadEvents: true);
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= HandleUndoRedo;
    }

    private void OnFocus()
    {
        // Sinkronkan ulang kalau clip/controller/event diubah dari window atau asset editor lain.
        RefreshClipList(reloadEvents: true);
    }

    private void OnGUI()
    {
        EnsureStyles();

        if (animator != null && animator.runtimeAnimatorController != cachedController)
            RefreshClipList(reloadEvents: true);

        DrawToolbar();
        DrawAnimatorHeader();

        if (animator == null)
        {
            EditorGUILayout.HelpBox(
                "Isi field Animator di atas. Drag komponen Animator dari Hierarchy (atau prefab) ke field tersebut, " +
                "maka semua Animation Clip dari controller-nya akan tampil di sini.",
                MessageType.Info);
            return;
        }

        if (animator.runtimeAnimatorController == null)
        {
            EditorGUILayout.HelpBox(
                $"Animator \"{animator.name}\" belum memiliki Runtime Animator Controller. " +
                "Assign controller terlebih dahulu pada komponen Animator.",
                MessageType.Warning);
            return;
        }

        EditorGUILayout.Space(2f);

        EditorGUILayout.BeginHorizontal();
        DrawClipListPanel();
        DrawClipDetailPanel();
        EditorGUILayout.EndHorizontal();
    }

    private void EnsureStyles()
    {
        if (stylesReady) return;

        clipTitleStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 14,
            margin = new RectOffset(0, 0, 0, 2),
        };

        sectionHeaderStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 12,
        };

        columnHeaderStyle = new GUIStyle(EditorStyles.miniBoldLabel)
        {
            alignment = TextAnchor.MiddleLeft,
        };

        clipButtonStyle = new GUIStyle(EditorStyles.miniButton)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(8, 6, 2, 2),
            fixedHeight = 24f,
        };

        selectedClipButtonStyle = new GUIStyle(clipButtonStyle);
        selectedClipButtonStyle.normal.textColor = Color.white;
        selectedClipButtonStyle.hover.textColor = Color.white;
        selectedClipButtonStyle.active.textColor = Color.white;

        stylesReady = true;
    }

    // ------------------------------------------------------------------ Toolbar

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        {
            EditorGUILayout.LabelField("Search", EditorStyles.toolbarButton, GUILayout.Width(48f));

            string newSearch = EditorGUILayout.TextField(
                searchText,
                EditorStyles.toolbarSearchField,
                GUILayout.MinWidth(120f));
            if (newSearch != searchText)
            {
                searchText = newSearch;
                RebuildFilteredClips();
                Repaint();
            }

            bool newOnlyWithEvents = GUILayout.Toggle(
                onlyClipsWithEvents,
                new GUIContent("With Events", "Hanya tampilkan clip yang sudah punya Animation Event."),
                EditorStyles.toolbarButton,
                GUILayout.Width(86f));
            if (newOnlyWithEvents != onlyClipsWithEvents)
            {
                onlyClipsWithEvents = newOnlyWithEvents;
                RebuildFilteredClips();
                Repaint();
            }

            showClipPath = GUILayout.Toggle(
                showClipPath,
                new GUIContent("Path", "Tampilkan path asset clip."),
                EditorStyles.toolbarButton,
                GUILayout.Width(44f));

            GUILayout.FlexibleSpace();

            EditorGUILayout.LabelField(
                $"{filteredClips.Count}/{clips.Count} clips",
                EditorStyles.miniLabel,
                GUILayout.Width(86f));

            if (GUILayout.Button(new GUIContent("Refresh", "Muat ulang daftar clip dan event dari controller."),
                    EditorStyles.toolbarButton, GUILayout.Width(60f)))
                RefreshClipList(reloadEvents: true);

            if (GUILayout.Button(new GUIContent("Save All", "Simpan semua perubahan Animation Event ke asset."),
                    EditorStyles.toolbarButton, GUILayout.Width(60f)))
                SaveAll();
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawAnimatorHeader()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        {
            EditorGUILayout.BeginHorizontal();
            {
                EditorGUI.BeginChangeCheck();
                Animator newAnimator = (Animator)EditorGUILayout.ObjectField(
                    new GUIContent("Animator", "Animator yang Animation Clip-nya ingin dilihat / diubah."),
                    animator,
                    typeof(Animator),
                    true,
                    GUILayout.MinWidth(240f));

                if (EditorGUI.EndChangeCheck())
                {
                    animator = newAnimator;
                    selectedClip = null;
                    RefreshClipList(reloadEvents: true);
                }

                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(animator == null))
                {
                    if (GUILayout.Button(new GUIContent("Ping Animator", "Ping Animator di Hierarchy / Project."),
                            EditorStyles.miniButton, GUILayout.Width(100f)))
                        PingObject(animator);
                }
            }
            EditorGUILayout.EndHorizontal();

            if (animator != null)
            {
                RuntimeAnimatorController controller = animator.runtimeAnimatorController;
                EditorGUILayout.BeginHorizontal();
                {
                    EditorGUILayout.LabelField(
                        controller != null
                            ? $"Controller: {controller.name}  •  {clips.Count} Animation Clip"
                            : "Controller: (belum di-assign)",
                        EditorStyles.miniLabel);

                    GUILayout.FlexibleSpace();

                    using (new EditorGUI.DisabledScope(controller == null))
                    {
                        if (GUILayout.Button(new GUIContent("Ping Controller", "Ping Runtime Animator Controller."),
                                EditorStyles.miniButton, GUILayout.Width(110f)))
                            PingObject(controller);
                    }
                }
                EditorGUILayout.EndHorizontal();
            }
        }
        EditorGUILayout.EndVertical();
    }

    // ---------------------------------------------------------------- Clip list

    private void DrawClipListPanel()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(LeftPanelWidth));
        {
            EditorGUILayout.BeginHorizontal();
            {
                EditorGUILayout.LabelField($"Animation Clips ({filteredClips.Count})", sectionHeaderStyle);
                GUILayout.FlexibleSpace();

                if (GUILayout.Button(new GUIContent("↻", "Muat ulang daftar clip."),
                        EditorStyles.miniButton, GUILayout.Width(24f)))
                    RefreshClipList(reloadEvents: true);
            }
            EditorGUILayout.EndHorizontal();

            clipScroll = EditorGUILayout.BeginScrollView(
                clipScroll,
                EditorStyles.helpBox,
                GUILayout.ExpandHeight(true));

            if (filteredClips.Count == 0)
            {
                EditorGUILayout.HelpBox("Tidak ada Animation Clip yang cocok dengan filter.", MessageType.Info);
            }
            else
            {
                foreach (AnimationClip clip in filteredClips)
                    DrawClipListRow(clip);
            }

            EditorGUILayout.EndScrollView();
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawClipListRow(AnimationClip clip)
    {
        bool isSelected = clip == selectedClip;
        int eventCount = GetEventCount(clip);

        string label = (isSelected ? "▶ " : "    ") + clip.name + (eventCount > 0 ? $"  ({eventCount})" : string.Empty);
        string tooltip = $"{clip.name}\n{GetClipSummary(clip, eventCount)}\n{AssetDatabase.GetAssetPath(clip)}";

        Color previousBackground = GUI.backgroundColor;
        if (isSelected)
            GUI.backgroundColor = new Color(0.24f, 0.48f, 0.86f);

        if (GUILayout.Button(new GUIContent(label, tooltip),
                isSelected ? selectedClipButtonStyle : clipButtonStyle,
                GUILayout.Height(24f)))
        {
            SelectClip(clip);
        }

        GUI.backgroundColor = previousBackground;
    }

    // --------------------------------------------------------------- Clip detail

    private void DrawClipDetailPanel()
    {
        EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        {
            if (selectedClip == null)
            {
                EditorGUILayout.HelpBox(
                    "Pilih salah satu Animation Clip di kiri (mis. Idle) untuk melihat dan mengubah Animation Event-nya.",
                    MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            DrawClipHeader();
            DrawClipInfoRow();
            DrawTimeline();

            bool editable = IsEditableClip(selectedClip, out string readOnlyReason);
            if (!editable)
                EditorGUILayout.HelpBox(readOnlyReason, MessageType.Warning);

            EditorGUILayout.Space(4f);
            DrawEventsSection(editable);
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawClipHeader()
    {
        EditorGUILayout.BeginHorizontal();
        {
            EditorGUILayout.LabelField(selectedClip.name, clipTitleStyle);
            GUILayout.FlexibleSpace();

            if (GUILayout.Button(new GUIContent("Open", "Buka clip di Animation window."),
                    EditorStyles.miniButton, GUILayout.Width(54f)))
                AssetDatabase.OpenAsset(selectedClip);

            if (GUILayout.Button(new GUIContent("Ping", "Ping asset clip di Project."),
                    EditorStyles.miniButton, GUILayout.Width(54f)))
                PingObject(selectedClip);

            if (GUILayout.Button(new GUIContent("Save", "Simpan asset clip ini."),
                    EditorStyles.miniButton, GUILayout.Width(54f)))
                SaveAll();
        }
        EditorGUILayout.EndHorizontal();

        if (showClipPath)
        {
            string path = AssetDatabase.GetAssetPath(selectedClip);
            EditorGUILayout.LabelField(
                string.IsNullOrEmpty(path) ? "(clip bukan asset di disk)" : path,
                EditorStyles.miniLabel);
        }
    }

    private void DrawClipInfoRow()
    {
        float frameRate = GetFrameRate(selectedClip);
        int totalFrames = Mathf.Max(0, Mathf.RoundToInt(selectedClip.length * frameRate));

        bool loopTime = false;
        try
        {
            loopTime = AnimationUtility.GetAnimationClipSettings(selectedClip).loopTime;
        }
        catch
        {
            // Abaikan: sebagian clip runtime tidak punya settings yang bisa dibaca.
        }

        EditorGUILayout.BeginHorizontal();
        {
            DrawInfoBlock("Duration", $"{selectedClip.length:0.###} s");
            DrawInfoBlock("Frame Rate", $"{frameRate:0.##} fps");
            DrawInfoBlock("Total Frames", totalFrames.ToString());
            DrawInfoBlock("Loop", loopTime ? "Yes" : "No");
            DrawInfoBlock("Events", events.Count.ToString());
        }
        EditorGUILayout.EndHorizontal();
    }

    private static void DrawInfoBlock(string label, string value)
    {
        EditorGUILayout.BeginVertical(GUILayout.MinWidth(76f), GUILayout.ExpandWidth(true));
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniLabel);
            EditorGUILayout.LabelField(value, EditorStyles.boldLabel);
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawTimeline()
    {
        Rect rect = GUILayoutUtility.GetRect(0f, 26f, GUILayout.ExpandWidth(true));
        rect = EditorGUI.IndentedRect(rect);

        EditorGUI.DrawRect(rect, new Color(0.1f, 0.1f, 0.1f, 0.2f));
        EditorGUI.DrawRect(
            new Rect(rect.x, rect.yMax - 1f, rect.width, 1f),
            new Color(0.5f, 0.5f, 0.5f, 0.55f));

        float length = Mathf.Max(0.0001f, selectedClip.length);

        foreach (AnimationEvent animationEvent in events)
        {
            if (animationEvent == null) continue;

            float normalized = Mathf.Clamp01(animationEvent.time / length);
            float x = rect.x + normalized * rect.width;

            EditorGUI.DrawRect(
                new Rect(x - 1.5f, rect.y + 3f, 3f, rect.height - 7f),
                new Color(1f, 0.56f, 0.15f));
        }

        GUI.Label(new Rect(rect.x + 4f, rect.y, 70f, rect.height), "0s", EditorStyles.miniLabel);
        GUI.Label(
            new Rect(rect.xMax - 74f, rect.y, 70f, rect.height),
            $"{selectedClip.length:0.##}s",
            EditorStyles.miniLabel);
    }

    private void DrawEventsSection(bool editable)
    {
        EditorGUILayout.BeginHorizontal();
        {
            EditorGUILayout.LabelField($"Animation Events ({events.Count})", sectionHeaderStyle);
            GUILayout.FlexibleSpace();

            using (new EditorGUI.DisabledScope(!editable))
            {
                if (GUILayout.Button(new GUIContent("+ Add Event", "Tambah Animation Event baru di detik 0."),
                        EditorStyles.miniButton, GUILayout.Width(92f)))
                    AddEvent();

                if (GUILayout.Button(new GUIContent("Reload", "Muat ulang event dari asset clip."),
                        EditorStyles.miniButton, GUILayout.Width(62f)))
                    ReloadEvents();
            }
        }
        EditorGUILayout.EndHorizontal();

        if (events.Count == 0)
        {
            EditorGUILayout.HelpBox(
                editable
                    ? "Clip ini belum memiliki Animation Event. Klik \"+ Add Event\" untuk membuat event pertama."
                    : "Clip ini belum memiliki Animation Event.",
                MessageType.Info);
            return;
        }

        DrawEventHeader();

        eventScroll = EditorGUILayout.BeginScrollView(
            eventScroll,
            EditorStyles.helpBox,
            GUILayout.ExpandHeight(true));

        List<AnimationEvent> orderedEvents = events
            .Where(animationEvent => animationEvent != null)
            .OrderBy(animationEvent => animationEvent.time)
            .ThenBy(animationEvent => animationEvent.functionName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (int i = 0; i < orderedEvents.Count; i++)
            DrawEventRow(orderedEvents[i], i, editable);

        EditorGUILayout.EndScrollView();
    }

    private void DrawEventHeader()
    {
        EditorGUILayout.BeginHorizontal();
        {
            GUILayout.Label(new GUIContent("#", "Urutan event berdasarkan waktu."),
                columnHeaderStyle, GUILayout.Width(24f));
            GUILayout.Label(new GUIContent("Time (s)", "Waktu event dalam detik."),
                columnHeaderStyle, GUILayout.Width(TimeColumnWidth));
            GUILayout.Label(new GUIContent("Frame", "Frame event (0-based) berdasarkan frame rate clip."),
                columnHeaderStyle, GUILayout.Width(FrameColumnWidth));
            GUILayout.Label(new GUIContent("Function", "Method yang dipanggil event ini."),
                columnHeaderStyle, GUILayout.MinWidth(100f), GUILayout.ExpandWidth(true));
            GUILayout.Space(FunctionMenuWidth + 4f);
            GUILayout.Label(new GUIContent("Parameter", "Parameter yang dikirim ke function."),
                columnHeaderStyle, GUILayout.Width(ParameterTypeWidth + ParameterValueWidth + 4f));
            GUILayout.Space(RemoveButtonWidth + 4f);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawEventRow(AnimationEvent animationEvent, int index, bool editable)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        {
            EditorGUILayout.BeginHorizontal();
            {
                GUILayout.Label((index + 1).ToString(), EditorStyles.miniLabel, GUILayout.Width(24f));

                // Time (detik)
                using (new EditorGUI.DisabledScope(!editable))
                {
                    EditorGUI.BeginChangeCheck();
                    float newTime = EditorGUILayout.DelayedFloatField(
                        animationEvent.time,
                        GUILayout.Width(TimeColumnWidth - 4f));
                    if (EditorGUI.EndChangeCheck())
                    {
                        animationEvent.time = Mathf.Clamp(
                            newTime,
                            0f,
                            Mathf.Max(0f, selectedClip.length));
                        ApplyEvents("Edit Animation Event Time");
                    }
                }

                // Frame
                using (new EditorGUI.DisabledScope(!editable))
                {
                    int currentFrame = TimeToFrame(animationEvent.time, selectedClip);

                    EditorGUI.BeginChangeCheck();
                    int newFrame = EditorGUILayout.DelayedIntField(
                        currentFrame,
                        GUILayout.Width(FrameColumnWidth - 6f));
                    if (EditorGUI.EndChangeCheck())
                    {
                        animationEvent.time = FrameToTime(newFrame, selectedClip);
                        ApplyEvents("Edit Animation Event Frame");
                    }
                }

                // Function name
                using (new EditorGUI.DisabledScope(!editable))
                {
                    EditorGUI.BeginChangeCheck();
                    string newFunctionName = EditorGUILayout.DelayedTextField(
                        animationEvent.functionName,
                        GUILayout.MinWidth(100f),
                        GUILayout.ExpandWidth(true));
                    if (EditorGUI.EndChangeCheck())
                    {
                        animationEvent.functionName = string.IsNullOrWhiteSpace(newFunctionName)
                            ? string.Empty
                            : newFunctionName.Trim();
                        ApplyEvents("Edit Animation Event Function");
                    }
                }

                using (new EditorGUI.DisabledScope(!editable))
                {
                    if (GUILayout.Button(
                            new GUIContent("▾", "Pilih function dari komponen pada GameObject Animator."),
                            EditorStyles.miniButton,
                            GUILayout.Width(FunctionMenuWidth)))
                        ShowFunctionMenu(animationEvent);
                }

                // Parameter type + value
                EventParameterType parameterType = GetParameterType(animationEvent);

                using (new EditorGUI.DisabledScope(!editable))
                {
                    EditorGUI.BeginChangeCheck();
                    EventParameterType newParameterType = (EventParameterType)EditorGUILayout.EnumPopup(
                        parameterType,
                        GUILayout.Width(ParameterTypeWidth));
                    if (EditorGUI.EndChangeCheck())
                    {
                        SetParameterType(animationEvent, newParameterType);
                        parameterType = newParameterType;
                        ApplyEvents("Edit Animation Event Parameter Type");
                    }

                    DrawParameterValue(animationEvent, parameterType);
                }

                using (new EditorGUI.DisabledScope(!editable))
                {
                    if (GUILayout.Button(new GUIContent("✕", "Hapus Animation Event ini."),
                            EditorStyles.miniButton, GUILayout.Width(RemoveButtonWidth)))
                    {
                        events.Remove(animationEvent);
                        parameterTypes.Remove(animationEvent);
                        ApplyEvents("Remove Animation Event");
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            if (string.IsNullOrWhiteSpace(animationEvent.functionName))
            {
                EditorGUILayout.HelpBox(
                    "Function name masih kosong. Unity akan mengabaikan event ini saat animation berjalan.",
                    MessageType.Warning);
            }
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawParameterValue(AnimationEvent animationEvent, EventParameterType parameterType)
    {
        switch (parameterType)
        {
            case EventParameterType.None:
                GUILayout.Space(ParameterValueWidth);
                break;

            case EventParameterType.Float:
                EditorGUI.BeginChangeCheck();
                float newFloat = EditorGUILayout.DelayedFloatField(
                    animationEvent.floatParameter,
                    GUILayout.Width(ParameterValueWidth));
                if (EditorGUI.EndChangeCheck())
                {
                    animationEvent.floatParameter = newFloat;
                    ApplyEvents("Edit Animation Event Float Parameter");
                }
                break;

            case EventParameterType.Int:
                EditorGUI.BeginChangeCheck();
                int newInt = EditorGUILayout.DelayedIntField(
                    animationEvent.intParameter,
                    GUILayout.Width(ParameterValueWidth));
                if (EditorGUI.EndChangeCheck())
                {
                    animationEvent.intParameter = newInt;
                    ApplyEvents("Edit Animation Event Int Parameter");
                }
                break;

            case EventParameterType.String:
                EditorGUI.BeginChangeCheck();
                string newString = EditorGUILayout.DelayedTextField(
                    animationEvent.stringParameter,
                    GUILayout.Width(ParameterValueWidth));
                if (EditorGUI.EndChangeCheck())
                {
                    animationEvent.stringParameter = newString ?? string.Empty;
                    ApplyEvents("Edit Animation Event String Parameter");
                }
                break;

            case EventParameterType.Object:
                EditorGUI.BeginChangeCheck();
                UnityEngine.Object newObject = EditorGUILayout.ObjectField(
                    animationEvent.objectReferenceParameter,
                    typeof(UnityEngine.Object),
                    false,
                    GUILayout.Width(ParameterValueWidth));
                if (EditorGUI.EndChangeCheck())
                {
                    animationEvent.objectReferenceParameter = newObject;
                    ApplyEvents("Edit Animation Event Object Parameter");
                }
                break;
        }
    }

    // ------------------------------------------------------------- Function menu

    private void ShowFunctionMenu(AnimationEvent target)
    {
        if (target == null) return;
        if (!IsEditableClip(selectedClip, out _)) return;

        RebuildFunctionEntries();

        GenericMenu menu = new GenericMenu();

        if (functionEntries.Count == 0)
        {
            menu.AddDisabledItem(new GUIContent(
                "Tidak ada method valid pada GameObject Animator. Ketik function name secara manual."));
        }
        else
        {
            menu.AddDisabledItem(new GUIContent("Pilih function (dipanggil pada GameObject Animator):"));

            foreach (FunctionEntry entry in functionEntries)
            {
                FunctionEntry capturedEntry = entry;

                menu.AddItem(
                    new GUIContent(capturedEntry.DisplayName, capturedEntry.Tooltip),
                    target.functionName == capturedEntry.Name,
                    () =>
                    {
                        if (target == null) return;

                        target.functionName = capturedEntry.Name;
                        SetParameterType(target, capturedEntry.ParameterType);
                        ApplyEvents("Assign Animation Event Function");
                        Repaint();
                    });
            }
        }

        menu.ShowAsContext();
    }

    private void RebuildFunctionEntries()
    {
        functionEntries.Clear();

        if (animator == null) return;

        HashSet<string> seenSignatures = new HashSet<string>(StringComparer.Ordinal);

        foreach (MonoBehaviour behaviour in animator.gameObject.GetComponents<MonoBehaviour>())
        {
            if (behaviour == null) continue;

            Type behaviourType = behaviour.GetType();

            for (Type type = behaviourType; type != null && !StopBaseTypes.Contains(type); type = type.BaseType)
            {
                MethodInfo[] methods;

                try
                {
                    methods = type.GetMethods(
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic |
                        BindingFlags.DeclaredOnly);
                }
                catch
                {
                    continue;
                }

                foreach (MethodInfo method in methods)
                {
                    if (method == null) continue;
                    if (method.IsSpecialName || method.IsGenericMethodDefinition) continue;
                    if (method.ReturnType != typeof(void)) continue;
                    if (method.Name.StartsWith("get_", StringComparison.Ordinal) ||
                        method.Name.StartsWith("set_", StringComparison.Ordinal))
                        continue;

                    ParameterInfo[] parameters = method.GetParameters();
                    if (parameters.Length > 1) continue;
                    if (parameters.Length == 1 && !IsSupportedEventParameter(parameters[0].ParameterType))
                        continue;

                    string signature = behaviourType.FullName + "|" + method.Name + "|" + parameters.Length;
                    if (!seenSignatures.Add(signature)) continue;

                    EventParameterType parameterType = EventParameterType.None;
                    string parameterLabel = "()";

                    if (parameters.Length == 1)
                    {
                        Type parameterTypeInfo = parameters[0].ParameterType;
                        parameterType = GetEventParameterType(parameterTypeInfo);
                        parameterLabel = "(" + GetFriendlyTypeName(parameterTypeInfo) + ")";
                    }

                    functionEntries.Add(new FunctionEntry
                    {
                        Name = method.Name,
                        DisplayName = $"{behaviourType.Name}/{method.Name}{parameterLabel}",
                        Tooltip = $"{behaviourType.Name}.{method.Name} pada GameObject \"{animator.gameObject.name}\"",
                        ParameterType = parameterType,
                    });
                }
            }
        }

        functionEntries.Sort((left, right) =>
            string.Compare(left.DisplayName, right.DisplayName, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsSupportedEventParameter(Type type)
    {
        if (type == null) return false;

        return type == typeof(float) ||
               type == typeof(int) ||
               type == typeof(string) ||
               type.IsEnum ||
               typeof(UnityEngine.Object).IsAssignableFrom(type);
    }

    private static EventParameterType GetEventParameterType(Type type)
    {
        if (type == typeof(float)) return EventParameterType.Float;
        if (type == typeof(int) || type.IsEnum) return EventParameterType.Int;
        if (type == typeof(string)) return EventParameterType.String;
        if (typeof(UnityEngine.Object).IsAssignableFrom(type)) return EventParameterType.Object;
        return EventParameterType.None;
    }

    private static string GetFriendlyTypeName(Type type)
    {
        if (type == null) return "?";
        if (type == typeof(float)) return "float";
        if (type == typeof(int)) return "int";
        if (type == typeof(string)) return "string";
        return type.Name;
    }

    // ------------------------------------------------------------- Event editing

    private void SelectClip(AnimationClip clip)
    {
        if (clip == null || clip == selectedClip) return;

        selectedClip = clip;
        eventScroll = Vector2.zero;
        ReloadEvents();
        Repaint();
    }

    private void ReloadEvents()
    {
        events.Clear();
        parameterTypes.Clear();

        if (selectedClip != null)
        {
            AnimationEvent[] clipEvents = AnimationUtility.GetAnimationEvents(selectedClip);

            if (clipEvents != null)
                events.AddRange(clipEvents.Where(animationEvent => animationEvent != null));

            eventCounts[selectedClip] = events.Count;
        }

        Repaint();
    }

    private void AddEvent()
    {
        if (!IsEditableClip(selectedClip, out _)) return;

        AnimationEvent animationEvent = new AnimationEvent
        {
            time = 0f,
            functionName = string.Empty,
            messageOptions = SendMessageOptions.DontRequireReceiver,
        };

        events.Add(animationEvent);
        parameterTypes[animationEvent] = EventParameterType.None;
        ApplyEvents("Add Animation Event");

        eventScroll.y = float.MaxValue;
    }

    private void ApplyEvents(string undoLabel)
    {
        if (selectedClip == null) return;
        if (!IsEditableClip(selectedClip, out _)) return;

        Undo.RegisterCompleteObjectUndo(selectedClip, undoLabel);

        AnimationEvent[] payload = events
            .Where(animationEvent => animationEvent != null)
            .OrderBy(animationEvent => animationEvent.time)
            .ToArray();

        AnimationUtility.SetAnimationEvents(selectedClip, payload);

        EditorUtility.SetDirty(selectedClip);
        eventCounts[selectedClip] = payload.Length;
        RebuildFilteredClips();
        Repaint();
    }

    private EventParameterType GetParameterType(AnimationEvent animationEvent)
    {
        if (animationEvent == null) return EventParameterType.None;

        if (parameterTypes.TryGetValue(animationEvent, out EventParameterType cachedType))
            return cachedType;

        EventParameterType inferredType = InferParameterType(animationEvent);
        parameterTypes[animationEvent] = inferredType;
        return inferredType;
    }

    private static EventParameterType InferParameterType(AnimationEvent animationEvent)
    {
        if (!string.IsNullOrEmpty(animationEvent.stringParameter)) return EventParameterType.String;
        if (animationEvent.objectReferenceParameter != null) return EventParameterType.Object;
        if (animationEvent.intParameter != 0) return EventParameterType.Int;
        if (!Mathf.Approximately(animationEvent.floatParameter, 0f)) return EventParameterType.Float;
        return EventParameterType.None;
    }

    private void SetParameterType(AnimationEvent animationEvent, EventParameterType parameterType)
    {
        if (animationEvent == null) return;

        if (parameterType != EventParameterType.Float) animationEvent.floatParameter = 0f;
        if (parameterType != EventParameterType.Int) animationEvent.intParameter = 0;
        if (parameterType != EventParameterType.String) animationEvent.stringParameter = string.Empty;
        if (parameterType != EventParameterType.Object) animationEvent.objectReferenceParameter = null;

        parameterTypes[animationEvent] = parameterType;
    }

    private void HandleUndoRedo()
    {
        ReloadEvents();
        RefreshEventCounts();
        RebuildFunctionEntries();
        Repaint();
    }

    // ---------------------------------------------------------------- Refresh

    private void RefreshClipList(bool reloadEvents)
    {
        cachedController = animator != null ? animator.runtimeAnimatorController : null;

        clips.Clear();
        eventCounts.Clear();

        if (cachedController != null)
        {
            AnimationClip[] controllerClips = cachedController.animationClips;

            if (controllerClips != null)
            {
                foreach (AnimationClip clip in controllerClips)
                {
                    if (clip == null || clips.Contains(clip)) continue;

                    clips.Add(clip);
                    eventCounts[clip] = CountEvents(clip);
                }
            }
        }

        clips.Sort(CompareClips);
        RebuildFilteredClips();

        if (selectedClip != null && !clips.Contains(selectedClip))
        {
            selectedClip = null;
            reloadEvents = true;
        }

        if (selectedClip == null && filteredClips.Count > 0)
        {
            selectedClip = filteredClips[0];
            reloadEvents = true;
        }

        if (reloadEvents)
            ReloadEvents();

        RebuildFunctionEntries();
        Repaint();
    }

    private void RefreshEventCounts()
    {
        List<AnimationClip> allClips = clips.ToList();

        eventCounts.Clear();

        foreach (AnimationClip clip in allClips)
        {
            if (clip == null) continue;
            eventCounts[clip] = CountEvents(clip);
        }

        if (selectedClip != null)
            eventCounts[selectedClip] = events.Count;
    }

    private void RebuildFilteredClips()
    {
        filteredClips.Clear();

        foreach (AnimationClip clip in clips)
        {
            if (clip == null) continue;
            if (onlyClipsWithEvents && GetEventCount(clip) <= 0) continue;

            if (!string.IsNullOrWhiteSpace(searchText))
            {
                bool matches = (clip.name ?? string.Empty)
                    .IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0;

                if (!matches)
                {
                    string path = AssetDatabase.GetAssetPath(clip);
                    matches = !string.IsNullOrEmpty(path) &&
                              path.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0;
                }

                if (!matches) continue;
            }

            filteredClips.Add(clip);
        }
    }

    private void SaveAll()
    {
        AssetDatabase.SaveAssets();
        Debug.Log("[AnimationEventMappingWindow] Semua perubahan Animation Event disimpan.");
        ShowNotification(new GUIContent("Animation events saved"));
    }

    // ----------------------------------------------------------------- Helpers

    private static int CompareClips(AnimationClip left, AnimationClip right)
    {
        int nameComparison = string.Compare(
            left != null ? left.name : string.Empty,
            right != null ? right.name : string.Empty,
            StringComparison.OrdinalIgnoreCase);

        if (nameComparison != 0) return nameComparison;

        return string.Compare(
            AssetDatabase.GetAssetPath(left),
            AssetDatabase.GetAssetPath(right),
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsEditableClip(AnimationClip clip, out string reason)
    {
        reason = string.Empty;

        if (clip == null)
        {
            reason = "Belum ada Animation Clip yang dipilih.";
            return false;
        }

        string path = AssetDatabase.GetAssetPath(clip);

        if (string.IsNullOrEmpty(path))
        {
            reason = "Clip ini bukan asset di disk (runtime-generated), sehingga Animation Event tidak bisa diedit.";
            return false;
        }

        if (path.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
        {
            reason =
                "Clip berada di dalam package yang immutable, sehingga Animation Event-nya tidak bisa diubah dari project ini. " +
                "Copy clip tersebut ke folder Assets terlebih dahulu.";
            return false;
        }

        // Clip bisa berupa .anim biasa, atau sub-asset AnimationClip di dalam asset lain
        // (mis. controller hasil bake). Semua itu tetap editable selama bukan hasil model importer.
        if (AssetImporter.GetAtPath(path) is ModelImporter)
        {
            reason =
                $"Clip ini berasal dari model importer ({System.IO.Path.GetExtension(path)}), sehingga event-nya read-only di window ini. " +
                "Untuk mengubah event pada clip model, buka Model Import Settings > Animations > Events.";
            return false;
        }

        return true;
    }

    private int GetEventCount(AnimationClip clip)
    {
        if (clip == null) return 0;

        return eventCounts.TryGetValue(clip, out int count) ? count : 0;
    }

    private static int CountEvents(AnimationClip clip)
    {
        if (clip == null) return 0;

        AnimationEvent[] clipEvents = AnimationUtility.GetAnimationEvents(clip);
        return clipEvents != null ? clipEvents.Length : 0;
    }

    private static float GetFrameRate(AnimationClip clip)
    {
        if (clip == null || clip.frameRate <= 0.001f) return DefaultFrameRate;
        return clip.frameRate;
    }

    private static int TimeToFrame(float time, AnimationClip clip)
    {
        return Mathf.RoundToInt(time * GetFrameRate(clip));
    }

    private static float FrameToTime(int frame, AnimationClip clip)
    {
        float frameRate = GetFrameRate(clip);
        float time = frame / frameRate;

        if (clip == null) return Mathf.Max(0f, time);
        return Mathf.Clamp(time, 0f, Mathf.Max(0f, clip.length));
    }

    private static string GetClipSummary(AnimationClip clip, int eventCount)
    {
        if (clip == null) return string.Empty;

        float frameRate = GetFrameRate(clip);
        int totalFrames = Mathf.Max(0, Mathf.RoundToInt(clip.length * frameRate));

        return $"{clip.length:0.###} s  •  {totalFrames} frames  •  {frameRate:0.##} fps  •  {eventCount} events";
    }

    private static void PingObject(UnityEngine.Object target)
    {
        if (target == null) return;

        Selection.activeObject = target;
        EditorGUIUtility.PingObject(target);
    }
}
