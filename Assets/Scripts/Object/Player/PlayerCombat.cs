using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCombat : MonoBehaviour
{
    private Animator animator;
    //TODO 后续补全攻击的连贯 设置预输入阈值
    private void Awake()
    {
        animator = GetComponent<Animator>();
    }
    
    public void OnAttackCheck()
    {
        if (!animator.GetBool("Attacking"))
            return;
        switch (PlayerMgr.Instance.currentWeaponType)
        {
            case 0:
                Collider[] colliders = Physics.OverlapSphere(transform.position + transform.forward, 2, 1 << LayerMask.NameToLayer("Enemy"));
                foreach (Collider other in colliders)
                {
                    EnemyObject enemyObject = other.GetComponent<EnemyObject>();
                    enemyObject.TakeDamage(new HitInfo(gameObject,PlayerMgr.Instance.GetAtkValue(),transform.position));
                }
                break;
        }
    }
    public void Attack()
    {
        animator.SetTrigger("Atk");
        animator.SetBool("Attacking",true);
    }
}
