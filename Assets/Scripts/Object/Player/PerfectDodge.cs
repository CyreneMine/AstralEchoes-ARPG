using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PerfectDodge : MonoBehaviour
{
    private PlayerController player; // 持有可调参数的玩家
    private DodgeGhost ghost; // 每个玩家只创建一个，不跟随玩家移动
    private float nextReadyTime; // 世界时间，时缓期间冷却同样减速
    private PerfectDodgeEffect effect; // 时缓期间才提交渲染

    public void Initialize(PlayerController controller)
    {
        player = controller;
        GameObject instance = new GameObject("DodgeGhost");
        instance.SetActive(false);
        SceneManager.MoveGameObjectToScene(instance, gameObject.scene);
        ghost = instance.AddComponent<DodgeGhost>();
        ghost.Initialize(this, player.Controller);
        effect = gameObject.AddComponent<PerfectDodgeEffect>();
    }

    public void BeginWindow()
    {
        if (!isActiveAndEnabled || Time.time < nextReadyTime || TimeMgr.Instance.IsSlowing) return;
        ghost.transform.SetPositionAndRotation(transform.position, transform.rotation);
        ghost.transform.localScale = transform.lossyScale;
        ghost.gameObject.SetActive(true);
    }

    public void EndWindow()
    {
        if (ghost) ghost.gameObject.SetActive(false);
    }

    internal bool TryTrigger()
    {
        if (!ghost.gameObject.activeSelf || !player.isActiveAndEnabled || player.Health.isDead ||
            !player.Health.isInvincible || Time.time < nextReadyTime) return false;

        EndWindow();
        if (!TimeMgr.Instance.StartSlow(player.DodgeScale, player.DodgeDuration)) return false;
        nextReadyTime = Time.time + player.DodgeCooldown;
        effect.Play(player.DodgeStyle, ghost.transform.position + Vector3.up);
        return true;
    }

    private void OnDisable() => EndWindow();

    private void OnDestroy()
    {
        if (ghost) Destroy(ghost.gameObject);
    }
}
