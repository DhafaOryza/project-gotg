using UnityEngine;

[CreateAssetMenu(fileName = "NewWeaponSkillData", menuName = "Data/Weapon/Weapon Skill Data")]
public class WeaponSkillDataSO : ScriptableObject
{
    [Header("Skill")]
    public string skillId;
    public Sprite icon;
    [Min(0)] public int damageBonus;

    [Header("Animator")]
    [Min(1)] public int attackVariant = 1;

    [Header("Execution")]
    [Min(0f)] public float cooldown = 1f;
    public Vector3 hitboxSize = new Vector3(2f, 2f, 1f);
    public GameObject vfxPrefab;
    public GameObject damageTextPrefab;
    public AudioClip soundEffect;

    public virtual bool Execute(PlayerBaseEntity user, Transform attackPoint, Vector2 aimDirection)
    {
        if (!TryGetAttackContext(user, attackPoint, aimDirection, out Vector3 origin, out Vector2 direction,
                out int damage, out bool isLucky))
            return false;
        if (user.EquippedWeapon.weaponType != WeaponType.Melee)
            return false;

        Vector3 center = origin + (Vector3)(direction * (hitboxSize.x * 0.5f));
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        Collider[] hits = Physics.OverlapBox(center, hitboxSize * 0.5f, Quaternion.Euler(0f, 0f, angle));
        BaseEntity closest = null;
        float closestDistance = float.MaxValue;
        foreach (Collider hit in hits)
        {
            BaseEntity target = hit.GetComponentInParent<BaseEntity>();
            if (target == null || target == user || target is PlayerBaseEntity || target.IsDead) continue;
            float distance = (target.transform.position - origin).sqrMagnitude;
            if (distance < closestDistance) { closestDistance = distance; closest = target; }
        }
        if (closest != null) ApplyDamage(user, closest, origin, damage, isLucky);

        if (vfxPrefab != null)
        {
            GameObject fx = Instantiate(vfxPrefab, origin + (Vector3)(direction * (hitboxSize.x * 0.5f)), Quaternion.identity);

            if (direction.x < 0f)
            {
                Vector3 scale = fx.transform.localScale;
                scale.x = -Mathf.Abs(scale.x);
                fx.transform.localScale = scale;
            }
        }


        PlaySoundEffect(origin);
        return true;
    }

    protected bool TryGetAttackContext(PlayerBaseEntity user, Transform attackPoint, Vector2 aimDirection,
        out Vector3 origin, out Vector2 direction, out int damage, out bool isLucky)
    {
        origin = Vector3.zero;
        direction = Vector2.right;
        damage = 0;
        isLucky = false;
        if (user == null || user.EquippedWeapon == null) return false;

        origin = attackPoint != null ? attackPoint.position : user.transform.position;
        direction = aimDirection.sqrMagnitude > 0.0001f ? aimDirection.normalized : Vector2.right;
        int rawDamage = Mathf.Max(0, user.EquippedWeapon.baseDamage + damageBonus);
        damage = user.CalculateDamageWithLucky(rawDamage, out isLucky);
        return true;
    }

    protected void PlaySoundEffect(Vector3 position)
    {
        if (soundEffect != null) AudioManager.Instance?.PlaySfxAtPoint(soundEffect, position);
    }

    protected void ApplyDamage(PlayerBaseEntity user, BaseEntity target, Vector3 origin, int damage, bool isLucky)
    {
        target.TakeDamage(damage);
        target.ApplyKnockback(origin, 8f);
        if (damageTextPrefab != null)
        {
            Vector3 position = target.transform.position + Vector3.up * 1.5f;
            GameObject text = Instantiate(damageTextPrefab, position, Quaternion.identity);
            if (text.TryGetComponent(out FloatingDamageText floatingText)) floatingText.Setup(damage, isLucky);
        }
        if (target.IsDead || target.currentHealth <= 0f)
            user.GetComponent<PlayerPassiveController>()?.HandleEnemyKilled();
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(skillId)) skillId = name;
        attackVariant = Mathf.Max(1, attackVariant);
    }
}
