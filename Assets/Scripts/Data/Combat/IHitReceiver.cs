// 残影和角色都可以接收一次命中，分别决定结算结果。
public interface IHitReceiver
{
    HitResult TakeDamage(HitInfo hitInfo);
}
