using UnityEngine;

public class EntityParticleEffect : MonoBehaviour
{
    [Header("Particle Settings")]
    [SerializeField] private GameObject hitEffectPrefab;
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 0.5f, 0f);
    [SerializeField] private float effectLifetime = 2f;

    private BaseEntity baseEntity;

    private void Awake()
    {
        baseEntity = GetComponent<BaseEntity>();
    }

    private void OnEnable()
    {
        if (baseEntity != null)
        {
            baseEntity.OnDamaged += PlayHitParticle;
        }
    }

    private void OnDisable()
    {
        if (baseEntity != null)
        {
            baseEntity.OnDamaged -= PlayHitParticle;
        }
    }

    /// <summary>
    /// Dipanggil otomatis saat event OnDamaged pada BaseEntity terpicu.
    /// </summary>
    private void PlayHitParticle(int damageAmount)
    {
        if (hitEffectPrefab == null) return;

        Vector3 spawnPosition = transform.position + spawnOffset;

        GameObject effectInstance = Instantiate(hitEffectPrefab, spawnPosition, Quaternion.identity);

        Destroy(effectInstance, effectLifetime);
    }
}