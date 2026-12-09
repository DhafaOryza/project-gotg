using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.VFX;

public enum EffectType
{
    None,
    HitStop,
    HitShake,
    HitFlash,
    HitImpact,
}

[System.Serializable]
public class HitEffect
{
    [Tooltip("Jenis effect yang dijalankan. Field di bawahnya mengikuti type yang dipilih.")]
    public EffectType type = EffectType.None;

    [Header("Hit Stop Properties")]
    [Tooltip("Durasi freeze (detik, real time) untuk effect bertipe HitStop.")]
    [Min(0f)] public float hitStopDuration = 0.05f;

    [Header("Hit Shake Properties")]
    public CameraEffectsManager cameraEffectsManager;

    [Header("Hit Flash Properties")]
    [Tooltip("Hanya dipakai oleh HitFlash: durasi flash (detik).")]
    public MeshRenderer currentMeshRenderer;
    [Min(0f)] public float hitFlashDuration = 0.1f;

    [Header("Hit Impact Properties")]
    [Tooltip("Hanya dipakai oleh HitImpact: prefab VFX yang di-spawn saat hit.")]
    public GameObject prefab;

    [Tooltip("Hanya dipakai oleh HitImpact: offset posisi lokal dari entity. (0,0,0) = posisi entity.")]
    public Vector3 spawnPoint;

    [Tooltip("Hanya dipakai oleh HitImpact: jeda (detik) sebelum VFX di-spawn.")]
    [Min(0f)]
    public float delay;
}

public class HitEffectHook : MonoBehaviour
{
    private static readonly int BlackTintPropertyId = Shader.PropertyToID("_Black");

    [Tooltip("Daftar effect yang dijalankan saat animation event memanggil hook ini.")]
    public List<HitEffect> effects = new List<HitEffect>();

    private Coroutine hitStopRoutine;
    private float hitStopEndTime;

    private MaterialPropertyBlock flashPropertyBlock;
    private MeshRenderer activeFlashRenderer;
    private Coroutine flashRoutine;

    /// <summary>
    /// Entry point Animation Event: eksekusi SEMUA effect di list sesuai urutannya.
    /// Panggil method ini dari Animation Event bila semua effect harus jalan di frame yang sama.
    /// </summary>
    public void PlayEffects()
    {
        if (effects == null) return;

        foreach (HitEffect effect in effects)
            ExecuteEffect(effect);
    }

    /// <summary>
    /// Entry point Animation Event: eksekusi satu effect berdasarkan index-nya di list.
    /// Berguna kalau tiap effect harus dipicu di frame animation yang berbeda.
    /// </summary>
    public void PlayEffect(EffectType type)
    {
        if (effects == null) return;

        foreach (HitEffect effect in effects)
        {
            if (effect.type == type)
            {
                ExecuteEffect(effect);
                return;
            }
        }

        Debug.LogWarning($"[HitEffectHook] Tidak ada effect dengan type {type} di list.", this);
    }

    private void ExecuteEffect(HitEffect effect)
    {
        if (effect == null) return;

        switch (effect.type)
        {
            case EffectType.HitStop:
                PlayHitStop(effect.hitStopDuration);
                break;

            case EffectType.HitShake:
                PlayHitShake(effect);
                break;

            case EffectType.HitFlash:
                PlayHitFlash(effect);
                break;

            case EffectType.HitImpact:
                PlayHitImpact(effect);
                break;

            // EffectType.None sengaja tidak melakukan apa-apa.
        }
    }

    private void PlayHitStop(float duration)
    {
        if (duration <= 0f || !gameObject.activeInHierarchy) return;

        CameraEffectsManager manager = CameraEffectsManager.Instance;
        if (manager != null)
        {
            manager.PlayHitStop(duration);
            return;
        }

        // Extend active freeze without pushing an extra freeze count.
        hitStopEndTime = Mathf.Max(hitStopEndTime, Time.realtimeSinceStartup + duration);

        if (hitStopRoutine == null)
        {
            TimeScaleManager.PushFreeze(0f);
            hitStopRoutine = StartCoroutine(HitStopRoutine());
        }
    }

    private IEnumerator HitStopRoutine()
    {
        // Real time, supaya durasi freeze tetap akurat walau timeScale = 0.
        while (Time.realtimeSinceStartup < hitStopEndTime)
            yield return null;

        hitStopRoutine = null;
        hitStopEndTime = 0f;
        TimeScaleManager.PopFreeze();
    }

