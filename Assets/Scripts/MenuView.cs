using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

/// <summary>Keep the backdrop head-relative but the buttons stationary for controller rays.</summary>
public sealed class MenuView : MonoBehaviour
{
    private Camera view;
    private RectTransform background;
    private RectTransform panel;
    private bool placePanel;
    private bool stereo;
    private bool waitingForPose;

    public static MenuView Create(Camera camera, Color color, int layer)
    {
        var obj = new GameObject("Menu backdrop", typeof(RectTransform), typeof(Canvas), typeof(Image));
        obj.layer = layer;
        var layout = obj.AddComponent<MenuView>();
        layout.view = camera;
        layout.background = (RectTransform)obj.transform;
        layout.background.SetParent(camera.transform, false);
        var canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.sortingOrder = -100;
        var image = obj.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        obj.SetActive(false);
        return layout;
    }

    public void Show(RectTransform next)
    {
        if (gameObject.activeSelf && panel == next) return;
        panel = next;
        gameObject.SetActive(true);
        placePanel = true;
        Layout();
        placePanel = true; // Recheck after the XR rig's first Update.
        waitingForPose = true;
    }

    void LateUpdate() => Layout();

    private void Layout()
    {
        if (!panel || !view) return;
        bool xr = view.stereoEnabled;
        ViewExtents(view, out var inner, out var outer);
        const float backdropDepth = 0.85f;
        background.localPosition = Vector3.forward * backdropDepth;
        var size = outer * (2f * backdropDepth) + Vector2.one * 0.24f;
        if (background.sizeDelta != size) background.sizeDelta = size;

        const float distance = 1.3f;
        var available = inner * distance - Vector2.one * (xr ? 0.045f : 0f);
        float scale = 2f * Mathf.Min(available.x / panel.rect.width, available.y / panel.rect.height);
        var panelScale = Vector3.one * Mathf.Clamp(scale * 0.9f, 0.0001f, 0.00265f);
        if (panel.localScale != panelScale) panel.localScale = panelScale;
        if (xr && waitingForPose && InputDevices.GetDeviceAtXRNode(XRNode.Head)
                .TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && tracked)
        {
            placePanel = true;
            waitingForPose = false;
        }
        if (placePanel || stereo != xr)
        {
            var head = view.transform;
            var rotation = Quaternion.LookRotation(head.forward, Vector3.up);
            panel.SetPositionAndRotation(head.position + head.forward * distance, rotation);
            stereo = xr;
            placePanel = false;
        }
    }

    // The background spans the union of both asymmetric frusta. Controls fit their overlap.
    internal static void ViewExtents(Camera camera, out Vector2 inner, out Vector2 outer)
    {
        var left = camera.stereoEnabled ? camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left) : camera.projectionMatrix;
        var right = camera.stereoEnabled ? camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right) : left;
        outer = Vector2.Max(Extent(left, 1), Extent(right, 1));
        inner = Vector2.Min(Extent(left, -1), Extent(right, -1));
    }

    private static Vector2 Extent(Matrix4x4 projection, float sign) => new Vector2(
        (1f + sign * Mathf.Abs(projection.m02)) / Mathf.Abs(projection.m00),
        (1f + sign * Mathf.Abs(projection.m12)) / Mathf.Abs(projection.m11));
}
