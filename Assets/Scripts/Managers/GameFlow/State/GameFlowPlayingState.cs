using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class GameFlowPlayingState : GameFlowState
{
    public GameFlowPlayingState(GameFlowMgr owner) : base(owner)
    {
    }

    public override void Enter()
    {
        PlayerMgr.Instance.ShowCursor(false);
        PlayerMgr.Instance.OpenInput();
        UIManager.Instance.ShowPanel<GamePanel>();
    }

    public override void Update()
    {
        if (Keyboard.current.leftAltKey.wasPressedThisFrame)
            PlayerMgr.Instance.ShowCursor(true);
        bool panelNeedCursor = UIManager.Instance.GetPanel<DialoguePanel>()!=null||owner.PauseCount > 0;
        if (Keyboard.current.leftAltKey.wasReleasedThisFrame&&!panelNeedCursor)
            PlayerMgr.Instance.ShowCursor(false);
        if (PlayerMgr.Instance.inputActions.UI.Cancel.WasPressedThisFrame())
        {
            if (!UIManager.Instance.CloseTopPopup())
                UIManager.Instance.ShowPanel<PausePanel>();
            return;
        }
    }

    public override void Exit()
    {
        UIManager.Instance.HidePanel<GamePanel>();
    }
}