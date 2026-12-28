using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "NewWeaponRangeSkillData", menuName = "Data/Weapon/Weapon Range Skill Data")]
public class WeaponSkillRangeDataSO : WeaponSkillDataSO
{
    [Header("Range")]
    public GameObject projectilePrefab;
    [FormerlySerializedAs("range")]
    [Min(0f)] public float maxRange = 8f;

    public override bool Execute(PlayerBaseEntity user, Transform attackPoint, Vector2 aimDirection)
    {
        if (!TryGetAttackContext(user, attackPoint, aimDirection, out Vector3 origin,
                out Vector2 direction, out int damage, out bool isLucky))
            return false;
        if (user.EquippedWeapon.weaponType != WeaponType.Ranged || projectilePrefab == null)
            return false;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        GameObject projectileObject = Instantiate(projectilePrefab, origin, Quaternion.Euler(0f, 0f, angle));
        if (!projectileObject.TryGetComponent(out SkillProjectile projectile))
        {
            Destroy(projectileObject);
            Debug.LogWarning($"[{name}] Projectile prefab harus memiliki SkillProjectile.", this);
            return false;
        }

        projectile.Setup(user, damage, maxRange, false, isLucky, damageTextPrefab);
        if (vfxPrefab != null)
            Instantiate(vfxPrefab, projectileObject.transform.position, projectileObject.transform.rotation, projectileObject.transform);
        PlaySoundEffect(origin);
        return true;
    }

    private void OnValidate()
    {
        maxRange = Mathf.Max(0f, maxRange);
    }
}
