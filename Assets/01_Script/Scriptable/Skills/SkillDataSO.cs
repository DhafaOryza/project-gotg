using UnityEngine;
using UnityEngine.Serialization;

public enum SkillTargetType
{
    Enemy,
    Self,
    Any
}

public enum SkillExecutionType
{
    Active,
    Passive
}

public enum AnimationType
{
    Attack,
    Skill
}

[CreateAssetMenu(fileName = "NewSkillData", menuName = "Data/Skill/Skill Data")]
public class SkillDataSO : ScriptableObject
{
    [Header("General Info")]
    public string skillId;
    public string displayName;
    [TextArea] public string description;
    public int baseValue;

    [Header("UI Progression & Level")]
    public int currentLevel = 1;
    public int maxLevel = 5;
    public int upgradeCost = 500;

    [Header("Skill Tier & Type")]
    [Range(1, 4)]
    public int tier = 1;
    public TypeRange typeRange;
    public SkillType skillType;
    public TargetMode targetMode;
    public bool isProjectile = false;

    [Header("Execution Mode")]
    public SkillExecutionType executionType = SkillExecutionType.Active;

    [Header("Attack Animation")]
    [Tooltip("Jenis animasi: Attack (pakai parameter Attack/Attack Variant) atau Skill (pakai parameter Skill/Skill Variant).")]
    public AnimationType animationType = AnimationType.Attack;

    [Tooltip("Nomor varian pada Base_Player_Controller. Jika AnimationType=Attack → pakai \"Attack Variant\" (1=Attack_001). Jika Skill → pakai \"Skill Variant\" (1=Skill_001).")]
    [Min(0)]
    public int attackVariant = 1;

    [Header("UI & Visual")]
    public Sprite icon;

    [Header("Purchase")]
    public int price = 100;

    [Header("Progression Default")]
    [Tooltip("true = belum dibeli; false = sudah dibeli dan bisa dipakai di Skill Loadout.")]
    public bool locked = true;

    /// <summary>Raised when a skill is bought, so open UI panels can refresh.</summary>
    public static event System.Action<SkillDataSO> OnPurchased;

    /// <summary>A skill is owned once it is no longer locked.</summary>
    public bool IsPurchased
    {
        get
        {
            var session = GameSessionData.Instance;
            if (session != null) return session.IsSkillPurchased(this);
            return !locked;
        }
    }

    /// <summary>Marks this skill as bought and notifies any listening UI.</summary>
    public void MarkAsPurchased()
    {
        // Config asset is never mutated. Purchase lives in GameSessionData runtime state.
        var session = GameSessionData.Instance ?? GameSessionData.GetOrCreate();
        if (session != null) session.Purchase(skillId);
    }

    public static void NotifyPurchased(SkillDataSO skill)
    {
        if (skill != null) OnPurchased?.Invoke(skill);
    }


    [Header("Targeting & Cooldown")]
    public SkillTargetType targetType = SkillTargetType.Enemy;
    public float cooldown = 3f;
    public Color skillColor = Color.white;

    [Header("Range hitbox")]
    public float maxRange = 2f;
    public Vector3 HitboxSize = new Vector3(2f, 2f, 1f);

    [Header("Visual Prefabs")]
    public GameObject skillPrefab;
    public GameObject ghostPreviewPrefab;
    public GameObject damageTextPrefab;
    [FormerlySerializedAs("VfxPrefab")]
    [Tooltip("VFX untuk skill. Jika projectile, VFX akan menjadi child dari projectile.")]
    public GameObject vfxPrefab;
    [Tooltip("Offset world-space (tidak ikut rotasi aim) untuk posisi spawn VFX melee. Pakai Y negatif untuk efek yang menempel ke tanah (mis. Hammer Smash).")]
    public Vector3 meleeVfxSpawnOffset = Vector3.zero;
    [Tooltip("Jarak dorong tambahan ke depan (mengikuti arah hadap/aim horizontal) agar efek tidak terlalu menempel ke player.")]
    public float meleeVfxForwardDistance = 0f;

    [Header("SFX Audio Clips")]
    public AudioClip clip;

    /// <summary>
    /// Fungsi untuk menaikkan level skill saat tombol Upgrade ditekan di UI.
    /// </summary>
    public void LevelUp()
    {
        // Config asset is never mutated. Level lives in GameSessionData runtime state.
        var session = GameSessionData.Instance ?? GameSessionData.GetOrCreate();
        if (session != null) session.LevelUpSkill(skillId);
    }

