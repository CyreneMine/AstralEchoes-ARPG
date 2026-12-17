using System;
using UnityEngine;

public class EnemyObject : CharacterObject
{
    [SerializeField] private int enemyId;
    public int EnemyId => enemyId;
    public HealthBarController hpController;
    public EnemyAI ai;
    protected override void Awake()
    {
        base.Awake();
        //TODO 测试使用 先写死后续动态更新
        Init(enemyId,CharacterConfig.CharacterType.Enemy);
        UpdateHealthBar();
    }

    public void UpdateHealthBar()
    {
      hpController.updateHealthBar(health.CurrentHp,health.MaxHp);
    }

    public override HitResult TakeDamage(HitInfo hitInfo)
    {
        HitResult result = base.TakeDamage(hitInfo);
        UpdateHealthBar();
        return result;
    }

    public void Spawn(Vector3 pos,Transform[] patrolPoints)
    {
        health.Respawn();
        UpdateHealthBar();
        ai.ResetAI(pos, patrolPoints);
    }
}
