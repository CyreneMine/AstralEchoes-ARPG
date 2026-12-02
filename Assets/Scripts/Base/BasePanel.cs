using System;
using UnityEngine;
using UnityEngine.Events;

public abstract class BasePanel : MonoBehaviour
{
    public virtual bool PauseGame => false;
    public virtual bool IsPopup => false;//参与逐层关闭
    public abstract void Init();
    private bool isShow = false;
    private CanvasGroup canvasGroup;
    [SerializeField] private float fadeSpeed = 5f;
    private UnityAction callback;
    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    private void Start()
    {
        Init();
    }

    protected virtual void Update()
    {
        UpdateDoSomething();
        if (isShow && canvasGroup.alpha < 1)
        {
            canvasGroup.alpha += fadeSpeed * Time.unscaledDeltaTime;
            if (canvasGroup.alpha >= 1)
            {
                canvasGroup.interactable = true;
                canvasGroup.alpha = 1;
                callback?.Invoke();
            }
        }else if (!isShow && canvasGroup.alpha > 0)
        {
            canvasGroup.alpha -= fadeSpeed * Time.unscaledDeltaTime;
            if (canvasGroup.alpha <= 0)
            {
                canvasGroup.interactable = true;
                canvasGroup.alpha = 0;
                callback?.Invoke();
            }
        }
    }

    public void SetNotInteractable()
    {
        canvasGroup.interactable = false;
    }
    public virtual void UpdateDoSomething()
    {
        
    }
    public virtual void ShowMe(UnityAction callback = null)
    {
        canvasGroup.interactable = false;
        canvasGroup.alpha = 0;
        this.callback = callback;
        isShow = true;
    }
    public virtual void HideMe(UnityAction callback = null)
    {
        canvasGroup.interactable = false;
        canvasGroup.alpha = 1;
        this.callback = callback;
        isShow = false;
    }
}
