using UnityEngine;
using UnityEngine.UI;

public class ScreenBorder : MonoBehaviour
{
    [SerializeField] private Color pickupColor = Color.green;
    [SerializeField] private Color damageColor = Color.red;
    [SerializeField, Min(0.05f)] private float fadeTime = 0.6f;
    [SerializeField, Range(0.02f, 0.4f)] private float thickness = 0.15f;
    [SerializeField] private RawImage border;

    private static ScreenBorder instance;
    private Material flashMaterial;
    private Color color;
    private float strength;

    void Awake()
    {
        flashMaterial = new Material(Resources.Load<Shader>("PeripheralFlash"));
        border.material = flashMaterial;
        border.raycastTarget = false;
        border.enabled = false;
    }

    void OnEnable() => instance = this;

    void OnDisable()
    {
        if (instance == this) instance = null;
        strength = 0f;
        if (border != null) border.enabled = false;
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
        flashMaterial.SetFloat("_Thickness", thickness);
        color = flashColor;
        strength = 1f;
        border.enabled = true;
    }

    void LateUpdate()
    {
        if (!border.enabled) return;
        border.enabled = strength > 0f;
        border.color = new Color(color.r, color.g, color.b, color.a * strength);
        strength = Mathf.Max(0f, strength - Time.unscaledDeltaTime / fadeTime);
    }

    void OnDestroy()
    {
        if (flashMaterial != null) Destroy(flashMaterial);
    }
}
