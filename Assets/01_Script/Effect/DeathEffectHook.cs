using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DeathEffect
{
    [Tooltip("VFX prefab when the entity dies.")]
    public GameObject VFXPrefab;

    [Tooltip("Local spawn offset relative to the entity. (0,0,0) spawns at the entity's position.")]
    public Vector3 spawnPoint;
}

public class DeathEffectHook : MonoBehaviour
{
    public List<DeathEffect> effects = new List<DeathEffect>();

    public void PlayDeathEffect()
    {
        foreach (DeathEffect effect in effects)
        {
            Vector3 spawnPosition = transform.TransformPoint(effect.spawnPoint);
            Instantiate(effect.VFXPrefab, spawnPosition, transform.rotation);
        }
    }

    #region Gizmos

    private void OnDrawGizmos()
    {
        foreach (DeathEffect effect in effects)
        {
            Vector3 spawnPosition = transform.TransformPoint(effect.spawnPoint);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(spawnPosition, 0.25f);
        }
    }

    #endregion
}
