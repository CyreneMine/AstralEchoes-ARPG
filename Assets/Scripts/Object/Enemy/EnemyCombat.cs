using System.Collections;
using UnityEngine;

public class EnemyCombat : MonoBehaviour
{
    private Animator animator;
    private CharacterConfig.CharacterData config;
    private CharacterHealth health;
    private EnemyObject enemyObject;
    private float lastTime;
    private bool isAttacking;
    public bool IsAttacking => isAttacking&&Time.time <attackStartTime+maxAttackTime;
    private float attackStartTime;
    [SerializeField]private float maxAttackTime = 3f;
    [SerializeField] private bool continueAfterParry; // 精英和首领勾选后，弹反不打断后续攻击
    private Coroutine parryStop;
    private float speedBeforeStop;
    private void Awake()
    {
        enemyObject = GetComponent<EnemyObject>();
        animator = GetComponent<Animator>();
        config = ConfigMgr.Instance.GetCharacterData(CharacterConfig.CharacterType.Enemy, enemyObject.EnemyId);
        health = GetComponent<CharacterHealth>();
    }
    public void TryAttack()
    {
        if (health.isDead)
            return;
        if (Time.time > config.atkCooldown+lastTime)
        {
            if (animator !=null)
            {
                animator.SetTrigger("fire");
                isAttacking = true;
                attackStartTime = Time.time;
                lastTime = Time.time;
            }
        }
    }

    public void OnAttackCheck()
    {
        if (!isAttacking)
            return;
        //动画事件
        Collider[] colliders = Physics.OverlapSphere(transform.position, config.atkRange, 1 << LayerMask.NameToLayer("Player"), QueryTriggerInteraction.Collide);
        foreach (Collider collider in colliders)
        {
            if (health.isDead)
                return;
            if (!collider.TryGetComponent(out IHitReceiver receiver)) continue;
            HitResult result = receiver.TakeDamage(new HitInfo(gameObject, config.atk, transform.position));
            if (result.outcome == HitOutcome.Parried && !continueAfterParry)
            {
                OnAttackEnd();
                if (TryGetComponent(out EnemyAI ai) && ai.isActiveAndEnabled)
                {
                    ai.OnParried();
                    if (parryStop == null && animator && isActiveAndEnabled)
                        parryStop = StartCoroutine(StopOnParry());
                }
                return;
            }
        }
    }
    private IEnumerator StopOnParry()
    {
        // 只停被弹开的敌人，不影响全局暂停计数和其他敌人的连续攻击。
        speedBeforeStop = animator.speed;
        animator.speed = 0f;
        yield return new WaitForSeconds(0.06f);
        animator.speed = speedBeforeStop;
        parryStop = null;
    }

    private void OnDisable()
    {
        if (parryStop == null) return;
        StopCoroutine(parryStop);
        if (animator) animator.speed = speedBeforeStop;
        parryStop = null;
    }

    public void OnAttackEnd()
    {
        isAttacking = false;
    }
}
