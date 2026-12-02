using UnityEngine;
using UnityEngine.SceneManagement;

public class GameFlowLoadingState:GameFlowState
{
    public GameFlowLoadingState(GameFlowMgr owner) : base(owner)
    {
    }

    private float minShowTime = 1f;
    private float displayProgress;
    private float timer;
    private AsyncOperation async;
    private LoadingPanel loadingPanel;
    public override void Enter()
    {
        UIManager.Instance.HidePanel<GamePanel>();
        owner.ResetPause();
        displayProgress = 0;
        timer = 0;
        async = SceneManager.LoadSceneAsync(owner.TargetSceneName);
        async.allowSceneActivation = false; //加载完不切换
        loadingPanel = UIManager.Instance.ShowPanel<LoadingPanel>();
    }

    public override void Update()
    {
        timer +=Time.unscaledDeltaTime;
        float progress = Mathf.Clamp01(async.progress/0.9f);
        float speed = ((progress >= 1f && timer >= minShowTime) ? 5f : 1f) / minShowTime;
        displayProgress = Mathf.MoveTowards(displayProgress, progress, Time.unscaledDeltaTime*speed);
        loadingPanel.SetFillImage(displayProgress);
        if (displayProgress >=1f)
            async.allowSceneActivation = true;
    }

    public override void Exit()
    {
        UIManager.Instance.HidePanel<LoadingPanel>();
    }
}
