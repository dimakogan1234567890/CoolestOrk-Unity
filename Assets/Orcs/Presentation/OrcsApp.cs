using System;
using System.Collections;
using CoolestOrc.Core;
using CoolestOrc.Storage;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoolestOrc.Presentation
{
    public sealed partial class OrcsApp : MonoBehaviour
    {
        private VisualElement root;
        private VisualElement page;
        private VisualElement overlay;
        private PanelSettings panel;
        private AudioSource audioSource;
        private AudioClip clickSound;
        private LocalMatchSession session;
        private MatchSaveStore saveStore;
        private int savedVersion = -1;
        private bool saveFailed;
        private bool focused = true;
        private Card selected;
        private int selectedSide = 1;
        private int focusPlayer;
        private int focusTerritory;
        private int playerCount = 2;
        private bool useBots;
        private bool setupBots;
        private bool muted;
        private bool paused;
        private float volume;
        private float botAt;
        private string screen = "loading";
        private Vector2 lastScreen;
        private Rect lastSafeArea;
        private readonly TacticalBot bot = new TacticalBot();
        private bool HumanTurn { get { return session != null && !session.View.Finished && (!useBots || session.View.ActivePlayerId == 0); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<OrcsApp>() != null) return;
            new GameObject("Orcs Application").AddComponent<OrcsApp>();
        }
        private IEnumerator Start()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToPortrait = false; Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true; Screen.autorotateToLandscapeRight = true;
            UiText.English = PlayerPrefs.GetInt("orcs.language", 0) == 1;
            muted = PlayerPrefs.GetInt("orcs.muted", 0) == 1; volume = PlayerPrefs.GetFloat("orcs.volume", .65f);
            AudioListener.volume = muted ? 0 : volume;
            var cameraObject = new GameObject("UI Background Camera"); cameraObject.transform.SetParent(transform);
            var camera = cameraObject.AddComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(16, 25, 24, 255); camera.cullingMask = 0;
            cameraObject.AddComponent<AudioListener>();
            audioSource = gameObject.AddComponent<AudioSource>();
            clickSound = AudioClip.Create("Interface click", 1600, 1, 22050, false);
            var samples = new float[1600];
            for (int i = 0; i < samples.Length; i++) samples[i] = Mathf.Sin(i * .22f) * .09f * (1 - i / (float)samples.Length);
            clickSound.SetData(samples, 0);
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; panel.referenceResolution = new Vector2Int(960, 540);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; panel.match = 1;
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("OrcsTheme");
            var document = gameObject.AddComponent<UIDocument>(); document.panelSettings = panel;
            root = document.rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>("OrcsStyles")); root.AddToClassList("app");
            root.RegisterCallback<PointerMoveEvent>(DragMove);
            root.RegisterCallback<PointerUpEvent>(DragEnd);
            root.RegisterCallback<PointerCancelEvent>(e => { ResetGesture(); root.ReleasePointer(e.pointerId); });
            root.RegisterCallback<PointerCaptureOutEvent>(e => ResetGesture());
            root.RegisterCallback<GeometryChangedEvent>(e => ApplySafeArea());
            NewPage(); var loading = Element(page, "center"); Label(loading, UiText.T("САМЫЙ КРУТОЙ ОРК", "THE COOLEST ORC"), "title");
            Label(loading, UiText.T("Загрузка…", "Loading…"), "subtitle");
            yield return null;
            RestoreMatch();
            ShowMenu();
            if (loadNotice != null)
            {
                var box = Dialog(UiText.T("Сохранение партии", "Saved match"), loadNotice);
                Button(box, UiText.T("Понятно", "OK"), CloseDialog); loadNotice = null;
            }
        }
        private void Update()
        {
            if (root == null) return;
            if (lastScreen != new Vector2(Screen.width, Screen.height) || lastSafeArea != Screen.safeArea) ApplySafeArea();
            if (Input.GetKeyDown(KeyCode.Escape)) Back();
            if (paused || !focused || overlay != null || session == null || session.View.Finished || !useBots || session.View.ActivePlayerId == 0 || screen != "board") return;
            if (Time.unscaledTime < botAt) return;
            var move = bot.ChooseMove(session.View, session.LegalMoves());
            if (move != null) session.Submit(move);
        }
        private void OnApplicationPause(bool value) { paused = value; if (value) { CancelCardGesture(); SaveMatch(); } else botAt = Time.unscaledTime + 1f; }
        private void OnApplicationFocus(bool value) { focused = value; if (!value) { CancelCardGesture(); SaveMatch(); } else botAt = Time.unscaledTime + 1f; }
        private void OnApplicationQuit() { SaveMatch(); }
        private void OnDestroy()
        { if (session != null) session.Changed -= OnMatchChanged; if (panel != null) Destroy(panel); if (clickSound != null) Destroy(clickSound); }

        private void ApplySafeArea()
        {
            if (root == null || Screen.width == 0 || Screen.height == 0) return;
            lastScreen = new Vector2(Screen.width, Screen.height); lastSafeArea = Screen.safeArea;
            float scale = root.resolvedStyle.height / Screen.height;
            if (float.IsNaN(scale) || scale <= 0) return;
            root.style.paddingLeft = 10 + lastSafeArea.xMin * scale;
            root.style.paddingRight = 10 + (Screen.width - lastSafeArea.xMax) * scale;
            root.style.paddingTop = 8 + (Screen.height - lastSafeArea.yMax) * scale;
            root.style.paddingBottom = 8 + lastSafeArea.yMin * scale;
        }
        private static VisualElement Element(VisualElement parent, string className)
        { var e = new VisualElement(); e.AddToClassList(className); parent.Add(e); return e; }
        private static Label Label(VisualElement parent, string text, string className = "body")
        { var e = new Label(text); e.AddToClassList(className); e.pickingMode = PickingMode.Ignore; parent.Add(e); return e; }
        private Button Button(VisualElement parent, string text, Action action, string className = "button")
        {
            var button = new Button(() => { if (!muted && audioSource != null) audioSource.PlayOneShot(clickSound); action(); }) { text = text };
            button.AddToClassList(className); parent.Add(button); return button;
        }
        private void NewPage()
        {
            root.Clear(); overlay = null; page = Element(root, "page");
        }
        private void Header(string title)
        {
            var header = Element(page, "header"); Label(header, title, "heading");
            Button(header, muted ? UiText.T("Звук: выкл.", "Sound: off") : UiText.T("Звук: вкл.", "Sound: on"), () => { muted = !muted; SaveSettings(); RenderCurrent(); }, "small-button");
            if (saveFailed)
            {
                var notice = Element(page, "save-notice-row");
                Label(notice, UiText.T("Не удалось сохранить партию", "Could not save the match"), "save-notice");
                Button(notice, UiText.T("Повторить сохранение", "Retry save"), () => { SaveMatch(); RenderCurrent(); }, "small-button");
            }
        }
        private void Footer(Action back)
        { var footer = Element(page, "footer"); Button(footer, UiText.T("‹ Назад", "‹ Back"), back, "small-button"); }
        private void SaveSettings()
        {
            PlayerPrefs.SetInt("orcs.muted", muted ? 1 : 0); PlayerPrefs.SetInt("orcs.language", UiText.English ? 1 : 0);
            PlayerPrefs.SetFloat("orcs.volume", volume); PlayerPrefs.Save(); AudioListener.volume = muted ? 0 : volume;
        }
        private void ShowMenu()
        {
            screen = "menu"; selected = null; NewPage(); Header("");
            var center = Element(page, "center"); Label(center, UiText.T("САМЫЙ\nКРУТОЙ ОРК", "THE\nCOOLEST ORC"), "title");
            if (session != null) Button(center, session.View.Finished ? UiText.T("Итоги партии", "Match results") : UiText.T("Продолжить", "Continue"), ShowBoard);
            Button(center, UiText.T("Играть", "Play"), ShowModes);
            Button(center, UiText.T("Правила", "Rules"), ShowRules);
            Button(center, UiText.T("Настройки", "Settings"), ShowSettings);
        }
        private void ShowModes()
        {
            screen = "modes"; NewPage(); Header(UiText.T("Играть", "Play")); var center = Element(page, "center");
            Button(center, "Hot seat", () => ShowSetup(false)); Button(center, UiText.T("Игра с ботами", "Play with bots"), () => ShowSetup(true)); Footer(ShowMenu);
        }
        private void ShowSetup(bool bots)
        {
            setupBots = bots; screen = "setup"; NewPage(); Header(bots ? UiText.T("Игра с ботами", "Play with bots") : "Hot seat");
            var center = Element(page, "center"); Label(center, UiText.T("Количество игроков", "Number of players"), "heading");
            var choices = Element(center, "row");
            for (int n = 2; n <= 4; n++) { int count = n; var button = Button(choices, n.ToString(), () => { playerCount = count; ShowSetup(bots); }, "count-button"); button.EnableInClassList("chosen", n == playerCount); }
            if (session != null && !session.View.Finished) Label(center, UiText.T("Новая партия заменит текущее сохранение.", "A new match replaces the current save."), "subtitle");
            Button(center, UiText.T("Начать", "Start"), StartMatch); Footer(ShowModes);
        }
        private void StartMatch()
        {
            if (session != null) session.Changed -= OnMatchChanged;
            previewSides.Clear();
            useBots = setupBots; var names = new string[playerCount];
            for (int i = 0; i < names.Length; i++) names[i] = useBots && i > 0 ? UiText.T("Бот ", "Bot ") + i : UiText.T("Игрок ", "Player ") + (i + 1);
            session = new LocalMatchSession(names, Environment.TickCount); session.Changed += OnMatchChanged;
            savedVersion = -1; SaveMatch();
            selected = null; botAt = Time.unscaledTime + 1f; ShowBoard();
        }
        private void OnMatchChanged(MatchView view)
        { SaveMatch(); selected = null; botAt = Time.unscaledTime + 1f; if (view.Finished) ShowResults(); else ShowBoard(); }
        private void ShowRules()
        {
            screen = "rules"; NewPage(); Header(UiText.T("Правила", "Rules"));
            var scroll = new ScrollView(); scroll.AddToClassList("rules-scroll"); page.Add(scroll); Label(scroll, UiText.Rules(), "rules-text"); Footer(ShowMenu);
        }
        private void ShowSettings()
        {
            screen = "settings"; NewPage(); Header(UiText.T("Настройки", "Settings")); var center = Element(page, "center");
            Label(center, UiText.T("Громкость", "Volume"), "heading");
            var slider = new Slider(0, 1) { value = volume }; slider.AddToClassList("volume"); center.Add(slider);
            slider.RegisterValueChangedCallback(e => { volume = e.newValue; SaveSettings(); });
            var row = Element(center, "row");
            Action switchLanguage = () => { UiText.English = !UiText.English; SaveSettings(); ShowSettings(); };
            Button(row, "‹", switchLanguage, "small-button"); Label(row, UiText.English ? "English" : "Русский", "heading"); Button(row, "›", switchLanguage, "small-button"); Footer(ShowMenu);
        }
        private void Back()
        {
            CancelCardGesture();
            if (overlay != null) { CloseDialog(); return; }
            if (selected != null) { selected = null; ShowBoard(); return; }
            if (screen == "hand" || screen == "territory" || screen == "history") ShowBoard();
            else if (screen == "board" || screen == "rules" || screen == "settings" || screen == "modes") ShowMenu();
            else if (screen == "setup") ShowModes();
            // Main menu and results intentionally have no Back action.
        }
        private void RenderCurrent()
        {
            switch (screen)
            {
                case "board": ShowBoard(); break; case "hand": ShowHand(focusPlayer); break; case "territory": ShowTerritory(focusTerritory); break;
                case "modes": ShowModes(); break; case "setup": ShowSetup(setupBots); break; case "rules": ShowRules(); break;
                case "settings": ShowSettings(); break; case "results": ShowResults(); break;
                case "history": ShowHistory(); break;
                default: ShowMenu(); break;
            }
        }
        private VisualElement Dialog(string title, string message)
        {
            CloseDialog(); overlay = Element(root, "overlay"); var box = Element(overlay, "dialog"); Label(box, title, "heading"); Label(box, message, "dialog-text"); return box;
        }
        private void CloseDialog() { if (overlay != null) overlay.RemoveFromHierarchy(); overlay = null; botAt = Time.unscaledTime + 1f; }
        private void ShowError(MoveError error)
        { var box = Dialog(UiText.T("Ход недоступен", "Move unavailable"), UiText.Error(error)); Button(box, UiText.T("Понятно", "OK"), CloseDialog); }
    }
}
