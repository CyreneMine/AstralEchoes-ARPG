using TMPro;
using UnityEngine.Events;
using UnityEngine.UI;

public class ConfirmPanel : BasePanel
{
    public override bool IsPopup => true;
    public Button btnConfirm, btnCancel;
    public TMP_Text txtMessage;
    
    public override void Init()
    {
        
    }
    public void Init(string message,UnityAction confirmCallback = null, UnityAction cancelCallback =null)
    {
        txtMessage.text = message;
        confirmCallback += OnclickConfirm;
        cancelCallback += OnclickCancel;
        btnConfirm.onClick.AddListener(confirmCallback);
        btnCancel.onClick.AddListener(cancelCallback);
    }
    private void OnclickConfirm()
    {
        UIManager.Instance.HidePanel<ConfirmPanel>();
    }

    private void OnclickCancel()
    {
        UIManager.Instance.HidePanel<ConfirmPanel>();
    }
}