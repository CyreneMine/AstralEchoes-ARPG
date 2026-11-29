using UnityEngine;

public class EnemyPatrolState : EnemyState
{
    public EnemyPatrolState(EnemyAI owner) : base(owner){}

    public override void Enter()
    {
        owner.MoveToCurrentPatrolPoint();
    }
    public override void Update()
    {
        if (owner.isWooden)
            return;
        if (owner.CanLookPlayer())
        {
            owner.StartChase();
            return;
        }
            
        if (owner.HasArrived())
        {
            owner.ChangeState(owner.WaitState);
            return;
        }
    }

    public override void Exit()
    {
        
    }
}
