using Unity.Cinemachine;
using UnityEngine.Events;

public class SettingMgr : BaseManager<SettingMgr>
{
    public SettingData SettingData => settingData;

    private SettingData settingData;
    public event UnityAction<SettingData> OnSettingChanged;

    private SettingMgr()
    {
        settingData = JsonMgr.Instance.LoadData<SettingData>("SettingData");
    }

    public void SetSettingData(SettingData settingData)
    {
        this.settingData = settingData;
        OnSettingChanged?.Invoke(settingData);
    }
    public void SetSensitivity(float sensitivity)
    {
        settingData.sensitivity = sensitivity;
        OnSettingChanged?.Invoke(settingData);
    }

    public void Save()
    {
        JsonMgr.Instance.SaveData(settingData, "SettingData");
    }
}