using UnityEngine;

/// <summary>Gives attack charge on touching the player. Can be deflected; a weak touch is harmless.</summary>
public class BonusProjectile : Projectile
{
    [Header("Bonus")]
    public int chargeAmount = 1;

    protected override bool DropsOnFailedDeflect => false;

    protected override void OnPlayerHit()
    {
        ProjectileFeedback.ReportCharge(chargeAmount);
    }
}
