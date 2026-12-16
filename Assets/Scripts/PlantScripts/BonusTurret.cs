using UnityEngine;

/// <summary>Turret for bonus shots. Add bonus-only behaviour here.</summary>
public class BonusTurret : Turret
{
    protected override void OnFired(Projectile shot)
    {
        if (!(shot is BonusProjectile))
            Debug.LogWarning($"[BonusTurret] {name}: projectile prefab is not a BonusProjectile", this);
    }
}
