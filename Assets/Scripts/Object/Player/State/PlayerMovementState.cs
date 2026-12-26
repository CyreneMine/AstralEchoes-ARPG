using UnityEngine;

public class PlayerMovementState : PlayerState
{
    public PlayerMovementState(PlayerController owner) : base(owner)
    {
    }
    public override void Enter()
    {
        owner.inputActionsPlayer = PlayerMgr.Instance.inputActions.Player;
    }

    public override void Update()
    {
        
        if (owner.inputActionsPlayer.Sprint.WasPressedThisFrame())
        {
            owner.ChangeState(owner.PlayerDodgingState);
            return;
        }

        if (owner.BlockState.CanEnter && owner.inputActionsPlayer.Block.WasPressedThisFrame())
        {
            owner.ChangeState(owner.BlockState);
            return;
        }

        if (owner.AttackPressed)
        {
            owner.ChangeState(owner.PlayerAttackState);
            return;
        }
        owner.FaceMoveDirection();
        Move();
        owner.Animator.SetFloat("Velocity", owner.currentSpeed/owner.RunSpeed);
    }

    private void Move()
    {
        float changeSpeed = owner.HasInputMove ? owner.Acceleration : owner.Deceleration;
        float targetSpeed = owner.GetTargetSpeed();
        owner.currentSpeed = Mathf.MoveTowards(owner.currentSpeed, targetSpeed, changeSpeed * TimeMgr.Instance.PlayerDeltaTime);
        Vector3 horizontalVelocity = owner.transform.forward * owner.currentSpeed;
        owner.SetHorizontalVelocity(horizontalVelocity);
    }

    public override void Exit()
    {
        owner.currentSpeed = 0f;
        owner.Animator.SetFloat("Velocity", 0f);
    }
}
