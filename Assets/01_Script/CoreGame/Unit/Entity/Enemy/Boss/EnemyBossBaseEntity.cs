using UnityEngine;

public class EnemyBossBaseEntity : EnemyBaseEntity
{
    private EnemyBossDataSO bossData => entityData as EnemyBossDataSO;

    public override void ApplyKnockback(Vector3 sourcePosition, float force)
    {
        if (bossData != null && bossData.isImmuneToKnockback)
            return;

        base.ApplyKnockback(sourcePosition, force);
    }

    protected override void PerformAttack()
    {
        PlayAttackSfx();
        DealDamageToTarget();
    }
}
