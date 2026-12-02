using UnityEngine;
using UnityEngine.UI;

public class BeginPanel : BasePanel
{
    public Button btnContinue, btnNewGame, btnPractice, btnSetting, btnClose;

    public override void Init()
    {
        btnContinue.onClick.AddListener(() => { GameFlowMgr.Instance.LoadScene("DemoScene"); });
        btnNewGame.onClick.AddListener(() =>
        {
            ConfirmPanel panel = UIManager.Instance.ShowPanel<ConfirmPanel>();
            panel.Init("开始新的旅程？\n当前存档会被清空",() =>
            {
                PlayerMgr.Instance.ResetData();
                MissionMgr.Instance.ResetData();
                PlayerItemMgr.Instance.ResetData();
                BuffMgr.Instance.ClearAll();
                GameFlowMgr.Instance.LoadScene("DemoScene"); 
            });
        });
        btnPractice.onClick.AddListener(() => { GameFlowMgr.Instance.LoadScene("PracticeScene"); });
        btnSetting.onClick.AddListener(() => { UIManager.Instance.ShowPanel<SettingPanel>(); });
        btnClose.onClick.AddListener(() => { Application.Quit(); });
    }
}