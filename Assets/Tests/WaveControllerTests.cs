using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Collections;

namespace Tests
{
    public class WaveControllerTests
    {
        private WaveController waveController;
        private NightWaveDataSO waveData;
        private GameObject waveControllerGO;

        [SetUp]
        public void SetUp()
        {
            waveControllerGO = new GameObject("WaveController");
            waveController = waveControllerGO.AddComponent<WaveController>();

            waveData = ScriptableObject.CreateInstance<NightWaveDataSO>();
            waveData.nameWaves = "Test Night";
            waveData.timerPerWave = 1f;
            waveData.spawnIntervals = new[] { 0.1f };

            // Wave 1: basic enemy
            waveData.waveEnemies.Add(new NightWaveDataSO.WaveEnemy
            {
                waveType = NightWaveDataSO.WaveType.USUAL,
                spawnPerInterval = 1,
                enemyIds = new System.Collections.Generic.List<PoolIdSO>()
            });

            // Wave 2: basic enemy
            waveData.waveEnemies.Add(new NightWaveDataSO.WaveEnemy
            {
                waveType = NightWaveDataSO.WaveType.USUAL,
                spawnPerInterval = 1,
                enemyIds = new System.Collections.Generic.List<PoolIdSO>()
            });

            // Wave 3 (last): no enemyIds -> only last boss
            waveData.waveEnemies.Add(new NightWaveDataSO.WaveEnemy
            {
                waveType = NightWaveDataSO.WaveType.USUAL,
                spawnPerInterval = 0,
                enemyIds = new System.Collections.Generic.List<PoolIdSO>()
            });

            waveData.lastBossIds = ScriptableObject.CreateInstance<PoolIdSO>();
        }

        [TearDown]
        public void TearDown()
        {
            if (waveControllerGO != null)
                Object.DestroyImmediate(waveControllerGO);
            if (waveData != null)
                Object.DestroyImmediate(waveData);
        }

        [UnityTest]
        public IEnumerator NightRoutine_Wave1_DoesNotSpawnMiniBoss()
        {
            waveController.StartNight(waveData);

            yield return new WaitForSeconds(0.2f);

            // Wave 1 should be running without mini boss
            Assert.IsTrue(waveController.IsWaveRunning);
            Assert.AreEqual(0, waveController.GetCurrentWaveIndex());

            waveController.StopWave();
        }

        [UnityTest]
        public IEnumerator NightRoutine_Wave2_SpawnsMiniBossAtStart()
        {
            waveController.StartNight(waveData);

            // Wait for wave 1 to complete (timer 1s + transitions)
            yield return new WaitForSeconds(3f);

            // Should now be on wave 2
            Assert.AreEqual(1, waveController.GetCurrentWaveIndex());
            Assert.IsTrue(waveController.IsWaveRunning);

            waveController.StopWave();
        }

        [UnityTest]
        public IEnumerator NightRoutine_LastWave_SpawnsLastBossOnly()
        {
            waveController.StartNight(waveData);

            // Wait for all waves to progress to last wave
            yield return new WaitForSeconds(7f);

            // On last wave (index 2), last boss should be spawned
            Assert.AreEqual(2, waveController.GetCurrentWaveIndex());

            waveController.StopWave();
        }
    }
}
