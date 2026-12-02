using UnityEngine;
using UnityEngine.Events;

public class BlackPanel : BasePanel
{
    public override void Init()
    {
        
    }

    public override void ShowMe(UnityAction callback = null)
    {
        callback += () =>
        {
            TimerMgr.Instance.AddTimer(0.2f,() =>UIManager.Instance.HidePanel<BlackPanel>(),true);
        };
        base.ShowMe(callback);
    }
}
