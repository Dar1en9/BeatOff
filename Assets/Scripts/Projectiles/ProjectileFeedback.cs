using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ProjectileFeedback : MonoBehaviour
{
    private const int MaxHealth = 5;
    private static ProjectileFeedback instance;

    private int health = MaxHealth;
    private int deflections;
    private Text hud;

    public static bool IsGameOver => instance != null && instance.health == 0;

    void Awake()
    {
        instance = this;
    }

    void LateUpdate()
    {
        if (hud == null && Camera.main is Camera camera)
            CreateHud(camera);
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    public static void ReportDeflection()
    {
        if (IsGameOver) return;

        Debug.Log("отбито");
        if (instance != null)
        {
            instance.deflections++;
            instance.RefreshHud();
        }
    }

    public static void ReportDamage(string reason)
    {
        if (IsGameOver) return;

        Debug.Log($"не отбито: {reason}");
        if (instance == null) return;

        instance.health--;
        instance.RefreshHud();
        if (IsGameOver)
        {
            Debug.Log("игра завершена");
            foreach (var projectile in FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                Destroy(projectile.gameObject);
        }
    }

    void CreateHud(Camera camera)
    {
        var canvasObject = new GameObject("Player HUD", typeof(RectTransform), typeof(Canvas));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var canvasRect = (RectTransform)canvas.transform;
        canvasRect.SetParent(camera.transform, false);
        //Расположение UI здоровья и очков
        canvasRect.localPosition = new Vector3(-0.5f, 0.4f, 1f);
        canvasRect.localScale = Vector3.one * 0.001f;
        canvasRect.sizeDelta = new Vector2(360f, 100f);

        var labelObject = new GameObject("Health and deflections", typeof(RectTransform), typeof(Text), typeof(Outline));
        hud = labelObject.GetComponent<Text>();
        var labelRect = hud.rectTransform;
        labelRect.SetParent(canvasRect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        hud.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        hud.fontSize = 34;
        hud.alignment = TextAnchor.MiddleLeft;
        hud.raycastTarget = false;
        var outline = labelObject.GetComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(2f, -2f);
        RefreshHud();
    }

    void RefreshHud()
    {
        if (hud != null)
            hud.text = $"Здоровье: {health}/{MaxHealth}\nОтбито: {deflections}";
    }
}
