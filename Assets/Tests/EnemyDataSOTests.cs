using NUnit.Framework;
using UnityEngine;

namespace Tests
{
    public class EnemyDataSOTests
    {
        [Test]
        public void PatrolSettings_DefaultValues_AreCorrect()
        {
            var data = ScriptableObject.CreateInstance<EnemyDataSO>();

            Assert.AreEqual(4f, data.granaryPatrolRadius);
            Assert.AreEqual(1.5f, data.patrolWaitTime);
        }

        [Test]
        public void PatrolSettings_CanBeAssigned_RetainsValues()
        {
            var data = ScriptableObject.CreateInstance<EnemyDataSO>();
            data.granaryPatrolRadius = 8f;
            data.patrolWaitTime = 3f;

            Assert.AreEqual(8f, data.granaryPatrolRadius);
            Assert.AreEqual(3f, data.patrolWaitTime);
        }

        [Test]
        public void TargetPriority_Default_IsClosest()
        {
            var data = ScriptableObject.CreateInstance<EnemyDataSO>();
            Assert.AreEqual(EnemyTargetPriority.CLOSEST, data.targetPriority);
        }
    }
}
