using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

public class KeyMappingWindow : EditorWindow
{
    private const string KeyboardSpriteFolder = "Assets/04_Arts/UI/Key Mapping/keyboard";
    private const string ControllerSpriteFolder = "Assets/04_Arts/UI/Key Mapping/controller";
    private const float StickListenThreshold = 0.5f;

    private enum InputDeviceType
    {
        Keyboard,
        Controller
    }

    private static readonly Dictionary<KeyCode, string> SpriteNameByKey = new Dictionary<KeyCode, string>
    {
        { KeyCode.Backspace, "keyboard_backspace" },
        { KeyCode.Tab, "keyboard_tab" },
        { KeyCode.Return, "keyboard_enter" },
        { KeyCode.KeypadEnter, "keyboard_numpad_enter" },
        { KeyCode.Pause, "keyboard_pause" },
        { KeyCode.Escape, "keyboard_escape" },
        { KeyCode.Space, "keyboard_space" },
        { KeyCode.Exclaim, "keyboard_exclamation" },
        { KeyCode.DoubleQuote, "keyboard_quote" },
        { KeyCode.Hash, "keyboard_3" },
        { KeyCode.Dollar, "keyboard_4" },
        { KeyCode.Ampersand, "keyboard_7" },
        { KeyCode.Quote, "keyboard_apostrophe" },
        { KeyCode.LeftParen, "keyboard_9" },
        { KeyCode.RightParen, "keyboard_0" },
        { KeyCode.Asterisk, "keyboard_asterisk" },
        { KeyCode.Plus, "keyboard_plus" },
        { KeyCode.Comma, "keyboard_comma" },
        { KeyCode.Minus, "keyboard_minus" },
        { KeyCode.Period, "keyboard_period" },
        { KeyCode.Slash, "keyboard_slash_forward" },
        { KeyCode.Colon, "keyboard_colon" },
        { KeyCode.Semicolon, "keyboard_semicolon" },
        { KeyCode.Less, "keyboard_bracket_less" },
        { KeyCode.Equals, "keyboard_equals" },
        { KeyCode.Greater, "keyboard_bracket_greater" },
        { KeyCode.Question, "keyboard_question" },
        { KeyCode.At, "keyboard_2" },
        { KeyCode.LeftBracket, "keyboard_bracket_open" },
        { KeyCode.Backslash, "keyboard_slash_back" },
        { KeyCode.RightBracket, "keyboard_bracket_close" },
        { KeyCode.Caret, "keyboard_caret" },
        { KeyCode.Underscore, "keyboard_underscore" },
        { KeyCode.BackQuote, "keyboard_tilde" },
        { KeyCode.Delete, "keyboard_delete" },
        { KeyCode.Insert, "keyboard_insert" },
        { KeyCode.Home, "keyboard_home" },
        { KeyCode.End, "keyboard_end" },
        { KeyCode.PageUp, "keyboard_page_up" },
        { KeyCode.PageDown, "keyboard_page_down" },
        { KeyCode.LeftArrow, "keyboard_arrow_left" },
        { KeyCode.RightArrow, "keyboard_arrow_right" },
        { KeyCode.UpArrow, "keyboard_arrow_up" },
        { KeyCode.DownArrow, "keyboard_arrow_down" },
        { KeyCode.Numlock, "keyboard_numlock" },
        { KeyCode.CapsLock, "keyboard_capslock" },
        { KeyCode.ScrollLock, "keyboard_scroll_lock" },
        { KeyCode.Print, "keyboard_printscreen" },
        { KeyCode.RightShift, "keyboard_shift" },
        { KeyCode.LeftShift, "keyboard_shift" },
        { KeyCode.RightControl, "keyboard_ctrl" },
        { KeyCode.LeftControl, "keyboard_ctrl" },
        { KeyCode.RightAlt, "keyboard_alt" },
        { KeyCode.LeftAlt, "keyboard_alt" },
        { KeyCode.LeftCommand, "keyboard_command" },
        { KeyCode.RightCommand, "keyboard_command" },
        { KeyCode.LeftWindows, "keyboard_win" },
        { KeyCode.RightWindows, "keyboard_win" },
        { KeyCode.Mouse0, "mouse_left" },
        { KeyCode.Mouse1, "mouse_right" },
        { KeyCode.Mouse2, "mouse" },
        { KeyCode.Mouse3, "mouse_side_forward" },
        { KeyCode.Mouse4, "mouse_side_back" },
    };

