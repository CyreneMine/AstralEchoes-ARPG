using UnityEngine;
using UnityEngine.UI;

public class ControlsPanel : BasePanel
{
    public override bool IsPopup => true;
    public Button btnClose;
    public override void Init()
    {
        btnClose.onClick.AddListener(() =>
        {
            UIManager.Instance.HidePanel<ControlsPanel>();
        });
    }
    
}
