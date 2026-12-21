using System;
using System.Collections;
using UnityEngine;

public class WaveController : MonoBehaviour
{
    [SerializeField] private LevelSpawnerManager spawner;
    [SerializeField] private int currentWaveIndex = 0;
    [SerializeField] private NightWaveDataSO waveData; // data night yang sedang dijalankan

    [Tooltip("Seberapa sering (detik) sisa musuh dicek setelah semua wave selesai.")]
    [SerializeField] private float enemyCheckInterval = 0.5f;

    [Header("Spawn Limit")]
    [Tooltip("Total maksimal musuh yang boleh di-spawn dalam 1 night. Diambil dari NightWaveDataSO saat StartNight. 0 = tidak dibatasi.")]
    [SerializeField, Min(0)] private int maxEnemySpawn = 0;
    [SerializeField] private int spawnedEnemyCount = 0;

    [Header("Slowmo & Delay")]
    [Tooltip("Durasi slowmo (timeScale) saat musuh terakhir mati. 0 = disable.")]
    [SerializeField, Min(0f)] private float lastEnemySlowmoDuration = 1.5f;
    [Tooltip("TimeScale saat slowmo (0 = freeze, 1 = normal).")]
    [SerializeField, Range(0f, 1f)] private float slowmoTimeScale = 0.1f;
    [Tooltip("Delay sebelum panel Result muncul setelah menang/kalah.")]
    [SerializeField, Min(0f)] private float resultDelay = 2f;

    private Coroutine nightRoutine;

    // Bangunan yang kalau hancur berarti kalah (lumbung). Didengarkan lewat event OnDied.
    private BuildingBase loseTarget;

    // Pengaman supaya ResultUI hanya muncul sekali per night (menang dan kalah bisa saling berdekatan).
    private bool nightEnded;

    // ---------- Runtime state & events ----------
    public bool IsWaveRunning { get; private set; }
    public float WaveTimeRemaining { get; private set; }

    /// <summary>True saat semua wave sudah habis tapi player masih harus membersihkan musuh yang tersisa.</summary>
    public bool IsClearingEnemies { get; private set; }

    /// <summary>Dipicu saat fase "bersihkan sisa musuh" dimulai (mis. untuk menampilkan petunjuk di UI).</summary>
    public event Action OnEnemyClearPhaseStarted;

    private void SubscribeLoseCondition()
    {
        UnsubscribeLoseCondition();

        var granary = GameManager.Instance?.levelSpawnerManager?.GetCurrentGranary();
        if (granary == null)
        {
            Debug.LogWarning("[WaveController] Granary tidak ditemukan, kondisi kalah tidak aktif.");
            return;
        }

        loseTarget = granary;
        loseTarget.OnDied += HandleGranaryDied;
    }

    private void UnsubscribeLoseCondition()
    {
        if (loseTarget != null)
            loseTarget.OnDied -= HandleGranaryDied;

        loseTarget = null;
    }

    private void OnDestroy()
    {
        UnsubscribeLoseCondition();
    }

    #region Night / Wave Control

    /// <summary>Dipanggil NightController. Menjalankan seluruh wave dalam satu night.</summary>
    public void StartNight(NightWaveDataSO nightData)
    {
        StartNight(nightData, nightData != null ? nightData.maxEnemySpawn : 0);
    }

    /// <summary>Dipanggil NightController. Menjalankan seluruh wave dalam satu night dengan batas spawn.</summary>
    public void StartNight(NightWaveDataSO nightData, int maxSpawnCount)
    {
        if (IsWaveRunning)
        {
            Debug.LogWarning("[WaveController] Night masih berjalan, hentikan dulu dengan StopWave().");
            return;
        }

        spawner = GameManager.Instance?.levelSpawnerManager;
        waveData = nightData;
        currentWaveIndex = 0; // night baru selalu mulai dari wave pertama
        // 0 atau negatif = tidak dibatasi (kompatibel dengan data lama yang belum punya nilai max)
        maxEnemySpawn = maxSpawnCount > 0 ? maxSpawnCount : int.MaxValue;
        spawnedEnemyCount = 0;

        if (!IsNightValid()) return;

        var waveMeter = FindFirstObjectByType<WaveMeterUI>();
        if (waveMeter != null)
            waveMeter.SetupFlagMarker();

        nightEnded = false;
        IsClearingEnemies = false;
        SubscribeLoseCondition();

        nightRoutine = StartCoroutine(NightRoutine());
        SaveDataCollector.CollectAndSave();
    }

