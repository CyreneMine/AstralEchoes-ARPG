using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class SettingPanel : BasePanel
{
    public override bool IsPopup => true;
    public override bool PauseGame => true;
    public Button btnClose,btnReset,btnApply;
    public Toggle togTabCamera,togTabAudio,togTabVideo;
    public Slider sldSensitivity;
    private SettingData data;
    public override void Init()
    { 
        data = SettingMgr.Instance.SettingData;
        sldSensitivity.value = data.sensitivity;
        sldSensitivity.onValueChanged.AddListener(delegate
        {
            SettingMgr.Instance.SetSensitivity(sldSensitivity.value);
        });
        btnClose.onClick.AddListener(() =>
        {
            UIManager.Instance.HidePanel<SettingPanel>();
        });
        btnReset.onClick.AddListener(() =>
        {
            SettingData settingData = new SettingData();
            SettingMgr.Instance.SetSettingData(settingData);
            data = settingData;
            UpdatePanel();
        });
        btnApply.onClick.AddListener(() =>
        {
            SettingMgr.Instance.Save();
        });
    }

    private void UpdatePanel()
    {
        sldSensitivity.value = data.sensitivity;
    }
    public override void HideMe(UnityAction callback = null)
    {
        callback += () =>
        {
            SettingMgr.Instance.Save();
        };
        base.HideMe(callback);
    }
}