    public bool Activate(BaseEntity user, Transform attackPoint, Vector2 aimDirection)
    {
        Vector3 spawnPos = attackPoint != null ? attackPoint.position : user.transform.position;
        float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
        Quaternion rotation = Quaternion.Euler(0f, 0f, angle);

        bool isLucky = false;
        int finalDamage = baseValue;

        if (user is PlayerBaseEntity playerUser)
            finalDamage = user != null ? playerUser.CalculateDamageWithLucky(baseValue, out isLucky) : baseValue;

        if (isProjectile)
        {
            if (skillPrefab == null)
            {
                Debug.LogWarning($"[{displayName}] Prefab Projectile belum diisi!");
                return false;
            }

            GameObject spawned = Instantiate(skillPrefab, spawnPos, rotation);
            if (spawned.TryGetComponent(out SkillProjectile projectile))
            {
                bool isAOE = (targetMode == TargetMode.AOE_TARGET);
                projectile.Setup(user, finalDamage, maxRange, isAOE, isLucky, damageTextPrefab);
            }

            SpawnProjectileVfx(spawned);
            PlaySfx(spawnPos);
            return true;
        }

        if (vfxPrefab != null)
        {
            Vector3 fxPos = spawnPos + meleeVfxSpawnOffset;
            float dirX;
            if (user != null)
            {
                float dx = attackPoint != null ? attackPoint.position.x - user.transform.position.x : aimDirection.x;
                dirX = Mathf.Abs(dx) > 0.001f ? Mathf.Sign(dx) : (Mathf.Abs(aimDirection.x) > 0.01f ? Mathf.Sign(aimDirection.x) : 1f);
            }
            else
            {
                dirX = Mathf.Abs(aimDirection.x) > 0.01f ? Mathf.Sign(aimDirection.x) : 1f;
            }

            if (meleeVfxForwardDistance != 0f)
                fxPos.x += dirX * meleeVfxForwardDistance;

            GameObject fx = Instantiate(vfxPrefab, fxPos, Quaternion.identity);

            // Mirror for left-facing attacks (no Z rotation, so no vertical flip).
            if (dirX < 0f)
            {
                Vector3 scale = fx.transform.localScale;
                scale.x = -Mathf.Abs(scale.x);
                fx.transform.localScale = scale;
            }

            Destroy(fx, 2f);
        }

        PlaySfx(spawnPos);

        Vector3 boxCenter = spawnPos + (Vector3)(aimDirection.normalized * (maxRange * 0.5f));
        Collider[] hits = Physics.OverlapBox(boxCenter, HitboxSize * 0.5f, rotation);

        if (targetMode == TargetMode.SINGLE_TARGET)
        {
            BaseEntity closestTarget = null;
            float closestDistance = float.MaxValue;

            foreach (var hit in hits)
            {
                var target = hit.GetComponentInParent<BaseEntity>();
                if (target != null && target != user && !(target is PlayerBaseEntity))
                {
                    float dist = Vector3.Distance(spawnPos, target.transform.position);
                    if (dist < closestDistance)
                    {
                        closestDistance = dist;
                        closestTarget = target;
                    }
                }
            }

            if (closestTarget != null)
            {
                closestTarget?.TakeDamage(finalDamage);
                closestTarget?.ApplyKnockback(spawnPos, force: 8f);
                ShowDamageText(closestTarget.transform.position, finalDamage, isLucky);

                if ((closestTarget.currentHealth <= 0 || closestTarget.IsDead) && user is PlayerBaseEntity playeruser)
                {
                    // Debug.Log("<color=green>[KILL DETECTED] Single target musuh tewas!</color>");
                    playeruser.OnEnemyKilledByPlayer();
                }
            }

        }
        else
        {
            foreach (var hit in hits)
            {
                var target = hit.GetComponentInParent<BaseEntity>();
                if (target != null && target != user && !(target is PlayerBaseEntity))
                {
                    target.TakeDamage(finalDamage);
                    target?.ApplyKnockback(spawnPos, force: 8f);
                    ShowDamageText(target.transform.position, finalDamage, isLucky);

                    if ((target.currentHealth <= 0 || target.IsDead) && user != null && user is PlayerBaseEntity playerAoeUser)
                    {
                        // Debug.Log("<color=green>[KILL DETECTED] AOE target musuh tewas!</color>");
                        playerAoeUser.OnEnemyKilledByPlayer();
                    }
                }
            }
        }

        return true;
    }

    private void SpawnProjectileVfx(GameObject projectile)
    {
        if (vfxPrefab == null || projectile == null) return;

        Instantiate(vfxPrefab, projectile.transform.position, projectile.transform.rotation, projectile.transform);
    }

    public void ShowDamageText(Vector3 targetPos, int damage, bool isLucky)
    {
        if (damageTextPrefab == null) return;
        Vector3 spawnPos = targetPos + Vector3.up * 1.5f + new Vector3(Random.Range(-0.3f, 0.3f), 0f, 0f);
        GameObject textGO = Instantiate(damageTextPrefab, spawnPos, Quaternion.identity);

        if (textGO.TryGetComponent(out FloatingDamageText floatText))
            floatText.Setup(damage, isLucky);
    }

    /// <summary>
    /// Checks if this skill can appear in the skill tree. Tier 1 is always available;
    /// higher tiers require at least one purchased skill from the previous tier.
    /// </summary>
    public bool CanUnlock(GameSessionData sessionData)
    {
        if (tier == 1) return true;

        int targetTier = tier - 1;
        if (sessionData == null || sessionData.skills == null) return false;

        int purchasedPreviousTierCount = sessionData.skills.FindAll(
            s => s != null && s.tier == targetTier && sessionData.IsSkillPurchased(s)).Count;

        return purchasedPreviousTierCount >= 1;
    }

    /// <summary>
    /// Hooks this skill's audio clip to AudioManager.PlaySfx().
    /// </summary>
    public void PlaySfx(Vector3 position)
    {
        if (clip == null)
        {
            Debug.LogWarning($"[{displayName}] SFX clip is not assigned.");
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            Debug.LogWarning($"[{displayName}] AudioManager instance not found.");
            return;
        }

        audioManager.PlaySfxAtPoint(clip, position);
    }
}