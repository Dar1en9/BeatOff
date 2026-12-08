using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ProjectileFeedback : MonoBehaviour
{
    private const int MaxHealth = 5;
    private const int PointsPerDeflection = 20;
    private static ProjectileFeedback instance;

    private int health = MaxHealth;
    private int deflections;
    private Text hud;
    private Text scoreLabel;
    private Text levelLabel;
    private Text minimumScoreLabel;
    private Text maximumScoreLabel;
    private RectTransform progressFill;

    internal readonly struct DifficultyTier
    {
        public readonly int Level;
        public readonly int MinimumScore;
        public readonly int MaximumScore;
        public readonly float IncomingSlotCooldown;
        public readonly int IncomingSlotLimit;

        public DifficultyTier(int level, int minimumScore, int maximumScore, float cooldown, int slotLimit)
        {
            Level = level;
            MinimumScore = minimumScore;
            MaximumScore = maximumScore;
            IncomingSlotCooldown = cooldown;
            IncomingSlotLimit = slotLimit;
        }

        public float Progress(int score) =>
            Level == 4 ? 1f : Mathf.InverseLerp(MinimumScore, MaximumScore, score);
    }

    public int Score => deflections * PointsPerDeflection;
    public static bool IsGameOver => instance != null && instance.health == 0;
    internal static DifficultyTier CurrentDifficulty => GetDifficulty(instance != null ? instance.Score : 0);

    internal static DifficultyTier GetDifficulty(int score) => score switch
    {
        <= 200 => new DifficultyTier(1, 0, 200, 2f, 2),
        <= 600 => new DifficultyTier(2, 201, 600, 1.5f, 2),
        <= 1500 => new DifficultyTier(3, 601, 1500, 1.2f, 2),
        _ => new DifficultyTier(4, 1501, 9999, 1f, 3)
    };

    void Awake()
    {
        instance = this;
        Projectile.ResetIncomingSlots();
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
        canvasRect.pivot = new Vector2(0.5f, 1f);
        canvasRect.sizeDelta = new Vector2(360f, 145f);

        hud = CreateLabel(canvasRect, "Health", 0f, 38f, 34, TextAnchor.MiddleLeft);

        var track = CreatePanel(canvasRect, "Difficulty track", new Color(0.10f, 0.13f, 0.21f, 0.96f));
        track.anchorMin = track.anchorMax = new Vector2(0f, 1f);
        track.pivot = new Vector2(0f, 1f);
        track.anchoredPosition = new Vector2(0f, -39f);
        track.sizeDelta = new Vector2(canvasRect.sizeDelta.x, 34f);
        progressFill = CreatePanel(track, "Difficulty progress", new Color(0.12f, 0.48f, 0.75f));
        progressFill.anchorMin = Vector2.zero;
        progressFill.offsetMin = Vector2.zero;
        progressFill.offsetMax = Vector2.zero;

        levelLabel = CreateLabel(track, "Current level", 0f, 34f, 26, TextAnchor.MiddleCenter);
        minimumScoreLabel = CreateLabel(canvasRect, "Level start", 75f, 29f, 22, TextAnchor.MiddleLeft);
        maximumScoreLabel = CreateLabel(canvasRect, "Level end", 75f, 29f, 22, TextAnchor.MiddleRight);
        scoreLabel = CreateLabel(canvasRect, "Score", 105f, 38f, 34, TextAnchor.MiddleLeft);
        RefreshHud();
    }

    static RectTransform CreatePanel(RectTransform parent, string name, Color color)
    {
        var panel = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        panel.rectTransform.SetParent(parent, false);
        panel.color = color;
        panel.raycastTarget = false;
        return panel.rectTransform;
    }

    static Text CreateLabel(RectTransform parent, string name, float top, float height, int fontSize, TextAnchor alignment)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
        var rect = label.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(0f, -top);
        rect.sizeDelta = new Vector2(0f, height);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.raycastTarget = false;
        var outline = label.GetComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(2f, -2f);
        return label;
    }

    void RefreshHud()
    {
        if (hud == null) return;

        var difficulty = GetDifficulty(Score);
        hud.text = $"Здоровье: {health}/{MaxHealth}";
        scoreLabel.text = $"Очки: {Score}";
        levelLabel.text = $"Уровень {difficulty.Level}";
        minimumScoreLabel.text = difficulty.MinimumScore.ToString();
        maximumScoreLabel.text = difficulty.MaximumScore.ToString();
        progressFill.anchorMax = new Vector2(difficulty.Progress(Score), 1f);
    }
}
