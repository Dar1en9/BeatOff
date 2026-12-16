using UnityEngine;
using UnityEngine.UI;

/// <summary>Flashes a coloured border in front of the XR camera.</summary>
public class ScreenBorder : MonoBehaviour
{
    [SerializeField] private Color pickupColor = Color.green;
    [SerializeField] private Color damageColor = Color.red;
    [SerializeField, Min(0.05f)] private float fadeTime = 0.6f;
    [SerializeField, Range(0.02f, 0.4f)] private float thickness = 0.15f;
    [Tooltip("Frame size in metres, half a metre from the eyes.")]
    [SerializeField] private Vector2 size = new Vector2(0.7f, 0.6f);

    private static ScreenBorder instance;
    private RawImage border;
    private Texture2D texture;
    private Color color;
    private float strength;

    void Awake() => instance = this;

    public static void FlashPickup()
    {
        if (instance != null) instance.Flash(instance.pickupColor);
    }

    public static void FlashDamage()
    {
        if (instance != null) instance.Flash(instance.damageColor);
    }

    void Flash(Color flashColor)
    {
        color = flashColor;
        strength = 1f;
    }

    void LateUpdate()
    {
        if (border == null)
        {
            if (Camera.main == null) return;
            Create(Camera.main.transform);
        }

        border.enabled = strength > 0f;
        border.color = new Color(color.r, color.g, color.b, color.a * strength);
        strength = Mathf.Max(0f, strength - Time.deltaTime / fadeTime);
    }

    void Create(Transform head)
    {
        var canvasObject = new GameObject("Screen Border", typeof(RectTransform), typeof(Canvas));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100;

        var rect = (RectTransform)canvas.transform;
        rect.SetParent(head, false);
        rect.localPosition = new Vector3(0f, 0f, 0.5f);
        rect.sizeDelta = size;

        // White texture, opaque at the edges and clear in the middle.
        const int res = 128;
        texture = new Texture2D(res, res, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < res; y++)
        for (int x = 0; x < res; x++)
        {
            float u = x / (res - 1f), v = y / (res - 1f);
            float edge = Mathf.Min(u, 1f - u, v, 1f - v);
            texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - edge / thickness)));
        }
        texture.Apply();

        border = canvasObject.AddComponent<RawImage>();
        border.texture = texture;
        border.raycastTarget = false;
    }

    void OnDestroy()
    {
        if (border != null) Destroy(border.gameObject);
        if (texture != null) Destroy(texture);
    }
}
