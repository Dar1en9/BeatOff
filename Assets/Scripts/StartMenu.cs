#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
#endif
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

[DisallowMultipleComponent]
public sealed class StartMenu : MonoBehaviour
{
    [SerializeField] private ProjectileFeedback playerGameState;
    [SerializeField] private AreaSpawner plantSpawner;
    [SerializeField] private GameObject leftShield;
    [SerializeField] private GameObject rightShield;

    [System.Serializable]
    private class ShieldOption
    {
        public Mesh mesh;
        public Material material;
        public Button left;
        public Button right;
    }

    [SerializeField] private RectTransform shields;
    [SerializeField] private Button openShields;
    [SerializeField] private Button closeShields;
    [SerializeField] private ShieldOption[] shieldOptions;

    private const string LeftShieldKey = "BeatOff.LeftShield";
    private const string RightShieldKey = "BeatOff.RightShield";

    private const string EffectsKey = "BeatOff.EffectsVolume";
    private const string MusicKey = "BeatOff.MusicVolume";
    private const string BestScoreKey = "BeatOff.BestScore";
    private const string BestLevelKey = "BeatOff.BestLevel";
    private const string LastScoreKey = "BeatOff.LastScore";
    private const string LastLevelKey = "BeatOff.LastLevel";

    private static readonly Color Ink = new Color32(27, 21, 40, 255);
    private static readonly Color Surface = new Color32(49, 37, 68, 255);
    private static readonly Color Cream = new Color32(255, 246, 229, 255);
    private static readonly Color Lilac = new Color32(216, 180, 254, 255);

    private static readonly string[] RuleBodies =
    {
        "Активно взмахните щитом левой или правой руки, чтобы отбить снаряд. Отбитым снарядом можно уничтожить растение.\n\nУ вас 5 единиц здоровья. Обычный и дуговой снаряды отнимают по 1, тяжёлый — 2. Если просто подставить щит без взмаха, вы тоже получите урон.",
        "<b>Обычное растение</b> стреляет прямо.\n\n<color=#FFB453><b>Оранжевый бутон</b></color> выпускает медленный шар с шипами. Хватит лёгкого взмаха. Урон — 2.\n\n<color=#D8B4FE><b>Фиолетовый цветок</b></color> стреляет по дуге. Отбивайте снаряд на спуске.\n\n<color=#76EAA2><b>Зелёные семена</b></color> пропускайте мимо щитов для заряда.",
        "Дайте семени долететь до вас, чтобы получить заряд. Количество собранных семян видно на шкале.\n\nКогда соберёте 10 семян, нажмите основную кнопку правого контроллера (A на Quest). Атака тратит заряд и убирает все растения и снаряды с поля.",
        "Каждый отбитый снаряд даёт 20 очков. С ростом счёта пауза между снарядами уменьшается.\n\n<b>1</b>     0–200 очков     ·     2 с\n<b>2</b>     201–600 очков     ·     1,5 с\n<b>3</b>     601–1500 очков     ·     1,2 с\n<b>4</b>     от 1501 очка     ·     1 с, до трёх снарядов одновременно\n\nНа четвёртом уровне шкала заполнена, а счёт продолжает расти."
    };

    [SerializeField] private RectTransform root;
    [SerializeField] private RectTransform resultsRoot;
    [SerializeField] private RectTransform home;
    [SerializeField] private RectTransform rules;
    [SerializeField] private RectTransform settings;
    [SerializeField] private RectTransform results;
    [SerializeField] private Text resultScore;
    [SerializeField] private Text resultLevel;
    [SerializeField] private Text bestResult;
    [SerializeField] private Text lastResult;
    [SerializeField] private Text ruleBody;
    [SerializeField] private Button[] ruleTabs;
    [SerializeField] private Button play;
    [SerializeField] private Button openRules;
    [SerializeField] private Button openSettings;
    [SerializeField] private Button retry;
    [SerializeField] private Button closeRules;
    [SerializeField] private Button closeSettings;
    [SerializeField] private Button returnHome;
    [SerializeField] private Slider effectsSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Text effectsValue;
    [SerializeField] private Text musicValue;

    private void OnEnable() => playerGameState.RoundEnded += ShowResults;

    private void OnDisable() => playerGameState.RoundEnded -= ShowResults;

#if UNITY_EDITOR
    private GameObject keyboardTarget;
    private NearFarInteractor keyboardRay;
    private int keyboardClickFrame;
    private bool keyboardTriggerHeld;

