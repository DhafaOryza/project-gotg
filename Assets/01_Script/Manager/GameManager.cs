using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public PoolManager poolManager;
    public LevelSpawnerManager levelSpawnerManager;
    public NightController nightController;
    public WaveController waveController;
    public QuestManager questManager;
    public PlayerController playerController;
    public SkillsManager skillsManager;
    public CinemachineCamera cinemachine;
    public PlayerUI playerUI;
    public EnvController envController;
    public ItemManager itemManager;
    public CurrencyManager currencyManager;
    public TrackerBattle trackerBattle;
    public CameraEffectsManager cameraEffectsManager;

    [Header("Game Flow")]
    [SerializeField] private GameState currentState = GameState.Starting;

    [Tooltip("Setelah kalah: true = mulai lagi dari Night 1, false = ulangi night yang sama.")]
    [SerializeField] private bool restartFromFirstNightOnLose = false;

    [Header("Save")]
    [SerializeField] private float _autoSaveInterval = 10f;

    /// <summary>State saat ini. Ubah lewat SetState() supaya alur yang menyertainya ikut dijalankan.</summary>
    public GameState gameState => currentState;

    /// <summary>True selama transisi layar berjalan; perpindahan state ditolak selama itu.</summary>
    public bool IsTransitioning { get; private set; }

    public event System.Action<GameState> OnGameStateChanged;

    private bool hasInitialized = false;
    private float _autoSaveTimer;
    private bool _isAbortingNight;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) SaveDataCollector.CollectAndSave();
    }

    private void OnApplicationQuit()
    {
        SaveDataCollector.CollectAndSave();
    }

    void Start()
    {
        if (hasInitialized) return;
        InitilaizeManagers();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        hasInitialized = false;
        InitilaizeManagers();
    }

    private void Update()
    {
        if (currentState != GameState.Combat || IsTransitioning) return;

        _autoSaveTimer += Time.unscaledDeltaTime;
        if (_autoSaveTimer < _autoSaveInterval) return;

        _autoSaveTimer = 0f;
        SaveDataCollector.CollectAndSave();
    }

    #region Initialize (GameState.Starting saat pertama kali)

    private void InitilaizeManagers()
    {
        if (hasInitialized) return;
        hasInitialized = true;

        // Awal permainan / scene baru selalu dimulai dari Starting.
        currentState = GameState.Starting;
        IsTransitioning = false;

        // Validation Object Manager
        if (poolManager == null) poolManager = Object.FindAnyObjectByType<PoolManager>();
        if (levelSpawnerManager == null) levelSpawnerManager = Object.FindAnyObjectByType<LevelSpawnerManager>();
        if (nightController == null) nightController = Object.FindAnyObjectByType<NightController>();
        if (waveController == null) waveController = Object.FindFirstObjectByType<WaveController>();
        if (questManager == null) questManager = Object.FindAnyObjectByType<QuestManager>();
        if (playerController == null) playerController = Object.FindFirstObjectByType<PlayerController>();
        if (skillsManager == null) skillsManager = Object.FindFirstObjectByType<SkillsManager>();
        if (cinemachine == null) cinemachine = Object.FindAnyObjectByType<CinemachineCamera>();
        if (playerUI == null) playerUI = Object.FindAnyObjectByType<PlayerUI>();
        if (envController == null) envController = Object.FindAnyObjectByType<EnvController>();
        if (itemManager == null) itemManager = Object.FindAnyObjectByType<ItemManager>();
        if (currencyManager == null) currencyManager = Object.FindFirstObjectByType<CurrencyManager>();
        if (trackerBattle == null) trackerBattle = Object.FindAnyObjectByType<TrackerBattle>();
        if (cameraEffectsManager == null) cameraEffectsManager = Object.FindAnyObjectByType<CameraEffectsManager>();

        // Load saved money into CurrencyManager BEFORE any auto-save can overwrite it
        if (currencyManager != null && SaveManager.Instance != null && SaveManager.Instance.HasSave)
        {
            currencyManager.LoadMoney(SaveManager.Instance.Money);
        }

        // Initliaze The Manager; (spawn player, lumbung, dan NPC dengan HP penuh)
        if (poolManager != null) poolManager.Initialize();
        if (levelSpawnerManager != null) levelSpawnerManager.Initialize();
        if (nightController != null) nightController.Initialize();
        if (trackerBattle != null) trackerBattle.Initialize();
        if (questManager != null) questManager.Initialize();
        if (playerController != null) playerController.Setup();

        // Do NOT auto-save here; it would overwrite loaded progress with defaults.
        // SaveDataCollector.CollectAndSave();
    }

    #endregion

    #region State Machine

    /// <summary>
    /// Pindah ke state baru dan jalankan alur yang menyertainya.
    /// Return false kalau perpindahan ditolak (transisi sedang berjalan, state tidak valid, atau manager belum siap).
    ///   Starting -> Combat : player menekan Start Night
    ///   Combat   -> Reset  : menang, player menekan Continue
    ///   Combat   -> Starting : kalah, player menekan Continue
    ///   Reset    -> Combat : Start Night di hari berikutnya
    /// </summary>
    public bool SetState(GameState next)
    {
        if (IsTransitioning)
        {
            Debug.LogWarning($"[GameManager] Transisi sedang berjalan, perpindahan ke {next} diabaikan.");
            return false;
        }

        if (!IsValidTransition(currentState, next))
        {
            Debug.LogWarning($"[GameManager] Perpindahan state tidak valid: {currentState} -> {next}.");
            return false;
        }

        if (!CanEnter(next)) return false;

        var previous = currentState;
        currentState = next;

        // Batalkan cast skill yang sedang berjalan saat keluar dari malam (Combat).
        if (previous == GameState.Combat && next != GameState.Combat)
            playerController?.CancelSkillCast();

        Debug.Log($"[GameManager] State: {previous} -> {next}");
        OnGameStateChanged?.Invoke(next);

        switch (next)
        {
            case GameState.Combat: EnterCombat(); break;
            case GameState.Reset: EnterReset(); break;
            case GameState.Starting: EnterStarting(); break;
        }

        _autoSaveTimer = 0f;

        // Abort menyimpan sekali setelah dunia kembali ke siang, bukan di tengah transisi.
        if (!_isAbortingNight)
            SaveDataCollector.CollectAndSave();

        return true;
    }

    private static bool IsValidTransition(GameState from, GameState to)
    {
        switch (from)
        {
            case GameState.Starting: return to == GameState.Combat;
            case GameState.Combat: return to == GameState.Reset || to == GameState.Starting;
            case GameState.Reset: return to == GameState.Combat;
            default: return false;
        }
    }

    private bool CanEnter(GameState next)
    {
        if (levelSpawnerManager == null || nightController == null)
        {
            Debug.LogError("[GameManager] levelSpawnerManager atau nightController belum tersedia.");
            return false;
        }

        if (next == GameState.Combat && !nightController.IsInitialized)
        {
            Debug.LogWarning("[GameManager] NightController belum di-Initialize, Combat tidak bisa dimulai.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Aborts the running night and returns to the day phase without leaving the run.
    /// The current night index is kept so the player can retry the same night.
    /// </summary>
    public bool AbortNight()
    {
        if (currentState != GameState.Combat || IsTransitioning) return false;

        _isAbortingNight = true;
        bool moved = SetState(GameState.Starting);
        _isAbortingNight = false;

        return moved;
    }

    #endregion

    #region Combat (siang -> malam)

    private void EnterCombat()
    {
        // Langsung (sebelum transisi): tutup panel dan kunci semua interaksi.
        playerUI?.DeactivatePreparationUI();
        levelSpawnerManager.SetAllInteractable(false);

        RunTransition(
            DayTransitionType.Night,
            $"Night {nightController.CurrentNightIndex + 1}",
            onMidpoint: SwitchWorldToNight,    // layar tertutup penuh
            onComplete: nightController.BeginWaves);   // layar terang: musuh mulai muncul
    }

    private void SwitchWorldToNight()
    {
        var player = levelSpawnerManager.GetCurrentPlayer();
        if (player != null)
        {
            player.RedrawSkill();
            player.RedrawConsumbale();
        }
           

        if (playerUI != null)
        {
            playerUI.HUD.ActivateSkillHUD();
            playerUI.HUD.ActivateItemsHUD();
            playerUI.HUD.ActivateWaveMeter();
        }

        levelSpawnerManager.DespawnAllNPC();
        envController?.SwitchToNight();

        AudioManager.Instance?.PlayNightBgm();
    }

    #endregion

    #region Reset (menang -> pagi)

    private void EnterReset()
    {
        // Naik ke night berikutnya (label "Day N" memakai indeks yang sudah diperbarui).
        if (!nightController.ProceedToNextNight())
        {
            // Semua night selesai: transisi dari malam ke siang, lalu tampilkan credit.
            RunTransition(
                DayTransitionType.Day,
                $"Day {nightController.CurrentNightIndex + 1}",
                onMidpoint: SwitchWorldToDay,
                onComplete: () => SceneManager.LoadScene("Credits"));
            return;
        }

        RunTransition(
            DayTransitionType.Day,
            $"Day {nightController.CurrentNightIndex + 1}",
            onMidpoint: SwitchWorldToDay,
            onComplete: UnlockInteractions);
    }

    private void SwitchWorldToDay()
    {
        if (playerUI != null)
        {
            playerUI.HUD.DeactivateSkillHUD();
            playerUI.HUD.DeactivateItemsHUD();
            playerUI.HUD.DeactivateWaveMeter();
        }

        levelSpawnerManager.DespawnAllEnemy();
        levelSpawnerManager.SpawnNPCs();

        envController?.SwitchToDay();

        AudioManager.Instance?.PlayDayBgm();
    }

    #endregion

    #region Starting (setelah kalah)

    // Dipanggil saat kembali ke Starting setelah kalah atau saat night di-abort.
    // Saat pertama kali, Starting ditangani InitilaizeManagers.
    private void EnterStarting()
    {
        bool aborting = _isAbortingNight;

        // Abort tidak boleh menghapus progres night, walaupun restartFromFirstNightOnLose aktif.
        if (!aborting && restartFromFirstNightOnLose)
            nightController.ResetProgress();

        // Pastikan wave benar-benar berhenti (biasanya sudah berhenti saat lumbung hancur).
        waveController?.StopWave();

        // Abort tidak menghasilkan reward, jadi tracker dihentikan tanpa report.
        if (aborting) trackerBattle?.CancelBattle();

        RunTransition(
            DayTransitionType.Day,
            $"Day {nightController.CurrentNightIndex + 1}",
            onMidpoint: () =>
            {
                RestartWorld();

                // Simpan setelah dunia kembali ke siang supaya HP player/lumbung yang tersimpan sudah pulih.
                if (aborting) SaveDataCollector.CollectAndSave();
            },
            onComplete: UnlockInteractions);
    }

    /// <summary>
    /// Roguelike Game Over: hapus save file, reset semua runtime state, load MainMenu.
    /// Dipanggil dari ResultUI saat player klik Continue pada hasil kalah.
    /// </summary>
    public void HandleGameOver()
    {
        Debug.Log("[GameManager] Game Over - Roguelike death: clearing save and loading MainMenu");

        // 1. Hapus save file
        SaveManager.Instance?.ClearSave();

        // 2. Reset runtime state ke default (skills, items, currency)
        ResetAllRuntimeState();

        // 3. Pastikan timeScale normal
        TimeScaleManager.SetBaseScale(1f);
        Time.timeScale = 1f;

        // 4. Load MainMenu scene
        LoadManager.LoadScene("MainMenu");
    }

    private void ResetAllRuntimeState()
    {
        // Reset skills ke baseline (locked, level 1)
        var session = GameSessionData.Instance;
        if (session != null)
            session.ResetSkillStatesToDefault();

        // Reset items (clear inventory & loadout)
        itemManager?.ClearAll();

        // Reset currency ke 0
        if (currencyManager != null)
        {
            // Langsung set _money = 0 tanpa trigger event/auto-save
            currencyManager.LoadMoney(0);
        }

        // Reset night controller ke night 0
        nightController?.ResetProgress();

        // Stop wave controller
        waveController?.StopWave();

        // Cancel tracker
        trackerBattle?.CancelBattle();
    }

    private void RestartWorld()
    {
        if (playerUI != null)
        {
            playerUI.HUD.DeactivateSkillHUD();
            playerUI.HUD.DeactivateItemsHUD();
            playerUI.HUD.DeactivateWaveMeter();
        }

        levelSpawnerManager.DespawnAllEnemy();
        levelSpawnerManager.ResetCharacters();    // player dan lumbung kembali dengan HP penuh
        levelSpawnerManager.SpawnNPCs();

        playerController?.Stop();
        envController?.SwitchToDay();

        AudioManager.Instance?.PlayDayBgm();
    }

    #endregion

    #region Helpers

    private void UnlockInteractions()
    {
        levelSpawnerManager?.SetAllInteractable(true);
    }

    // Jalankan transisi layar; kalau DayTransitionUI tidak ada, langkahnya dijalankan langsung.
    private void RunTransition(DayTransitionType type, string label, System.Action onMidpoint, System.Action onComplete)
    {
        var transition = playerUI != null ? playerUI.DayTransition : null;

        if (transition == null)
        {
            onMidpoint?.Invoke();
            onComplete?.Invoke();
            return;
        }

        IsTransitioning = true;

        bool started = transition.Play(type, label, onMidpoint, () =>
        {
            IsTransitioning = false;
            onComplete?.Invoke();
        });

        // Transisi lain sedang berjalan: jangan sampai alur macet, jalankan langsung.
        if (!started)
        {
            IsTransitioning = false;
            onMidpoint?.Invoke();
            onComplete?.Invoke();
        }
    }

    #endregion
}