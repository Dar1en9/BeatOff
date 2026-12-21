using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class ShieldSelectionTests
{
    private const string LeftKey = "BeatOff.LeftShield";
    private const string RightKey = "BeatOff.RightShield";

    private static Object Menu() =>
        Object.FindFirstObjectByType(Assembly.Load("Assembly-CSharp").GetType("StartMenu"));

    private static T Field<T>(string name)
    {
        var menu = Menu();
        return (T)menu.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(menu);
    }

    private static void CheckHand(string field, string model)
    {
        var hand = Field<GameObject>(field);
        var mesh = hand.GetComponent<MeshFilter>().sharedMesh;
        Assert.AreEqual(model, mesh.name);
        Assert.AreEqual(mesh.bounds.size, hand.GetComponent<BoxCollider>().size);
        var material = hand.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.AreEqual(model, material.name);
        Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name);
        foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
            Assert.IsNotNull(material.GetTexture(map));
        Assert.AreSame(material.GetTexture("_MetallicGlossMap"), material.GetTexture("_OcclusionMap"));
        Assert.IsTrue(material.IsKeywordEnabled("_OCCLUSIONMAP"));
        Assert.IsFalse(material.IsKeywordEnabled("_EMISSION"));
        Assert.IsNull(material.GetTexture("_EmissionMap"));
        Assert.AreEqual(0f, material.GetColor("_EmissionColor").maxColorComponent);
    }

    private static void Restore(string key, string value)
    {
        if (value == "") PlayerPrefs.DeleteKey(key);
        else PlayerPrefs.SetString(key, value);
    }

    [UnityTest]
    public IEnumerator HandsCanChangeIndependentlyAndSurviveSceneReload()
    {
        yield return new EnterPlayMode();
        string left = PlayerPrefs.GetString(LeftKey);
        string right = PlayerPrefs.GetString(RightKey);
        try
        {
            PlayerPrefs.DeleteKey(LeftKey);
            PlayerPrefs.DeleteKey(RightKey);
            yield return SceneManager.LoadSceneAsync("BasicScene");
            var probe = GameObject.Find("Player Area Reflections").GetComponent<ReflectionProbe>();
            Assert.AreEqual(UnityEngine.Rendering.ReflectionProbeMode.Custom, probe.mode);
            Assert.IsInstanceOf<Cubemap>(probe.customBakedTexture);
            Field<Button>("openShields").onClick.Invoke();
            var page = Field<RectTransform>("shields");
            Assert.IsTrue(page.gameObject.activeInHierarchy);
            page.Find("Left Kite").GetComponent<Button>().onClick.Invoke();
            CheckHand("leftShield", "Kite");
            CheckHand("rightShield", "Buckler");
            page.Find("Right Kite").GetComponent<Button>().onClick.Invoke();
            page.Find("Left Buckler").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(page.Find("Right Kite/Selected").gameObject.activeInHierarchy);
            Assert.IsFalse(page.Find("Right Buckler/Selected").gameObject.activeSelf);
            Field<Button>("closeShields").onClick.Invoke();
            Assert.IsTrue(Field<RectTransform>("home").gameObject.activeInHierarchy);
            yield return SceneManager.LoadSceneAsync("BasicScene");
            Field<Button>("play").onClick.Invoke();
            CheckHand("leftShield", "Buckler");
            CheckHand("rightShield", "Kite");
            foreach (string field in new[] { "leftShield", "rightShield" })
            {
                var shield = Field<GameObject>(field);
                Assert.IsTrue(shield.activeSelf);
                // XR disables the controller parent when no device is tracked in batch mode.
                shield.transform.parent.gameObject.SetActive(true);
                Assert.IsTrue(shield.activeInHierarchy && shield.GetComponent<MeshRenderer>().enabled);
                Assert.IsTrue(shield.GetComponent<BoxCollider>().isTrigger);
            }
        }
        finally
        {
            Restore(LeftKey, left);
            Restore(RightKey, right);
            PlayerPrefs.Save();
        }
        yield return new ExitPlayMode();
    }
}
