using UnityEngine;

using UnityEngine.UI;

public class BeginPanel : BasePanel
{
    public Button btnContinue, btnNewGame, btnPractice, btnSetting, btnClose;
    public override void Init()
    {
        btnContinue.onClick.AddListener(() => { GameFlowMgr.Instance.LoadScene("DemoScene"); });
        btnNewGame.onClick.AddListener(() => { });
        btnPractice.onClick.AddListener(() => { GameFlowMgr.Instance.LoadScene("PracticeScene"); });
        btnSetting.onClick.AddListener(() => { });
        btnClose.onClick.AddListener(() => { Application.Quit(); });
    }
}