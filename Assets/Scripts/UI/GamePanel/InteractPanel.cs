using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InteractPanel : BasePanel
{
    public Button[] buttonObjs;
    public GameObject owner;

    protected override void Update()
    {
        base.Update();
        if (gameObject.activeSelf)
        {
            if (PlayerMgr.Instance.inputActions.Player.Interact.WasPressedThisFrame())
            {
                ClickDialogue();
            }
        }
    }

    public void SetOwner(GameObject obj)
    {
        owner = obj;
    }
    public override void Init()
    {
        buttonObjs = transform.GetComponentsInChildren<Button>();
        if (buttonObjs == null || buttonObjs.Length > 0)
        {
            foreach (Button buttonObj in buttonObjs)
            {
                Button button = buttonObj;
                if (button.GetComponentInChildren<TMP_Text>().text.Equals("对话"))
                {
                    button.onClick.AddListener(ClickDialogue);
                }
                else
                {
                    //TODO 留空后续补全功能
                }
                
            }
        }
    }
    public void ClickDialogue()
    {
        if (owner == null)
            return;
        PlayerMgr.Instance.ShowCursor(true);
        //如果触发按钮显示 必定存在GamePanel
        TestDialogue dialogue = owner.GetComponent<TestDialogue>();
        owner = null;
        if (dialogue !=null)
        {
            dialogue.StartDialogue();
        }
        UIManager.Instance.HidePanel<InteractPanel>();
    }
}
