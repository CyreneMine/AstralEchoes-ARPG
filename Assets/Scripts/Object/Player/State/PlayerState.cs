public abstract class PlayerState :IState
{
    protected PlayerController owner;

    public PlayerState(PlayerController owner)
    {
        this.owner = owner;
    }
    public abstract void Enter();

    public abstract void Update();

    public abstract void Exit();

    // 返回 null 表示当前状态不拦截这次命中，继续常规生命结算。
    public virtual HitResult? ResolveHit(HitInfo hitInfo) => null;
}
