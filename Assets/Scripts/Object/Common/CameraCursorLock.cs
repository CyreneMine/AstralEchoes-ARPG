using System;
using Unity.Cinemachine;
using UnityEngine;

public class CameraCursorLock : MonoBehaviour
{
    private CinemachineInputAxisController ciac;
    private void Awake()
    {
        ciac = GetComponent<CinemachineInputAxisController>();
    }

    private void OnEnable()
    {
        HandleCursorChanged(PlayerMgr.Instance.CurrentIsCursor);
        PlayerMgr.Instance.OnCursorChanged += HandleCursorChanged;
        SettingMgr.Instance.OnSettingChanged += SetSensitivity;
        SettingMgr.Instance.SetSensitivity(SettingMgr.Instance.SettingData.sensitivity);
        
    }

    private void SetSensitivity(SettingData settingData)
    {
        foreach (var controller in ciac.Controllers)
        {
            if (controller.Name =="Look Orbit X")
            {
                controller.Input.Gain = settingData.sensitivity;
            }
            else if (controller.Name =="Look Orbit Y")
            {
                controller.Input.Gain = -settingData.sensitivity;
            }
            //TODO 其他设置后续扩充
        }
        
    }
    private void OnDisable()
    {
        PlayerMgr.Instance.OnCursorChanged -= HandleCursorChanged;
        SettingMgr.Instance.OnSettingChanged -= SetSensitivity;
    }

    private void HandleCursorChanged(bool isCursor)
    {
        ciac.enabled = !isCursor;
    }
}
