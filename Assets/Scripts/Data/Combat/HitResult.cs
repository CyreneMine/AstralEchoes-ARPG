public readonly struct HitResult
{
    public readonly HitOutcome outcome;
    public readonly float realDamage;

    public HitResult(HitOutcome outcome, float realDamage)
    {
        this.outcome = outcome;
        this.realDamage = realDamage;
    }
}

public enum HitOutcome
{
    Ignored,
    Normal,
    Invincible,
    Blocked,
    Parried,
    PerfectDodged
}