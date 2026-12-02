using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LoadingPanel:BasePanel
{
    public Image fillImage;
    public TMP_Text loadingText;
    public RectTransform spinner;
    [SerializeField] private float spinSpeed = 180f;

    public override void Init()
    {
        
    }

    public override void UpdateDoSomething()
    {
        if (spinner != null)
            spinner.Rotate(0f, 0f, -spinSpeed * Time.unscaledDeltaTime);
    }

    public void SetFillImage(float fillAmount)
    {
        fillImage.fillAmount = fillAmount;
        loadingText.text = Mathf.RoundToInt(fillAmount*100 )+ "%";
    }
}
