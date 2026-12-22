using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewWaveData", menuName = "Data/Wave/Wave Data")]
public class NightWaveDataSO : ScriptableObject
{
    public string nameWaves;
    public float timerPerWave = 180f;
    public float[] spawnIntervals = new[] { 3f, 5f, 8f };

    public List<WaveEnemy> waveEnemies = new List<WaveEnemy>();

    [Header("Special Enemy Spawn Settings")]
    [Tooltip("Persentase progress (0.25 = 25% / seperempat) saat special enemy pertama kali dipicu untuk spawn.")]
    [Range(0.05f, 0.95f)] public float specialSpawnTriggerProgress = 0.25f;

    [Tooltip("Daftar Pool ID Special Enemy (misal: GoblinHealer, ScoutGoblin, GoldGoblin).")]
    public List<PoolIdSO> specialEnemyIds = new List<PoolIdSO>();

    [Tooltip("Jeda acak antar spawn special enemy berikutnya setelah spawn pertama (detik).")]
    public float[] specialSpawnIntervals = new[] { 15f, 20f };

    [Header("Mini Boss Spawn")]
    [Tooltip("Daftar jenis mini boss. Setiap mini boss yang spawn dipilih random dari daftar ini.")]
    public List<PoolIdSO> miniBossIds = new List<PoolIdSO>();
    [Min(0)] public int maxMiniBossSpawn = 0;

    [Header("Last Boss Spawn")]
    public PoolIdSO lastBossIds;

    [System.Serializable]
    public class WaveEnemy
    {
        public WaveType waveType = WaveType.USUAL;
        public int spawnPerInterval = 3;
        public List<PoolIdSO> enemyIds = new List<PoolIdSO>();
    }
}