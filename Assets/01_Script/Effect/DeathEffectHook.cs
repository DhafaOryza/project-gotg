using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hook yang dipanggil melalui Animation Event.
/// Hanya menyimpan data effect; seluruh eksekusi dilakukan oleh EffectExecutor.
/// EffectType dan HitEffect didefinisikan di EffectExecutor.cs.
/// </summary>
public class DeathEffectHook : MonoBehaviour
{
    [Tooltip("Daftar effect yang dijalankan saat animation event memanggil hook ini.")]
    public List<HitEffect> effects = new List<HitEffect>();

    private EffectExecutor executor;

    private EffectExecutor Executor => executor ??= new EffectExecutor(this);

    /// <summary>
    /// Entry point Animation Event: eksekusi SEMUA effect di list sesuai urutan.
    /// Panggil method ini dari Animation Event bila semua effect harus jalan di frame yang sama.
    /// </summary>
    public void PlayDeathEffect()
    {
        Executor.ExecuteEffects(effects);
    }

    /// <summary>
    /// Entry point Animation Event: eksekusi satu effect berdasarkan type-nya di list.
    /// Berguna kalau tiap effect harus dipicu di frame animation yang berbeda.
    /// </summary>
    public void PlayDeathEffect(EffectType type)
    {
        Executor.ExecuteEffect(type, effects);
    }

    private void OnDisable()
    {
        // Hentikan flash yang masih berjalan supaya renderer tidak tertinggal putih.
        executor?.Cancel();
    }

    #region Gizmos

    private void OnDrawGizmos()
    {
        if (effects == null) return;

        foreach (HitEffect effect in effects)
        {
            if (effect == null || effect.type != EffectType.HitImpact) continue;

            Vector3 spawnPosition = transform.TransformPoint(effect.spawnPoint);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(spawnPosition, 0.25f);
        }
    }

    #endregion
}