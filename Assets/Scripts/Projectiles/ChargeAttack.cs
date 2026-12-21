using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Fires a ring of seeds and extra seeds aimed at existing threats.</summary>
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
        while (active.Count > 0) Recycle(active.Count - 1);
    }

    void Update()
    {
        if (attackAction.action != null && attackAction.action.WasPressedThisFrame())
            Attack();
    }

    void Attack()
    {
        if (!ProjectileFeedback.TryUseCharges()) return;

        var camera = Camera.main;
        Vector3 origin = camera ? camera.transform.position + Vector3.down * 0.35f : transform.position;
        for (int i = 0; i < ringCount; i++)
            Launch(origin, Quaternion.Euler(0, i * 360f / ringCount, 0) * Vector3.forward);

        foreach (var turret in FindObjectsByType<Turret>(FindObjectsSortMode.None))
            AimAt(origin, turret);
        foreach (var shot in FindObjectsByType<Projectile>(FindObjectsSortMode.None))
            AimAt(origin, shot);
    }

    [Header("Seed burst")]
    [SerializeField, Range(4, 48)] int ringCount = 20;
    [SerializeField, Min(1f)] float speed = 13f;
    [SerializeField, Min(0.01f)] float radius = 0.075f;
    [SerializeField, Min(1f)] float range = 16f;
    [SerializeField] Color seedColor = new Color(1f, 0.68f, 0.08f);

    class Seed
    {
        public Transform visual;
        public Collider target;
        public Vector3 direction;
        public float remaining;
    }

    readonly List<Seed> active = new();
    readonly Stack<Seed> pool = new();
    Collider[] overlaps = new Collider[16];

    void AimAt(Vector3 origin, Component threat)
    {
        var target = threat.GetComponentInChildren<Collider>();
        if (target && target.enabled && target.bounds.SqrDistance(origin) <= range * range)
            Launch(origin, (target.bounds.center - origin).normalized, target);
    }

    void Launch(Vector3 origin, Vector3 direction, Collider target = null)
    {
        if (!pool.TryPop(out var seed))
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Charge Seed";
            sphere.transform.SetParent(transform, true);
            // Only the swept query below handles hits. Never push the player or trigger shields.
            sphere.GetComponent<SphereCollider>().enabled = false;
            var mesh = sphere.GetComponent<MeshRenderer>();
            mesh.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", seedColor);
            mesh.SetPropertyBlock(properties);
            seed = new Seed { visual = sphere.transform };
        }

        seed.visual.position = origin;
        seed.visual.localScale = Vector3.one * (2f * radius);
        seed.visual.gameObject.SetActive(true);
        seed.direction = direction;
        seed.remaining = range;
        seed.target = target;
        active.Add(seed);
    }

    void FixedUpdate()
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var seed = active[i];
            Vector3 from = seed.visual.position;
            if (seed.target && seed.target.enabled)
                seed.direction = (seed.target.bounds.center - from).normalized;

            float step = Mathf.Min(speed * Time.fixedDeltaTime, seed.remaining);
            Vector3 to = from + seed.direction * step;
            seed.visual.position = to;
            seed.remaining -= step;
            if (HitThreat(from, to) || seed.remaining <= 0f)
                Recycle(i);
        }
    }

    bool HitThreat(Vector3 from, Vector3 to)
    {
        // Sweep the entire step, including targets already touching the launch point.
        int count;
        while ((count = Physics.OverlapCapsuleNonAlloc(from, to, radius, overlaps,
                   Physics.AllLayers, QueryTriggerInteraction.Collide)) == overlaps.Length)
            System.Array.Resize(ref overlaps, overlaps.Length * 2);

        for (int i = 0; i < count; i++)
        {
            Component threat = overlaps[i].GetComponentInParent<Projectile>();
            if (!threat) threat = overlaps[i].GetComponentInParent<Turret>();
            if (!threat || !threat.gameObject.activeInHierarchy) continue;

            threat.gameObject.SetActive(false);
            Destroy(threat.gameObject);
            return true;
        }
        return false;
    }

    void Recycle(int index)
    {
        var seed = active[index];
        seed.visual.gameObject.SetActive(false);
        seed.target = null;
        pool.Push(seed);
        active.RemoveAt(index);
    }

    [ContextMenu("Test: Fire Charge Attack")]
    void TestAttack()
    {
        if (Application.isPlaying) Attack();
    }

    [ContextMenu("Test: Fill Charges")]
    void FillCharges() => ProjectileFeedback.ReportCharge(ProjectileFeedback.MaxCharges);
}