    /// <summary>Hentikan night sebelum waktunya (mis. game over).</summary>
    public void StopWave()
    {
        UnsubscribeLoseCondition();
        IsClearingEnemies = false;

        if (!IsWaveRunning) return;

        if (nightRoutine != null) StopCoroutine(nightRoutine);
        nightRoutine = null;
        IsWaveRunning = false;
    }

    private IEnumerator NightRoutine()
    {
        IsWaveRunning = true;

        // jalankan wave satu per satu sampai waveEnemies habis atau batas spawn tercapai
        while (currentWaveIndex < waveData.waveEnemies.Count && spawnedEnemyCount < maxEnemySpawn)
        {
            // Di-yield langsung (bukan StartCoroutine) supaya StopCoroutine(nightRoutine)
            // ikut menghentikan wave yang sedang berjalan.
            yield return WaveRoutine(currentWaveIndex);
            currentWaveIndex++;
            SaveDataCollector.CollectAndSave();
        }

        // Semua wave selesai atau batas spawn tercapai. Tunggu sampai semua musuh yang sudah di-spawn dibersihkan.
        IsClearingEnemies = true;
        WaveTimeRemaining = 0f;
        OnEnemyClearPhaseStarted?.Invoke();

        var wait = new WaitForSeconds(enemyCheckInterval);
        while (spawner != null && spawner.GetAliveEnemyCount() > 0)
            yield return wait;

        IsClearingEnemies = false;

        // Tidak ada musuh tersisa dan lumbung masih bertahan: menang.
        HandleEndWave(NightResult.Clear);
    }

    private IEnumerator WaveRoutine(int waveIndex)
    {
        WaveTimeRemaining = waveData.timerPerWave;
        float spawnTimer = 0f; // 0 -> spawn pertama langsung di awal wave

        while (WaveTimeRemaining > 0f)
        {
            if (spawnedEnemyCount >= maxEnemySpawn)
            {
                WaveTimeRemaining = 0f;
                yield break;
            }

            if (spawnTimer <= 0f)
            {
                int remainingToSpawn = maxEnemySpawn - spawnedEnemyCount;
                int spawned = spawner.SpawnEnemy(waveData.waveEnemies[waveIndex], remainingToSpawn);
                spawnedEnemyCount += spawned;

                // Jika belum ada yang berhasil di-spawn (mis. data tidak valid), hindari loop ketat.
                spawnTimer = GetRandomSpawnInterval();

                if (spawnedEnemyCount >= maxEnemySpawn)
                {
                    WaveTimeRemaining = 0f;
                    yield break;
                }
            }

            yield return null;

            float dt = Time.deltaTime;
            WaveTimeRemaining = Mathf.Max(0f, WaveTimeRemaining - dt);
            spawnTimer -= dt;
        }
    }

    private float GetRandomSpawnInterval()
    {
        float[] intervals = waveData != null ? waveData.spawnIntervals : null;

        if (intervals == null || intervals.Length == 0)
            return 3f;

        float picked = intervals[UnityEngine.Random.Range(0, intervals.Length)];
        return Mathf.Max(0.1f, picked);
    }

    private bool IsNightValid()
    {
        if (spawner == null)
        {
            Debug.LogWarning("[WaveController] Referensi LevelSpawnerManager belum di-assign.");
            return false;
        }

        if (waveData == null || waveData.waveEnemies == null || waveData.waveEnemies.Count == 0)
        {
            Debug.LogWarning("[WaveController] NightWaveData kosong atau tidak valid.");
            return false;
        }

        return true;
    }

    #endregion

    #region End of Night (Clear / Lose)

