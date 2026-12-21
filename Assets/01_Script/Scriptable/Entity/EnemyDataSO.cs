using UnityEngine;

public enum EnemyType
{
    Basic,
    Healer,
    Scout,
    Tanker,
    MiniBoss,
    Boss
}

[CreateAssetMenu(fileName = "NewEnemyData", menuName = "Data/Entity/Enemy Data")]
public class EnemyDataSO : EntityDataSO
{
    [Header("Type")]
    public EnemyType enemyType;

    [Header ("Execute Settings")]
    public float attackDamage = 90f;
    public float attackRange = 1.5f;
    public float attackCooldown = 1.2f;

    [Min(0)] public int healerHealAmount = 25;

    [Header("Scout Summon")]
    [Min(0)] public int scoutSummonCount = 10;
    [Min(0f)] public float scoutSummonInterval = 10f;
    [Min(0f)] public float scoutSummonRadius = 2f;
    public PoolIdSO scoutSummonPoolId;

    [Min(0)] public int armorHealth = 100;
    [Min(1f)] public float miniBossDamageMultiplier = 1.5f;
    [Min(1f)] public float bossDamageMultiplier = 2f;

    [Header ("Target Priority")]
    public EnemyTargetPriority targetPriority = EnemyTargetPriority.CLOSEST;
    [Header ("Threat Level")]
    public ThreatTier threatTier = ThreatTier.LOW;
    private void OnEnable()
    {
        _faction = FactionType.ENEMY;
    }
}