using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class BeginPanel : BasePanel
{
    public Button btnContinue,btnNewGame,btnPractice,btnSetting,btnClose;
    public override void Init()
    {
        btnContinue.onClick.AddListener(() =>
        {
            SetNotInteractable();
            StartLoadAsync("DemoScene");
        });
        btnNewGame.onClick.AddListener(() =>
        {

        });
        btnPractice.onClick.AddListener(() =>
        {
            SetNotInteractable();
            StartLoadAsync("PracticeScene");
        });
        btnSetting.onClick.AddListener(()=>
        {
            
        });
        btnClose.onClick.AddListener(() =>
        {
            Application.Quit();
        });
    }

    private void StartLoadAsync(string sceneName)
    {
        AsyncOperation async = SceneManager.LoadSceneAsync(sceneName);
        async.completed += operation =>
        {
            UIManager.Instance.HidePanel<BeginPanel>();
            UIManager.Instance.ShowPanel<GamePanel>();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        };
    }
}
