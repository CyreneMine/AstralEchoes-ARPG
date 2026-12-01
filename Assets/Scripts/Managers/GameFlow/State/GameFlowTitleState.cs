using UnityEngine.SceneManagement;

public class GameFlowTitleState : GameFlowState
{
    public GameFlowTitleState(GameFlowMgr owner) : base(owner)
    {
    }

    public override void Enter()
    {
        PlayerMgr.Instance.ShowCursor(true);
        UIManager.Instance.ShowPanel<BeginPanel>();
    }

    public override void Update()
    {
        
    }

    public override void Exit()
    {
        UIManager.Instance.HidePanel<BeginPanel>();
    }
}
