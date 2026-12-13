using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 全部界面由代码生成：主菜单、HUD、选塔面板、暂停菜单、设置、新手引导、结算界面。
/// 中文字体用系统字体动态创建，不需要导入字体资源。
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    // 配色
    private static readonly Color BgDark = new Color(0.04f, 0.05f, 0.09f, 0.94f);
    private static readonly Color PanelColor = new Color(0.08f, 0.10f, 0.15f, 0.97f);
    private static readonly Color Accent = new Color(0.25f, 0.85f, 0.95f, 1f);
    private static readonly Color TextColor = new Color(0.88f, 0.93f, 1f, 1f);
    private static readonly Color BtnColor = new Color(0.13f, 0.18f, 0.26f, 1f);

    private Font font;

    private GameObject mainMenu;
    private GameObject hudRoot;
    private GameObject pauseMenu;
    private GameObject settingsPanel;
    private GameObject guidePanel;
    private GameObject resultPanel;

    private Text hudText;
    private Text resultTitle;
    private Text resultDetail;

    private Button[] towerButtons;
    private Text[] towerButtonLabels;
    private Image[] towerButtonImages;

    private Button sfxButton;
    private Text sfxButtonLabel;
    private Button bgmButton;
    private Text bgmButtonLabel;

    private bool started;
    private bool paused;
    private bool finished;
    private bool guideShown;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        font = Font.CreateDynamicFontFromOSFont(
            new string[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 30);

        EnsureEventSystem();
        BuildMainMenu();
        BuildHud();
        BuildPauseMenu();
        BuildSettings();
        BuildGuide();
        BuildResult();

        ShowOnly(mainMenu);
        Time.timeScale = 0f;
    }

    private void Update()
    {
        if (finished) return;

        if (!started) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (paused) Resume();
            else Pause();
        }

        UpdateHud();
        RefreshTowerButtons();
    }

    // ---------------- 对外接口 ----------------

    /// <summary>玩家是否已经点过"开始游戏"（波次生成器要等这个）。</summary>
    public bool GameStarted
    {
        get { return started; }
    }

    public void StartGame()
    {
        AudioManager.PlayClick();
        started = true;
        finished = false;
        paused = false;
        Time.timeScale = 1f;

        if (!guideShown)
        {
            guideShown = true;
            ShowOnly(guidePanel);
            Time.timeScale = 0f;
        }
        else
        {
            ShowOnly(null);
        }
    }

    public void CloseGuide()
    {
        AudioManager.PlayClick();
        ShowOnly(null);
        Time.timeScale = 1f;
    }

    public void Pause()
    {
        if (finished) return;
        AudioManager.PlayClick();
        paused = true;
        Time.timeScale = 0f;
        ShowOnly(pauseMenu);
    }

    public void Resume()
    {
        AudioManager.PlayClick();
        paused = false;
        Time.timeScale = 1f;
        ShowOnly(null);
    }

    public void OpenSettings()
    {
        AudioManager.PlayClick();
        ShowOnly(settingsPanel);
        RefreshSettingsButtons();
    }

    public void CloseSettings()
    {
        AudioManager.PlayClick();
        ShowOnly(pauseMenu);
    }

    public void ToggleSfx()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetSfx(!AudioManager.Instance.sfxOn);
        }
        AudioManager.PlayClick();
        RefreshSettingsButtons();
    }

    public void ToggleBgm()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetBgm(!AudioManager.Instance.bgmOn);
        }
        AudioManager.PlayClick();
        RefreshSettingsButtons();
    }

    /// <summary>结算：胜利或失败。</summary>
    public void ShowResult(bool win)
    {
        finished = true;
        started = false;
        paused = false;
        Time.timeScale = 0f;

        if (resultTitle != null)
        {
            resultTitle.text = win ? "防线守住了" : "基地被摧毁";
            resultTitle.color = win ? Accent : new Color(1f, 0.35f, 0.35f);
        }

        if (resultDetail != null)
        {
            string detail = "";
            if (GameManager.Instance != null)
            {
                detail = "剩余基地血量 " + GameManager.Instance.BaseHealth + " / " + GameManager.Instance.maxBaseHealth;
            }
            resultDetail.text = detail;
        }

        if (win) AudioManager.PlayWin();
        else AudioManager.PlayLose();

        ShowOnly(resultPanel);
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void BackToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    /// <summary>点击某个塔型按钮。</summary>
    public void SelectTower(int index)
    {
        if (BuildManager.Instance == null) return;
        BuildManager.Instance.Select(index);
        AudioManager.PlayClick();
        RefreshTowerButtons();
    }

    // ---------------- HUD ----------------

    private void UpdateHud()
    {
        if (hudText == null || GameManager.Instance == null) return;

        GameManager gm = GameManager.Instance;
        int alive = FindObjectsOfType<EnemyHealth>().Length;

        int pooled = PoolManager.Instance != null ? PoolManager.Instance.IdleCount : 0;

        hudText.text = "基地 " + gm.BaseHealth + " / " + gm.maxBaseHealth +
                       "        能量 " + gm.Energy +
                       "        波次 " + gm.CurrentWave + " / " + gm.TotalWaves +
                       "        场上敌人 " + alive +
                       "        对象池空闲 " + pooled;
    }

    private void RefreshTowerButtons()
    {
        if (BuildManager.Instance == null || towerButtons == null) return;

        TowerSpec[] specs = BuildManager.Instance.specs;
        if (specs == null) return;

        int sel = BuildManager.Instance.SelectedIndex;

        for (int i = 0; i < towerButtons.Length; i++)
        {
            if (towerButtons[i] == null) continue;

            bool has = i < specs.Length;
            towerButtons[i].gameObject.SetActive(has);
            if (!has) continue;

            if (towerButtonLabels[i] != null)
            {
                towerButtonLabels[i].text = specs[i].displayName + "\n" + specs[i].cost + " 能量";
            }

            if (towerButtonImages[i] != null)
            {
                Color c = specs[i].color1;
                towerButtonImages[i].color = (i == sel)
                    ? new Color(c.r, c.g, c.b, 0.95f)
                    : new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, 0.85f);
            }
        }
    }

    private void RefreshSettingsButtons()
    {
        if (AudioManager.Instance == null) return;

        if (sfxButtonLabel != null)
        {
            sfxButtonLabel.text = "音效：" + (AudioManager.Instance.sfxOn ? "开" : "关");
        }

        if (bgmButtonLabel != null)
        {
            bgmButtonLabel.text = "音乐：" + (AudioManager.Instance.bgmOn ? "开" : "关");
        }
    }

    // ---------------- 构建界面 ----------------

    private void EnsureEventSystem()
    {
        if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null) return;

        GameObject es = new GameObject("EventSystem");
        es.AddComponent<UnityEngine.EventSystems.EventSystem>();
        es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
    }

    private Canvas CreateCanvas()
    {
        GameObject go = new GameObject("UICanvas");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
                                   Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private Text MakeText(string name, Transform parent, string content, int size,
                          Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 rectSize,
                          TextAnchor align, Color color)
    {
        RectTransform rt = MakeRect(name, parent, anchorMin, anchorMax, pivot, pos, rectSize);

        Text t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.text = content;
        t.alignment = align;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private Button MakeButton(string label, Transform parent, Vector2 pos, Vector2 size,
                              Color bg, int fontSize, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rt = MakeRect("Btn_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                    new Vector2(0.5f, 0.5f), pos, size);

        Image img = rt.gameObject.AddComponent<Image>();
        img.color = bg;

        Button btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        Text t = MakeText("Label", rt, label, fontSize,
                          Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                          TextAnchor.MiddleCenter, Color.white);

        RectTransform trt = t.rectTransform;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        return btn;
    }

    private GameObject MakeFullPanel(string name, Transform parent, Color color)
    {
        RectTransform rt = MakeRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                                    Vector2.zero, Vector2.zero);

        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;

        return rt.gameObject;
    }

    private void BuildMainMenu()
    {
        Canvas canvas = CreateCanvas();
        Transform root = canvas.transform;

        mainMenu = MakeFullPanel("MainMenu", root, BgDark);

        MakeText("Title", mainMenu.transform, "蓝垒防线", 96,
                 new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                 new Vector2(0f, 250f), new Vector2(1200f, 130f), TextAnchor.MiddleCenter, Accent);

        MakeText("Sub", mainMenu.transform, "BLUE BASTION   ·   2D 塔防", 30,
                 new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                 new Vector2(0f, 160f), new Vector2(1200f, 60f), TextAnchor.MiddleCenter, TextColor);

        MakeText("Desc", mainMenu.transform,
                 "沿着路线布置防御塔，守住蓝垒核心。\n" +
                 "击败敌人获得能量，用来建造新塔或升级现有防御。\n" +
                 "三种塔各有专长：单体速射、范围爆发、范围减速。",
                 26,
                 new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                 new Vector2(0f, 20f), new Vector2(1300f, 160f), TextAnchor.MiddleCenter, TextColor);

        MakeButton("开始游戏", mainMenu.transform, new Vector2(0f, -120f), new Vector2(340f, 84f),
                   new Color(0.15f, 0.45f, 0.55f, 1f), 34, StartGame);

        MakeButton("退出游戏", mainMenu.transform, new Vector2(0f, -230f), new Vector2(260f, 64f),
                   BtnColor, 26, QuitGame);
    }

    private void BuildHud()
    {
        Transform root = mainMenu.transform.parent;

        hudRoot = MakeFullPanel("Hud", root, new Color(0f, 0f, 0f, 0f));
        hudRoot.GetComponent<Image>().raycastTarget = false;

        hudText = MakeText("HudText", hudRoot.transform, "", 28,
                           new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                           new Vector2(36f, -28f), new Vector2(1500f, 46f), TextAnchor.MiddleLeft, TextColor);

        MakeText("Hint", hudRoot.transform, "ESC 暂停    ·    数字键 1/2/3 切换塔型", 22,
                 new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                 new Vector2(-36f, -28f), new Vector2(800f, 36f), TextAnchor.MiddleRight,
                 new Color(0.6f, 0.7f, 0.85f, 1f));

        // 底部三个选塔按钮
        towerButtons = new Button[3];
        towerButtonLabels = new Text[3];
        towerButtonImages = new Image[3];

        float[] xs = { -300f, 0f, 300f };

        for (int i = 0; i < 3; i++)
        {
            int index = i; // 闭包捕获

            Button b = MakeButton("Tower" + i, hudRoot.transform,
                                  new Vector2(xs[i], 0f), new Vector2(270f, 110f),
                                  BtnColor, 26, () => SelectTower(index));

            RectTransform rt = b.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(xs[i], 34f);

            towerButtons[i] = b;
            towerButtonImages[i] = b.GetComponent<Image>();
            towerButtonLabels[i] = b.GetComponentInChildren<Text>();
        }
    }

    private void BuildPauseMenu()
    {
        Transform root = mainMenu.transform.parent;

        pauseMenu = MakeFullPanel("PauseMenu", root, BgDark);

        MakeText("PauseTitle", pauseMenu.transform, "已暂停", 64,
                 new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                 new Vector2(0f, 220f), new Vector2(800f, 90f), TextAnchor.MiddleCenter, Accent);

        MakeButton("继续游戏", pauseMenu.transform, new Vector2(0f, 80f), new Vector2(340f, 76f),
                   new Color(0.15f, 0.45f, 0.55f, 1f), 30, Resume);

        MakeButton("设置", pauseMenu.transform, new Vector2(0f, -20f), new Vector2(340f, 76f),
                   BtnColor, 30, OpenSettings);

        MakeButton("回主菜单", pauseMenu.transform, new Vector2(0f, -120f), new Vector2(340f, 76f),
                   BtnColor, 30, BackToMenu);
    }

    private void BuildSettings()
    {
        Transform root = mainMenu.transform.parent;

        settingsPanel = MakeFullPanel("Settings", root, BgDark);

        MakeText("SettingsTitle", settingsPanel.transform, "设置", 64,
                 new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                 new Vector2(0f, 240f), new Vector2(800f, 90f), TextAnchor.MiddleCenter, Accent);

        sfxButton = MakeButton("音效：开", settingsPanel.transform, new Vector2(0f, 90f),
                               new Vector2(340f, 76f), BtnColor, 30, ToggleSfx);
        sfxButtonLabel = sfxButton.GetComponentInChildren<Text>();

        bgmButton = MakeButton("音乐：开", settingsPanel.transform, new Vector2(0f, -10f),
                               new Vector2(340f, 76f), BtnColor, 30, ToggleBgm);
        bgmButtonLabel = bgmButton.GetComponentInChildren<Text>();

        MakeButton("返回", settingsPanel.transform, new Vector2(0f, -120f), new Vector2(340f, 76f),
                   new Color(0.15f, 0.45f, 0.55f, 1f), 30, CloseSettings);
    }

    private void BuildGuide()
    {
        Transform root = mainMenu.transform.parent;

        guidePanel = MakeFullPanel("Guide", root, BgDark);

        MakeText("GuideTitle", guidePanel.transform, "怎么玩", 56,
                 new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                 new Vector2(0f, 260f), new Vector2(800f, 80f), TextAnchor.MiddleCenter, Accent);

        MakeText("GuideBody", guidePanel.transform,
                 "1. 按 1 / 2 / 3 或点底部按钮，选择要建造的塔型。\n" +
                 "2. 点击地图上的灰色格子建造，消耗能量。\n" +
                 "3. 再点一座已建好的塔，可以花能量升级（最高 3 级）。\n" +
                 "4. 击败敌人获得能量，敌人走到终点会扣基地血量。\n" +
                 "5. 守住全部 6 波就获胜，基地血量归零则失败。\n\n" +
                 "提示：紫色范围塔适合打密集队形，青色减速塔能拖住快速敌人。",
                 28,
                 new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                 new Vector2(0f, 40f), new Vector2(1400f, 420f), TextAnchor.UpperLeft, TextColor);

        MakeButton("我知道了", guidePanel.transform, new Vector2(0f, -300f), new Vector2(320f, 76f),
                   new Color(0.15f, 0.45f, 0.55f, 1f), 30, CloseGuide);
    }

    private void BuildResult()
    {
        Transform root = mainMenu.transform.parent;

        resultPanel = MakeFullPanel("Result", root, BgDark);

        resultTitle = MakeText("ResultTitle", resultPanel.transform, "胜利", 80,
                               new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                               new Vector2(0f, 200f), new Vector2(1000f, 110f), TextAnchor.MiddleCenter, Accent);

        resultDetail = MakeText("ResultDetail", resultPanel.transform, "", 30,
                                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                new Vector2(0f, 100f), new Vector2(1000f, 50f), TextAnchor.MiddleCenter, TextColor);

        MakeButton("再玩一次", resultPanel.transform, new Vector2(0f, -30f), new Vector2(340f, 76f),
                   new Color(0.15f, 0.45f, 0.55f, 1f), 30, Restart);

        MakeButton("回主菜单", resultPanel.transform, new Vector2(0f, -130f), new Vector2(340f, 76f),
                   BtnColor, 30, BackToMenu);
    }

    private void ShowOnly(GameObject panel)
    {
        SetActive(mainMenu, panel == mainMenu);
        SetActive(pauseMenu, panel == pauseMenu);
        SetActive(settingsPanel, panel == settingsPanel);
        SetActive(guidePanel, panel == guidePanel);
        SetActive(resultPanel, panel == resultPanel);

        // HUD 只在游戏进行中显示
        SetActive(hudRoot, started && !finished && panel == null);
    }

    private void SetActive(GameObject go, bool active)
    {
        if (go != null) go.SetActive(active);
    }
}