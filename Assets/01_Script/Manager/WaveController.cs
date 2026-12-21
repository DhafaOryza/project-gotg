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

    [Header("Special / Boss Spawn")]
    [Tooltip("Jeda (detik) sebelum mini boss spawn di akhir wave, agar player sempat merapikan sisa enemy.")]
    [SerializeField, Min(0f)] private float miniBossPreSpawnDelay = 2f;
    [Tooltip("Special enemy mulai spawn setelah progress night melewati nilai ini (0.25 = 1/4 durasi night).")]
    [SerializeField, Range(0f, 1f)] private float specialSpawnStartProgress = 0.25f;

    private bool lastBossSpawned = false;
    private bool lastBossDefeated = false;

    [Header("Slowmo & Delay")]
    [Tooltip("Durasi slowmo (timeScale) saat musuh terakhir mati. 0 = disable.")]
    [SerializeField, Min(0f)] private float lastEnemySlowmoDuration = 1.5f;
    [Tooltip("TimeScale saat slowmo (0 = freeze, 1 = normal).")]
    [SerializeField, Range(0f, 1f)] private float slowmoTimeScale = 0.1f;
    [Tooltip("Delay sebelum panel Result muncul setelah menang/kalah.")]
    [SerializeField, Min(0f)] private float resultDelay = 2f;

    private Coroutine nightRoutine;
    private Coroutine specialSpawnRoutine;
    private bool suppressSpecialSpawn;

    // Bangunan yang kalau hancur berarti kalah (lumbung). Didengarkan lewat event OnDied.
    private BuildingBase loseTarget;

    // Pengaman supaya ResultUI hanya muncul sekali per night (menang dan kalah bisa saling berdekatan).
    private bool nightEnded;

    // Wave transition gate: mencegah naik wave sebelum semua musuh wave saat ini mati.
    private bool isWaveTransitioning;
    private float frozenProgress;
    public bool IsWaveTransitioning => isWaveTransitioning;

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
        lastBossSpawned = false;
        lastBossDefeated = false;
        suppressSpecialSpawn = false;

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
        if (specialSpawnRoutine != null)
        {
            StopCoroutine(specialSpawnRoutine);
            specialSpawnRoutine = null;
        }
        IsWaveRunning = false;
    }

    private IEnumerator NightRoutine()
    {
        IsWaveRunning = true;

        if (HasSpecialEnemiesConfigured())
            specialSpawnRoutine = StartCoroutine(SpecialEnemyRoutine());

        // jalankan wave satu per satu sampai waveEnemies habis
        while (currentWaveIndex < waveData.waveEnemies.Count)
        {
            // Di-yield langsung (bukan StartCoroutine) supaya StopCoroutine(nightRoutine)
            // ikut menghentikan wave yang sedang berjalan.
            yield return WaveRoutine(currentWaveIndex);
            yield return WaveTransitionGate(currentWaveIndex);
            currentWaveIndex++;
            SaveDataCollector.CollectAndSave();
        }

        // Semua wave selesai atau batas spawn tercapai. Tunggu sampai semua musuh yang sudah di-spawn dibersihkan.
        IsClearingEnemies = true;
        suppressSpecialSpawn = true;
        WaveTimeRemaining = 0f;
        OnEnemyClearPhaseStarted?.Invoke();

        var wait = new WaitForSeconds(enemyCheckInterval);
        while (spawner != null && spawner.GetAliveEnemyCount() > 0)
            yield return wait;

        // Spawn last boss setelah semua enemy biasa dibersihkan.
        if (ShouldSpawnLastBoss())
        {
            SpawnLastBoss();

            // Night baru selesai setelah last boss benar-benar dikalahkan.
            // Kalau spawn gagal (error sudah di-log), jangan menunggu selamanya: lanjut selesaikan night.
            if (lastBossSpawned)
            {
                while (spawner != null && spawner.GetAliveEnemyCount() > 0)
                    yield return wait;

                lastBossDefeated = true;
            }
        }

        if (specialSpawnRoutine != null)
        {
            StopCoroutine(specialSpawnRoutine);
            specialSpawnRoutine = null;
        }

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
                break;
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
                    break;
                }
            }

            yield return null;

            float dt = Time.deltaTime;
            WaveTimeRemaining = Mathf.Max(0f, WaveTimeRemaining - dt);
            spawnTimer -= dt;
        }

        // Wave hampir/ sudah berakhir: beri waktu player meratakan sisa enemy, lalu spawn mini boss + enemy.
        yield return MiniBossSequence(waveIndex);
    }

    private IEnumerator MiniBossSequence(int waveIndex)
    {
        if (waveData == null || spawner == null) yield break;
        if (waveData.miniBossIds == null || waveData.miniBossIds.Count == 0) yield break;
        if (waveData.maxMiniBossSpawn <= 0) yield break; // 0 = tidak ada mini boss di akhir wave

        // Jeda agar player bisa merapikan sisa enemy terlebih dahulu.
        bool wasSuppressingSpecial = suppressSpecialSpawn;
        suppressSpecialSpawn = true;

        var wait = new WaitForSeconds(enemyCheckInterval);
        while (spawner != null && spawner.GetAliveEnemyCount() > 0)
            yield return wait;

        if (miniBossPreSpawnDelay > 0f)
            yield return new WaitForSeconds(miniBossPreSpawnDelay);

        suppressSpecialSpawn = wasSuppressingSpecial;

        // Spawn mini boss sebanyak maxMiniBossSpawn (random dari list).
        int miniBossSpawned = SpawnMiniBossesForWave();

        // Kroco/wave enemy ikut keluar bersama mini boss (tidak dibiarkan mini boss keluar sendirian).
        if (miniBossSpawned > 0 && waveData.waveEnemies != null && waveIndex >= 0 && waveIndex < waveData.waveEnemies.Count)
        {
            int remainingToSpawn = maxEnemySpawn - spawnedEnemyCount;
            if (remainingToSpawn <= 0)
                remainingToSpawn = int.MaxValue; // pastikan escort kroco tetap keluar saat mini boss spawn

            int spawned = spawner.SpawnEnemy(waveData.waveEnemies[waveIndex], remainingToSpawn);
            spawnedEnemyCount += spawned;
        }
    }

    // Jumlah mini boss per wave diambil dari NightWaveDataSO.maxMiniBossSpawn.
    // Setiap akhir wave akan spawn sebanyak count itu (bukan total kumulatif per night).
    // Tiap mini boss dipilih random dari miniBossIds (id yang sama boleh terpilih berulang).
    private int SpawnMiniBossesForWave()
    {
        if (waveData == null || spawner == null) return 0;
        if (waveData.miniBossIds == null || waveData.miniBossIds.Count == 0) return 0;

        int count = Mathf.Max(0, waveData.maxMiniBossSpawn);
        if (count <= 0) return 0;

        int spawnedCount = 0;
        for (int i = 0; i < count; i++)
        {
            PoolIdSO miniBossId = waveData.miniBossIds[UnityEngine.Random.Range(0, waveData.miniBossIds.Count)];
            if (miniBossId == null) continue;

            var spawned = spawner.SpawnEnemyById(miniBossId);
            if (spawned != null)
            {
                spawnedCount++;
            }
            else
            {
                Debug.LogWarning($"[WaveController] Mini boss gagal di-spawn (id: {miniBossId.name}). Cek PoolCatalog, prefab, dan Enemy Spawn Positions.");
            }
        }

        return spawnedCount;
    }

    private bool HasSpecialEnemiesConfigured()
    {
        return waveData != null && waveData.specialEnemyIds != null && waveData.specialEnemyIds.Count > 0;
    }

    private IEnumerator SpecialEnemyRoutine()
    {
        // Mulai spawn special enemy setelah progress night melewati batas (default 1/4), sama dengan Wave Meter UI.
        while (!nightEnded && GetTotalNightProgress() < specialSpawnStartProgress)
            yield return null;

        while (!nightEnded && IsWaveRunning)
        {
            float wait = GetRandomSpecialSpawnInterval();
            float t = 0f;
            while (t < wait && !nightEnded && IsWaveRunning)
            {
                t += Time.deltaTime;
                yield return null;
            }

            if (nightEnded || !IsWaveRunning) yield break;
            if (IsClearingEnemies || suppressSpecialSpawn) continue; // jangan spawn special saat fase clear / jeda mini boss

            SpawnRandomSpecialEnemy();
        }
    }

    private void SpawnRandomSpecialEnemy()
    {
        if (waveData == null || spawner == null) return;
        if (waveData.specialEnemyIds == null || waveData.specialEnemyIds.Count == 0) return;

        PoolIdSO enemyId = waveData.specialEnemyIds[UnityEngine.Random.Range(0, waveData.specialEnemyIds.Count)];
        if (enemyId == null) return;

        spawner.SpawnEnemyById(enemyId);
    }

    private float GetRandomSpecialSpawnInterval()
    {
        float[] intervals = waveData != null ? waveData.specialSpawnIntervals : null;
        if (intervals == null || intervals.Length == 0)
            return 15f;

        float picked = intervals[UnityEngine.Random.Range(0, intervals.Length)];
        return Mathf.Max(0.1f, picked);
    }

    private float GetTotalNightDuration()
    {
        if (waveData == null || waveData.waveEnemies == null) return 0f;
        return Mathf.Max(0f, waveData.waveEnemies.Count * waveData.timerPerWave);
    }

    private bool ShouldSpawnLastBoss()
    {
        return !nightEnded && !lastBossSpawned && waveData != null && waveData.lastBossIds != null;
    }

    private void SpawnLastBoss()
    {
        if (!ShouldSpawnLastBoss() || spawner == null) return;

        var spawned = spawner.SpawnEnemyById(waveData.lastBossIds);
        lastBossSpawned = spawned != null;

        if (!lastBossSpawned)
            Debug.LogError($"[WaveController] Last boss gagal di-spawn (id: {waveData.lastBossIds.name}). Cek PoolCatalog, prefab (harus punya EnemyBaseEntity), dan Enemy Spawn Positions.");
    }

    private IEnumerator WaveTransitionGate(int waveIndex)
    {
        // Tangkap progres sebelum gate aktif agar GetTotalNightProgress tidak merujuk ke diri sendiri.
        frozenProgress = GetTotalNightProgress();
        isWaveTransitioning = true;

        // Tunggu sampai semua musuh wave ini mati (termasuk miniboss / boss jika ada).
        var wait = new WaitForSeconds(enemyCheckInterval);
        while (spawner != null && spawner.GetAliveEnemyCount() > 0)
            yield return wait;

        // Beri player jeda 2 detik sebelum wave berikutnya dimulai.
        yield return new WaitForSeconds(2f);

        isWaveTransitioning = false;
        frozenProgress = 0f;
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
        if (spawner != null && spawner.GetAliveEnemyCount() == 0 && IsFinalKill())
        {
            TriggerLastEnemySlowmo();
        }
    }

    // Slowmo hanya untuk kill terakhir night: fase clear sudah berjalan dan tidak ada last boss yang masih menunggu spawn.
    private bool IsFinalKill()
    {
        if (!IsClearingEnemies) return false;

        bool lastBossPending = waveData != null && waveData.lastBossIds != null && !lastBossSpawned;
        return !lastBossPending;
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

        if (isWaveTransitioning) return frozenProgress;

        if (IsClearingEnemies) return 1.0f;

        float completedWaveTime = currentWaveIndex * waveData.timerPerWave;
        float currentWaveElapsedTime = Mathf.Max(0f, waveData.timerPerWave - WaveTimeRemaining);
        float totalElapsedTime = completedWaveTime + currentWaveElapsedTime; 
        return Mathf.Clamp01(totalElapsedTime / totalDuration);
    }

    public int GetTotalWavesCount => waveData != null && waveData.waveEnemies != null ? waveData.waveEnemies.Count : 0;

    #endregion
}