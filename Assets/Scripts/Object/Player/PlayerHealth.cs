
public class PlayerHealth : CharacterHealth
{
    public bool isInvincible;
    public override void TakeDamage(float damage)
    {
        if (isInvincible)
            return;
        base.TakeDamage(damage);
        // UIManager.Instance.GetPanel<GamePanel>().UpdateHpBar(CurrentHp,MaxHp);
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