    private void PlayHitFlash(HitEffect effect)
    {
        if (effect.hitFlashDuration <= 0f || !gameObject.activeInHierarchy || effect.currentMeshRenderer == null) return;

        MeshRenderer target = effect.currentMeshRenderer;
        if (target == null)
        {
            Debug.LogWarning("[HitEffectHook] HitFlash tidak memiliki MeshRenderer.", this);
            return;
        }

        bool supportsBlackTint = false;
        foreach (Material material in target.sharedMaterials)
        {
            if (material != null && material.HasProperty(BlackTintPropertyId))
            {
                supportsBlackTint = true;
                break;
            }
        }

        if (!supportsBlackTint)
        {
            Debug.LogWarning("[HitEffectHook] Material HitFlash tidak memiliki properti _Black.", target);
            return;
        }

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            RestoreBlackTint();
        }

        activeFlashRenderer = target;
        flashRoutine = StartCoroutine(HitFlashRoutine(target, effect.hitFlashDuration));
    }

    private void PlayHitShake(HitEffect effect)
    {
        if (!gameObject.activeInHierarchy) return;

        CameraEffectsManager target = effect.cameraEffectsManager != null
            ? effect.cameraEffectsManager
            : CameraEffectsManager.Instance;

        if (target == null)
        {
            Debug.LogWarning("[HitEffectHook] HitShake tidak memiliki CameraEffectsManager.", this);
            return;
        }

        target.PlayHitShake();
    }

    private IEnumerator HitFlashRoutine(MeshRenderer target, float duration)
    {
        SetBlackTint(target, Color.white);

        yield return new WaitForSecondsRealtime(duration);

        if (activeFlashRenderer == target)
            RestoreBlackTint();

        flashRoutine = null;
    }

    private void SetBlackTint(MeshRenderer target, Color color)
    {
        if (target == null) return;

        if (flashPropertyBlock == null)
            flashPropertyBlock = new MaterialPropertyBlock();

        target.GetPropertyBlock(flashPropertyBlock);
        flashPropertyBlock.SetColor(BlackTintPropertyId, color);
        target.SetPropertyBlock(flashPropertyBlock);
    }

    private void RestoreBlackTint()
    {
        if (activeFlashRenderer != null)
            SetBlackTint(activeFlashRenderer, Color.black);

        activeFlashRenderer = null;
    }

    private void PlayHitImpact(HitEffect effect)
    {
        if (effect.prefab == null)
        {
            Debug.LogWarning("[HitEffectHook] HitImpact tidak punya prefab, effect dilewati.", this);
            return;
        }

        if (effect.delay > 0f)
            StartCoroutine(SpawnImpactAfterDelay(effect));
        else
            SpawnImpact(effect);
    }

    private IEnumerator SpawnImpactAfterDelay(HitEffect effect)
    {
        yield return new WaitForSecondsRealtime(effect.delay);

        if (effect == null || effect.prefab == null) yield break;

        SpawnImpact(effect);
    }

    private void SpawnImpact(HitEffect effect)
    {
        Vector3 spawnPosition = transform.TransformPoint(effect.spawnPoint);

        GameObject spawned = Instantiate(effect.prefab, spawnPosition, transform.rotation);

        // Pastikan VFX Graph ikut main, karena prefab hasil Instantiate belum tentu auto-play.
        foreach (VisualEffect visualEffect in spawned.GetComponentsInChildren<VisualEffect>(true))
        {
            visualEffect.Reinit();
            visualEffect.Play();
        }

        Destroy(spawned, GetVfxLifetime(spawned));
    }

    /// <summary>
    /// Menghitung umur VFX dari ParticleSystem di dalamnya, fallback 2 detik
    /// (sama dengan lifetime VFX melee di SkillDataSO).
    /// </summary>
    private static float GetVfxLifetime(GameObject vfx)
    {
        float lifetime = 0f;

        foreach (ParticleSystem particleSystem in vfx.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particleSystem.main;
            lifetime = Mathf.Max(lifetime, main.duration + main.startLifetime.constantMax);
        }

        return lifetime > 0f ? lifetime + 0.1f : 2f;
    }

    private void OnDisable()
    {
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }
        RestoreBlackTint();

        // Jangan tinggalkan game dalam keadaan freeze kalau object dimatikan saat hit stop berjalan.
        if (hitStopRoutine == null) return;

        StopCoroutine(hitStopRoutine);
        hitStopRoutine = null;
        hitStopEndTime = 0f;
        TimeScaleManager.PopFreeze();
    }

    #region Gizmos

    void OnDrawGizmos()
    {
        foreach (HitEffect effect in effects)
        {
            if (effect == null || effect.type != EffectType.HitImpact) continue;

            Vector3 spawnPosition = transform.TransformPoint(effect.spawnPoint);

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(spawnPosition, 0.5f);
        }
    }

    #endregion
}