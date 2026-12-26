using UnityEngine;

// 仅供攻击范围查询，不参与角色移动。复用同一个胶囊，跟随玩家生命周期。
[RequireComponent(typeof(CapsuleCollider))]
public sealed class DodgeGhost : MonoBehaviour, IHitReceiver
{
    private PerfectDodge owner; // 持有残影的能力组件

    public void Initialize(PerfectDodge ability, CharacterController body)
    {
        owner = ability;
        gameObject.layer = body.gameObject.layer;
        CapsuleCollider shape = GetComponent<CapsuleCollider>();
        shape.isTrigger = true;
        shape.center = body.center;
        shape.radius = body.radius;
        shape.height = body.height;
    }

    public HitResult TakeDamage(HitInfo hitInfo)
    {
        // 同帧已取到的查询结果可能包含刚失效的残影。
        if (!isActiveAndEnabled || !owner || !owner.TryTrigger())
            return new HitResult(HitOutcome.Ignored, 0f);

        return new HitResult(HitOutcome.PerfectDodged, 0f);
    }
}