    private readonly Dictionary<string, Sprite> spritesByName = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
    private KeyMappingSO mappingAsset;
    private SerializedObject serializedMapping;
    [SerializeField] private InputDeviceType inputDeviceType;
    private InputAction controllerCaptureAction;
    private InputActionRebindingExtensions.RebindingOperation controllerRebindOperation;
    private bool isListening;
    private int listeningIndex = -1;
    private string listenStatus = "Pilih KeyMappingSO, lalu tambah mapping atau tekan Listen.";
    private Vector2 scrollPosition;

    [MenuItem("Tools/Input/Key Mapping")]
    public static void ShowWindow()
    {
        KeyMappingWindow window = GetWindow<KeyMappingWindow>("Key Mapping");
        window.minSize = new Vector2(620f, 380f);
        window.Show();
    }

    private void OnEnable()
    {
        LoadSprites();
    }

    private void OnDisable()
    {
        StopListening();
    }

    private void OnGUI()
    {
        DrawToolbar();

        if (mappingAsset == null)
        {
            EditorGUILayout.HelpBox("Pilih asset KeyMappingSO untuk mulai mengatur key dan sprite.", MessageType.Info);
            HandleListeningEvent();
            return;
        }

        if (serializedMapping == null || serializedMapping.targetObject != mappingAsset)
            serializedMapping = new SerializedObject(mappingAsset);

        serializedMapping.Update();
        SerializedProperty mappings = serializedMapping.FindProperty("keyMappings");
        if (mappings == null)
        {
            EditorGUILayout.HelpBox("Field 'keyMappings' tidak ditemukan di KeyMappingSO.", MessageType.Error);
            HandleListeningEvent();
            return;
        }

        DrawMappingList(mappings);
        serializedMapping.ApplyModifiedProperties();
        HandleListeningEvent();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        using (new EditorGUI.DisabledScope(isListening))
        {
            inputDeviceType = (InputDeviceType)EditorGUILayout.EnumPopup(
                inputDeviceType, EditorStyles.toolbarPopup, GUILayout.Width(110f));
        }

        EditorGUI.BeginChangeCheck();
        mappingAsset = (KeyMappingSO)EditorGUILayout.ObjectField(
            mappingAsset, typeof(KeyMappingSO), false, GUILayout.MinWidth(220f));
        if (EditorGUI.EndChangeCheck())
            serializedMapping = mappingAsset != null ? new SerializedObject(mappingAsset) : null;

        if (GUILayout.Button("Refresh Sprites", EditorStyles.toolbarButton, GUILayout.Width(100f)))
            LoadSprites();

        using (new EditorGUI.DisabledScope(mappingAsset == null))
        {
            if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(50f)))
            {
                serializedMapping?.ApplyModifiedProperties();
                EditorUtility.SetDirty(mappingAsset);
                AssetDatabase.SaveAssets();
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(listenStatus, EditorStyles.miniLabel);
    }

