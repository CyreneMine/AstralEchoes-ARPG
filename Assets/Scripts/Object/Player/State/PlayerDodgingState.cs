using UnityEngine;

public class PlayerDodgingState : PlayerState
{
    public PlayerDodgingState(PlayerController owner) : base(owner)
    {
    }
    float dashTimer;
    public override void Enter()
    {
        owner.Health.isInvincible = true;
        dashTimer = owner.DashDuration;
        owner.PerfectDodge.BeginWindow();
        owner.currentSpeed = owner.DashSpeed;
        owner.Animator.SetTrigger("Quick");
    }

    public override void Update()
    {
        dashTimer -= TimeMgr.Instance.PlayerDeltaTime;
        if (dashTimer <= 0)
            owner.ChangeState(owner.PlayerMovementState);
        owner.SetHorizontalVelocity(owner.transform.forward * owner.currentSpeed);
    }

    public override void Exit()
    {
        owner.PerfectDodge.EndWindow();
        owner.Health.isInvincible = false;
    }
}