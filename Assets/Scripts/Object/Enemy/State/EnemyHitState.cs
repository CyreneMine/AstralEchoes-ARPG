using UnityEngine;

public class EnemyHitState : EnemyState
{
    public EnemyHitState(EnemyAI owner) : base(owner)
    {
    }

    float currentTime;

    public override void Enter()
    {
        owner.Agent.isStopped = true;
        owner.Agent.velocity = Vector3.zero;
        currentTime = Time.time;
        
        //TODO 这里可以更具owner的伤害数字给不同的受击动作 后面有时间再细化
        owner.Animator.SetTrigger("hit");
    }

    public override void Update()
    {
        if (currentTime + owner.Config.stiffTime < Time.time)
        {
            if (owner.isWooden)
            {
                owner.ChangeState(owner.PatrolState);
                return;
            }
            owner.ChangeState(owner.ReturnState);
        }
    }

    public override void Exit()
    {
        owner.Agent.isStopped = false;
    }
}