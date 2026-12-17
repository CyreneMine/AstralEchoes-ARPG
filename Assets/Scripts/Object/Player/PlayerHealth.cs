
public class PlayerHealth : CharacterHealth
{
    public bool isInvincible;
    public override HitResult TakeDamage(HitInfo hitInfo)
    {
        if (isInvincible)
            return new HitResult(HitOutcome.Invincible,0);
        return base.TakeDamage(hitInfo);
    }

    public override void Dead()
    {
        base.Dead();
        PlayerMgr.Instance.PlayerStateChange(true);
    }

    public override void Respawn()
    {
        base.Respawn();
        PlayerMgr.Instance.PlayerStateChange(false);
    }
}