    private void DrawMappingList(SerializedProperty mappings)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"Mappings ({mappings.arraySize})", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Add Mapping", GUILayout.Width(100f)))
            AddMapping(mappings);
        EditorGUILayout.EndHorizontal();

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        for (int i = 0; i < mappings.arraySize; i++)
        {
            SerializedProperty mapping = mappings.GetArrayElementAtIndex(i);
            SerializedProperty key = mapping.FindPropertyRelative("key");
            SerializedProperty icon = mapping.FindPropertyRelative("keyIcon");
            SerializedProperty controlPath = mapping.FindPropertyRelative("inputControlPath");

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            DrawSpritePreview(icon.objectReferenceValue as Sprite);

            EditorGUILayout.PropertyField(key, GUIContent.none, GUILayout.Width(180f));
            EditorGUILayout.PropertyField(icon, new GUIContent("Key Sprite"), GUILayout.MinWidth(180f));

            if (isListening && listeningIndex == i)
            {
                if (GUILayout.Button("Cancel", GUILayout.Width(65f)))
                    CancelListening();
            }
            else if (GUILayout.Button("Listen", GUILayout.Width(65f)))
            {
                StartListening(i);
            }

            if (GUILayout.Button("Remove", GUILayout.Width(65f)))
            {
                if (isListening && listeningIndex == i)
                    CancelListening();

                mappings.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }

            EditorGUILayout.EndHorizontal();
            if (inputDeviceType == InputDeviceType.Controller && controlPath != null)
                EditorGUILayout.PropertyField(controlPath, new GUIContent("Input Control Path"));

            if (isListening && listeningIndex == i)
            {
                string help = inputDeviceType == InputDeviceType.Controller
                    ? "Tekan tombol atau gerakkan analog kiri/kanan lebih dari setengah. Escape untuk batal."
                    : "Tekan tombol keyboard atau klik tombol mouse. Escape untuk batal.";
                EditorGUILayout.HelpBox(help, MessageType.Info);
            }
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
    }

    private void AddMapping(SerializedProperty mappings)
    {
        int index = mappings.arraySize;
        mappings.InsertArrayElementAtIndex(index);
        SerializedProperty mapping = mappings.GetArrayElementAtIndex(index);
        mapping.FindPropertyRelative("key").intValue = (int)KeyCode.None;
        mapping.FindPropertyRelative("keyIcon").objectReferenceValue = null;
        mapping.FindPropertyRelative("inputControlPath").stringValue = string.Empty;
        serializedMapping.ApplyModifiedProperties();
        serializedMapping.Update();
        EditorUtility.SetDirty(mappingAsset);
    }

    private void StartListening(int index)
    {
        StopListening();
        isListening = true;
        listeningIndex = index;
        listenStatus = inputDeviceType == InputDeviceType.Controller
            ? Gamepad.all.Count > 0
                ? $"Listening for controller mapping {index + 1} — press a controller button."
                : "Menunggu Gamepad terdeteksi oleh Unity Input System..."
            : $"Listening for mapping {index + 1} — press a key or mouse button.";
        GUI.FocusControl(null);
        Focus();
        if (inputDeviceType == InputDeviceType.Controller)
        {
            InputSystem.onAfterUpdate += CheckControllerStickInput;
            StartControllerListening();
        }
        Repaint();
    }

    private void CancelListening()
    {
        StopListening();
        listenStatus = "Listening dibatalkan.";
        Repaint();
    }

    private void StopListening()
    {
        InputSystem.onAfterUpdate -= CheckControllerStickInput;

        if (controllerRebindOperation != null)
        {
            controllerRebindOperation.Dispose();
            controllerRebindOperation = null;
        }

        if (controllerCaptureAction != null)
        {
            controllerCaptureAction.Disable();
            controllerCaptureAction.Dispose();
            controllerCaptureAction = null;
        }

        isListening = false;
        listeningIndex = -1;
    }