    /// <summary>
    /// Satu pintu untuk mengakhiri night, baik menang maupun kalah.
    /// Menghentikan wave yang masih berjalan lalu menampilkan ResultUI sesuai hasilnya.
    /// </summary>
    private void HandleEndWave(NightResult result)
    {
        if (nightEnded) return;
        nightEnded = true;

        UnsubscribeLoseCondition();

        // Kalah di tengah wave / saat membersihkan musuh: hentikan semuanya.
        if (nightRoutine != null)
        {
            StopCoroutine(nightRoutine);
            nightRoutine = null;
        }
        IsWaveRunning = false;
        IsClearingEnemies = false;

        Debug.Log($"[WaveController] Night berakhir: {result}");

        // Delay sebelum tampilkan ResultUI (slowmo & delay sudah ditangani di TriggerLastEnemySlowmo)
        StartCoroutine(ShowResultAfterDelay(result));
    }

    private IEnumerator ShowResultAfterDelay(NightResult result)
    {
        // Wait for resultDelay seconds (unscaled time so it works even during slowmo)
        float elapsed = 0f;
        while (elapsed < resultDelay)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        var playerUI = PlayerUI.Instance;
        if (playerUI != null)
            playerUI.ActivateResultUI(result);
    }

    /// <summary>
    /// Dipanggil saat musuh mati. Cek apakah ini musuh terakhir yang hidup.
    /// Kalau iya, trigger slowmo.
    /// </summary>
    public void NotifyEnemyDied()
    {
        if (nightEnded || !IsWaveRunning) return;

        // Cek apakah masih ada musuh lain yang hidup
        if (spawner != null && spawner.GetAliveEnemyCount() == 0)
        {
            TriggerLastEnemySlowmo();
        }
    }

    private void TriggerLastEnemySlowmo()
    {
        if (lastEnemySlowmoDuration <= 0f) return;

        TimeScaleManager.PushFreeze(slowmoTimeScale);

        // Kembalikan timeScale normal setelah durasi slowmo (pakai unscaled time)
        StartCoroutine(RestoreTimeScaleAfterSlowmo());
    }

    private IEnumerator RestoreTimeScaleAfterSlowmo()
    {
        float elapsed = 0f;
        while (elapsed < lastEnemySlowmoDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        TimeScaleManager.PopFreeze();
    }

    // Dipicu BuildingBase.OnDied saat HP lumbung mencapai 0.
    private void HandleGranaryDied()
    {
        HandleEndWave(NightResult.Lose);
    }

    #endregion

    #region Public API

    public int GetCurrentWaveIndex() => currentWaveIndex;
    public void SetCurrentWaveIndex(int setWaveIndex) => currentWaveIndex = setWaveIndex;
    public NightWaveDataSO GetWaveData() => waveData;
    public int MaxEnemySpawn => maxEnemySpawn;
    public int SpawnedEnemyCount => spawnedEnemyCount;
    public int RemainingEnemySpawn => Mathf.Max(0, maxEnemySpawn - spawnedEnemyCount);

    /// <summary>
    /// Menghitung persentase keseluruhan malam (0.0f sampai 1.0f) untuk kebutuhan Wave Meter UI.
    /// </summary>
    
    public float GetTotalNightProgress()
    {
        if (waveData == null || waveData.waveEnemies == null || waveData.waveEnemies.Count == 0)
            return 0;

        int totalWaves = waveData.waveEnemies.Count;
        float totalDuration = totalWaves * waveData.timerPerWave;
        if (totalDuration <= 0f ) return 0f;

        if (IsClearingEnemies) return 1.0f;

        float completedWaveTime = currentWaveIndex * waveData.timerPerWave;
        float currentWaveElapsedTime = Mathf.Max(0f, waveData.timerPerWave - WaveTimeRemaining);
        float totalElapsedTime = completedWaveTime + currentWaveElapsedTime; 
        return Mathf.Clamp01(totalElapsedTime / totalDuration);
    }

    public int GetTotalWavesCount => waveData != null && waveData.waveEnemies != null ? waveData.waveEnemies.Count : 0;

    #endregion
}