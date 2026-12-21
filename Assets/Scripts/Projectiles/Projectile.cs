using System.Collections.Generic;
using UnityEngine;


[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class Projectile : MonoBehaviour
{
    public enum HitResult
    {
        None,
        Deflected,
        DamagedPlayer,
        Environment
    }

    [Header("Motion")]
    public float speed = 8f;

    [Tooltip("Height in metres above the direct path at mid-flight. Zero for a straight shot.")]
    [Min(0f)] public float arcHeight;

    [Tooltip("Seconds before the projectile auto-despawns. 0 = never.")]
    public float maxLifetime = 8f;

    [Tooltip("Use continuous collision to avoid tunneling through thin shields.")]
    public bool useContinuousCollision = true;

    [Header("Damage")]
    [Min(1)] public int damage = 1;

    [Tooltip("Only apply damage to objects on these layers.")]
    public LayerMask playerLayers;

    [Header("Deflection")]
    [Tooltip("Metres below the original return trajectory after travelling 10 m at launch speed.")]
    [Min(0f)] public float returnDropAtTenMetres = 0.45f;

    [Tooltip("Minimum shield speed required to deflect. Below this, the shield blocks nothing.")]
    public float deflectSpeedThreshold = 2.5f;

    [Tooltip("How much shield velocity is added to the reflected projectile.")]
    [Range(0f, 1f)]
    public float shieldVelocityInfluence = 0.5f;

    [Tooltip("Layers considered a valid deflect surface (shields).")]
    public LayerMask shieldLayers;

    [Tooltip("Layer to switch to after a successful deflect. Should NOT collide with player/shield.")]
    public string deflectedLayerName = "DeflectedProjectile";

    [Tooltip("Seconds after deflection during which the projectile can't hit anything.")]
    public float postDeflectIgnoreTime = 0.05f;

    [Header("FX")]
    public GameObject deflectVfxPrefab;
    public GameObject impactVfxPrefab;

    [Header("Debug")]
    public bool debugLogs = false;

    // Runtime
    private Rigidbody rb;
    private Collider col;
    private readonly List<Collider> ignoredOnApproach = new();
    private Vector3 direction;
    private Vector3 launchPosition;
    private Vector3 directVelocity;
    private float arcDuration;
    private float arcElapsed;
    private Vector3 flightVelocity;
    private bool isDeflected;
    private bool isDropped;
    public bool IsDropped => isDropped;
    private float despawnTime = float.PositiveInfinity;
    public float droppedLifetime = 0.4f;
    private Vector3 previousPosition;

    public bool IsDeflected => isDeflected;
    
    // Shared across turrets. The third slot opens at difficulty level 4.
    private static readonly float[] incomingSlotReadyTimes = new float[3];
    private int incomingSlot = -1;

    internal static bool HasIncomingSlot => FindIncomingSlot() >= 0;

    private static int FindIncomingSlot() => System.Array.FindIndex(
        incomingSlotReadyTimes, 0, ProjectileFeedback.CurrentDifficulty.IncomingSlotLimit, IsIncomingSlotReady);

    private static bool IsIncomingSlotReady(float readyTime) => Time.time >= readyTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetIncomingSlots()
    {
        System.Array.Clear(incomingSlotReadyTimes, 0, incomingSlotReadyTimes.Length);
    }

    internal void ReserveIncomingSlot()
    {
        incomingSlot = FindIncomingSlot();
        if (incomingSlot >= 0)
            incomingSlotReadyTimes[incomingSlot] = float.PositiveInfinity;
    }

    private void ReleaseIncomingSlot()
    {
        if (incomingSlot < 0) return;

        incomingSlotReadyTimes[incomingSlot] = Time.time + ProjectileFeedback.CurrentDifficulty.IncomingSlotCooldown;
        incomingSlot = -1;
    }

    void OnDisable()
    {
        ReleaseIncomingSlot();
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();

        rb.useGravity = false;
        rb.collisionDetectionMode = useContinuousCollision
            ? CollisionDetectionMode.ContinuousDynamic
            : CollisionDetectionMode.Discrete;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    /// <summary>Displacement is measured to the aim point at launch, before the player moves.</summary>
    public void Initialize(Vector3 displacement, GameObject shooter)
    {
        launchPosition = previousPosition = transform.position;
        direction = displacement.normalized;
        directVelocity = direction * speed;
        arcElapsed = 0f;
        arcDuration = arcHeight > 0f && speed > 0f ? displacement.magnitude / speed : 0f;

        if (shooter != null)
        {
            // Ignore collisions with the shooter's own colliders.
            shooter.GetComponentsInChildren(ignoredOnApproach);
            foreach (var c in ignoredOnApproach)
                Physics.IgnoreCollision(col, c, true);
        }

        rb.linearVelocity = flightVelocity = directVelocity;

        if (maxLifetime > 0f)
        {
            despawnTime = Time.time + maxLifetime;
        }
        if (arcDuration > 0f)
            despawnTime = Mathf.Min(despawnTime, Time.time + arcDuration + 0.75f);
    }

    void FixedUpdate()
    {
        if (ProjectileFeedback.IsGameOver) return;

        if (Time.time >= despawnTime)
        {
            Despawn();
            return;
        }

        // Detect a direct head/body hit even when the XR rig has no damage collider.
        if (!isDeflected && !isDropped && !hitPlayer && Camera.main != null)
        {
            Vector3 head = Camera.main.transform.position;
            Vector3 chest = head + Vector3.down * 0.35f;
            Vector3 travel = transform.position - previousPosition;
            float t = travel.sqrMagnitude > 0f
                ? Mathf.Clamp01(Vector3.Dot(chest - previousPosition, travel) / travel.sqrMagnitude) : 0f;
            Vector3 closest = previousPosition + travel * t;
            if (Vector3.Distance(closest, chest) < 0.3f || Vector3.Distance(transform.position, head) < 0.25f)
                HitPlayer();
        }
        previousPosition = transform.position;

        if (isDropped || hitPlayer) return;
        if (isDeflected)
        {
            // Scale acceleration by speed squared so slow shots can still reach the field.
            float acceleration = 2f * returnDropAtTenMetres * speed * speed / 100f;
            flightVelocity.y -= acceleration * Time.fixedDeltaTime;
            rb.linearVelocity = flightVelocity;
            if (flightVelocity.sqrMagnitude > 0.0001f)
                rb.MoveRotation(Quaternion.LookRotation(flightVelocity));
            return;
        }
        if (arcDuration > 0f)
        {
            // y = 4h*u*(1-u). The derivative at the step midpoint gives the exact
            // displacement over that physics step, including the descending half.
            float u = (arcElapsed + Time.fixedDeltaTime * 0.5f) / arcDuration;
            float riseSpeed = 4f * arcHeight * (1f - 2f * u) / arcDuration;
            flightVelocity = directVelocity + Vector3.up * riseSpeed;
            direction = flightVelocity.normalized;
            rb.linearVelocity = flightVelocity;
            rb.MoveRotation(Quaternion.LookRotation(direction));
            arcElapsed += Time.fixedDeltaTime;
        }
        else if (rb.linearVelocity.sqrMagnitude > 0.0001f)
        {
            rb.linearVelocity = rb.linearVelocity.normalized * speed;
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        HandleHit(collision.collider, collision.contacts.Length > 0
            ? collision.contacts[0].point
            : transform.position,
            collision.contacts.Length > 0
            ? collision.contacts[0].normal
            : -direction);
    }

    /// <summary>Used if you switch to trigger colliders.</summary>
    void OnTriggerEnter(Collider other)
    {
        // Only needed if the projectile collider is a trigger.
        HandleHit(other, transform.position, -direction);
    }

    void HandleHit(Collider other, Vector3 point, Vector3 normal)
    {
        if (isDropped || hitPlayer || ProjectileFeedback.IsGameOver) return;
        if (other.GetComponentInParent<Projectile>() != null)
        {
            Physics.IgnoreCollision(col, other, true);
            rb.linearVelocity = flightVelocity;
            return;
        }
        if (other.isTrigger && other.GetComponentInParent<Shield>() == null
            && !IsInLayerMask(other.gameObject.layer, playerLayers)) return;
        if (debugLogs)
            Debug.Log($"[Projectile] Hit {other.name} (layer {LayerMask.LayerToName(other.gameObject.layer)})");

        // --- Shield check ---
        if (other.GetComponentInParent<Shield>() != null)
        {
            Shield shield = other.GetComponentInParent<Shield>(); if (isDeflected) return;
            if (shield != null)
            {
                bool fastEnough = shield.HasActiveSwing(deflectSpeedThreshold);
                bool facingRight = shield.CanDeflectFrom(direction);

                if (fastEnough && facingRight)
                {
                    Deflect(shield, point, normal);
                    return;
                }
                else if (debugLogs)
                {
                    Debug.Log($"[Projectile] Deflect failed. Speed {shield.Velocity.magnitude:F2}, facingOK {facingRight}");
                }
            }
        }

        // Failed swipes damage the player and drop the ball.
        if (other.GetComponentInParent<Shield>() != null)
        {
            if (DropsOnFailedDeflect) Drop();
            return;
        }
        // --- Player damage ---
        if (IsInLayerMask(other.gameObject.layer, playerLayers) && !isDeflected)
        {
            HitPlayer();
            return;
        }

        // Incoming balls travel through scenery and neighbouring plants.
        // Only resolved player hits or the flight timeout may remove them.
        if (!isDeflected)
        {
            ignoredOnApproach.Add(other);
            Physics.IgnoreCollision(col, other, true);
            rb.linearVelocity = flightVelocity;
            return;
        }
        if (IsInLayerMask(other.gameObject.layer, playerLayers)) return;

        // Returning shots destroy plants, including their child colliders.
        if (isDeflected)
        {
            var plant = other.GetComponentInParent<Turret>();
            if (plant != null) Destroy(plant.gameObject);
        }

        // --- Environment / anything else ---
        SpawnVfx(impactVfxPrefab, point, normal);
        Despawn();
    }

    void Deflect(Shield shield, Vector3 point, Vector3 normal)
    {
        isDeflected = true;
        ProjectileFeedback.ReportDeflection();
        ReleaseIncomingSlot();
        despawnTime = maxLifetime > 0f ? Time.time + maxLifetime : float.PositiveInfinity;

        // Return towards the field; lateral hand motion steers within a 30 degree cone.
        Vector3 returnDirection = arcDuration > 0f
            ? (launchPosition - rb.position).normalized
            : -direction;
        Vector3 lateralPush = Vector3.ProjectOnPlane(shield.Velocity, returnDirection)
            * shieldVelocityInfluence;
        lateralPush = Vector3.ClampMagnitude(lateralPush, speed * Mathf.Tan(30f * Mathf.Deg2Rad));
        direction = (returnDirection * speed + lateralPush).normalized;
        rb.linearVelocity = flightVelocity = direction * speed;
        transform.rotation = Quaternion.LookRotation(direction);

        // Restore the floor, scenery and plants passed on the way in.
        foreach (var c in ignoredOnApproach)
            if (c != null) Physics.IgnoreCollision(col, c, false);
        ignoredOnApproach.Clear();
        // Re-layer so it no longer hits the player or shields.
        int layer = LayerMask.NameToLayer(deflectedLayerName);
        if (layer >= 0)
            gameObject.layer = layer;
        else if (debugLogs)
            Debug.LogWarning($"[Projectile] Layer '{deflectedLayerName}' not found. Create it in Project Settings → Tags and Layers.");

        // Brief ignore window so the shield that deflected it doesn't immediately re-trigger.
        if (shield.TryGetComponent<Collider>(out var shieldCol) && postDeflectIgnoreTime > 0f)
        {
            Physics.IgnoreCollision(col, shieldCol, true);
            CancelInvoke(nameof(ReenableShieldCollision));
            Invoke(nameof(ReenableShieldCollision), postDeflectIgnoreTime);
        }

        SpawnVfx(deflectVfxPrefab, point, normal);
        shield.OnDeflect(this);

        if (debugLogs)
            Debug.Log($"[Projectile] Deflected! Shield speed {shield.Velocity.magnitude:F2}");
    }

    private Collider lastIgnoredShield;
    void ReenableShieldCollision()
    {
        // We don't keep a reference long-term; leaving the collision ignored
        // for a single shield is usually fine since the projectile is now
        // on a layer that doesn't interact with shields at all.
    }

    void SpawnVfx(GameObject prefab, Vector3 point, Vector3 normal)
    {
        if (prefab == null) return;
        Instantiate(prefab, point, Quaternion.LookRotation(normal));
    }

    private bool hitPlayer;
    void HitPlayer()
    {
        if (isDropped || isDeflected || hitPlayer || ProjectileFeedback.IsGameOver) return;
        hitPlayer = true;
        ReleaseIncomingSlot();
        OnPlayerHit();
        rb.linearVelocity = Vector3.zero;
        col.enabled = false;
        foreach (var visual in GetComponentsInChildren<Renderer>()) visual.enabled = false;
        despawnTime = Time.time + 0.02f;
    }

    // Override these in subclasses to make new projectile types.
    protected virtual bool DropsOnFailedDeflect => true;

    protected virtual void OnPlayerHit()
    {
        ProjectileFeedback.ReportDamage("попадание в игрока", damage);
    }

    void Drop()
    {
        if (isDropped || isDeflected || hitPlayer || ProjectileFeedback.IsGameOver) return;
        isDropped = true;
        ReleaseIncomingSlot();
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.useGravity = true;
        despawnTime = Time.time + Mathf.Max(0.1f, droppedLifetime);
        ProjectileFeedback.ReportDamage("снаряд упал после контакта со щитом", damage);
    }

    void Despawn()
    {
        CancelInvoke();
        Destroy(gameObject);
    }

    static bool IsInLayerMask(int layer, LayerMask mask)
    {
        return (mask.value & (1 << layer)) != 0;
    }
}
