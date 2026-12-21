using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class PlantVariantTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static System.Type GameType(string name) => Assembly.Load("Assembly-CSharp").GetType(name, true);

    private static GameObject Plant(string kind) =>
        AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Plants/{kind}Plant.prefab");

    private static Component Shot(string kind)
    {
        var turret = Plant(kind).GetComponent(GameType("Turret"));
        var prefab = (GameObject)turret.GetType().GetField("projectilePrefab").GetValue(turret);
        Assert.AreEqual("Projectile_" + kind, prefab.name);
        return prefab.GetComponent(GameType("Projectile"));
    }

    private static void ShieldContact(Component shot, float speed)
    {
        var hand = new GameObject("Test shield");
        var collider = hand.AddComponent<BoxCollider>();
        var shield = hand.AddComponent(GameType("Shield"));
        var velocity = Vector3.forward * speed;
        shield.GetType().GetField("rawVelocity", Private).SetValue(shield, velocity);
        shield.GetType().GetProperty("Velocity").GetSetMethod(true).Invoke(shield, new object[] { velocity });
        GameType("Projectile").GetMethod("HandleHit", Private).Invoke(shot,
            new object[] { collider, shot.transform.position, Vector3.forward });
        Object.Destroy(hand);
    }

    [UnityTest]
    public IEnumerator ReflectedShotsFallAndDisappearOnTheSceneFloor()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("BasicScene");
        var floor = GameObject.Find("Plane").GetComponent<Collider>();
        var type = GameType("Projectile");
        var kinds = new[] { "Basic", "Heavy", "Arc", "Bonus" };
        var bodies = new Rigidbody[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Prefabs/Projectiles/Projectile_{kinds[i]}.prefab");
            // Start beyond the side wall next to the player, with only the ground below.
            var contact = new Vector3(3f * i - 4.5f, 1.15f, 6f);
            var ball = Object.Instantiate(prefab, contact + Vector3.forward * 10f, Quaternion.identity);
            var shot = ball.GetComponent(type);
            var body = bodies[i] = ball.GetComponent<Rigidbody>();
            type.GetMethod("Initialize").Invoke(shot, new object[] { Vector3.back * 10f, null });
            // An incoming shot may have already passed through this collider.
            type.GetMethod("HandleHit", Private).Invoke(shot, new object[] { floor, Vector3.zero, Vector3.up });
            body.position = contact;
            ShieldContact(shot, 4f);
            Assert.IsFalse(Physics.GetIgnoreCollision(ball.GetComponent<Collider>(), floor));
            Assert.Greater(body.linearVelocity.z, 0f);
        }

        float start = Time.time;
        while (Time.time - start < 0.3f) yield return null;
        foreach (var body in bodies)
        {
            Assert.Less(body.linearVelocity.y, 0f);
            Assert.That(body.position.y, Is.InRange(0.8f, 1.15f));
        }
        // All four must disappear before their eight-second lifetime expires.
        while (bodies.Any(body => body != null) && Time.time - start < 6f) yield return null;
        for (int i = 0; i < kinds.Length; i++)
            Assert.IsTrue(bodies[i] == null, kinds[i]);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator HeavyShotNeedsOnlyALightSwingAndDealsTwoDamageOnce()
    {
        yield return new EnterPlayMode();
        var state = new GameObject("Test game state").AddComponent(GameType("ProjectileFeedback"));
        var health = state.GetType().GetField("health", Private);
        var prefab = Shot("Heavy");
        var type = prefab.GetType();
        var hit = type.GetMethod("HitPlayer", Private);

        Component Fire()
        {
            var shot = Object.Instantiate(prefab, Vector3.forward * 10f, Quaternion.identity);
            type.GetMethod("Initialize").Invoke(shot, new object[] { Vector3.back * 10f, null });
            return shot;
        }

        var reflected = Fire();
        Assert.Less(reflected.GetComponent<Rigidbody>().linearVelocity.magnitude, 4f);
        ShieldContact(reflected, 1.5f);
        Assert.AreEqual(true, type.GetProperty("IsDeflected").GetValue(reflected));
        Assert.AreEqual(5, health.GetValue(state));

        var direct = Fire();
        hit.Invoke(direct, null);
        hit.Invoke(direct, null);
        Assert.AreEqual(3, health.GetValue(state));
        var dropped = Fire();
        ShieldContact(dropped, 0f);
        hit.Invoke(dropped, null);
        Assert.AreEqual(1, health.GetValue(state));
        hit.Invoke(Fire(), null);
        Assert.AreEqual(0, health.GetValue(state));
        Assert.AreEqual(true, state.GetType().GetProperty("IsGameOver").GetValue(null));
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator SceneSpawnsBothVariantsAndArcDescendsBeforeReturningToPlant()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("BasicScene");
        var spawner = Object.FindFirstObjectByType(GameType("AreaSpawner"), FindObjectsInactive.Include);
        var entries = (IList)spawner.GetType().GetField("specialSpawns").GetValue(spawner);
        var weights = entries.Cast<object>().ToDictionary(
            e => (GameObject)e.GetType().GetField("prefab").GetValue(e),
            e => (float)e.GetType().GetField("chance").GetValue(e));
        foreach (string kind in new[] { "Heavy", "Arc", "Bonus" })
            Assert.Greater(weights[Plant(kind)], 0f);
        Assert.Less(weights.Values.Sum(), 1f);

        Vector3 start = new Vector3(0, 30, 8);
        var plant = Object.Instantiate(Plant("Arc"), start, Quaternion.LookRotation(Vector3.back));
        var turret = (MonoBehaviour)plant.GetComponent(GameType("Turret"));
        turret.enabled = false;
        turret.GetType().GetMethod("Fire", Private).Invoke(turret, new object[] { start + Vector3.back * 8f });
        var shot = (Component)Object.FindFirstObjectByType(GameType("Projectile"));
        Assert.AreEqual(Shot("Arc").name + "(Clone)", shot.name);
        var body = shot.GetComponent<Rigidbody>();
        float deadline = Time.time + 1.5f;
        float peak = 0f;
        while (body.position.z > 1f && Time.time < deadline)
        {
            yield return null;
            peak = Mathf.Max(peak, body.position.y - start.y);
        }
        Assert.That(peak, Is.EqualTo(1.65f).Within(0.18f));
        Assert.Less(body.linearVelocity.y, 0f);
        Assert.That(body.position.x, Is.EqualTo(start.x).Within(0.01f));
        ShieldContact(shot, 3f);
        Assert.Greater(body.linearVelocity.z, 0f);
        Assert.AreEqual(true, shot.GetType().GetProperty("IsDeflected").GetValue(shot));
        deadline = Time.time + 1.6f;
        while (plant != null && Time.time < deadline) yield return null;
        Assert.IsTrue(plant == null, "The reflected shot must be able to hit its own plant.");

        // A second shot from normal spawn height should reach the player without a shield.
        var state = Object.FindFirstObjectByType(GameType("ProjectileFeedback"), FindObjectsInactive.Include);
        ((Component)state).gameObject.SetActive(true);
        var health = state.GetType().GetField("health", Private);
        var head = Camera.main.transform;
        var origin = head.position + Vector3.forward * 8f + Vector3.down * 0.6f;
        var incoming = Object.Instantiate(Plant("Arc"), origin, Quaternion.LookRotation(Vector3.back));
        var gun = (MonoBehaviour)incoming.GetComponent(GameType("Turret"));
        gun.enabled = false;
        var offset = (Vector3)gun.GetType().GetField("targetOffset").GetValue(gun);
        gun.GetType().GetMethod("Fire", Private).Invoke(gun, new object[] { head.position + offset });
        deadline = Time.time + 1.6f;
        while ((int)health.GetValue(state) == 5 && Time.time < deadline) yield return null;
        Assert.AreEqual(4, health.GetValue(state));
        yield return new ExitPlayMode();
    }
}
