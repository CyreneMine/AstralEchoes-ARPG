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
        btnControls.onClick.AddListener(() => { });
        btnSetting.onClick.AddListener(() =>
        {
            UIManager.Instance.ShowPanel<SettingPanel>(); 
        });
        btnBackToTitle.onClick.AddListener(() =>
        {
            GameFlowMgr.Instance.BackToTitle();
            UIManager.Instance.HidePanel<PausePanel>();
        });
        btnCloseGame.onClick.AddListener(() => { Application.Quit(); });
    }
}