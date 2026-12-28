using UnityEngine;

public class PlayerAnimation : MonoBehaviour
{
    private static readonly int MoveHash = Animator.StringToHash("IsWalking");
    private static readonly int Knockout = Animator.StringToHash("IsKnockOut");
    private static readonly int Hit = Animator.StringToHash("Hit");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int AttackVariantHash = Animator.StringToHash("Attack Variant");
    private static readonly int WeaponVariantHash = Animator.StringToHash("Weapon Variant");

    [SerializeField] private Animator animator;
    [SerializeField] private PlayerBaseEntity playerBaseEntity;
    [SerializeField, Min(0f)] private float movementThreshold = 0.1f;
    private Rigidbody playerRigidbody;
    private bool hasMoveParameter;
    private bool hasKnockoutParameter;
    private bool hasHitTrigger;
    private bool hasAttackTrigger;
    private bool hasAttackVariant;
    private bool hasWeaponVariant;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (playerBaseEntity == null) playerBaseEntity = GetComponentInParent<PlayerBaseEntity>();
        CachePlayerReferences();
        CacheAnimatorParameters();
    }

    public void Bind(PlayerBaseEntity player)
    {
        if (playerBaseEntity != null)
            playerBaseEntity.OnDamaged -= HandleDamaged;

        playerBaseEntity = player;
        CachePlayerReferences();
        CacheAnimatorParameters();
        SubscribeToPlayerDamage();
    }

    private void OnEnable()
    {
        if (playerBaseEntity == null)
            playerBaseEntity = GetComponentInParent<PlayerBaseEntity>();
        CachePlayerReferences();
        SubscribeToPlayerDamage();
    }

    private void OnDisable()
    {
        if (playerBaseEntity != null)
            playerBaseEntity.OnDamaged -= HandleDamaged;
    }

    private void Update()
    {
        if (animator == null || playerBaseEntity == null) return;

        if (hasMoveParameter)
        {
            bool isWalking = playerBaseEntity.CanAct && playerRigidbody != null &&
                Mathf.Abs(playerRigidbody.linearVelocity.x) > movementThreshold;
            animator.SetBool(MoveHash, isWalking);
        }

        if (hasKnockoutParameter)
            animator.SetBool(Knockout, playerBaseEntity.IsKnockDown);
    }

    private void HandleDamaged(int amount)
    {
        if (animator == null || !hasHitTrigger || playerBaseEntity == null ||
            playerBaseEntity.IsKnockDown || playerBaseEntity.CurrentHealth <= 0)
            return;

        animator.ResetTrigger(Hit);
        animator.SetTrigger(Hit);
    }

    private void SubscribeToPlayerDamage()
    {
        if (isActiveAndEnabled && playerBaseEntity != null)
        {
            playerBaseEntity.OnDamaged -= HandleDamaged;
            playerBaseEntity.OnDamaged += HandleDamaged;
        }
    }

    private void CachePlayerReferences()
    {
        playerRigidbody = playerBaseEntity != null
            ? playerBaseEntity.GetComponent<Rigidbody>()
            : GetComponentInParent<Rigidbody>();
    }


    public bool PlayAttack(int weaponVariant, int attackVariant)
    {
        if (animator == null || !hasAttackTrigger) return false;

        if (hasWeaponVariant)
            animator.SetInteger(WeaponVariantHash, Mathf.Max(1, weaponVariant));
        if (hasAttackVariant)
            animator.SetInteger(AttackVariantHash, Mathf.Max(1, attackVariant));

        animator.ResetTrigger(AttackHash);
        animator.SetTrigger(AttackHash);
        return true;
    }

    public void SetWeaponVariant(int weaponVariant)
    {
        if (animator != null && hasWeaponVariant)
            animator.SetInteger(WeaponVariantHash, Mathf.Max(1, weaponVariant));
    }

    // Dipanggil oleh Animation Event pada frame serangan mengenai target.
    public void OnAttackAnimationEvent()
    {
        if (playerBaseEntity == null)
            playerBaseEntity = GetComponentInParent<PlayerBaseEntity>();
        playerBaseEntity?.ExecuteDamage();
    }

    private void CacheAnimatorParameters()
    {
        hasMoveParameter = false;
        hasKnockoutParameter = false;
        hasHitTrigger = false;
        hasAttackTrigger = false;
        hasAttackVariant = false;
        hasWeaponVariant = false;
        if (animator == null) return;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == MoveHash && parameter.type == AnimatorControllerParameterType.Bool)
                hasMoveParameter = true;
            else if (parameter.nameHash == Knockout && parameter.type == AnimatorControllerParameterType.Bool)
                hasKnockoutParameter = true;
            else if (parameter.nameHash == Hit && parameter.type == AnimatorControllerParameterType.Trigger)
                hasHitTrigger = true;
            else if (parameter.nameHash == AttackHash && parameter.type == AnimatorControllerParameterType.Trigger)
                hasAttackTrigger = true;
            else if (parameter.nameHash == AttackVariantHash && parameter.type == AnimatorControllerParameterType.Int)
                hasAttackVariant = true;
            else if (parameter.nameHash == WeaponVariantHash && parameter.type == AnimatorControllerParameterType.Int)
                hasWeaponVariant = true;
        }
    }
}
