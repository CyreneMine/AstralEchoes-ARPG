using UnityEngine;
using UnityEngine.UI;

public class PausePanel : BasePanel
{
    public override bool IsPopup => true;
    public override bool PauseGame => true;
    public Button btnResume, btnControls, btnSetting, btnBackToTitle, btnCloseGame;

    public override void Init()
    {
        btnResume.onClick.AddListener(() =>
        {
            UIManager.Instance.HidePanel<PausePanel>();
        });
        btnControls.onClick.AddListener(() =>
        {
            UIManager.Instance.ShowPanel<ControlsPanel>();
        });
        btnSetting.onClick.AddListener(() =>
        {
            UIManager.Instance.ShowPanel<SettingPanel>(); 
        });
        btnBackToTitle.onClick.AddListener(() =>
        {
            ConfirmPanel panel = UIManager.Instance.ShowPanel<ConfirmPanel>();
            panel.Init("是否返回标题，这会导致未保存数据丢失！", () =>
            {
                UIManager.Instance.HidePanel<PausePanel>(false);
                GameFlowMgr.Instance.BackToTitle();
            });
        });
        btnCloseGame.onClick.AddListener(() => { Application.Quit(); });
    }
}