using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class WaveController : MonoBehaviour
{
    [SerializeField] private LevelSpawnerManager spawner;
    [SerializeField] private int currentWaveIndex = 0;
    [SerializeField] private NightWaveDataSO waveData; // data night yang sedang dijalankan

    [Tooltip("Seberapa sering (detik) sisa musuh dicek setelah semua wave selesai.")]
    [SerializeField] private float enemyCheckInterval = 0.5f;

    [Header("Special / Boss Spawn")]
    [Tooltip("Jeda (detik) sebelum mini boss spawn di akhir wave, agar player sempat merapikan sisa enemy.")]
    [SerializeField, Min(0f)] private float miniBossPreSpawnDelay = 2f;

    [Header("Special Event")]
    [Tooltip("Event Unity yang dipicu setiap kali musuh special/event berhasil di-spawn.")]
    [SerializeField] private UnityEvent<PoolIdSO> onSpecialEnemySpawnedEvent;

    public event Action<PoolIdSO> OnSpecialEnemySpawned;
    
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

    /// <summary>Dipicu saat wave baru dimulai. Parameter: indeks wave 1-based (1 = wave pertama).</summary>
    public event Action<int> OnWaveStarted;

    /// <summary>Dipicu saat wave selesai dan gate transisi lolos (semua musuh wave itu telah dikalahkan). Parameter: indeks wave 1-based.</summary>
    public event Action<int> OnWaveCompleted;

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
        if (IsWaveRunning)
        {
            Debug.LogWarning("[WaveController] Night masih berjalan, hentikan dulu dengan StopWave().");
            return;
        }

        spawner = GameManager.Instance?.levelSpawnerManager;
        waveData = nightData;
        currentWaveIndex = 0; // night baru selalu mulai dari wave pertama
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

        // jalankan wave satu per satu sampai waveEnemies habis
        while (currentWaveIndex < waveData.waveEnemies.Count)
        {
            bool isLastWave = currentWaveIndex == waveData.waveEnemies.Count - 1;

            // Beri tahu UI bahwa wave baru dimulai (indeks 1-based untuk tampilan).
            OnWaveStarted?.Invoke(currentWaveIndex + 1);

            // Trigger event/special spawn khusus wave ini (jika ada). Berjalan independen dari spawn biasa.
            StartSpecialSpawnForWave(currentWaveIndex);

            if (isLastWave)
            {
                // Wave terakhir: hanya last boss, tanpa enemy biasa.
                SpawnLastBoss();

                // Tunggu sampai semua musuh (termasuk last boss) dikalahkan.
                var wait = new WaitForSeconds(enemyCheckInterval);
                while (spawner != null && spawner.GetAliveEnemyCount() > 0)
                    yield return wait;

                lastBossDefeated = true;
                StopSpecialSpawnRoutine();

                // Beri tahu UI bahwa wave ini selesai.
                OnWaveCompleted?.Invoke(currentWaveIndex + 1);
                currentWaveIndex++;
                SaveDataCollector.CollectAndSave();
                break;
            }

            // Wave bukan terakhir: spawn mini boss di awal wave (kecuali wave pertama).
            if (currentWaveIndex > 0)
            {
                SpawnMiniBossesForWave();
            }

            // Di-yield langsung (bukan StartCoroutine) supaya StopCoroutine(nightRoutine)
            // ikut menghentikan wave yang sedang berjalan.
            yield return WaveRoutine(currentWaveIndex);
            yield return WaveTransitionGate(currentWaveIndex);

            // Beri tahu UI bahwa wave ini selesai (semua musuh wave itu telah dikalahkan).
            OnWaveCompleted?.Invoke(currentWaveIndex + 1);
            currentWaveIndex++;
            SaveDataCollector.CollectAndSave();
        }

        // Semua wave selesai. Tunggu sampai semua musuh yang sudah di-spawn dibersihkan.
        IsClearingEnemies = true;
        suppressSpecialSpawn = true;
        StopSpecialSpawnRoutine();
        WaveTimeRemaining = 0f;
        OnEnemyClearPhaseStarted?.Invoke();

        var waitClear = new WaitForSeconds(enemyCheckInterval);
        while (spawner != null && spawner.GetAliveEnemyCount() > 0)
            yield return waitClear;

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
            if (spawnTimer <= 0f)
            {
                spawner.SpawnEnemy(waveData.waveEnemies[waveIndex]);

                // Jika belum ada yang berhasil di-spawn (mis. data tidak valid), hindari loop ketat.
                spawnTimer = GetRandomSpawnInterval();
            }

            yield return null;

            float dt = Time.deltaTime;
            WaveTimeRemaining = Mathf.Max(0f, WaveTimeRemaining - dt);
            spawnTimer -= dt;
        }

        // Wave selesai. Mini boss sudah di-spawn di awal wave (jika bukan wave pertama).
    }

    // Jumlah mini boss per wave diambil dari NightWaveDataSO.maxMiniBossSpawn.
    // Mini boss di-spawn di awal SETIAP wave (kecuali wave pertama).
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

    private void StartSpecialSpawnForWave(int waveIndex)
    {
        StopSpecialSpawnRoutine();

        var eventSO = GetEventForWave(waveIndex);
        if (!IsEventValid(eventSO)) return;

        specialSpawnRoutine = StartCoroutine(SpecialEnemyRoutine(eventSO));
    }

    private void StopSpecialSpawnRoutine()
    {
        if (specialSpawnRoutine != null)
        {
            StopCoroutine(specialSpawnRoutine);
            specialSpawnRoutine = null;
        }
    }

    private EventSO GetEventForWave(int waveIndex)
    {
        if (waveData == null || waveData.waveEnemies == null) return null;
        if (waveIndex < 0 || waveIndex >= waveData.waveEnemies.Count) return null;
        return waveData.waveEnemies[waveIndex].eventSO;
    }

    private bool IsEventValid(EventSO eventSO)
    {
        return eventSO != null && eventSO.enemyIds != null && eventSO.enemyIds.Count > 0;
    }

    /// <summary>
    /// Menjalankan event untuk wave aktif: langsung spawn satu musuh event saat wave mulai,
    /// lalu lanjut spawn berkala dengan interval milik EventSO (independen dari spawn wave biasa).
    /// Durasi event mengikuti eventSO.eventDuration (terpisah dari durasi wave).
    /// </summary>
    private IEnumerator SpecialEnemyRoutine(EventSO eventSO)
    {
        if (!IsEventValid(eventSO)) yield break;

        float duration = Mathf.Max(0.1f, eventSO.eventDuration);
        float elapsed = 0f;

        // Spawn pertama saat wave mulai.
        if (!nightEnded && IsWaveRunning && !IsClearingEnemies && !suppressSpecialSpawn)
        {
            SpawnRandomSpecialEnemy(eventSO);
        }

        while (!nightEnded && IsWaveRunning && elapsed < duration)
        {
            float wait = Mathf.Max(0.1f, eventSO.spawnInterval);
            float t = 0f;
            while (t < wait && !nightEnded && IsWaveRunning && elapsed < duration)
            {
                float dt = Time.deltaTime;
                t += dt;
                elapsed += dt;
                yield return null;
            }

            if (nightEnded || !IsWaveRunning) yield break;
            if (elapsed >= duration) break;
            if (IsClearingEnemies || suppressSpecialSpawn) continue;

            SpawnRandomSpecialEnemy(eventSO);
        }
    }

    private EnemyBaseEntity SpawnRandomSpecialEnemy(EventSO eventSO)
    {
        if (spawner == null || !IsEventValid(eventSO)) return null;

        PoolIdSO enemyId = eventSO.enemyIds[UnityEngine.Random.Range(0, eventSO.enemyIds.Count)];
        if (enemyId == null) return null;

        var spawned = spawner.SpawnEnemyById(enemyId);
        if (spawned != null)
        {
            OnSpecialEnemySpawned?.Invoke(enemyId);
            onSpecialEnemySpawnedEvent?.Invoke(enemyId);
            Debug.Log($"[WaveController] Event enemy spawned: {enemyId.name} (event: {eventSO.EventName})");
        }

        return spawned;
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

        // Hentikan spawn special selama transisi wave agar sisa musuh bisa benar-benar habis.
        bool wasSuppressingSpecialSpawn = suppressSpecialSpawn;
        suppressSpecialSpawn = true;

        // Tunggu sampai semua musuh wave ini mati (termasuk miniboss / boss jika ada).
        var wait = new WaitForSeconds(enemyCheckInterval);
        while (spawner != null && spawner.GetAliveEnemyCount() > 0)
            yield return wait;

        // Beri player jeda 2 detik sebelum wave berikutnya dimulai.
        yield return new WaitForSeconds(2f);

        suppressSpecialSpawn = wasSuppressingSpecialSpawn;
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
        StopSpecialSpawnRoutine();
        IsWaveRunning = false;
        IsClearingEnemies = false;
        suppressSpecialSpawn = false;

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