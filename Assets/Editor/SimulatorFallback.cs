using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Management;

internal static class SimulatorFallback
{
    // The sample simulator removes real HMDs on enable. Keep it inactive in the
    // scene until XR Management has tried to start the physical display.
    [InitializeOnLoadMethod]
    private static void Register()
    {
        SceneManager.sceneLoaded -= EnableWithoutHeadset;
        SceneManager.sceneLoaded += EnableWithoutHeadset;
    }

    private static void EnableWithoutHeadset(Scene scene, LoadSceneMode mode)
    {
        if (!Application.isPlaying || scene.path != "Assets/Scenes/BasicScene.unity")
            return;

        if (XRSettings.isDeviceActive || XRGeneralSettings.Instance?.Manager?.activeLoader != null)
            return;

        foreach (var root in scene.GetRootGameObjects())
            if (root.CompareTag("EditorOnly") && root.TryGetComponent<XRInteractionSimulator>(out _))
                root.SetActive(true);
    }
}
