using UnityEngine;
using UnityEngine.VFX;

/// <summary>
/// Menjalankan VFX Graph + semua ParticleSystem pada prefab HealSpell_Enhanced secara bersamaan.
/// Otomatis main saat prefab aktif. Aktifkan Loop kalau efeknya dipakai sebagai aura yang terus menyala.
/// </summary>
public class VFXScript : MonoBehaviour
{
    [Tooltip("Ulangi efek terus-menerus (mis. aura heal dari passive). Matikan untuk sekali main.")]
    [SerializeField] private bool loop = false;

    [Tooltip("Jeda antar pengulangan (detik) saat Loop aktif. Satu putaran efek berdurasi sekitar 2.5 detik.")]
    [SerializeField] private float loopInterval = 2.4f;

    [Tooltip("Hancurkan GameObject setelah VFX Graph dan semua ParticleSystem selesai.")]
    [SerializeField] private bool destroyWhenFinished = true;

    private VisualEffect vfx;
    private ParticleSystem[] particleSystems;
    private float timer;
    private Coroutine destroyRoutine;

    private void Awake()
    {
        vfx = GetComponentInChildren<VisualEffect>(true);
        particleSystems = GetComponentsInChildren<ParticleSystem>(true);
    }

    private void OnEnable()
    {
        Play();
    }

    private void Update()
    {
        if (!loop) return;

        timer += Time.deltaTime;
        if (timer >= loopInterval)
            Play();
    }

    public void SetLoop(bool value)
    {
        loop = value;
    }

    /// <summary>Mulai ulang seluruh efek dari awal.</summary>
    public void Play()
    {
        timer = 0f;

        if (vfx != null)
        {
            vfx.Reinit();
            vfx.Play();
        }

        if (particleSystems != null)
        {
            foreach (var ps in particleSystems)
            {
                if (ps == null) continue;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Play(true);
            }
        }

        if (destroyRoutine != null)
        {
            StopCoroutine(destroyRoutine);
            destroyRoutine = null;
        }

        if (destroyWhenFinished && !loop)
            destroyRoutine = StartCoroutine(DestroyWhenEffectsFinish());
    }

    private System.Collections.IEnumerator DestroyWhenEffectsFinish()
    {
        // VisualEffect.aliveParticleCount is refreshed asynchronously by Unity.
        if (vfx != null)
            yield return new WaitForSecondsRealtime(1.1f);
        else
            yield return null;

        while (AreEffectsAlive())
            yield return null;

        Destroy(gameObject);
    }

    private bool AreEffectsAlive()
    {
        if (vfx != null && vfx.aliveParticleCount > 0)
            return true;

        if (particleSystems != null)
        {
            foreach (ParticleSystem ps in particleSystems)
            {
                if (ps != null && ps.IsAlive(true))
                    return true;
            }
        }

        return false;
    }
}
