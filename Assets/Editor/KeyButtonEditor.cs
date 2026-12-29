using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

[CustomEditor(typeof(KeyButton))]
public class KeyButtonEditor : Editor
{
    private SerializedProperty currentButtonProperty;
    private SerializedProperty inputReferenceProperty;
    private SerializedProperty inputActionMapNameProperty;
    private SerializedProperty inputActionNameProperty;
    private SerializedProperty compositePartNameProperty;
    private SerializedProperty requireUIInputModeProperty;

    private void OnEnable()
    {
        currentButtonProperty = serializedObject.FindProperty("currentButton");
        inputReferenceProperty = serializedObject.FindProperty("inputReference");
        inputActionMapNameProperty = serializedObject.FindProperty("inputActionMapName");
        inputActionNameProperty = serializedObject.FindProperty("inputActionName");
        compositePartNameProperty = serializedObject.FindProperty("compositePartName");
        requireUIInputModeProperty = serializedObject.FindProperty("requireUIInputMode");
    }

public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(currentButtonProperty);
        EditorGUILayout.PropertyField(inputReferenceProperty);

        InputActionAsset inputReference = inputReferenceProperty.objectReferenceValue as InputActionAsset;
        if (inputReference == null)
        {
            EditorGUILayout.HelpBox("Assign an Input Action Asset to select its Action Map and Input Action.", MessageType.Info);
            EditorGUILayout.PropertyField(requireUIInputModeProperty);
            serializedObject.ApplyModifiedProperties();
            return;
        }

        DrawActionMapDropdown(inputReference);

        InputActionMap selectedMap = inputReference.FindActionMap(inputActionMapNameProperty.stringValue, false);
        if (selectedMap == null)
        {
            EditorGUILayout.HelpBox($"Action Map '{inputActionMapNameProperty.stringValue}' was not found in '{inputReference.name}'.", MessageType.Warning);
            EditorGUILayout.PropertyField(requireUIInputModeProperty);
            serializedObject.ApplyModifiedProperties();
            return;
        }

        DrawInputActionDropdown(selectedMap);

        InputAction selectedAction = selectedMap.FindAction(inputActionNameProperty.stringValue, false);
        if (selectedAction != null)
        {
            if (IsVector2Action(selectedAction) || HasDirectionalCompositeParts(selectedAction))
                DrawCompositePartDropdown(selectedAction);
            else
                compositePartNameProperty.stringValue = string.Empty;

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Selected Input", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Type", selectedAction.type.ToString());
            if (!string.IsNullOrEmpty(selectedAction.expectedControlType))
                EditorGUILayout.LabelField("Control Type", selectedAction.expectedControlType);
        }
        else
        {
            compositePartNameProperty.stringValue = string.Empty;
            EditorGUILayout.HelpBox("Select an Input Action.", MessageType.Info);
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.PropertyField(requireUIInputModeProperty);
        serializedObject.ApplyModifiedProperties();
    }

private void DrawActionMapDropdown(InputActionAsset inputReference)
    {
        List<string> mapNames = new List<string>();
        foreach (InputActionMap actionMap in inputReference.actionMaps)
            mapNames.Add(actionMap.name);

        if (mapNames.Count == 0)
        {
            EditorGUILayout.HelpBox("This Input Action Asset has no Action Maps.", MessageType.Warning);
            return;
        }

        int selectedIndex = mapNames.IndexOf(inputActionMapNameProperty.stringValue);
        if (selectedIndex < 0)
            selectedIndex = 0;

        int newIndex = EditorGUILayout.Popup("Input Action Map", selectedIndex, mapNames.ToArray());
        if (newIndex != selectedIndex)
        {
            inputActionNameProperty.stringValue = string.Empty;
            compositePartNameProperty.stringValue = string.Empty;
        }

        inputActionMapNameProperty.stringValue = mapNames[newIndex];
    }

private void DrawInputActionDropdown(InputActionMap actionMap)
    {
        List<string> actionNames = new List<string>();
        foreach (InputAction action in actionMap.actions)
            actionNames.Add(action.name);

        if (actionNames.Count == 0)
        {
            EditorGUILayout.HelpBox($"Action Map '{actionMap.name}' has no Input Actions.", MessageType.Warning);
            inputActionNameProperty.stringValue = string.Empty;
            compositePartNameProperty.stringValue = string.Empty;
            return;
        }

        int selectedIndex = actionNames.IndexOf(inputActionNameProperty.stringValue);
        if (selectedIndex < 0)
            selectedIndex = 0;

        int newIndex = EditorGUILayout.Popup("Input Action", selectedIndex, actionNames.ToArray());
        if (newIndex != selectedIndex)
            compositePartNameProperty.stringValue = string.Empty;

        inputActionNameProperty.stringValue = actionNames[newIndex];
    }







private static bool IsVector2Action(InputAction action)
    {
        return string.Equals(
            action.expectedControlType,
            "Vector2",
            System.StringComparison.OrdinalIgnoreCase);
    }

    private void DrawCompositePartDropdown(InputAction action)
    {
        List<string> partNames = new List<string> { "Any Composite Part" };
        List<string> partValues = new List<string> { string.Empty };

        foreach (InputBinding binding in action.bindings)
        {
            if (!binding.isPartOfComposite || string.IsNullOrWhiteSpace(binding.name))
                continue;

            bool alreadyAdded = false;
            foreach (string partName in partValues)
            {
                if (string.Equals(partName, binding.name, System.StringComparison.OrdinalIgnoreCase))
                {
                    alreadyAdded = true;
                    break;
                }
            }

            if (alreadyAdded)
                continue;

            partNames.Add(binding.name);
            partValues.Add(binding.name);
        }

        if (partValues.Count == 1)
        {
            compositePartNameProperty.stringValue = string.Empty;
            EditorGUILayout.HelpBox("This Vector2 action has no composite parts.", MessageType.Info);
            return;
        }

        int selectedIndex = partValues.FindIndex(part =>
            string.Equals(part, compositePartNameProperty.stringValue, System.StringComparison.OrdinalIgnoreCase));
        if (selectedIndex < 0)
            selectedIndex = 0;

        int newIndex = EditorGUILayout.Popup("Composite Part", selectedIndex, partNames.ToArray());
        compositePartNameProperty.stringValue = partValues[newIndex];
    }


private static bool HasDirectionalCompositeParts(InputAction action)
    {
        bool hasUp = false;
        bool hasDown = false;
        bool hasLeft = false;
        bool hasRight = false;

        foreach (InputBinding binding in action.bindings)
        {
            if (!binding.isPartOfComposite)
                continue;

            if (string.Equals(binding.name, "Up", System.StringComparison.OrdinalIgnoreCase)) hasUp = true;
            else if (string.Equals(binding.name, "Down", System.StringComparison.OrdinalIgnoreCase)) hasDown = true;
            else if (string.Equals(binding.name, "Left", System.StringComparison.OrdinalIgnoreCase)) hasLeft = true;
            else if (string.Equals(binding.name, "Right", System.StringComparison.OrdinalIgnoreCase)) hasRight = true;
        }

        return hasUp && hasDown && hasLeft && hasRight;
    }
}
