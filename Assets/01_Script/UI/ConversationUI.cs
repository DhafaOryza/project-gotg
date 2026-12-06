using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Spine.Unity;

[System.Serializable]
public class NPCPortrait
{
    public string npcId;
    [SpineSkin(dataField: "skeletonDataAsset", defaultAsEmptyString: true)]
    public string initialSkinName;
    [SpineAnimation(dataField: "skeletonDataAsset")]
    public string startingAnimation;
}

public class ConversationUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject _dialogPanel;
    [SerializeField] private TextMeshProUGUI _nameText;
    [SerializeField] private TextMeshProUGUI _dialogueText;
    [SerializeField] private SkeletonGraphic _skeletonGraphic;

    [SerializeField] private List<NPCPortrait> _npcPortraits = new List<NPCPortrait>();

    [Header("Typewriter Settings")]
    [SerializeField] private float _typingSpeed = 0.03f;

    private string[] _currentLines;
    private int _currentLineIndex;
    private Coroutine _typingCoroutine;
    private bool _isTyping;
    private Action _onDialogCompletedCallback;

    public bool IsDialogOpen => isActiveAndEnabled && _dialogPanel != null && _dialogPanel.activeInHierarchy;

    private void Update()
    {
        if (gameObject.activeSelf && _dialogPanel != null && _dialogPanel.activeSelf && Input.GetMouseButtonDown(0))
        {
            OnContinueClicked();
        }
    }

    public void StartDialog(NPCDataSO npcData, Action onComplete = null)
    {
        if (npcData == null) return;

        if (!gameObject.activeSelf) gameObject.SetActive(true);

        string[] lines = npcData.DialogueLines;
        if (lines == null || lines.Length == 0)
        {
            onComplete?.Invoke();
            return;
        }

        _currentLines = lines;
        _currentLineIndex = 0;
        _onDialogCompletedCallback = onComplete;

        if (_nameText != null) _nameText.text = npcData.NpcName;

        UpdateNpcPortrait(npcData);
        if (_dialogPanel != null) _dialogPanel.SetActive(true);

        ShowCurrentLine();
    }

    public void StartNPCDialog(NPCDataSO npcData, Action onComplete = null)
    {
        if (npcData == null) return;
        StartDialog(npcData, onComplete);
    }

    private void UpdateNpcPortrait(NPCDataSO npcData)
    {
        if (_npcPortraits == null)
        {
            Debug.LogWarning("[ConversationUI] Daftar NPC portraits belum diatur.", this);
            return;
        }

        NPCPortrait portrait = _npcPortraits.Find(entry =>
            entry != null && string.Equals(entry.npcId, npcData.NpcId, StringComparison.Ordinal));

        if (portrait == null)
        {
            Debug.LogWarning($"[ConversationUI] Portrait untuk NPC ID '{npcData.NpcId}' tidak ditemukan.", this);
            return;
        }

        if (_skeletonGraphic == null)
        {
            Debug.LogWarning("[ConversationUI] SkeletonGraphic untuk portrait belum diatur.", this);
            return;
        }

        if (!_skeletonGraphic.IsValid)
            _skeletonGraphic.Initialize(false);

        if (!_skeletonGraphic.IsValid)
        {
            Debug.LogWarning("[ConversationUI] SkeletonGraphic belum berhasil diinisialisasi.", _skeletonGraphic);
            return;
        }

        if (string.IsNullOrWhiteSpace(portrait.initialSkinName))
        {
            _skeletonGraphic.Skeleton.SetSkin((Spine.Skin)null);
        }
        else
        {
            Spine.Skin skin = _skeletonGraphic.Skeleton.Data.FindSkin(portrait.initialSkinName);
            if (skin == null)
            {
                Debug.LogWarning(
                    $"[ConversationUI] Skin '{portrait.initialSkinName}' tidak ditemukan untuk NPC ID '{npcData.NpcId}'.",
                    _skeletonGraphic);
            }
            else
            {
                _skeletonGraphic.Skeleton.SetSkin(skin);
            }
        }

        _skeletonGraphic.Skeleton.SetSlotsToSetupPose();
        _skeletonGraphic.AnimationState.ClearTracks();
        _skeletonGraphic.Skeleton.SetToSetupPose();

        if (string.IsNullOrWhiteSpace(portrait.startingAnimation))
            return;

        Spine.Animation animation = _skeletonGraphic.Skeleton.Data.FindAnimation(portrait.startingAnimation);
        if (animation == null)
        {
            Debug.LogWarning(
                $"[ConversationUI] Animation '{portrait.startingAnimation}' tidak ditemukan untuk NPC ID '{npcData.NpcId}'.",
                _skeletonGraphic);
            return;
        }

        _skeletonGraphic.AnimationState.SetAnimation(0, animation, true);
    }

    private void ShowCurrentLine()
    {
        if (_typingCoroutine != null) StopCoroutine(_typingCoroutine);
        _typingCoroutine = StartCoroutine(TypeLineRoutine(_currentLines[_currentLineIndex]));
    }

    private IEnumerator TypeLineRoutine(string line)
    {
        _isTyping = true;
        _dialogueText.text = "";

        foreach (char c in line.ToCharArray())
        {
            _dialogueText.text += c;
            yield return new WaitForSecondsRealtime(_typingSpeed);
        }

        _isTyping = false;
    }

    public void OnContinueClicked()
    {
        if (!IsDialogOpen) return;

        if (_isTyping)
        {
            if (_typingCoroutine != null) StopCoroutine(_typingCoroutine);
            _dialogueText.text = _currentLines[_currentLineIndex];
            _isTyping = false;
            return;
        }

        _currentLineIndex++;

        if (_currentLineIndex < _currentLines.Length)
        {
            ShowCurrentLine();
        }
        else
        {
            EndDialog();
        }
    }

    private void EndDialog()
    {
        if (_dialogPanel != null) _dialogPanel.SetActive(false);

        // Panggil callback untuk melanjutkan proses setelah dialog selesai
        Action callback = _onDialogCompletedCallback;
        _onDialogCompletedCallback = null;
        callback?.Invoke();
    }
}
