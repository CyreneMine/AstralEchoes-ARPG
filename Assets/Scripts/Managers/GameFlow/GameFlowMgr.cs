using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameFlowMgr : BaseManager<GameFlowMgr>
{
    private const string TitleSceneName = "BeginScene";
    StateMachine stateMachine;
    GameFlowTitleState gameFlowTitleState;
    GameFlowLoadingState gameFlowLoadingState;
    GameFlowPlayingState gameFlowPlayingState;
    GameFlowDeadState gameFlowDeadState;
    private Vector3 spawnPos;
    private string targetSceneName;
    private int pauseCount;
    public string TargetSceneName => targetSceneName;

    public int PauseCount => pauseCount;

    public GameFlowTitleState GameFlowTitleState => gameFlowTitleState;
    public GameFlowLoadingState GameFlowLoadingState => gameFlowLoadingState;
    public GameFlowPlayingState GameFlowPlayingState => gameFlowPlayingState;
    public GameFlowDeadState GameFlowDeadState => gameFlowDeadState;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        _ = Instance;
    }
    private GameFlowMgr()
    {
        stateMachine = new StateMachine();
        gameFlowDeadState = new GameFlowDeadState(this);
        gameFlowLoadingState = new GameFlowLoadingState(this);
        gameFlowPlayingState = new GameFlowPlayingState(this);
        gameFlowTitleState = new GameFlowTitleState(this);
        MonoMgr.Instance.OnUpdate += Update;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Update()
    {
        stateMachine.Update();
    }
    public void ChangeState(GameFlowState newState)
    {
        stateMachine.ChangeState(newState);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == TitleSceneName)
        {
            ChangeState(GameFlowTitleState);
            return;
        }
        spawnPos = PlayerMgr.Instance.player.transform.position;
        ChangeState(GameFlowPlayingState);
    }

    public void LoadScene(string sceneName)
    {
        if (stateMachine.CurrentState is GameFlowLoadingState)
            return;
        targetSceneName = sceneName;
        ChangeState(GameFlowLoadingState);
    }
    public void Retry()
    {
        if (stateMachine.CurrentState != gameFlowDeadState)
            return;
        UIManager.Instance.ShowPanel<BlackPanel>(() =>
        {
            PlayerMgr.Instance.player.GetComponent<CharacterController>().enabled = false;
            PlayerMgr.Instance.player.transform.position = spawnPos;
            PlayerMgr.Instance.player.GetComponent<CharacterController>().enabled = true;
            PlayerMgr.Instance.player.Health.Respawn();
        });
        ChangeState(gameFlowPlayingState);
    }

    public void BackToTitle()
    {
        LoadScene(TitleSceneName);
    }

    public void RequestPause()
    {
        pauseCount++;
        if (pauseCount == 1)
        {
            TimeMgr.Instance.SetPaused(true);
            PlayerMgr.Instance.CloseInput();
            PlayerMgr.Instance.ShowCursor(true);
        }
    }

    public void ReleasePause()
    {
        if (pauseCount == 0)
            return;
        pauseCount--;
        if (pauseCount == 0)
        {
            TimeMgr.Instance.SetPaused(false);
            PlayerMgr.Instance.OpenInput();
            if (stateMachine.CurrentState == GameFlowPlayingState)
                PlayerMgr.Instance.ShowCursor(false);
           
        }
    }

    public void ResetPause()
    {
        pauseCount = 0;
        TimeMgr.Instance.Reset();
    }
}