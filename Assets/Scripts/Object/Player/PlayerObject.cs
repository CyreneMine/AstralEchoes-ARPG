using UnityEngine;

public class PlayerObject : CharacterObject
{
    private PlayerController controller;
    protected new PlayerHealth health => base.health as PlayerHealth;
    public new PlayerHealth Health => health;
    protected override void Awake()
    {
        base.Awake();
        controller = GetComponent<PlayerController>();
        PlayerMgr.Instance.InitPlayer(this);
        //TODO 测试写死 后续动态更新
        Init(0, CharacterConfig.CharacterType.Player);
        PlayerMgr.Instance.OnPlayerLevelChange += UpdateStats;
    }

    public override HitResult TakeDamage(HitInfo hitInfo)
    {
        if (health.isDead || health.isInvincible || !controller || !controller.isActiveAndEnabled)
            return base.TakeDamage(hitInfo);

        return controller.ResolveHit(hitInfo) ?? base.TakeDamage(hitInfo);
    }

    protected override int GetLevel()
    {
        return PlayerMgr.Instance.saveData.level;
    }

    public void ClearBuff()
    {
        Stats.ClearPlayerBuff();
        UpdateStats();
    }

    public void AddBuff(BuffType type, float value)
    {
        Stats.AddBuff(type, value);
        UpdateStats();
    }

    public void UpdateStats()
    {
        Stats.Recalculate(GetLevel());
        health.UpdateStats(Stats.MaxHp, Stats.Def);
    }

    private void OnDestroy()
    {
        PlayerMgr.Instance.OnPlayerLevelChange -= UpdateStats;
    }
}
