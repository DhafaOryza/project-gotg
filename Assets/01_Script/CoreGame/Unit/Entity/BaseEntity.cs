using System;
using System.Collections;
using UnityEngine;

public class BaseEntity : MonoBehaviour, IDamageable, IHealthSource
{
    [Header ("Blueprint Entity")]
    public EntityDataSO entityData;

    // Bonus Stats
    public int bonusMaxHP;

    public int maxHealth { get; private set; }
    public int currentHealth;

    public bool IsDead { get; protected set; }

    [Header ("Knockback Setting")]
    [SerializeField] protected float defaultKnockbackDuration = 0.2f;
    [NonSerialized] protected Rigidbody rb;
    public bool IsKnockedBack { get; private set; }

    [Header ("Attack Cooldown")]
    [SerializeField] protected float defaultAttackCooldown = 0.5f;
    // Time.time saat serangan boleh dipakai lagi. 0 = siap.
    float attackReadyTime;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public float AttackCooldownRemaining => Mathf.Max(0f, attackReadyTime - Time.time);
    public bool IsAttackOnCooldown => AttackCooldownRemaining > 0f;


    public event Action<int, int> OnHealthChanged; // current, max
    public event Action<int> OnDamaged;             // damage amount
    public event Action OnDied;

    protected virtual void Awake()
    {
        maxHealth = CalcMaxHP();
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody>();
    }

    void OnValidate()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public virtual void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0) return;

        currentHealth = Mathf.Max(0, currentHealth - amount);
        // Kena hit mengosongkan cooldown serangan, jadi entity bisa langsung menyerang lagi.
        ResetAttackCooldown();
        OnDamaged?.Invoke(amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0)
            Die();
    }

    protected void NotifyDamaged(int amount)
    {
        OnDamaged?.Invoke(amount);
    }

    public virtual void Heal(int amount)
    {
        if (IsDead || amount <= 0) return;

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    // Dipakai Morning Management ("Memulihkan HP player")
    public virtual void ResetState()
    {
        IsDead = false;
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    protected virtual void Die()
    {
        if (IsDead) return;

        IsDead = true;
        OnDied?.Invoke();
    }

    protected virtual void HandleDeathOrKnockdown()
    {
        Die();
    }

    /// <summary>
    /// Kosongkan cooldown serangan (siap menyerang lagi).
    /// Override di PlayerBaseEntity / EnemyBaseEntity kalau cooldown disimpan di subclass.
    /// </summary>
    public virtual void ResetAttackCooldown()
    {
        attackReadyTime = 0f;
    }

    /// <summary>
    /// Mulai cooldown serangan. duration &lt; 0 memakai defaultAttackCooldown.
    /// </summary>
    public virtual void StartAttackCooldown(float duration = -1f)
    {
        float cooldown = duration >= 0f ? duration : defaultAttackCooldown;
        attackReadyTime = cooldown > 0f ? Time.time + cooldown : 0f;
    }

    public virtual void ApplyKnockback(Vector3 sourcePosition, float force = 8f)
    {
        if (IsDead || force <= 0)
            return;

        if (rb == null)
            rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            float dirX = transform.position.x - sourcePosition.x;
            float SignX = Mathf.Abs(dirX) > 0.01f ? Mathf.Sign(dirX) : 1f;

            Vector3 knockbackDir = new Vector3(dirX, 0.4f, 0f).normalized;

            Vector3 vel = rb.linearVelocity;
            vel.x = knockbackDir.x * force;
            vel.y = knockbackDir.y * force;
            rb.linearVelocity = vel;

            StopCoroutine(nameof(KnockbackRoutine));
            StartCoroutine(KnockbackRoutine(defaultKnockbackDuration));
        }

    }



    #region Additional Stats

    /// <summary>
    /// Poin Vitality tambahan di luar entityData.baseVitality (dari AdditionalStatsSO).
    /// Di-override oleh entity yang punya stat tambahan, mis. PlayerBaseEntity.
    /// </summary>
    protected virtual int GetAdditionalVitality() => 0;

    /// <summary>
    /// Hitung ulang max HP, mis. setelah stat tambahan berubah.
    /// Max naik -> HP saat ini ikut naik sebesar selisihnya. Max turun -> HP dipotong sampai batas baru.
    /// </summary>
    public void RecalculateMaxHealth()
    {
        int previousMax = maxHealth;
        maxHealth = CalcMaxHP();

        if (maxHealth > previousMax && !IsDead)
            currentHealth += maxHealth - previousMax;

        currentHealth = Mathf.Min(currentHealth, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    #endregion

    #region Helper

    private int CalcMaxHP()
    {
        // entityData bisa null kalau GameSessionData/Registry ternyata tidak menyediakan PlayerDataSO
        // sama sekali (mis. lupa isi Registry asset) -> jangan crash, fallback ke 1 HP dan kasih tau lewat log.
        if (entityData == null)
        {
            Debug.LogError($"[{name}] entityData belum ter-set (GameSessionData/Registry tidak menyediakan PlayerDataSO). MaxHP di-default ke 1.");
            return 1;
        }

        // Vitality tambahan (AdditionalStatsSO) ikut dihitung ke max HP.
        float vitality = entityData.baseVitality + GetAdditionalVitality();
        int baseHp = Mathf.Max(1, Mathf.RoundToInt(vitality * entityData.hpPerVitality) + bonusMaxHP);
        return baseHp;
    }

    private IEnumerator KnockbackRoutine(float duration)
    {
        IsKnockedBack = true;
        yield return new WaitForSeconds(duration);
        IsKnockedBack = false;
    }

    #endregion
}