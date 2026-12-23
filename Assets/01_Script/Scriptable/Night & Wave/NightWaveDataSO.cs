using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewWaveData", menuName = "Data/Wave/Wave Data")]
public class NightWaveDataSO : ScriptableObject
{
    public string nameWaves;
    public float timerPerWave = 180f;
    public float[] spawnIntervals = new[] { 3f, 5f, 8f };

    public List<WaveEnemy> waveEnemies = new List<WaveEnemy>();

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

        [Header("Special Event")]
        [Tooltip("Event yang di-trigger saat wave ini mulai. Kosongkan jika wave ini tidak punya event.")]
        public EventSO eventSO;
    }
}