using UnityEngine;

public sealed class PlayerBlockState : PlayerState
{
    private static readonly int BlockPose = Animator.StringToHash("BlockTime");
    private static readonly int Block = Animator.StringToHash("Base Layer.Block");
    private static readonly int Locomotion = Animator.StringToHash("Base Layer.Blend Tree");
    private float poseElapsed; // 举剑动作用玩家时间，弹反窗口和冷却仍用世界时间
    private float nextBlockTime; // 松开右键不会重置冷却
    private float parryEndTime; // 每次成功后更新
    private int parryCount; // 仅在重新进入格挡时清零
    private GuardFeedback feedback;

    public PlayerBlockState(PlayerController owner) : base(owner) { }

    public bool CanEnter => owner.CanGuard && Time.time >= nextBlockTime;

    public override void Enter()
    {
        poseElapsed = 0f;
        float enteredAt = Time.time;
        nextBlockTime = enteredAt + owner.BlockCooldown;
        parryEndTime = enteredAt + owner.ParryWindow;
        parryCount = 0;
        owner.Animator.SetFloat(BlockPose, 0f);
        owner.Animator.CrossFadeInFixedTime(Block, 0.06f, 0, 0f);
    }

    public override void Update()
    {
        if (!owner.CanGuard || !owner.inputActionsPlayer.Block.IsPressed())
        {
            owner.ChangeState(owner.PlayerMovementState);
            return;
        }
        if (owner.inputActionsPlayer.Sprint.WasPressedThisFrame())
        {
            owner.ChangeState(owner.PlayerDodgingState);
            return;
        }

        owner.FaceMoveDirection();
        // S_Evade 共 44 帧，先举剑，再停在第 15 帧。仅控制当前动作的采样时间。
        poseElapsed += TimeMgr.Instance.PlayerDeltaTime;
        owner.Animator.SetFloat(BlockPose, Mathf.Min(poseElapsed * 30f, 15f) / 44f);
    }

    public override HitResult? ResolveHit(HitInfo hitInfo)
    {
        Vector3 direction = hitInfo.sourcePos - owner.transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.000001f) return null;
        float minDot = Mathf.Cos(owner.BlockAngle * 0.5f * Mathf.Deg2Rad);
        if (Vector3.Dot(owner.transform.forward, direction.normalized) < minDot) return null;

        bool parried = parryCount < owner.MaxParries && Time.time < parryEndTime;
        if (parried)
        {
            parryCount++;
            parryEndTime = Time.time + owner.ChainWindow;
        }
        HitOutcome outcome = parried ? HitOutcome.Parried : HitOutcome.Blocked;
        if (!feedback) feedback = GuardFeedback.Create(owner.transform);
        feedback.Show(outcome, parryCount);
        return new HitResult(outcome, 0f);
    }

    public override void Exit()
    {
        owner.Animator.CrossFadeInFixedTime(Locomotion, 0.14f, 0, 0f);
    }
}
