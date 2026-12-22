using UnityEngine;

public class EnemyBossBaseEntity : EnemyBaseEntity
{
    private EnemyDataSO bossData => entityData as EnemyDataSO;

    public override void ApplyKnockback(Vector3 sourcePosition, float force)
    {
        bool immune = false;

        if (bossData != null)
        {
            if (bossData.enemyType == EnemyType.Boss)
            {
                // Boss: sepenuhnya mengikuti pengaturan isImmuneToKnockback
                immune = bossData.isImmuneToKnockback;
            }
            else if (bossData.enemyType == EnemyType.MiniBoss)
            {
                // MiniBoss: armor melindungi dari knockback sampai habis
                if (!IsArmorDepleted)
                {
                    immune = true;
                }
                else
                {
                    // Armor habis -> mengikuti pengaturan isImmuneToKnockback
                    immune = bossData.isImmuneToKnockback;
                }
            }
        }

        if (immune)
            return;

        base.ApplyKnockback(sourcePosition, force);
    }

    protected override void PerformAttack()
    {
        PlayAttackSfx();
        DealDamageToTarget();
    }
}
