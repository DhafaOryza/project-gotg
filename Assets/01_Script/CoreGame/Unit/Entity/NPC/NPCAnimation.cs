using UnityEngine;

public class NPCAnimation : MonoBehaviour
{
    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");

    [SerializeField] private Animator _animator;
    [SerializeField] private NPCMovement _npcMovement;

    private void Awake()
    {
        if (_animator == null)
            _animator = GetComponentInChildren<Animator>();
            
        if (_npcMovement == null)
            _npcMovement = GetComponent<NPCMovement>();

        if (_npcMovement == null || _animator == null)
        {
            Debug.LogWarning($"[NPCAnimation] NPCMovement component not found on {gameObject.name}!");
        }
    }

    private void Update()
    {
        UpdateAnimationState();
    }

    /// <summary>
    /// Updates the animator walking parameter based on NPCMovement state.
    /// </summary>
    private void UpdateAnimationState()
    {
        if (_animator == null || _npcMovement == null) return;

        bool isWalking = _npcMovement.IsMoving;
        _animator.SetBool(IsWalkingHash, isWalking);
    }
}