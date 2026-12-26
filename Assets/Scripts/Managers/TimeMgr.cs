using System;
using UnityEngine;

// 只有这里写全局倍率。暂停计数仍由 GameFlowMgr 管理。
public sealed class TimeMgr : BaseManager<TimeMgr>
{
    private float remaining; // 未暂停的实际秒数
    private float slowScale = 1f; // 时缓期间世界时钟的倍率
    public bool IsPaused { get; private set; }
    public bool IsSlowing => remaining > 0f;
    public float PlayerDeltaTime => IsPaused ? 0f : Time.unscaledDeltaTime;
    public float SlowRemaining => remaining;
    public event Action OnTimeStateChanged;

    private TimeMgr()
    {
        MonoMgr.Instance.OnUpdate += Tick;
    }

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused) return;
        IsPaused = paused;
        ApplyTimeScale();
    }

    public bool StartSlow(float scale, float duration)
    {
        if (IsPaused || IsSlowing || duration <= 0f || scale <= 0f || scale >= 1f) return false;
        remaining = duration;
        slowScale = scale;
        ApplyTimeScale();
        return true;
    }

    private void Tick()
    {
        if (!IsSlowing || IsPaused) return;
        if (remaining <= PlayerDeltaTime) StopSlow();
        else remaining -= PlayerDeltaTime;
    }

    public void StopSlow()
    {
        if (!IsSlowing) return;
        remaining = 0f;
        ApplyTimeScale();
    }

    public void Reset()
    {
        IsPaused = false;
        remaining = 0f;
        ApplyTimeScale();
    }

    private void ApplyTimeScale()
    {
        Time.timeScale = IsPaused ? 0f : IsSlowing ? slowScale : 1f;
        OnTimeStateChanged?.Invoke();
    }
}
