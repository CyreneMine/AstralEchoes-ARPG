using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

public class ButtonHoverListener :MonoBehaviour,IPointerEnterHandler,ISelectHandler
{
    public event UnityAction<RectTransform> OnHover; 
    public void OnPointerEnter(PointerEventData eventData)
    {
        OnHover?.Invoke(transform as RectTransform);
    }
    public void OnSelect(BaseEventData eventData)
    {
        OnHover?.Invoke(transform as RectTransform);
    }
}