    private void StartControllerListening()
    {
        controllerCaptureAction = new InputAction("KeyMappingCapture", InputActionType.Button);
        controllerCaptureAction.AddBinding("<Gamepad>/buttonSouth");
        controllerRebindOperation = controllerCaptureAction
            .PerformInteractiveRebinding(0)
            .WithControlsHavingToMatchPath("<Gamepad>")
            .WithControlsExcluding("<Gamepad>/leftStick")
            .WithControlsExcluding("<Gamepad>/leftStick/*")
            .WithControlsExcluding("<Gamepad>/rightStick")
            .WithControlsExcluding("<Gamepad>/rightStick/*")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f)
            .OnComplete(CompleteControllerListening)
            .OnCancel(_ => CancelListening())
            .Start();
    }

    private void HandleListeningEvent()
    {
        if (!isListening || Event.current == null)
            return;

        Event inputEvent = Event.current;
        if (inputDeviceType == InputDeviceType.Controller)
        {
            return;
        }

        if (inputEvent.type == EventType.KeyDown)
        {
            if (inputEvent.keyCode == KeyCode.Escape)
            {
                CancelListening();
                inputEvent.Use();
                return;
            }

            if (inputEvent.keyCode != KeyCode.None)
            {
                ApplyKey(inputEvent.keyCode);
                inputEvent.Use();
                return;
            }
        }

        if (inputEvent.type == EventType.MouseDown && inputEvent.button >= 0 && inputEvent.button <= 4)
        {
            ApplyKey((KeyCode)((int)KeyCode.Mouse0 + inputEvent.button));
            inputEvent.Use();
        }
    }

    private void CompleteControllerListening(InputActionRebindingExtensions.RebindingOperation operation)
    {
        InputControl selectedControl = operation.selectedControl;
        if (selectedControl == null ||
            !TryGetControllerMapping(selectedControl, out KeyCode keyCode, out string spriteName))
        {
            listenStatus = selectedControl == null
                ? "Controller input tidak terdeteksi."
                : $"Control '{selectedControl.path}' belum memiliki mapping sprite.";
            StopListening();
            Repaint();
            return;
        }

        ApplyKey(keyCode, spriteName, selectedControl.path);
    }

    private void CheckControllerStickInput()
    {
        if (!isListening || inputDeviceType != InputDeviceType.Controller)
            return;

        foreach (Gamepad gamepad in Gamepad.all)
        {
            if (TryGetStickDirection(gamepad.leftStick.ReadValue(), out string leftDirection))
            {
                ApplyKey(
                    KeyCode.None,
                    "xbox_stick_l_" + leftDirection,
                    gamepad.leftStick.path + "/" + leftDirection);
                return;
            }

            if (TryGetStickDirection(gamepad.rightStick.ReadValue(), out string rightDirection))
            {
                ApplyKey(
                    KeyCode.None,
                    "xbox_stick_r_" + rightDirection,
                    gamepad.rightStick.path + "/" + rightDirection);
                return;
            }
        }
    }

    private static bool TryGetStickDirection(Vector2 value, out string direction)
    {
        float horizontal = Mathf.Abs(value.x);
        float vertical = Mathf.Abs(value.y);
        if (Mathf.Max(horizontal, vertical) < StickListenThreshold)
        {
            direction = null;
            return false;
        }

        if (horizontal > vertical)
            direction = value.x < 0f ? "left" : "right";
        else
            direction = value.y < 0f ? "down" : "up";

        return true;
    }

    private static bool TryGetControllerMapping(
        InputControl control, out KeyCode keyCode, out string spriteName)
    {
        string[] controlPaths =
        {
            "/buttonSouth",
            "/buttonEast",
            "/buttonWest",
            "/buttonNorth",
            "/leftShoulder",
            "/rightShoulder",
            "/select",
            "/start",
            "/leftStickPress",
            "/rightStickPress",
            "/leftTrigger",
            "/rightTrigger",
            "/dpad/up",
            "/dpad/down",
            "/dpad/left",
            "/dpad/right"
        };
        string[] spriteNames =
        {
            "xbox_button_a",
            "xbox_button_b",
            "xbox_button_x",
            "xbox_button_y",
            "xbox_lb",
            "xbox_rb",
            "xbox_button_back",
            "xbox_button_start",
            "xbox_ls",
            "xbox_rs",
            "xbox_lt",
            "xbox_rt",
            "xbox_dpad_up",
            "xbox_dpad_down",
            "xbox_dpad_left",
            "xbox_dpad_right"
        };

        for (int i = 0; i < controlPaths.Length; i++)
        {
            if (!control.path.EndsWith(controlPaths[i], StringComparison.OrdinalIgnoreCase))
                continue;

            keyCode = (KeyCode)((int)KeyCode.JoystickButton0 + i);
            spriteName = spriteNames[i];
            return true;
        }

        keyCode = KeyCode.None;
        spriteName = null;
        return false;
    }

    private void ApplyKey(KeyCode keyCode)
    {
        ApplyKey(keyCode, GetSpriteName(keyCode));
    }

    private void ApplyKey(KeyCode keyCode, string spriteName, string controlPath = "")
    {
        if (serializedMapping == null || listeningIndex < 0)
        {
            CancelListening();
            return;
        }

        serializedMapping.Update();
        SerializedProperty mappings = serializedMapping.FindProperty("keyMappings");
        if (mappings == null || listeningIndex >= mappings.arraySize)
        {
            CancelListening();
            return;
        }

        SerializedProperty mapping = mappings.GetArrayElementAtIndex(listeningIndex);
        mapping.FindPropertyRelative("key").intValue = (int)keyCode;
        SerializedProperty inputControlPath = mapping.FindPropertyRelative("inputControlPath");
        if (inputControlPath != null)
            inputControlPath.stringValue = controlPath;

        if (spritesByName.TryGetValue(spriteName, out Sprite sprite))
        {
            mapping.FindPropertyRelative("keyIcon").objectReferenceValue = sprite;
            listenStatus = $"Mapped {keyCode} → {sprite.name}";
        }
        else
        {
            listenStatus = $"Mapped {keyCode}, but no matching sprite '{spriteName}' was found. Assign one manually.";
        }

        serializedMapping.ApplyModifiedProperties();
        EditorUtility.SetDirty(mappingAsset);
        StopListening();
        Repaint();
    }

    private void LoadSprites()
    {
        spritesByName.Clear();
        LoadSpritesFromFolder(KeyboardSpriteFolder, "keyboard_", "mouse");
        LoadSpritesFromFolder(ControllerSpriteFolder, "xbox_", "controller_");

        listenStatus = $"Loaded {spritesByName.Count} keyboard and controller sprites.";
        Repaint();
    }

    private void LoadSpritesFromFolder(string folder, params string[] includedPrefixes)
    {
        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(asset is Sprite sprite))
                    continue;

                string spriteName = Path.GetFileNameWithoutExtension(path);
                if (includedPrefixes.Any(prefix =>
                        sprite.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                    spriteName = sprite.name;

                if (spriteName.EndsWith("_outline", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (spriteName.EndsWith("_icon", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!spritesByName.ContainsKey(spriteName))
                    spritesByName.Add(spriteName, sprite);
            }
        }
    }

    private static string GetSpriteName(KeyCode keyCode)
    {
        if (SpriteNameByKey.TryGetValue(keyCode, out string spriteName))
            return spriteName;

        string name = keyCode.ToString();
        if (name.Length == 1 && char.IsLetterOrDigit(name[0]))
            return "keyboard_" + name.ToLowerInvariant();

        if (name.StartsWith("Alpha", StringComparison.Ordinal))
            return "keyboard_" + name.Substring("Alpha".Length);

        if (name.StartsWith("Keypad", StringComparison.Ordinal))
        {
            string keypadName = name.Substring("Keypad".Length);
            if (keypadName.Length == 1 && char.IsDigit(keypadName[0]))
                return "keyboard_" + keypadName;
            if (keypadName == "Plus")
                return "keyboard_numpad_plus";
        }

        if (name.StartsWith("F", StringComparison.Ordinal) &&
            name.Length > 1 && int.TryParse(name.Substring(1), out int functionNumber) &&
            functionNumber >= 1 && functionNumber <= 12)
        {
            return "keyboard_" + name.ToLowerInvariant();
        }

        if (keyCode == KeyCode.Mouse3)
            return "mouse_side_forward";
        if (keyCode == KeyCode.Mouse4)
            return "mouse_side_back";

        return "keyboard_any";
    }

    private static void DrawSpritePreview(Sprite sprite)
    {
        Rect rect = GUILayoutUtility.GetRect(40f, 30f, GUILayout.Width(40f), GUILayout.Height(30f));
        if (sprite == null || sprite.texture == null)
        {
            EditorGUI.HelpBox(rect, "No Sprite", MessageType.None);
            return;
        }

        Rect uv = sprite.rect;
        Rect textureRect = new Rect(
            uv.x / sprite.texture.width,
            uv.y / sprite.texture.height,
            uv.width / sprite.texture.width,
            uv.height / sprite.texture.height);
        GUI.DrawTextureWithTexCoords(rect, sprite.texture, textureRect, true);
    }
}
