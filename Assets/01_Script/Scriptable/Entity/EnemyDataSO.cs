using UnityEngine;

public enum EnemyType
{
    Basic,
    Healer,
    Scout,
    Tanker,
    MiniBoss,
    Boss,
    Gold
}

[CreateAssetMenu(fileName = "NewEnemyData", menuName = "Data/Entity/Enemy Data")]
public class EnemyDataSO : EntityDataSO
{
    [Header("Type")]
    public EnemyType enemyType;

    [Header("Execute Settings")]
    public float attackDamage = 90f;
    public float attackRange = 1.5f;
    public float attackCooldown = 1.2f;

    [Header("Healer Settings")]
    [Min(0)] public int healerHealAmount = 30;
    [Min(0f)] public float healerHealRadius = 6f;
    [Min(0f)] public float healerHealInterval = 10f;
    [Min(0f)] public float healerStopFollowDistance = 2.5f; // Dipindahkan ke sini

    [Header("Scout Summon")]
    [Min(0)] public int scoutSummonCount = 10;
    [Min(0f)] public float scoutSummonInterval = 10f;
    [Min(0f)] public float scoutSummonRadius = 2f;
    public PoolIdSO scoutSummonPoolId;

    [Header("Scout Behavior")]
    [Min(0f)] public float scoutSafeDistanceFromGranary = 4f;
    [Min(0)] public int scoutInitialSummonCount = 3;
    [Min(0)] public int scoutRepeatSummonCount = 2;
    [Min(0f)] public float scoutRespawnCooldownSeconds = 10f;
    [Min(0f)] public float scoutMinionAheadDistance = 0.75f;
    [Min(0f)] public float scoutSideResolveFallbackDistance = 0.1f;

    [Header("Kill Bonus Settings")]
    [Min(0)] public int killBonusMoney = 100;

    [Header("Gold Steal Behavior")]
    [Min(1)] public int goldStealAttackCount = 3;
    [Min(1)] public int goldMoneyPerSteal = 1;
    [Min(0.1f)] public float goldStealAttackRange = 1.5f;
    [Min(0.1f)] public float goldRetreatArriveDistance = 0.2f;

    [Header("Boss / Armored Settings")]
    [Min(0)] public int armorHealth = 100;
    [Min(1f)] public float miniBossDamageMultiplier = 1.5f;
    [Min(1f)] public float bossDamageMultiplier = 2f;

    [Header("Target Priority")]
    public EnemyTargetPriority targetPriority = EnemyTargetPriority.CLOSEST;

    [Header("Patrol Settings")]
    [Min(0f)] public float granaryPatrolRadius = 4f;
    [Min(0f)] public float patrolWaitTime = 1.5f;

    [Header("Threat Level")]
    public ThreatTier threatTier = ThreatTier.LOW;

    [Header("Boss Settings")]
    public string bossTitle = "Boss";

    [Tooltip("Jika true, bos tidak terpental saat dipukul skill pemain.")]
    public bool isImmuneToKnockback = true;

    private void OnEnable()
    {
        _faction = FactionType.ENEMY;
    }
}