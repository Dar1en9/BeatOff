using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class ChargeAttackTests
{
    [UnityTest]
    public IEnumerator SeedsTravelBeforeDestroyingTargetsAndExpire()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("BasicScene");
        var assembly = Assembly.Load("Assembly-CSharp");
        var attack = (MonoBehaviour)Object.FindFirstObjectByType(assembly.GetType("ChargeAttack"), FindObjectsInactive.Include);
        attack.gameObject.SetActive(true);
        Vector3 origin = Camera.main.transform.position + Vector3.down * 0.35f;
        var plant = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        plant.transform.position = origin + Vector3.right * 5f;
        plant.AddComponent(assembly.GetType("Turret"));
        Physics.SyncTransforms();

        attack.SendMessage("Attack");
        Assert.IsNull(attack.transform.Find("Charge Seed"));
        attack.SendMessage("FillCharges");
        attack.SendMessage("Attack");
        Assert.IsTrue(plant.activeSelf);
        Assert.IsTrue(attack.transform.Find("Charge Seed").gameObject.activeSelf);

        // A projectile spawned after the burst can still intercept a radial seed.
        var shot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shot.transform.position = origin + Vector3.forward * 3f;
        var projectile = shot.AddComponent(assembly.GetType("Projectile"));
        projectile.GetType().GetMethod("Initialize").Invoke(projectile, new object[] { Vector3.zero, null });
        var missed = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        missed.transform.position = origin + Vector3.up * 4f;
        missed.AddComponent(assembly.GetType("Turret"));

        float deadline = Time.time + 1.6f;
        while (Time.time < deadline) yield return null;
        Assert.IsTrue(plant == null);
        Assert.IsTrue(shot == null);
        Assert.IsTrue(missed != null);
        foreach (Transform child in attack.transform)
            if (child.name == "Charge Seed") Assert.IsFalse(child.gameObject.activeSelf);
        yield return new ExitPlayMode();
    }
}
