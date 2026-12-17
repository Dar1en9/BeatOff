using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class ShieldHitTests
{
    [TestCase(0, 1, 0, 200, 2f, 2, 0f)]
    [TestCase(200, 1, 0, 200, 2f, 2, 1f)]
    [TestCase(201, 2, 201, 600, 1.5f, 2, 0f)]
    [TestCase(600, 2, 201, 600, 1.5f, 2, 1f)]
    [TestCase(601, 3, 601, 1500, 1.2f, 2, 0f)]
    [TestCase(1500, 3, 601, 1500, 1.2f, 2, 1f)]
    [TestCase(1501, 4, 1501, 9999, 1f, 3, 1f)]
    [TestCase(10000, 4, 1501, 9999, 1f, 3, 1f)]
    public void DifficultyUsesInclusiveScoreRanges(
        int score, int level, int minimum, int maximum, float cooldown, int slots, float progress)
    {
        var feedbackType = Assembly.Load("Assembly-CSharp").GetType("ProjectileFeedback");
        var difficulty = feedbackType.GetMethod("GetDifficulty", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { score });
        var tier = difficulty.GetType();

        Assert.That(tier.GetField("Level").GetValue(difficulty), Is.EqualTo(level));
        Assert.That(tier.GetField("MinimumScore").GetValue(difficulty), Is.EqualTo(minimum));
        Assert.That(tier.GetField("MaximumScore").GetValue(difficulty), Is.EqualTo(maximum));
        Assert.That(tier.GetField("IncomingSlotCooldown").GetValue(difficulty), Is.EqualTo(cooldown));
        Assert.That(tier.GetField("IncomingSlotLimit").GetValue(difficulty), Is.EqualTo(slots));
        Assert.That(tier.GetMethod("Progress").Invoke(difficulty, new object[] { score }), Is.EqualTo(progress));
    }

    [UnityTest]
    public IEnumerator FinalDifficultyOpensThirdSharedSlotAndUpdatesHud()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("BasicScene");

        var assembly = Assembly.Load("Assembly-CSharp");
        var projectileType = assembly.GetType("Projectile");
        var feedbackType = assembly.GetType("ProjectileFeedback");
        const BindingFlags instanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;
        const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.NonPublic;
        var stateObject = Array.Find(SceneManager.GetActiveScene().GetRootGameObjects(),
            root => root.name == "Player game state");
        var feedback = stateObject.GetComponent(feedbackType);
        stateObject.SetActive(true);
        var fill = (RectTransform)feedbackType.GetField("progressFill", instanceFlags).GetValue(feedback);
        var deflections = feedbackType.GetField("deflections", instanceFlags);
        var reportDeflection = feedbackType.GetMethod("ReportDeflection");
        var reserveSlot = projectileType.GetMethod("ReserveIncomingSlot", instanceFlags);
        var hasSlot = projectileType.GetProperty("HasIncomingSlot", staticFlags);
        var readyTimes = (float[])projectileType.GetField("incomingSlotReadyTimes", staticFlags).GetValue(null);

        var first = CreateProjectile();
        reserveSlot.Invoke(first, null);
        reserveSlot.Invoke(CreateProjectile(), null);
        Assert.That(hasSlot.GetValue(null), Is.False);
        Assert.That(fill.anchorMax.x, Is.Zero);

        deflections.SetValue(feedback, 9);
        reportDeflection.Invoke(null, null);
        Assert.That(LabelText("levelLabel"), Is.EqualTo("Уровень 1"));
        Assert.That(fill.anchorMax.x, Is.EqualTo(1f));
        reportDeflection.Invoke(null, null);
        Assert.That(LabelText("levelLabel"), Is.EqualTo("Уровень 2"));
        Assert.That(LabelText("minimumScoreLabel"), Is.EqualTo("201"));
        Assert.That(LabelText("maximumScoreLabel"), Is.EqualTo("600"));
        Assert.That(fill.anchorMax.x, Is.EqualTo(19f / 399f).Within(0.001f));

        deflections.SetValue(feedback, 74);
        reportDeflection.Invoke(null, null);
        Assert.That(LabelText("levelLabel"), Is.EqualTo("Уровень 3"));
        Assert.That(hasSlot.GetValue(null), Is.False);
        reportDeflection.Invoke(null, null);
        Assert.That(LabelText("levelLabel"), Is.EqualTo("Уровень 4"));
        Assert.That(LabelText("maximumScoreLabel"), Is.EqualTo("9999"));
        Assert.That(hasSlot.GetValue(null), Is.True);
        reserveSlot.Invoke(CreateProjectile(), null);
        Assert.That(hasSlot.GetValue(null), Is.False);

        projectileType.GetMethod("ReleaseIncomingSlot", instanceFlags).Invoke(first, null);
        Assert.That(readyTimes[0], Is.EqualTo(Time.time + 1f).Within(0.001f));
        Assert.That(hasSlot.GetValue(null), Is.False);

        deflections.SetValue(feedback, 499);
        reportDeflection.Invoke(null, null);
        Assert.That(LabelText("scoreLabel"), Is.EqualTo("Очки: 10000"));
        Assert.That(fill.anchorMax.x, Is.EqualTo(1f));
        yield return new ExitPlayMode();

        Component CreateProjectile()
        {
            var ball = new GameObject("Test projectile");
            ball.transform.position = Vector3.one * 100f;
            ball.AddComponent<SphereCollider>();
            return (Component)ball.AddComponent(projectileType);
        }

        string LabelText(string field)
        {
            var label = feedbackType.GetField(field, instanceFlags).GetValue(feedback);
            return (string)label.GetType().GetProperty("text").GetValue(label);
        }
    }

    [UnityTest]
    public IEnumerator DirectHitsAndFailedSwipesEndGame()
    {
        yield return new EnterPlayMode();

        var assembly = Assembly.Load("Assembly-CSharp");
        var projectileType = assembly.GetType("Projectile");
        var feedbackType = assembly.GetType("ProjectileFeedback");
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var feedback = new GameObject("Test game state").AddComponent(feedbackType);
        var health = feedbackType.GetField("health", flags);
        var score = feedbackType.GetProperty("Score");
        var reportDeflection = feedbackType.GetMethod("ReportDeflection");
        var isGameOver = feedbackType.GetProperty("IsGameOver");
        var hitPlayer = projectileType.GetMethod("HitPlayer", flags);
        var handleHit = projectileType.GetMethod("HandleHit", flags);
        var shieldObject = new GameObject("Test shield");
        var shieldCollider = shieldObject.AddComponent<BoxCollider>();
        shieldObject.AddComponent(assembly.GetType("Shield"));
        var shieldHit = new object[] { shieldCollider, Vector3.zero, Vector3.back };

        int startingHealth = (int)feedbackType.GetField("maxHealth", flags).GetValue(feedback);
        Assert.That(health.GetValue(feedback), Is.EqualTo(startingHealth));
        Assert.That(score.GetValue(feedback), Is.Zero);
        reportDeflection.Invoke(null, null);
        Assert.That(score.GetValue(feedback), Is.EqualTo(20));
        reportDeflection.Invoke(null, null);
        Assert.That(health.GetValue(feedback), Is.EqualTo(startingHealth));
        Assert.That(score.GetValue(feedback), Is.EqualTo(40));

        var dropped = CreateProjectile();
        handleHit.Invoke(dropped, shieldHit);
        handleHit.Invoke(dropped, shieldHit);
        hitPlayer.Invoke(dropped, null);
        Assert.That(health.GetValue(feedback), Is.EqualTo(startingHealth - 1));
        Assert.That(score.GetValue(feedback), Is.EqualTo(40));

        var first = CreateProjectile();
        hitPlayer.Invoke(first, null);
        hitPlayer.Invoke(first, null);
        Assert.That(health.GetValue(feedback), Is.EqualTo(startingHealth - 2));
        for (int remaining = startingHealth - 2; remaining > 1; remaining--)
            hitPlayer.Invoke(CreateProjectile(), null);
        Assert.That(health.GetValue(feedback), Is.EqualTo(1));
        Assert.That(isGameOver.GetValue(null), Is.False);

        var extra = CreateProjectile();
        LogAssert.Expect(LogType.Log, "игра завершена");
        handleHit.Invoke(CreateProjectile(), shieldHit);
        hitPlayer.Invoke(extra, null);
        reportDeflection.Invoke(null, null);
        Assert.That(health.GetValue(feedback), Is.Zero);
        Assert.That(score.GetValue(feedback), Is.EqualTo(40));
        Assert.That(isGameOver.GetValue(null), Is.True);
        yield return null;
        Assert.That(extra == null, Is.True);

        yield return new ExitPlayMode();

        Component CreateProjectile()
        {
            var ball = new GameObject("Test projectile");
            ball.transform.position = Vector3.one * 100f;
            ball.AddComponent<SphereCollider>();
            return (Component)ball.AddComponent(projectileType);
        }
    }

    [Test]
    public void IncomingSceneryHitPreservesFlightAndDirectHitHidesBall()
    {
        var type = Assembly.Load("Assembly-CSharp").GetType("Projectile");
        var ball = new GameObject("Ball");
        var scenery = new GameObject("Scenery");
        try
        {
            ball.AddComponent<SphereCollider>();
            var renderer = ball.AddComponent<MeshRenderer>();
            var projectile = ball.AddComponent(type);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            type.GetMethod("Awake", flags).Invoke(projectile, null);
            type.GetMethod("Initialize").Invoke(projectile, new object[] { Vector3.forward, null });
            float deadline = (float)type.GetField("despawnTime", flags).GetValue(projectile);
            type.GetMethod("HandleHit", flags).Invoke(projectile, new object[] { scenery.AddComponent<BoxCollider>(), Vector3.zero, Vector3.back });
            Assert.That((float)type.GetField("despawnTime", flags).GetValue(projectile), Is.EqualTo(deadline));
            Assert.That(ball.GetComponent<Rigidbody>().linearVelocity.z, Is.GreaterThan(0));
            type.GetMethod("HitPlayer", flags).Invoke(projectile, null);
            Assert.That(renderer.enabled, Is.False);
            Assert.That(ball.GetComponent<Collider>().enabled, Is.False);
            Assert.That((float)type.GetField("despawnTime", flags).GetValue(projectile) - Time.time, Is.EqualTo(0.02f).Within(0.01f));
        }
        finally { UnityEngine.Object.DestroyImmediate(ball); UnityEngine.Object.DestroyImmediate(scenery); }
    }

    [TestCase(0f, false)]
    [TestCase(0.1f, false)]
    [TestCase(4f, true)]
    public void HitRequiresActiveSwing(float handSpeed, bool expectedDeflect)
    {
        var assembly = Assembly.Load("Assembly-CSharp");
        var shieldType = assembly.GetType("Shield");
        var projectileType = assembly.GetType("Projectile");
        var hand = new GameObject("Test shield");
        var ball = new GameObject("Test ball");
        try
        {
            var collider = hand.AddComponent<BoxCollider>();
            var shield = hand.AddComponent(shieldType);
            shieldType.GetField("requireFacing").SetValue(shield, false);
            shieldType.GetField("rawVelocity", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(shield, Vector3.right * handSpeed);
            shieldType.GetProperty("Velocity").GetSetMethod(true).Invoke(shield, new object[] { Vector3.right * handSpeed });
            ball.AddComponent<SphereCollider>();
            var projectile = ball.AddComponent(projectileType);
            projectileType.GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(projectile, null);
            projectileType.GetField("maxLifetime").SetValue(projectile, 0f);
            projectileType.GetMethod("Initialize").Invoke(projectile, new object[] { Vector3.back, null });
            projectileType.GetMethod("HandleHit", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(projectile, new object[] { collider, Vector3.zero, Vector3.forward });
            Assert.That(projectileType.GetProperty("IsDeflected").GetValue(projectile), Is.EqualTo(expectedDeflect));
            Assert.That(projectileType.GetProperty("IsDropped").GetValue(projectile), Is.EqualTo(!expectedDeflect));
            Assert.That(ball.GetComponent<Rigidbody>().useGravity, Is.EqualTo(!expectedDeflect));
            float deadline = (float)projectileType.GetField("despawnTime", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(projectile);
            if (expectedDeflect)
                Assert.That(float.IsPositiveInfinity(deadline), Is.True, "Deflection must not use the drop timer");
            else
                Assert.That(deadline - Time.time, Is.EqualTo(0.4f).Within(0.02f));
            if (!expectedDeflect)
                Assert.That(ball.GetComponent<Rigidbody>().linearVelocity, Is.EqualTo(Vector3.zero));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(ball);
            UnityEngine.Object.DestroyImmediate(hand);
        }
    }
}
