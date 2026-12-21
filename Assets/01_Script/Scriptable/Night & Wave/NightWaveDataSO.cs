using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewWaveData", menuName = "Data/Wave/Wave Data")]
public class NightWaveDataSO : ScriptableObject
{
    public string nameWaves;
    public float timerPerWave = 180f;
    public float[] spawnIntervals = new[] { 3f, 5f, 8f };

    [Header("Spawn Limit")]
    [Tooltip("Total maksimal musuh yang akan di-spawn selama 1 night. 0 = tidak dibatasi.")]
    [Min(0)] public int maxEnemySpawn = 0;

    public List<WaveEnemy> waveEnemies = new List<WaveEnemy>();

    [Header("Special Enemy Spawn")]
    [Tooltip("Daftar special enemy (mis. healer, scout). Dipilih secara random saat di-spawn.")]
    public List<PoolIdSO> specialEnemyIds = new List<PoolIdSO>();

    [Tooltip("Jeda antar spawn special enemy (detik). Dipilih random dari nilai-nilai ini.")]
    public float[] specialSpawnIntervals = new[] { 15f, 20f };

    [Header("Mini Boss Spawn")]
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