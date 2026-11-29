using UnityEngine;

public class PlayerHitState : PlayerState
{
    public PlayerHitState(PlayerController owner) : base(owner)
    {
    }

    private float currentTime;
    public override void Enter()
    {
        currentTime = Time.time;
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
        if (Time.time > currentTime+owner.StiffTime)
        {
            owner.ChangeState(owner.PlayerMovementState);
        }
    }

    public override void Exit()
    {
        owner.isHiting = false;
    }
}
