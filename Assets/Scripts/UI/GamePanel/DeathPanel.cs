using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class DeathPanel :BasePanel
{
    public Button btnRespawn,btnBackToTitle;
    public override void Init()
    {
        btnRespawn.onClick.AddListener(() =>
        {
            GameFlowMgr.Instance.Retry();
            SetNotInteractable();
        });
        btnBackToTitle.onClick.AddListener(() =>
        {
            GameFlowMgr.Instance.BackToTitle();
            SetNotInteractable();
        });
    }
    
}
