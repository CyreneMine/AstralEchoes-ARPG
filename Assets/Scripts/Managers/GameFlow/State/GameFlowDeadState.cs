using UnityEngine;

public class GameFlowDeadState:GameFlowState
{
    private int timer;
    public GameFlowDeadState(GameFlowMgr owner) : base(owner)
    {
    }

    public override void Enter()
    {
        timer = TimerMgr.Instance.AddTimer(2f, () =>
        {
            UIManager.Instance.ShowPanel<DeathPanel>();
            PlayerMgr.Instance.ShowCursor(true);
        });
    }

    public override void Update()
    {
        
    }

    public override void Exit()
    {
        TimerMgr.Instance.RemoveTimer(timer);
        UIManager.Instance.HidePanel<DeathPanel>();
    }
}
