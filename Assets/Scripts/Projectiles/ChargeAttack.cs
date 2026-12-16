using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Destroys all active turrets when the charge meter is full.</summary>
public class ChargeAttack : MonoBehaviour
{
    [SerializeField] private InputActionProperty attackAction = new InputActionProperty(
        new InputAction("Charge Attack", InputActionType.Button,
            "<XRController>{RightHand}/primaryButton"));

    void OnEnable() => attackAction.action?.Enable();

    void OnDisable()
    {
        // Don't disable shared actions that come from an Input Actions asset.
        if (attackAction.reference == null) attackAction.action?.Disable();
    }

    void Update()
    {
        if (attackAction.action != null && attackAction.action.WasPressedThisFrame())
            Attack();
    }

    void Attack()
    {
        if (!ProjectileFeedback.TryUseCharges()) return;

        foreach (var turret in FindObjectsByType<Turret>(FindObjectsSortMode.None))
            Destroy(turret.gameObject);
        foreach (var shot in FindObjectsByType<Projectile>(FindObjectsSortMode.None))
            Destroy(shot.gameObject);
    }

    [ContextMenu("Test: Fill Charges")]
    void FillCharges() => ProjectileFeedback.ReportCharge(ProjectileFeedback.MaxCharges);
}
