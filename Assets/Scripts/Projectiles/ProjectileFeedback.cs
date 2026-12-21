using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ProjectileFeedback : MonoBehaviour
{
    [Header("Game Settings")]
    [SerializeField, Min(1)] private int maxHealth = 5;
    [SerializeField, Min(1)] private int maxCharges = 10;
    [SerializeField, Min(0)] private int projectileDeflectionScore = 20;

    private static ProjectileFeedback instance;

    private int health;
    private int deflections;
    private int charges;
    [SerializeField] private Text chargeLabel;
    [SerializeField] private Text hud;
    [SerializeField] private Text scoreLabel;
    [SerializeField] private Text levelLabel;
    [SerializeField] private Text minimumScoreLabel;
    [SerializeField] private Text maximumScoreLabel;
    [SerializeField] private RectTransform progressFill;
    [SerializeField] private GameObject hudCanvas;
    private RectTransform hudRect;
    private Camera hudCamera;
    private Vector2 lastHudArea;

    internal event Action<int, int> RoundEnded;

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

    public int Score => deflections * projectileDeflectionScore;
    public static int MaxCharges => instance != null ? instance.maxCharges : 0;
    public static bool IsGameOver => instance != null && instance.health == 0;
    internal static DifficultyTier CurrentDifficulty => GetDifficulty(instance != null ? instance.Score : 0);

    internal static DifficultyTier GetDifficulty(int score) => score switch
    {
        <= 200 => new DifficultyTier(1, 0, 200, 2f, 2),
        <= 600 => new DifficultyTier(2, 201, 600, 1.5f, 2),
        <= 1500 => new DifficultyTier(3, 601, 1500, 1.2f, 2),
        _ => new DifficultyTier(4, 1501, 9999, 1f, 3)
    };

    void OnEnable()
    {
        health = maxHealth;
        deflections = 0;
        charges = 0;
        instance = this;
        Projectile.ResetIncomingSlots();
        if (hudCanvas != null)
        {
            RefreshHud();
            hudCanvas.SetActive(true);
            hudRect = (RectTransform)hudCanvas.transform;
            hudCamera = hudCanvas.GetComponent<Canvas>().worldCamera;
            FitHud();
        }
    }

    private void FitHud()
    {
        if (!hudCamera) return;
        MenuView.ViewExtents(hudCamera, out var extent, out _);
        float distance = hudRect.localPosition.z;
        var safe = extent * distance - Vector2.one * (hudCamera.stereoEnabled ? 0.045f : 0f);
        if (safe == lastHudArea) return;
        lastHudArea = safe;
        float size = Mathf.Clamp(Mathf.Min(safe.x, safe.y), 0.12f, 1f);
        hudRect.localScale = Vector3.one * (size * 0.00155f);
        hudRect.anchoredPosition = new Vector2(-Mathf.Min(safe.x * 0.57f, 0.5f),
            Mathf.Min(safe.y * 0.62f, 0.48f));
    }

    void LateUpdate() => FitHud();

    void OnDisable()
    {
        if (instance == this)
            instance = null;
        if (hudCanvas != null)
            hudCanvas.SetActive(false);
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

    public static void ReportCharge(int amount)
    {
        if (IsGameOver || instance == null) return;

        instance.charges = Mathf.Min(instance.charges + amount, instance.maxCharges);
        ScreenBorder.FlashPickup();
        instance.RefreshHud();
    }

    /// <summary>Spends all charges if the meter is full.</summary>
    public static bool TryUseCharges()
    {
        if (IsGameOver || instance == null || instance.charges < instance.maxCharges) return false;

        instance.charges = 0;
        instance.RefreshHud();
        return true;
    }

    public static void ReportDamage(string reason, int amount = 1)
    {
        if (IsGameOver) return;

        Debug.Log($"не отбито: {reason}");
        if (instance == null) return;

        instance.health = Mathf.Max(0, instance.health - Mathf.Max(1, amount));
        ScreenBorder.FlashDamage();
        instance.RefreshHud();
        if (IsGameOver)
        {
            var completedRound = instance;
            int score = completedRound.Score;
            Debug.Log("игра завершена");
            foreach (var projectile in FindObjectsByType<Projectile>(FindObjectsSortMode.None))
            {
                projectile.gameObject.SetActive(false);
                Destroy(projectile.gameObject);
            }
            completedRound.RoundEnded?.Invoke(score, GetDifficulty(score).Level);
        }
    }

    void RefreshHud()
    {
        if (hud == null) return;

        var difficulty = GetDifficulty(Score);
        hud.text = $"Здоровье: {health}/{maxHealth}";
        scoreLabel.text = $"Очки: {Score}";
        chargeLabel.text = charges >= maxCharges
            ? "Атака готова!"
            : $"Заряд: {charges}/{maxCharges}";
        levelLabel.text = $"Уровень {difficulty.Level}";
        minimumScoreLabel.text = difficulty.MinimumScore.ToString();
        maximumScoreLabel.text = difficulty.MaximumScore.ToString();
        progressFill.anchorMax = new Vector2(difficulty.Progress(Score), 1f);
    }
}
