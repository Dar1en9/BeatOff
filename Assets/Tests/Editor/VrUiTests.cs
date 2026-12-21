using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class VrUiTests
{
    [UnityTest]
    public IEnumerator MenuAndFlashesCoverTheCamera()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("BasicScene");
        yield return null;
        var camera = Camera.main;
        var background = GameObject.Find("Menu backdrop");
        Assert.IsNotNull(background);
        var target = new RenderTexture(720, 640, 24);
        camera.targetTexture = target;
        camera.fieldOfView = 104;
        var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        yield return null;
        yield return null;
        Capture();
        AssertEdges(0);
        var assembly = Assembly.Load("Assembly-CSharp");
        var startMenu = Object.FindFirstObjectByType(assembly.GetType("StartMenu"));
        var play = (Button)startMenu.GetType().GetField("play", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(startMenu);
        play.onClick.Invoke();
        Assert.IsFalse(background.activeSelf);
        var feedback = assembly.GetType("ProjectileFeedback");
        feedback.GetMethod("ReportDamage").Invoke(null, new object[] { "UI test", 1 });
        yield return null;
        Capture();
        AssertEdges(1);
        feedback.GetMethod("ReportCharge").Invoke(null, new object[] { 1 });
        yield return null;
        Capture();
        AssertEdges(-1);
        float end = Time.unscaledTime + 0.4f;
        while (Time.unscaledTime < end) yield return null;
        Assert.IsFalse(GameObject.Find("Damage and Pickup Canvas").GetComponent<RawImage>().enabled);
        camera.targetTexture = null;
        Object.Destroy(frame);
        Object.Destroy(target);
        yield return new ExitPlayMode();

        void Capture()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            frame.Apply();
            RenderTexture.active = previous;
        }

        void AssertEdges(int redMinusGreenSign)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            foreach (var point in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
            {
                var c = frame.GetPixelBilinear(0.5f + point.x * 0.48f, 0.5f + point.y * 0.48f);
                if (redMinusGreenSign == 0)
                    Assert.Less(c.maxColorComponent, 0.23f, "Menu backdrop at " + point);
                else
                    Assert.Greater((c.r - c.g) * redMinusGreenSign, 0.25f, "Flash at " + point);
            }
        }
    }
}
