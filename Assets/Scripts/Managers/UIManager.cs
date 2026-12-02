using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class UIManager:BaseManager<UIManager>
{
    private Transform canvas;
    private List<BasePanel> popupList = new List<BasePanel>();
    private UIManager()
    {
        if (canvas == null)
            canvas = GameObject.Instantiate(Resources.Load<GameObject>("UI/Canvas")).transform;
        GameObject.DontDestroyOnLoad(canvas.gameObject);
    }

    public void PushPopup(BasePanel panel)
    {
        popupList.Add(panel);
    }

    public void OnPanelDestroyed(BasePanel panel)
    {
        if (panel.PauseGame)
            GameFlowMgr.Instance.ReleasePause();
        popupList.Remove(panel);
    }

    public bool CloseTopPopup()
    {
        if (popupList.Count == 0)
            return false;
        BasePanel top = popupList[popupList.Count - 1];
        HidePanel(top.GetType().Name);
        return true;
    }
    private Dictionary<string, BasePanel> panels = new Dictionary<string, BasePanel>();
    
    public T ShowPanel<T>(UnityAction callback = null) where T : BasePanel
    {
        string name = typeof(T).Name;
        if (panels.ContainsKey(name))
        {
            return panels[name] as T;
        }
        GameObject panel = GameObject.Instantiate(Resources.Load<GameObject>($"UI/{name}"));
        panel.transform.SetParent(canvas,false);
        T panelScript = panel.GetComponent<T>();
        panels.Add(name,panelScript);
        panelScript.ShowMe(callback);
        if (panelScript.PauseGame)
            GameFlowMgr.Instance.RequestPause();
        if (panelScript.IsPopup)
            PushPopup(panelScript);
        return panelScript;
    }
    public void HidePanel<T>(bool isFade = true) where T : BasePanel
    {
        HidePanel(typeof(T).Name,isFade);
    }

    public void HidePanel(string name,bool isFade = true)
    {
        if (panels.ContainsKey(name))
        {
            if (isFade)
            {
                panels[name].HideMe(() =>
                {
                    OnPanelDestroyed(panels[name]);
                    GameObject.Destroy(panels[name].gameObject);
                    panels.Remove(name);
                });
            }
            else
            {
                OnPanelDestroyed(panels[name]);
                GameObject.Destroy(panels[name].gameObject);
                panels.Remove(name);
            }
        }
    }
    public T GetPanel<T>() where T : BasePanel
    {
        string name = typeof(T).Name;
        if (panels.ContainsKey(name))
        {
            return panels[name] as T;
        }
        return null;
    }
}
