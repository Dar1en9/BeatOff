using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class GreenhouseTests
{
    [UnityTest]
    public IEnumerator GreenhouseUsesTheExistingPlayAreaAndFloor()
    {
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("BasicScene");
        yield return null;

        if (!UnityEngine.XR.XRSettings.isDeviceActive)
            Assert.IsNotNull(GameObject.Find("XR Interaction Simulator"), "Keep editor controls available without a headset.");

        var hall = GameObject.Find("Greenhouse");
        Assert.IsNotNull(hall);
        Assert.IsEmpty(hall.GetComponentsInChildren<Collider>(true),
            "The backdrop must not intercept incoming or reflected projectiles.");

        var floor = GameObject.Find("Plane");
        Assert.IsTrue(floor.GetComponent<Collider>().enabled);
        Assert.IsFalse(floor.GetComponent<MeshRenderer>().enabled);

        var renderer = hall.GetComponent<MeshRenderer>();
        Assert.IsTrue(renderer.enabled);
        Assert.IsTrue(renderer.bounds.Contains(Camera.main.transform.position));
        Assert.AreEqual(2, renderer.sharedMaterials.Length);
        foreach (var material in renderer.sharedMaterials)
        {
            Assert.IsNotNull(material);
            Assert.AreEqual("BeatOff/Greenhouse", material.shader.name);
        }

        var mesh = hall.GetComponent<MeshFilter>().sharedMesh;
        Assert.AreEqual(2, mesh.subMeshCount);
        Assert.LessOrEqual((mesh.GetIndexCount(0) + mesh.GetIndexCount(1)) / 3, 55000);
        yield return new ExitPlayMode();
    }
}
