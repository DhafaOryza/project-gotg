using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class PlayerBaseEntity : BaseEntity
{
    [Header("Item Loadout")]
    [SerializeField] private List<ItemDataSO> equippedItems = new List<ItemDataSO>();

    [Header("Knockdown & Revive Configs")]
    [SerializeField] private float reviveDuration = 9f;
    [SerializeField] private float reviveHpPercentage = 0.15f;

    [Header("Events")]
    [SerializeField] private UnityEvent onHitEvent;
    [SerializeField] private UnityEvent onKnockdownEvent;

    private float currentReviveTimer;
    private PlayerDataSO runtimePlayerData;
    private PlayerPassiveController passiveController;

    [Header("Weapon Loadout")]
    [SerializeField] private WeaponDataSO equippedWeapon;
    [SerializeField] private WeaponSkillDataSO[] equippedSkills = new WeaponSkillDataSO[WeaponDataSO.SkillSlotCount];
    [SerializeField, Min(0f)] private float attackEventFallbackTime = 1.25f;

    private PlayerAnimation playerAnimation;
    private Rigidbody playerRigidbody;

    [Header("Melee Attack Dash")]
    [SerializeField] private bool dashToEnemyBeforeMeleeAttack = true;
    [SerializeField, Min(0.1f)] private float attackDashRaycastDistance = 7f;
    [SerializeField, Min(0f)] private float attackDashStopDistance = 1f;
    [SerializeField, Min(0.1f)] private float attackDashSpeed = 16f;
    [SerializeField, Min(0.1f)] private float attackDashTimeout = 0.75f;
    [SerializeField] private LayerMask attackDashLayers = ~0;
    private bool isAttackDashing;
    private float attackDashTargetX;
    private float attackDashTimer;
    private float attackDashDirectionX;
    public bool IsAttackDashing => isAttackDashing;

    private float[] skillCooldowns = new float[WeaponDataSO.SkillSlotCount];
    private int pendingAttackSlot = -1;
    private Transform pendingAttackPoint;
    private Vector2 pendingAttackDirection = Vector2.right;
    private float pendingAttackTimer;

    public bool IsKnockDown { get; private set; }
    public float CurrentReviveTimer => currentReviveTimer;
    public float ReviveDuration => reviveDuration;
    public bool CanAct => !IsDead && !IsKnockDown;
    public WeaponDataSO EquippedWeapon => equippedWeapon;
    public IReadOnlyList<WeaponSkillDataSO> EquippedSkills => equippedSkills;
    public int EquippedSkillCount
    {
        get
        {
            int count = 0;
            if (equippedSkills != null)
                for (int i = 0; i < equippedSkills.Length; i++)
                    if (equippedSkills[i] != null) count++;
            return count;
        }
    }

    // Semua data stat tambahan (list, angka konversi) ada di PlayerDataSO.
    private PlayerDataSO PlayerData => entityData as PlayerDataSO;

    public IReadOnlyList<AdditionalStatsSO> AdditionalStats => PlayerData != null ? PlayerData.AdditionalStats : null;

    /// <summary>
    /// Kecepatan gerak setelah bonus Endurance. Dipakai PlayerController
    /// (gantikan playerEntity.entityData.moveSpeed).
    /// </summary>
    public float MoveSpeed
    {
        get
        {
            if (PlayerData != null) return PlayerData.GetMoveSpeed();
            return entityData != null ? entityData.moveSpeed : 0f;
        }
    }

    /// <summary>Pengali cooldown skill (skillCooldownMultiplier bawaan x pengurangan dari Haste).</summary>
    public float CooldownMultiplier
    {
        get
        {
            if (PlayerData != null) return PlayerData.GetCooldownMultiplier();
            return entityData != null ? entityData.skillCooldownMultiplier : 1f;
        }
    }

    public int CharacterLevel => PlayerData != null ? PlayerData.CurrentLevel : 1;
    public bool CanLevelUpCharacter => PlayerData != null && !PlayerData.IsCharacterMaxLevel;

    public int GetCharacterLevelUpPrice()
    {
        return PlayerData != null ? PlayerData.GetLevelUpPrice() : 0;
    }

    public int GetCharacterMaxHealthAtLevel(int targetLevel)
    {
        return PlayerData != null ? PlayerData.GetMaxHealthAtLevel(targetLevel, bonusMaxHP) : MaxHealth;
    }

    /// <summary>
    /// Pengali kecepatan animasi cast skill. 1f = normal, 4f = animasi 4x lebih cepat.
    /// Diperoleh dari PlayerDataSO.
    /// </summary>
    public float SkillAnimationSpeedMultiplier
    {
        get
        {
            if (PlayerData != null)
                return PlayerData.GetSkillAnimationSpeedMultiplier();
            return 1f;
        }
    }

    public float GetCharacterCooldownMultiplierAtLevel(int targetLevel)
    {
        return PlayerData != null ? PlayerData.GetCooldownMultiplierAtLevel(targetLevel) : CooldownMultiplier;
    }

    public bool LevelUpCharacter()
    {
        if (PlayerData == null || !PlayerData.TryLevelUpCharacter()) return false;

        RecalculateMaxHealth();
        return true;
    }


    protected override void Awake()
    {
        if (entityData is PlayerDataSO playerData)
        {
            runtimePlayerData = playerData.CreateRuntimeCopy();
            entityData = runtimePlayerData;
        }

        base.Awake();

        passiveController = GetComponent<PlayerPassiveController>();
        playerAnimation = GetComponentInChildren<PlayerAnimation>(true);
        if (playerAnimation != null) playerAnimation.Bind(this);
        EnsureWeaponSlots();
        EquipWeapon(equippedWeapon);
    }

    private void OnDestroy()
    {
        if (runtimePlayerData != null)
            runtimePlayerData.DestroyRuntimeCopy();
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        for (int i = 0; i < skillCooldowns.Length; i++)
            skillCooldowns[i] = Mathf.Max(0f, skillCooldowns[i] - deltaTime);

        if (pendingAttackSlot >= 0 && !isAttackDashing && pendingAttackTimer > 0f)
        {
            pendingAttackTimer -= deltaTime;
            if (pendingAttackTimer <= 0f)
                ExecuteDamage();
        }

        if (IsKnockDown)
        {
            CancelAttack();
            currentReviveTimer -= deltaTime;
            if (currentReviveTimer <= 0f)
                Revive();
        }
    }

    #region Additional Stats

    // Dipanggil BaseEntity.CalcMaxHP: Vitality tambahan ikut dihitung ke max HP.
    protected override int GetAdditionalVitality()
    {
        return PlayerData != null ? PlayerData.GetAdditionalVitality() : 0;
    }

    public void AddAdditionalStat(AdditionalStatsSO stat)
    {
        if (stat == null || PlayerData == null) return;

        PlayerData.AddAdditionalStat(stat);
        RecalculateMaxHealth();
    }

    public bool RemoveAdditionalStat(AdditionalStatsSO stat)
    {
        if (PlayerData == null || !PlayerData.RemoveAdditionalStat(stat)) return false;

        RecalculateMaxHealth();
        return true;
    }

    public void ClearAdditionalStats()
    {
        if (PlayerData == null) return;

        PlayerData.ClearAdditionalStats();
        RecalculateMaxHealth();
    }

    /// <summary>
    /// Naikkan level satu stat (maksimal sesuai Max Level di asset-nya) lalu hitung ulang max HP.
    /// Return false kalau stat sudah di level maksimal.
    /// </summary>
    public bool LevelUpAdditionalStat(AdditionalStatsSO stat)
    {
        if (stat == null || !stat.TryLevelUp()) return false;

        RecalculateMaxHealth();
        return true;
    }

    // Defense: damage yang diterima dikurangi persentase tertentu (minimal tetap 1).
    private int ApplyDefense(int amount)
    {
        return PlayerData != null ? PlayerData.ReduceDamage(amount) : amount;
    }

    #endregion

    public void RedrawConsumbale()
    {
        var itemManager = GameManager.Instance?.itemManager;
        if (itemManager == null)
        {
            Debug.LogWarning($"[{name}] RedrawItems: itemManager tidak ditemukan.");
            return;
        }

        equippedItems = new List<ItemDataSO>(itemManager.chosenItems);

    }

    public override void TakeDamage(int amount)
    {
        if (IsKnockDown || IsDead) return;

        if (passiveController != null && passiveController.CheckDodgeTrigger())
            return;

        // Defense mengurangi damage sebelum dihitung ke HP.
        base.TakeDamage(ApplyDefense(amount));

        TriggerOnHitEvent();

        if (currentHealth <= 0f && !IsKnockDown)
            StartKnockdown();

    }

    protected override void HandleDeathOrKnockdown()
    {
        if (!IsKnockDown)
            StartKnockdown();
    }

    public void StartKnockdown()
    {
        IsKnockDown = true;
        currentReviveTimer = reviveDuration;

        TriggerOnKnockdownEvent();

        Debug.Log($"[{name}] Player Knockdown! Revive dalam {reviveDuration} detik.");
        SaveDataCollector.CollectAndSave();
    }

    public void Revive()
    {
        if (!IsKnockDown) return;

        IsKnockDown = false;
        IsDead = false;

        int healAmount = Mathf.RoundToInt(maxHealth * reviveHpPercentage);
        Heal(healAmount);
        Debug.Log($"[{name}] Player berhasil Revive dengan {currentHealth} HP ({reviveHpPercentage * 100}% HP)!");
        SaveDataCollector.CollectAndSave();
    }

    public int CalculateDamageWithLucky(int baseDamage, out bool isLucky)
    {
        if (PlayerData != null)
            return PlayerData.CalculatedLuckyDamage(baseDamage, out isLucky);

        isLucky = false;
        return baseDamage;
    }

    #region Attack Functions

    private void EnsureWeaponSlots()
    {
        if (equippedSkills == null || equippedSkills.Length != WeaponDataSO.SkillSlotCount)
        {
            var slots = new WeaponSkillDataSO[WeaponDataSO.SkillSlotCount];
            if (equippedSkills != null)
                Array.Copy(equippedSkills, slots, Mathf.Min(equippedSkills.Length, slots.Length));
            equippedSkills = slots;
        }
        if (skillCooldowns == null || skillCooldowns.Length != WeaponDataSO.SkillSlotCount)
            skillCooldowns = new float[WeaponDataSO.SkillSlotCount];
    }

    public void EquipWeapon(WeaponDataSO weapon)
    {
        CancelAttack();
        EnsureWeaponSlots();
        equippedWeapon = weapon;
        Array.Clear(skillCooldowns, 0, skillCooldowns.Length);
        for (int i = 0; i < equippedSkills.Length; i++)
            equippedSkills[i] = weapon != null && weapon.skills != null && i < weapon.skills.Length
                ? weapon.skills[i]
                : null;
        playerAnimation?.SetWeaponVariant(weapon != null ? weapon.weaponVariant : 1);
    }

    public WeaponSkillDataSO GetEquippedSkillData(int slotIndex)
    {
        return slotIndex >= 0 && slotIndex < equippedSkills.Length ? equippedSkills[slotIndex] : null;
    }

    public float GetSkillCooldownRemaining(int slotIndex)
    {
        return slotIndex >= 0 && slotIndex < skillCooldowns.Length ? skillCooldowns[slotIndex] : 0f;
    }

    public float GetSkillCooldownTotal(int slotIndex)
    {
        WeaponSkillDataSO skill = GetEquippedSkillData(slotIndex);
        return skill != null ? skill.cooldown * CooldownMultiplier : 0f;
    }

    public bool RequestAttack(int slotIndex, Transform attackPoint, Vector2 aimDirection)
    {
        if (!CanAct || equippedWeapon == null || pendingAttackSlot >= 0 ||
            slotIndex < 0 || slotIndex >= equippedSkills.Length || skillCooldowns[slotIndex] > 0f)
            return false;

        WeaponSkillDataSO skill = equippedSkills[slotIndex];
        if (skill == null) return false;

        pendingAttackSlot = slotIndex;
        pendingAttackPoint = attackPoint;
        pendingAttackDirection = aimDirection.sqrMagnitude > 0.0001f ? aimDirection.normalized : Vector2.right;
        pendingAttackTimer = 0f;

        // Jalankan animasi attack langsung, bersamaan dengan dash jika target ditemukan.
        TryStartAttackDash();
        StartPendingAttackAnimation();
        return true;
    }

    private bool TryStartAttackDash()
    {
        if (!dashToEnemyBeforeMeleeAttack || equippedWeapon == null ||
            equippedWeapon.weaponType != WeaponType.Melee)
            return false;

        if (playerRigidbody == null)
            playerRigidbody = GetComponent<Rigidbody>();
        if (playerRigidbody == null) return false;

        float directionX = Mathf.Sign(pendingAttackDirection.x);
        if (Mathf.Abs(directionX) < 0.01f) return false;

        Vector3 rayOrigin = pendingAttackPoint != null
            ? pendingAttackPoint.position
            : transform.position + Vector3.up;
        Vector3 rayDirection = directionX > 0f ? Vector3.right : Vector3.left;
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, rayDirection, attackDashRaycastDistance,
            attackDashLayers, QueryTriggerInteraction.Ignore);

        RaycastHit nearestHit = default;
        bool foundHit = false;
        float nearestDistance = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.GetComponentInParent<PlayerBaseEntity>() == this)
                continue;
            if (hit.distance < nearestDistance)
            {
                nearestDistance = hit.distance;
                nearestHit = hit;
                foundHit = true;
            }
        }

        if (!foundHit || nearestHit.collider.GetComponentInParent<EnemyBaseEntity>() == null)
            return false;

        float targetX = nearestHit.point.x - directionX * attackDashStopDistance;
        float distanceToTarget = (targetX - playerRigidbody.position.x) * directionX;
        if (distanceToTarget <= 0.05f) return false;

        attackDashTargetX = targetX;
        attackDashDirectionX = directionX;
        attackDashTimer = attackDashTimeout;
        isAttackDashing = true;
        return true;
    }

    private void FixedUpdate()
    {
        if (!isAttackDashing) return;

        if (playerRigidbody == null || !CanAct || IsKnockedBack)
        {
            StopAttackDash();
            ClearPendingAttack();
            return;
        }

        float deltaX = attackDashTargetX - playerRigidbody.position.x;
        attackDashTimer -= Time.fixedDeltaTime;
        bool reachedTarget = Mathf.Abs(deltaX) <= 0.05f || Mathf.Sign(deltaX) != attackDashDirectionX;

        if (reachedTarget || attackDashTimer <= 0f)
        {
            StopAttackDash();
            return;
        }

        Vector3 velocity = playerRigidbody.linearVelocity;
        velocity.x = attackDashDirectionX * attackDashSpeed;
        playerRigidbody.linearVelocity = velocity;
    }

    private void StopAttackDash()
    {
        isAttackDashing = false;
        attackDashTimer = 0f;
        if (playerRigidbody == null) return;

        Vector3 velocity = playerRigidbody.linearVelocity;
        velocity.x = 0f;
        playerRigidbody.linearVelocity = velocity;
    }

    private void StartPendingAttackAnimation()
    {
        int slot = pendingAttackSlot;
        if (slot < 0 || slot >= equippedSkills.Length || equippedWeapon == null) return;

        WeaponSkillDataSO skill = equippedSkills[slot];
        if (skill == null) { ClearPendingAttack(); return; }

        pendingAttackTimer = attackEventFallbackTime;
        if (playerAnimation == null || !playerAnimation.PlayAttack(equippedWeapon.weaponVariant, skill.attackVariant))
            ExecuteDamage();
    }

    public void ExecuteDamage()
    {
        int slot = pendingAttackSlot;
        if (slot < 0 || slot >= equippedSkills.Length) return;

        WeaponSkillDataSO skill = equippedSkills[slot];
        Transform attackPoint = pendingAttackPoint;
        Vector2 direction = pendingAttackDirection;
        ClearPendingAttack();

        if (!CanAct || skill == null || equippedWeapon == null) return;
        if (skill.Execute(this, attackPoint, direction))
            skillCooldowns[slot] = skill.cooldown * CooldownMultiplier;
    }

    public void CancelAttack()
    {
        StopAttackDash();
        ClearPendingAttack();
    }

    private void ClearPendingAttack()
    {
        pendingAttackSlot = -1;
        pendingAttackPoint = null;
        pendingAttackTimer = 0f;
    }

    #endregion

    public override void ResetState()
    {
        CancelAttack();
        IsKnockDown = false;
        currentReviveTimer = 0f;

        base.ResetState();
    }

    #region Other Functions

    private void TriggerOnHitEvent()
    {
        onHitEvent?.Invoke();
    }

    private void TriggerOnKnockdownEvent()
    {
        onKnockdownEvent?.Invoke();
    }

    private void OnValidate()
    {
        if (equippedSkills == null || equippedSkills.Length != WeaponDataSO.SkillSlotCount)
            equippedSkills = new WeaponSkillDataSO[WeaponDataSO.SkillSlotCount];

        Array.Clear(equippedSkills, 0, equippedSkills.Length);
        if (equippedWeapon == null || equippedWeapon.skills == null)
            return;

        int copyCount = Mathf.Min(equippedSkills.Length, equippedWeapon.skills.Length);
        Array.Copy(equippedWeapon.skills, equippedSkills, copyCount);
    }

    #endregion
}
