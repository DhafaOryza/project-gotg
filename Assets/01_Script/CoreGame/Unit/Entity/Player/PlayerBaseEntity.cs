using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class PlayerBaseEntity : BaseEntity
{
    [Header("Skill Loadout")]
    [SerializeField] private List<SkillDataSO> equippedSkills = new List<SkillDataSO>();

    [Header("Item Loadout")]
    [SerializeField] private List<ItemDataSO> equippedItems = new List<ItemDataSO>();
    // [SerializeField] private int defaultItemQuantity = 2;

    [Header("Knockdown & Revive Configs")]
    [SerializeField] private float reviveDuration = 60f;
    [SerializeField] private float reviveHpPercentage = 0.15f;
    [SerializeField, Min(0.1f)] private float attackEventFallbackTime = 1.5f;

    [Header("Melee Dash-On-Attack & Raycast")]
    [Tooltip("Jika true, skill bukan projectile langsung memicu animasi attack sambil melesat ke musuh terdekat di depan (raycast).")]
    [SerializeField] private bool autoApproachOnEnemy = true;
    [Tooltip("Transform titik awal raycast. Kosongkan untuk memakai pivot player + raycastOriginOffset.")]
    [SerializeField] private Transform raycastOrigin;
    [Tooltip("Offset titik awal raycast dari pivot player jika raycastOrigin kosong.")]
    [SerializeField] private Vector3 raycastOriginOffset = new Vector3(0f, 1f, 0f);
    [Tooltip("Panjang raycast ke depan untuk mencari musuh terdekat.")]
    [SerializeField, Min(0f)] private float raycastRange = 5f;
    [Tooltip("Jarak berhenti dari musuh setelah melesat (sekitar jangkauan hitbox attack).")]
    [SerializeField, Min(0f)] private float approachStopDistance = 1f;
    [Tooltip("Kecepatan melesat ke musuh saat animasi attack berjalan (unit/detik). 0 = MoveSpeed * 2.")]
    [SerializeField, Min(0f)] private float approachDashSpeed = 18f;
    [Tooltip("Layer yang diperiksa raycast. Filter faction ENEMY tetap diterapkan.")]
    [SerializeField] private LayerMask raycastLayers = ~0;
    [Tooltip("Pengaman: maksimal durasi melesat; animasi & Animation Event tetap berjalan.")]
    [SerializeField, Min(0.1f)] private float approachTimeout = 1f;
    [Tooltip("Gambar raycast dan target di Scene view saat Player dipilih.")]
    [SerializeField] private bool drawRaycastGizmos = true;

    [Header("Raycast Debug (Runtime)")]
    [SerializeField] private bool lastRayHitEnemy;
    [SerializeField] private BaseEntity lastRayTarget;
    [SerializeField] private Vector3 lastRayOrigin;
    [SerializeField] private Vector3 lastRayDirection = Vector3.right;
    [SerializeField] private Vector3 lastRayHitPoint;
    [SerializeField] private float lastRayDistance;

    [Header("Events")]
    [SerializeField] private UnityEvent onHitEvent;
    [SerializeField] private UnityEvent onKnockdownEvent;

    private List<SkillRuntimeData> skillRuntime = new List<SkillRuntimeData>();
    private float currentReviveTimer;
    private PlayerDataSO runtimePlayerData;
    private PlayerAnimation playerAnimation;
    private PlayerPassiveController passiveController;
    private int pendingSkillSlot = -1;
    private Transform pendingAttackPoint;
    private Vector2 pendingSkillDirection;
    private float pendingSkillTimer;

    // State dash-on-attack (geraknya dijalankan PlayerController lewat IsApproachingEnemy / ApproachTargetX)
    private bool isDashingToEnemy;
    private float approachTargetX;
    private float pendingApproachTimer;
    private const float ArrivalTolerance = 0.15f;

    public bool IsApproachingEnemy => isDashingToEnemy;
    public float ApproachTargetX => approachTargetX;
    public float ApproachDashSpeed => approachDashSpeed > 0f ? approachDashSpeed : MoveSpeed * 2f;
    public float ApproachStopDistance => Mathf.Max(0f, approachStopDistance);

    public bool IsKnockDown { get; private set; }
    public bool HasPendingSkill => pendingSkillSlot >= 0;
    public float CurrentReviveTimer => currentReviveTimer;
    public float ReviveDuration => reviveDuration;
    public bool CanAct => !IsDead && !IsKnockDown;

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

        playerAnimation = GetComponentInChildren<PlayerAnimation>(true);
        InitializeSkillRuntimes();
        passiveController = GetComponent<PlayerPassiveController>();
    }

    private void OnDestroy()
    {
        if (runtimePlayerData != null)
            runtimePlayerData.DestroyRuntimeCopy();
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (IsKnockDown)
        {
            CancelPendingSkill();
            currentReviveTimer -= deltaTime;
            if (currentReviveTimer <= 0f)
                Revive();
        }

        // Hentikan dash begitu tiba / timeout. Animasi & Animation Event tetap berjalan
        // karena sudah dipicu sejak tombol skill ditekan.
        if (isDashingToEnemy)
        {
            pendingApproachTimer -= deltaTime;
            bool arrived = Mathf.Abs(approachTargetX - transform.position.x) <= ArrivalTolerance;

            if (!CanAct || pendingApproachTimer <= 0f || arrived)
                ClearPendingApproach();
        }

        if (pendingSkillSlot >= 0)
        {
            pendingSkillTimer -= deltaTime;
            if (pendingSkillTimer <= 0f)
            {
                Debug.LogWarning("[PlayerBaseEntity] Attack Animation Event tidak terpanggil; skill dijalankan lewat fallback.", this);
                ExecutePendingSkillFromAnimationEvent();
            }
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

    // Satu runtime per slot, termasuk slot kosong (null), supaya indeks skillRuntime
    // selalu sejajar dengan equippedSkills (slot 2 = tombol E walau slot 0 dan 1 kosong).
    private void InitializeSkillRuntimes()
    {
        skillRuntime.Clear();

        if (equippedSkills == null) return;

        var session = GameSessionData.GetOrCreate();

        foreach (var skill in equippedSkills)
        {
            if (skill == null)
            {
                skillRuntime.Add(null);
                continue;
            }

            var runtime = session != null ? session.GetSkillRuntime(skill) : null;
            skillRuntime.Add(runtime ?? new SkillRuntimeData(skill));
        }
    }

    public void RedrawSkill()
    {
        var skillsManager = GameManager.Instance?.skillsManager;
        if (skillsManager == null)
        {
            Debug.LogWarning($"[{name}] RedrawSkill: skillsManager tidak ditemukan, loadout tidak diperbarui.");
            return;
        }

        // SALIN list-nya (jangan di-assign langsung). Kalau equippedSkills menunjuk list yang sama
        // dengan skillsManager.choosenSkills, pemanggilan RedrawSkill berikutnya akan menjalankan
        // equippedSkills.Clear() dan ikut menghapus pilihan skill di SkillsManager.
        equippedSkills = new List<SkillDataSO>(skillsManager.choosenSkills);

        InitializeSkillRuntimes();
    }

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

    public bool TryUseSkill(int slotIndex, Transform attackPoint, Vector2 aimDirection)
    {
        if (!CanAct) return false;

        if (slotIndex < 0 || slotIndex >= equippedSkills.Count) return false;

        var skill = equippedSkills[slotIndex];
        if (skill == null) return false;

        // skillRuntime dibuat dari equippedSkills dengan urutan yang sama.
        if (slotIndex >= skillRuntime.Count) return false;

        var runtime = skillRuntime[slotIndex];
        if (runtime == null || runtime.isOnCooldown) return false;

        // Gagal (mis. prefab belum diisi) -> cooldown tidak dimulai.
        if (!skill.Activate(this, attackPoint, aimDirection)) return false;

        // Haste (dan skillCooldownMultiplier bawaan) memengaruhi cooldown.
        runtime.StartCooldown(skill.cooldown * CooldownMultiplier);

        return true;
    }

    public bool RequestSkillWithAnimation(int slotIndex, Transform attackPoint, Vector2 aimDirection)
    {
        if (!CanAct || pendingSkillSlot >= 0 || isDashingToEnemy || slotIndex < 0 || slotIndex >= equippedSkills.Count)
            return false;

        var skillData = equippedSkills[slotIndex];
        if (skillData == null || GetSkillCooldownRemaining(slotIndex) > 0f)
            return false;

        Vector2 dir = aimDirection.sqrMagnitude > 0f ? aimDirection.normalized : Vector2.right;

        // Skill melee (bukan projectile): langsung picu animasi attack sambil melesat ke musuh terdekat.
        // Damage tetap dijalankan oleh Animation Event pada clip attack.
        if (autoApproachOnEnemy && !skillData.isProjectile && skillData.targetType != SkillTargetType.Self)
        {
            Vector3 origin = GetRaycastOrigin();
            var target = FindNearestEnemyInFront(origin, dir);
            RecordRaycastDebug(origin, dir, target);

            if (target != null)
            {
                Vector2 approachAim = BeginApproach(target, dir);
                return StartSkillWithAnimation(slotIndex, attackPoint, approachAim);
            }
        }

        return StartSkillWithAnimation(slotIndex, attackPoint, dir);
    }

    private bool StartSkillWithAnimation(int slotIndex, Transform attackPoint, Vector2 aimDirection)
    {
        var skillData = GetEquippedSkillData(slotIndex);
        if (!CanAct || skillData == null) return false;

        pendingSkillSlot = slotIndex;
        pendingAttackPoint = attackPoint;
        pendingSkillDirection = aimDirection.sqrMagnitude > 0f ? aimDirection.normalized : Vector2.right;
        pendingSkillTimer = attackEventFallbackTime;

        int variant = skillData.attackVariant;
        bool animStarted = false;

        if (skillData.animationType == AnimationType.Skill)
        {
            animStarted = playerAnimation != null && playerAnimation.PlaySkill(variant);
        }
        else
        {
            animStarted = playerAnimation != null && playerAnimation.PlayAttack(variant);
        }

        if (!animStarted)
            ExecutePendingSkillFromAnimationEvent();

        return true;
    }

    private Vector3 GetRaycastOrigin()
    {
        if (raycastOrigin != null) return raycastOrigin.position;
        return transform.position + raycastOriginOffset;
    }

    private BaseEntity FindNearestEnemyInFront(Vector3 origin, Vector2 aim)
    {
        if (raycastRange <= 0f) return null;

        Vector3 dir = new Vector3(aim.x, aim.y, 0f);
        if (dir.sqrMagnitude < 0.0001f) return null;
        dir.Normalize();

        // RaycastAll supaya musuh tetap ketemu walau ada collider non-musuh (tanah/dekor) di depannya.
        RaycastHit[] hits = Physics.RaycastAll(origin, dir, raycastRange, raycastLayers, QueryTriggerInteraction.Collide);
        BaseEntity nearest = null;
        float nearestDist = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            var entity = hits[i].collider.GetComponentInParent<BaseEntity>();
            if (entity == null || entity == this || entity.IsDead) continue;
            if (entity is PlayerBaseEntity) continue;
            if (entity.entityData == null || entity.entityData.Faction != FactionType.ENEMY) continue;

            if (hits[i].distance < nearestDist)
            {
                nearestDist = hits[i].distance;
                nearest = entity;
            }
        }

        return nearest;
    }

    private void RecordRaycastDebug(Vector3 origin, Vector2 aim, BaseEntity target)
    {
        lastRayOrigin = origin;
        lastRayDirection = new Vector3(aim.x, aim.y, 0f).normalized;
        lastRayDistance = Mathf.Max(0f, raycastRange);
        lastRayHitEnemy = target != null;
        lastRayTarget = target;
        lastRayHitPoint = target != null
            ? target.transform.position
            : origin + lastRayDirection * lastRayDistance;
    }

    private Vector2 BeginApproach(BaseEntity target, Vector2 aim)
    {
        float sign = Mathf.Sign(target.transform.position.x - transform.position.x);
        if (sign == 0f) sign = aim.x >= 0f ? 1f : -1f;

        float stop = Mathf.Max(0f, approachStopDistance);
        float desiredX = target.transform.position.x - sign * stop;
        // Jangan sampai player lewat ke sisi seberang musuh.
        if (sign > 0f) desiredX = Mathf.Min(desiredX, target.transform.position.x - 0.1f);
        else desiredX = Mathf.Max(desiredX, target.transform.position.x + 0.1f);

        isDashingToEnemy = true;
        pendingApproachTimer = approachTimeout;
        approachTargetX = desiredX;

        return sign >= 0f ? Vector2.right : Vector2.left;
    }

    /// <summary>Hentikan dash ke musuh (dipanggil PlayerController saat sudah tiba agar tidak overshoot/flicker).</summary>
    public void StopApproachDash()
    {
        ClearPendingApproach();
    }

    private void ClearPendingApproach()
    {
        isDashingToEnemy = false;
        pendingApproachTimer = 0f;
    }

    public void ExecutePendingSkillFromAnimationEvent()
    {
        if (pendingSkillSlot < 0) return;

        var gm = GameManager.Instance;
        if (gm == null || gm.gameState != GameState.Combat || gm.IsTransitioning)
        {
            ClearPendingSkill();
            return;
        }
        int slot = pendingSkillSlot;
        Transform attackOrigin = pendingAttackPoint;
        Vector2 direction = pendingSkillDirection;
        ClearPendingSkill();

        if (CanAct)
            TryUseSkill(slot, attackOrigin, direction);
    }

    /// <summary>Batalkan skill yang menunggu animation event / fase mendekat (misal saat transisi malam -> siang).</summary>
    public void CancelPendingSkill()
    {
        ClearPendingSkill();
        ClearPendingApproach();
    }

    private void ClearPendingSkill()
    {
        pendingSkillSlot = -1;
        pendingAttackPoint = null;
        pendingSkillDirection = Vector2.zero;
        pendingSkillTimer = 0f;
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawRaycastGizmos) return;

        Vector3 origin = GetRaycastOrigin();
        Vector3 dir = Application.isPlaying && lastRayDistance > 0f
            ? lastRayDirection
            : ResolveEditorRaycastDirection();
        Vector3 end = origin + dir * Mathf.Max(0f, raycastRange);
        Vector3 drawnEnd = Application.isPlaying && lastRayHitEnemy ? lastRayHitPoint : end;

        Gizmos.color = lastRayHitEnemy ? Color.red : Color.yellow;
        Gizmos.DrawLine(origin, drawnEnd);
        Gizmos.DrawWireSphere(origin, 0.12f);
        Gizmos.DrawWireSphere(drawnEnd, lastRayHitEnemy ? 0.25f : 0.12f);

        if (Application.isPlaying && lastRayHitEnemy && lastRayTarget != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(lastRayTarget.transform.position, 0.3f);
        }

        if (IsApproachingEnemy)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(new Vector3(approachTargetX, origin.y, origin.z), 0.2f);
        }
    }

    private Vector3 ResolveEditorRaycastDirection()
    {
        var controller = GetComponentInParent<PlayerController>();
        if (controller != null)
            return new Vector3(controller.EditorFacingAim.x, controller.EditorFacingAim.y, 0f);

        return transform.localScale.x < 0f ? Vector3.right : Vector3.left;
    }

    /// <summary>
    ///  Helper Methods
    /// </summary>
    public float GetSkillCooldownRemaining(int slotIndex)
    {
        if (slotIndex >= 0 && slotIndex < skillRuntime.Count)
            return skillRuntime[slotIndex].RemainingCooldown;

        return 0f;
    }

    public int CalculateDamageWithLucky(int baseDamage, out bool isLucky)
    {
        if (PlayerData != null)
            return PlayerData.CalculatedLuckyDamage(baseDamage, out isLucky);

        isLucky = false;
        return baseDamage;
    }

    public void OnEnemyKilledByPlayer() => passiveController?.HandleEnemyKilled();

    public override void ResetState()
    {
        IsKnockDown = false;
        currentReviveTimer = 0f;

        base.ResetState();
        passiveController?.StopAllPassiveEffect();
    }

    /// <summary>
    /// Memberi tahu player jika drop skill meleset (opsional untuk feedback UI/SFX).
    /// </summary>
    public void NotifySkillDropMissed(int slotIndex)
    {
        Debug.Log($"[{name}] Skill pada slot {slotIndex} di-drop di tempat yang tidak valid.");
    }

    public SkillDataSO GetEquippedSkillData(int slotIndex)
    {
        if (slotIndex >= 0 && slotIndex < equippedSkills.Count)
            return equippedSkills[slotIndex];

        return null;
    }

    public SkillDataSO GetEquippedPassiveSkill()
    {
        if (equippedSkills != null && equippedSkills.Count > SkillsManager.PassiveSlotIndex)
            return equippedSkills[SkillsManager.PassiveSlotIndex];

        return null;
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

    #endregion
}