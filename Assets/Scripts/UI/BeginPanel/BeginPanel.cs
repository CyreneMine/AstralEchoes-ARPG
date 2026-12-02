using UnityEngine;
using UnityEngine.UI;

public class BeginPanel : BasePanel
{
    public Button btnContinue, btnNewGame, btnPractice, btnSetting, btnClose;
    public RectTransform selectMarkTransform;
    public override void Init()
    {
        BindHover(btnContinue);
        BindHover(btnNewGame);
        BindHover(btnPractice);
        BindHover(btnSetting);
        BindHover(btnClose);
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

    public void BindHover(Button btn)
    {
        ButtonHoverListener buttonHoverListener = btn.gameObject.AddComponent<ButtonHoverListener>();
        buttonHoverListener.OnHover += OnButtonHover;
    }

    public void OnButtonHover(RectTransform target)
    {
        Vector3 targetVector3 = new Vector3(selectMarkTransform.position.x, target.position.y,selectMarkTransform.position.z );
        selectMarkTransform.position = targetVector3;
    }

}