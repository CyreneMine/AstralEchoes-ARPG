public abstract class GameFlowState :IState
{
    protected GameFlowMgr owner;

    public GameFlowState(GameFlowMgr owner)
    {
        this.owner = owner;
    }
    public abstract void Enter();
    public abstract void Update();
    public abstract void Exit();
}
