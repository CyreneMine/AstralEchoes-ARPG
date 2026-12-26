using UnityEngine;

public class PlayerHitState : PlayerState
{
    public PlayerHitState(PlayerController owner) : base(owner)
    {
    }

    private float remaining; // 受击动画与硬直使用同一个玩家时钟
    public override void Enter()
    {
        remaining = owner.StiffTime;
        owner.currentSpeed = 0;
        owner.Animator.SetTrigger("Hit");
    }

    public override void Update()
    {
        if (owner.inputActionsPlayer.Sprint.WasPressedThisFrame())
        {
            owner.ChangeState(owner.PlayerDodgingState);
            return;
        }
        remaining -= TimeMgr.Instance.PlayerDeltaTime;
        if (remaining <= 0f)
        {
            owner.ChangeState(owner.PlayerMovementState);
        }
    }

    public override void Exit()
    {
        owner.isHiting = false;
    }
}
