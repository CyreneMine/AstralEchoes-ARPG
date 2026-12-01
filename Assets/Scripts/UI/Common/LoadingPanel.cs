using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LoadingPanel:BasePanel
{
    public Image fillImage;
    public TMP_Text loadingText;
    public override void Init()
    {
        
    }

    public void SetFillImage(float fillAmount)
    {
        fillImage.fillAmount = fillAmount;
        loadingText.text = Mathf.RoundToInt(fillAmount*100 )+ "%";
    }
}
