using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.VFX;

/// <summary>
/// Jenis effect yang bisa dipilih di HitEffectHook dan DeathEffectHook.
/// </summary>
public enum EffectType
{
    None,
    HitStop,
    HitShake,
    HitFlash,
    HitImpact,
}

/// <summary>
/// Data satu effect untuk disimpan di Inspector (dipakai HitEffectHook dan DeathEffectHook).
/// Field yang tampil di Inspector mengikuti <see cref="EffectType"/> terpilih (diatur HitEffectDrawer).
/// </summary>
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
    [Tooltip("Hanya dipakai oleh HitImpact: prefab VFX yang di-spawn.")]
    [FormerlySerializedAs("VFXPrefab")] // nama lama field ini di DeathEffect
    public GameObject prefab;

    [Tooltip("Hanya dipakai oleh HitImpact: offset posisi lokal dari entity. (0,0,0) = posisi entity.")]
    public Vector3 spawnPoint;

    [Tooltip("Hanya dipakai oleh HitImpact: jeda (detik) sebelum VFX di-spawn.")]
    [Min(0f)]
    public float delay;
}

/// <summary>
/// Tempat semua fungsi eksekusi effect (hit stop, camera shake, hit flash, spawn VFX).
/// HitEffectHook dan DeathEffectHook hanya menyimpan data effect (input) lalu memanggil class ini.
///
/// Satu instance dibuat per hook. Host dipakai untuk menjalankan coroutine
/// dan sebagai origin (posisi + rotasi) saat spawn VFX.
/// </summary>
public class EffectExecutor
{
    private const float FallbackVfxLifetime = 2f;
    private static readonly int BlackColorId = Shader.PropertyToID("_Black");

    private readonly MonoBehaviour host;

    // State hit flash (satu flash aktif per executor).
    private MaterialPropertyBlock flashPropertyBlock;
    private MeshRenderer activeFlashRenderer;
    private Coroutine flashRoutine;

    public EffectExecutor(MonoBehaviour host)
    {
        this.host = host;
    }

    private bool IsHostActive => host != null && host.gameObject.activeInHierarchy;

    #region Eksekusi Data Effect

    /// <summary>Jalankan SEMUA effect di list sesuai urutan.</summary>
    public void ExecuteEffects(IList<HitEffect> effects)
    {
        if (effects == null) return;

        for (int i = 0; i < effects.Count; i++)
            ExecuteEffect(effects[i]);
    }

    /// <summary>Jalankan effect pertama di list yang type-nya cocok.</summary>
    public void ExecuteEffect(EffectType type, IList<HitEffect> effects)
    {
        if (effects == null) return;

        for (int i = 0; i < effects.Count; i++)
        {
            HitEffect effect = effects[i];
            if (effect == null || effect.type != type) continue;

            ExecuteEffect(effect);
            return;
        }
    }

    /// <summary>Jalankan satu effect sesuai type-nya.</summary>
    public void ExecuteEffect(HitEffect effect)
    {
        if (effect == null || !IsHostActive) return;

        switch (effect.type)
        {
            case EffectType.HitStop:
                PlayHitStop(effect.hitStopDuration);
                break;

            case EffectType.HitShake:
                PlayHitShake(effect.cameraEffectsManager);
                break;

            case EffectType.HitFlash:
                PlayHitFlash(ResolveFlashRenderer(effect), effect.hitFlashDuration);
                break;

            case EffectType.HitImpact:
                SpawnVfx(effect.prefab, effect.spawnPoint, effect.delay);
                break;
        }
    }

    #endregion

    #region Fungsi Effect

    /// <summary>
    /// Freeze singkat (real time). Dijalankan lewat CameraEffectsManager supaya ikut
    /// TimeScaleManager dan mengikuti pengaturan Shake di Settings.
    /// </summary>
    public void PlayHitStop(float duration)
    {
        if (duration <= 0f || !IsHostActive) return;

        if (SettingsManager.Instance != null && !SettingsManager.Instance.ShakeEnabled) return;

        CameraEffectsManager cameraEffects = ResolveCameraEffects(null);
        if (cameraEffects == null)
        {
            Debug.LogWarning("[EffectExecutor] HitStop dilewati: CameraEffectsManager tidak ditemukan.", host);
            return;
        }

        cameraEffects.PlayHitStop(duration);
    }

    /// <summary>Camera shake standar. preferred boleh null (dicari otomatis).</summary>
    public void PlayHitShake(CameraEffectsManager preferred = null)
    {
        if (!IsHostActive) return;

        CameraEffectsManager cameraEffects = ResolveCameraEffects(preferred);
        if (cameraEffects == null)
        {
            Debug.LogWarning("[EffectExecutor] HitShake dilewati: CameraEffectsManager tidak ditemukan.", host);
            return;
        }

        cameraEffects.PlayHitShake();
    }

