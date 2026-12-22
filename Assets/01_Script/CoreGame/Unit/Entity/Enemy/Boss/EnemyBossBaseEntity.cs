using UnityEngine;

public class EnemyBossBaseEntity : EnemyBaseEntity
{
    private EnemyDataSO bossData => entityData as EnemyDataSO;

    public override void ApplyKnockback(Vector3 sourcePosition, float force)
    {
        if (bossData != null)
        {
            // Final Boss: Selalu kebal knockback tanpa syarat
            if (bossData.enemyType == EnemyType.Boss)
                return;

            // MiniBoss: Kebal selama armor masih ada; terkena knockback saat armor habis
            if (bossData.enemyType == EnemyType.MiniBoss && !IsArmorDepleted)
                return;
        }

        base.ApplyKnockback(sourcePosition, force);
    }

    protected override void PerformAttack()
    {
        PlayAttackSfx();
        DealDamageToTarget();
    }
}
