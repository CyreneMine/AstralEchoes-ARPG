using UnityEngine;

public class EnemyStiffState :EnemyState
{
    public EnemyStiffState(EnemyAI owner) : base(owner)
    {
    }
    float currentTime;
    public override void Enter()
    {
        currentTime = Time.time;
        //TODO 这里可以更具owner的伤害数字给不同的受击动作 后面有时间再细化
        owner.Animator.SetTrigger("hit");
    }

    public override void Update()
    {
        if (currentTime+owner.Config.stiffTime < Time.time)
        {
            owner.ChangeState(owner.ReturnState);
        }
    }

    public override void Exit()
    {
        
    }
}
