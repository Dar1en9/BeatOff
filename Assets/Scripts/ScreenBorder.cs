using UnityEngine;
using UnityEngine.UI;

/// <summary>Flashes a coloured border in front of the XR camera.</summary>
public class ScreenBorder : MonoBehaviour
{
    [SerializeField] private Color pickupColor = Color.green;
    [SerializeField] private Color damageColor = Color.red;
    [SerializeField, Min(0.05f)] private float fadeTime = 0.6f;
    [SerializeField, Range(0.02f, 0.4f)] private float thickness = 0.15f;
    private static ScreenBorder instance;
    [SerializeField] private RawImage border;
    private Texture2D texture;
    private Color color;
    private float strength;

    void OnEnable() => instance = this;

    void OnDisable()
    {
        if (instance == this)
            instance = null;
        strength = 0f;
        if (border != null)
            border.enabled = false;
    }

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
        border.enabled = strength > 0f;
        border.color = new Color(color.r, color.g, color.b, color.a * strength);
        strength = Mathf.Max(0f, strength - Time.deltaTime / fadeTime);
    }

    void Awake()
    {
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

        border.texture = texture;
    }

    void OnDestroy()
    {
        if (texture != null) Destroy(texture);
    }
}