    /// <summary>Flash putih (lewat property _Black) pada renderer selama duration detik (real time).</summary>
    public void PlayHitFlash(MeshRenderer target, float duration)
    {
        if (target == null || duration <= 0f || !IsHostActive) return;

        // Flash sebelumnya dihentikan dan dikembalikan ke warna normal dulu.
        if (flashRoutine != null)
        {
            host.StopCoroutine(flashRoutine);
            flashRoutine = null;
            RestoreBlackTint();
        }

        activeFlashRenderer = target;
        flashRoutine = host.StartCoroutine(HitFlashRoutine(target, duration));
    }

    /// <summary>
    /// Spawn prefab VFX di host.TransformPoint(localOffset) dengan rotasi host.
    /// VFX Graph di dalamnya di-Reinit + Play, lalu object dihapus setelah lifetime-nya habis.
    /// delay (detik, real time) menunda spawn.
    /// </summary>
    public void SpawnVfx(GameObject prefab, Vector3 localOffset, float delay = 0f)
    {
        if (prefab == null)
        {
            Debug.LogWarning("[EffectExecutor] Spawn VFX dilewati: prefab kosong.", host);
            return;
        }

        if (!IsHostActive) return;

        if (delay > 0f)
            host.StartCoroutine(SpawnVfxAfterDelay(prefab, localOffset, delay));
        else
            SpawnVfxNow(prefab, localOffset);
    }

    /// <summary>Hentikan flash yang sedang berjalan dan kembalikan warna. Panggil dari OnDisable hook.</summary>
    public void Cancel()
    {
        if (flashRoutine != null && host != null)
            host.StopCoroutine(flashRoutine);

        flashRoutine = null;
        RestoreBlackTint();
    }

    /// <summary>
    /// Umur VFX dari ParticleSystem di dalamnya. Kalau ada VFX Graph, minimal 2 detik
    /// (VFX Graph tidak bisa dibaca durasinya). Fallback 2 detik.
    /// </summary>
    public static float GetVfxLifetime(GameObject vfx)
    {
        float lifetime = 0f;

        foreach (ParticleSystem particleSystem in vfx.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particleSystem.main;
            lifetime = Mathf.Max(lifetime, main.duration + main.startLifetime.constantMax);
        }

        if (vfx.GetComponentInChildren<VisualEffect>(true) != null)
            lifetime = Mathf.Max(lifetime, FallbackVfxLifetime);

        return lifetime > 0f ? lifetime + 0.1f : FallbackVfxLifetime;
    }

    #endregion

    #region Internal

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
        flashPropertyBlock.SetColor(BlackColorId, color);
        target.SetPropertyBlock(flashPropertyBlock);
    }

    private void RestoreBlackTint()
    {
        if (activeFlashRenderer != null)
            SetBlackTint(activeFlashRenderer, Color.black);

        activeFlashRenderer = null;
    }

    private IEnumerator SpawnVfxAfterDelay(GameObject prefab, Vector3 localOffset, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);

        if (prefab == null || host == null) yield break;

        SpawnVfxNow(prefab, localOffset);
    }

    private void SpawnVfxNow(GameObject prefab, Vector3 localOffset)
    {
        Transform origin = host.transform;
        Vector3 position = origin.TransformPoint(localOffset);

        GameObject spawned = UnityEngine.Object.Instantiate(prefab, position, origin.rotation);

        // Pastikan VFX Graph ikut main, karena prefab hasil Instantiate belum tentu auto-play.
        foreach (VisualEffect visualEffect in spawned.GetComponentsInChildren<VisualEffect>(true))
        {
            visualEffect.Reinit();
            visualEffect.Play();
        }

        UnityEngine.Object.Destroy(spawned, GetVfxLifetime(spawned));
    }

    private MeshRenderer ResolveFlashRenderer(HitEffect effect)
    {
        if (effect.currentMeshRenderer != null) return effect.currentMeshRenderer;

        return host != null ? host.GetComponentInChildren<MeshRenderer>(true) : null;
    }

    private static CameraEffectsManager ResolveCameraEffects(CameraEffectsManager preferred)
    {
        if (preferred != null) return preferred;
        if (CameraEffectsManager.Instance != null) return CameraEffectsManager.Instance;

        return UnityEngine.Object.FindAnyObjectByType<CameraEffectsManager>();
    }

    #endregion
}