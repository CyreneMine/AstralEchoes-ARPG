using UnityEngine;

public readonly struct HitInfo
{
    public readonly GameObject attacker;
    public readonly float originalDamage;
    public readonly Vector3 sourcePos;
    public HitInfo(GameObject attacker, float originalDamage, Vector3 sourcePos)
    {
        this.attacker = attacker;
        this.originalDamage = originalDamage;
        this.sourcePos = sourcePos;
    }
}
