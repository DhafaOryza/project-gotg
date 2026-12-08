using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class KeyMapping
{
    public KeyCode key;
    public Sprite keyIcon;
    public string inputControlPath;
}

[CreateAssetMenu(fileName = "KeyMappingSO", menuName = "KeyMap/KeyMappingSO")]
public class KeyMappingSO : ScriptableObject
{
    [SerializeField] private List<KeyMapping> keyMappings = new List<KeyMapping>();

    public Sprite GetSpriteForKey(KeyCode key)
    {
        if (key == KeyCode.None || keyMappings == null)
            return null;

        foreach (KeyMapping mapping in keyMappings)
        {
            if (mapping != null && mapping.key == key)
                return mapping.keyIcon;
        }

        return null;
    }
}