    private RectTransform ActiveCanvas => resultsRoot.gameObject.activeSelf ? resultsRoot : root;

    private void LateUpdate()
    {
        if (!ActiveCanvas.gameObject.activeSelf || Keyboard.current == null || Mouse.current == null)
            return;

        bool triggerHeld = Keyboard.current.tKey.isPressed;
        if (triggerHeld && !keyboardTriggerHeld)
        {
            keyboardTarget = null;
            keyboardRay = null;
            keyboardClickFrame = 0;
            if (FindAnyObjectByType<XRInteractionSimulator>() != null)
                FindSimulatorTarget();
        }

        // Give the simulated XR trigger time to deliver its own click on release.
        if (!triggerHeld && keyboardTriggerHeld)
            keyboardClickFrame = Time.frameCount + 1;
        keyboardTriggerHeld = triggerHeld;
        if (keyboardTarget == null || keyboardClickFrame == 0 || Time.frameCount < keyboardClickFrame)
            return;

        var target = keyboardTarget;
        keyboardTarget = null;
        var currentTarget = keyboardRay != null ? ButtonUnderRay(keyboardRay) : ButtonUnderMouse();
        if (target == currentTarget)
            ExecuteEvents.Execute(target, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
    }

    private void FindSimulatorTarget()
    {
        if (!Mouse.current.rightButton.isPressed)
            keyboardTarget = ButtonUnderMouse();
        if (keyboardTarget != null)
            return;

        bool useLeft = Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed;
        var hand = useLeft ? InteractorHandedness.Left : InteractorHandedness.Right;
        foreach (var ray in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
        {
            if (ray.handedness != hand)
                continue;
            var button = ButtonUnderRay(ray);
            if (button == null)
                continue;
            keyboardRay = ray;
            keyboardTarget = button;
            return;
        }
    }

    private GameObject ButtonUnderRay(NearFarInteractor ray)
    {
        return ray.TryGetCurrentUIRaycastResult(out var hit) && hit.gameObject.transform.IsChildOf(ActiveCanvas)
            ? ExecuteEvents.GetEventHandler<ISubmitHandler>(hit.gameObject)
            : null;
    }

    private GameObject ButtonUnderMouse()
    {
        var pointer = new PointerEventData(EventSystem.current) { position = Mouse.current.position.ReadValue() };
        var hits = new List<RaycastResult>();
        ActiveCanvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
        return hits.Count == 0 ? null : ExecuteEvents.GetEventHandler<ISubmitHandler>(hits[0].gameObject);
    }
#endif

    private void Awake()
    {
        Bind(play, StartGame);
        Bind(retry, StartGame);
        Bind(openRules, () =>
        {
            ShowRule(0);
            Show(rules, ruleTabs[0]);
        });
        Bind(openSettings, () => Show(settings, effectsSlider));
        Bind(openShields, () => Show(shields, shieldOptions[0].left));
        Bind(closeShields, () =>
        {
            PlayerPrefs.Save();
            Show(home, openShields);
        });
        foreach (var option in shieldOptions)
        {
            Bind(option.left, () => SelectShield(true, option));
            Bind(option.right, () => SelectShield(false, option));
        }
        RestoreShield(true, LeftShieldKey);
        RestoreShield(false, RightShieldKey);
        Bind(closeRules, () => Show(home, openRules));
        Bind(closeSettings, CloseSettings);
        Bind(returnHome, () => Show(home, play));
        for (int index = 0; index < ruleTabs.Length; index++)
        {
            int page = index;
            Bind(ruleTabs[index], () => ShowRule(page));
        }
        BindVolume(effectsSlider, effectsValue, EffectsKey);
        BindVolume(musicSlider, musicValue, MusicKey);
    }

    private void RestoreShield(bool left, string key)
    {
        string saved = PlayerPrefs.GetString(key);
        var option = System.Array.Find(shieldOptions, item => item.mesh.name == saved);
        ApplyShield(left, option ?? shieldOptions[0]);
    }

    private void SelectShield(bool left, ShieldOption option)
    {
        ApplyShield(left, option);
        PlayerPrefs.SetString(left ? LeftShieldKey : RightShieldKey, option.mesh.name);
    }

    private void ApplyShield(bool left, ShieldOption option)
    {
        var hand = left ? leftShield : rightShield;
        // The meshes are in metres, centred on the original controller attachment.
        hand.transform.localScale = Vector3.one;
        hand.GetComponent<MeshFilter>().sharedMesh = option.mesh;
        hand.GetComponent<MeshRenderer>().sharedMaterial = option.material;
        var box = hand.GetComponent<BoxCollider>();
        box.center = option.mesh.bounds.center;
        box.size = option.mesh.bounds.size;

        foreach (var item in shieldOptions)
        {
            var button = left ? item.left : item.right;
            bool selected = item == option;
            button.targetGraphic.color = selected ? Lilac : Surface;
            button.GetComponentInChildren<Text>(true).color = selected ? Ink : Cream;
            button.transform.Find("Selected").gameObject.SetActive(selected);
        }
    }

    private MenuView menuView;

    private void OnDestroy()
    {
        if (menuView) Destroy(menuView.gameObject);
    }

    private void Start()
    {
        RefreshStatistics();
        Show(home, play);
    }

    private void RefreshStatistics()
    {
        bestResult.text = ReadResult(BestScoreKey, BestLevelKey);
        lastResult.text = ReadResult(LastScoreKey, LastLevelKey);
    }

    private static string ReadResult(string scoreKey, string levelKey)
    {
        if (!PlayerPrefs.HasKey(scoreKey) || !PlayerPrefs.HasKey(levelKey))
            return "—";

        return $"{PlayerPrefs.GetInt(scoreKey)} очк.  ·  Ур. {PlayerPrefs.GetInt(levelKey)}";
    }

    private void Bind(Button button, UnityAction action)
    {
#if UNITY_EDITOR
        button.onClick.AddListener(() => keyboardTarget = null);
#endif
        button.onClick.AddListener(action);
    }

    private static void BindVolume(Slider slider, Text label, string key)
    {
        slider.SetValueWithoutNotify(Mathf.Clamp01(PlayerPrefs.GetFloat(key, 1f)));
        label.text = $"{Mathf.RoundToInt(slider.value * 100f)}%";
        slider.onValueChanged.AddListener(value =>
        {
            label.text = $"{Mathf.RoundToInt(value * 100f)}%";
            PlayerPrefs.SetFloat(key, value);
        });
    }

    private void ShowRule(int page)
    {
        ruleBody.text = RuleBodies[page];
        for (int index = 0; index < ruleTabs.Length; index++)
        {
            bool active = index == page;
            var tab = ruleTabs[index];
            tab.targetGraphic.color = active ? Lilac : Surface;
            tab.GetComponentInChildren<Text>().color = active ? Ink : Cream;
        }
    }

    private void CloseSettings()
    {
        PlayerPrefs.Save();
        Show(home, openSettings);
    }

    private void Show(RectTransform page, Selectable selected)
    {
        bool showResults = page == results;
        if (!menuView)
            menuView = MenuView.Create(root.GetComponent<Canvas>().worldCamera, Ink, root.gameObject.layer);
        menuView.Show(showResults ? resultsRoot : root);
        home.gameObject.SetActive(page == home);
        rules.gameObject.SetActive(page == rules);
        settings.gameObject.SetActive(page == settings);
        shields.gameObject.SetActive(page == shields);
        results.gameObject.SetActive(showResults);
        root.gameObject.SetActive(!showResults);
        resultsRoot.gameObject.SetActive(showResults);
        EventSystem.current.SetSelectedGameObject(selected.gameObject);
    }

    private void StartGame()
    {
        EventSystem.current.SetSelectedGameObject(null);
        menuView.gameObject.SetActive(false);
        root.gameObject.SetActive(false);
        resultsRoot.gameObject.SetActive(false);
        leftShield.SetActive(true);
        rightShield.SetActive(true);
        playerGameState.gameObject.SetActive(true);
        plantSpawner.gameObject.SetActive(true);
    }

    private void SaveStatistics(int score, int level)
    {
        PlayerPrefs.SetInt(LastScoreKey, score);
        PlayerPrefs.SetInt(LastLevelKey, level);
        if (score > PlayerPrefs.GetInt(BestScoreKey, -1))
        {
            PlayerPrefs.SetInt(BestScoreKey, score);
            PlayerPrefs.SetInt(BestLevelKey, level);
        }
        PlayerPrefs.Save();
        RefreshStatistics();
    }

    private void ShowResults(int score, int level)
    {
        SaveStatistics(score, level);
        plantSpawner.gameObject.SetActive(false);
        plantSpawner.ClearRound();
        leftShield.SetActive(false);
        rightShield.SetActive(false);
        playerGameState.gameObject.SetActive(false);

        resultScore.text = score.ToString();
        resultLevel.text = level.ToString();
        Show(results, retry);
    }
}
