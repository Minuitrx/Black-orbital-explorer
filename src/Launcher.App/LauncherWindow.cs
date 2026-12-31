using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BlackOrbital.Core;
using BlackOrbital.Windows;
using global::Windows.Win32;
using global::Windows.Win32.Foundation;
using global::Windows.Win32.Graphics.Gdi;
using global::Windows.Win32.UI.HiDpi;
using global::Windows.Win32.UI.Input.KeyboardAndMouse;
using global::Windows.Win32.UI.Shell;
using global::Windows.Win32.UI.WindowsAndMessaging;

namespace BlackOrbital.App;

/// <summary>
/// Fenêtre du lanceur : raccourci global, saisie, boucle d'affichage et veille en jeu.
/// Fermée, elle attend un message de Windows : ni minuterie, ni image, ni ressource graphique.
/// </summary>
internal sealed unsafe class LauncherWindow : IDisposable
{
    public const string ClassName = "BlackOrbitalExplorer";
    public const uint QuitMessage = PInvoke.WM_APP + 1, OpenMessage = PInvoke.WM_APP + 5;
    private const uint TrayMessage = PInvoke.WM_APP + 2, AppsReadyMessage = PInvoke.WM_APP + 3, StorageReadyMessage = PInvoke.WM_APP + 4, BuildReadyMessage = PInvoke.WM_APP + 6;
    private const uint MenuOpen = 1, MenuStartup = 2, MenuScenarios = 3, MenuSettings = 4, MenuClearClipboard = 5, MenuQuit = 6, MenuVersion = 7;
    public const uint AnyProcess = uint.MaxValue; // ASFW_ANY
    private const int HotkeyId = 1;
    private static readonly TimeSpan AppsLifetime = TimeSpan.FromMinutes(10);
    private const double FirstFrameMs = 16;

    private static LauncherWindow? s_current;

    private readonly bool _software;
    private readonly bool _isolated;
    private readonly UsageTracker _usage;
    private readonly ClipboardHistory _history = new();
    private readonly ClipboardWatcher _clipboard;
    private readonly TrayIcon _tray;
    private readonly ActionRunner _runner;
    private readonly QueryEditor _editor = new();
    private readonly QueryHistory _typed = new();
    private readonly FolderView _folderView = new(FolderView.ReadLocal, TimeProvider.System);
    private readonly GameWatcher _games;
    private readonly TextPainter _text = new();
    private readonly float[] _constants = new float[SceneConstants.FloatCount];
    private readonly uint _shellMessage, _taskbarMessage;
    private readonly HWND _window;

    private LauncherSettings _settings;
    private DateTime _settingsDate;
    private CommandCatalog _catalog;
    private SearchEngine _engine;
    private LauncherSession _session;
    private SceneAnimator _scene;
    private SearchList _apps = SearchList.Empty, _files = SearchList.Empty, _recent = SearchList.Empty;
    private volatile SearchList? _freshApps, _freshFiles, _freshRecent;
    private CancellationTokenSource _reading = new();
    private DateTime _scenariosDate;
    private bool _commandsStale, _environmentStale;
    private long _appsRead;
    private bool _readingApps, _windowsKnown, _control, _shift, _alt;
    private string? _notice, _settingsNotice;
    private CancellationTokenSource? _storageScan;
    private volatile IReadOnlyList<PlanetItem>? _storage;
    private readonly Lock _storageGate = new();

    /// <summary>Dernière compilation de chaque planète. Le résultat est vide tant qu'elle tourne.</summary>
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, (BuildStep Step, DateTime Since, IReadOnlyList<PlanetItem>? Result)> _builds = new();

    /// <summary>Dernière planète qui a fini de compiler.</summary>
    private volatile LauncherCommand? _finished;

    private Renderer? _renderer;
    private bool _moving, _reducedMotion, _showMeasures, _hotkeyActive, _asleep;
    private int _pixelWidth, _pixelHeight;
    private float _scale = 1, _mouseX = -1, _mouseY = -1;
    private long _lastFrame, _motionStart, _lastFailure;
    private int _motionFrames, _wheel;
    private double _slowestRate = double.PositiveInfinity;
    private string _openMeasures = "", _measures = "";

    /// <param name="settings">Raccourci et jeux.</param>
    /// <param name="software">Vrai pour dessiner sans carte graphique.</param>
    /// <param name="isolated">Vrai pour le contrôle automatique : ni icône, ni presse-papiers, ni fichiers de l'utilisateur.</param>
    public LauncherWindow(LauncherSettings settings, bool software, bool isolated = false)
    {
        (_settings, _software, _isolated) = (settings, software, isolated);
        _usage = UsageTracker.FromJson(isolated ? null : AppFiles.LoadUsage(), TimeProvider.System);
        _games = new(new GameGuard(settings.Games));
        _runner = new(_games, Path.GetDirectoryName(AppFiles.ScenariosPath)!, AppFiles.Log);
        if (!isolated) _settingsDate = AppFiles.SettingsChangedAt();
        LoadCommands();
        s_current = this;

        var instance = PInvoke.GetModuleHandle(default(PCWSTR));
        fixed (char* name = ClassName, title = AppInfo.Name)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WindowProcedure,
                hInstance = instance,
                lpszClassName = name
            };
            if (PInvoke.RegisterClassEx(&windowClass) == 0) throw new InvalidOperationException("Classe de fenêtre refusée par Windows.");

            // Jamais « toujours au premier plan » : le lanceur ne doit pas pouvoir couvrir un jeu.
            _window = PInvoke.CreateWindowEx(WINDOW_EX_STYLE.WS_EX_NOREDIRECTIONBITMAP | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW, name, title,
                WINDOW_STYLE.WS_POPUP, 0, 0, 0, 0, default, default, instance, null);
        }
        if (_window.IsNull) throw new InvalidOperationException("Création de la fenêtre refusée par Windows.");

        // Windows prévient quand une fenêtre s'ouvre, se ferme ou passe devant. Ce n'est pas un hook : rien n'est injecté ni lu au clavier.
        _shellMessage = PInvoke.RegisterWindowMessage("SHELLHOOK");
        if (!PInvoke.RegisterShellHookWindow(_window))
            throw new InvalidOperationException("Windows refuse de signaler les fenêtres : la veille en jeu serait impossible.");
        _taskbarMessage = PInvoke.RegisterWindowMessage("TaskbarCreated");
        _clipboard = new((nint)_window.Value);
        _tray = new((nint)_window.Value, TrayMessage);
    }

    public LauncherSession Session => _session;
    public SceneAnimator Scene => _scene;
    public bool IsOpen => _renderer is not null;
    public bool IsShown => PInvoke.IsWindowVisible(_window);
    public bool IsMoving => _moving;
    public bool IsAsleep => _asleep;
    public int AppCount => _apps.Count;
    public ClipboardHistory History => _history;
    public int FramesDrawn { get; private set; }
    public double LastOpenMs { get; private set; }
    public uint LeakedReferences { get; private set; }
    public string Adapter { get; private set; } = "";

    /// <summary>Contrôle automatique : taille imposée, indépendante de l'écran.</summary>
    public (int Width, int Height)? ForcedSize { get; set; }

    /// <summary>Contrôle automatique : échelle de Windows utilisée avec <see cref="ForcedSize"/>, 1.5 pour 150 %.</summary>
    public float ForcedScale { get; set; } = 1;

    /// <summary>Contrôle automatique : anime même si Windows coupe les animations, pour mesurer la vraie scène.</summary>
    public bool ForceAnimations { get; set; }

    public (int Width, int Height) PixelSize => (_pixelWidth, _pixelHeight);
    public float PixelScale => _scale;

    /// <summary>Prend le raccourci, sauf si un jeu tourne déjà. Retourne faux si une autre application l'utilise.</summary>
    public bool Start()
    {
        CheckGames();
        if (!_asleep && !_hotkeyActive && !TakeSpare()) return false;
        ApplyRest();
        if (!_asleep) RefreshApps(AppsLifetime);
        return true;
    }

    /// <summary>Traite les messages et dessine tant que la scène bouge. Rend la main quand l'application doit s'arrêter.</summary>
    public void Run()
    {
        while (Pump())
        {
            if (_moving) WaitAndDraw();
            else PInvoke.WaitMessage();
        }
    }

    /// <summary>Contrôle automatique : fait vivre la fenêtre pendant un temps donné, ou jusqu'à une condition.</summary>
    public void RunFor(double milliseconds, Func<bool>? until = null)
    {
        var start = Stopwatch.GetTimestamp();
        while (Pump())
        {
            var left = milliseconds - Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (left <= 0 || until?.Invoke() == true) return;
            if (_moving) WaitAndDraw();
            else PInvoke.MsgWaitForMultipleObjectsEx(0, null, (uint)Math.Ceiling(left), QUEUE_STATUS_FLAGS.QS_ALLINPUT,
                MSG_WAIT_FOR_MULTIPLE_OBJECTS_EX_FLAGS.MWMO_INPUTAVAILABLE);
        }
    }

    /// <summary>Contrôle automatique : redessine l'image en cours, sans faire avancer la scène, et la copie au format BGRA.</summary>
    public void CaptureNow(byte[] pixels)
    {
        var moving = _moving;
        _renderer?.WaitUntilReady(2000);
        DrawFrame(0, pixels);
        _moving = moving;
    }

    public void Open()
    {
        if (IsOpen) return;
        var start = Stopwatch.GetTimestamp();
        CheckGames();
        if (_asleep) return;
        if (ForcedSize is null && PInvoke.SHQueryUserNotificationState(out var state).Succeeded
            && state == QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN)
        {
            AppFiles.Log("Ouverture refusée : une application Direct3D occupe tout l'écran.");
            return;
        }

        try
        {
            var area = PlaceWindow();
            if (!_isolated && (_commandsStale || AppFiles.ScenariosChangedAt() != _scenariosDate)) LoadCommands();
            _reducedMotion = !ForceAnimations && !AnimationsEnabled();
            _session.Show();
            _editor.Clear();
            _scene.Restart();
            _renderer = new(_window, _pixelWidth, _pixelHeight, _scale, _software);
            Adapter = _renderer.Adapter;
            var created = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

            StartMotion();
            _renderer.WaitUntilReady(1000);
            DrawFrame(FirstFrameMs);
            PInvoke.SetWindowPos(_window, default, area.X, area.Y, area.Width, area.Height, SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
            PInvoke.SetForegroundWindow(_window);
            LastOpenMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            _measures = _openMeasures = $"Ouverture {LastOpenMs:0.0} ms, dont {created:0.0} ms de création · {_pixelWidth} x {_pixelHeight} · {Adapter}";
            _slowestRate = double.PositiveInfinity;
            AppFiles.Log(_openMeasures);
            RefreshEnvironment();
            RefreshApps(AppsLifetime);
        }
        catch (Exception e)
        {
            AppFiles.Log($"Ouverture impossible : {e}");
            Close();
        }
    }

    /// <summary>Une installation a modifié les variables de Windows, comme PATH : les applis lancées d'ici doivent les recevoir.</summary>
    private void RefreshEnvironment()
    {
        if (!_environmentStale) return;
        _environmentStale = false;
        var changed = UserEnvironment.Refresh();
        AppFiles.Log(changed < 0 ? "Variables d'environnement illisibles." : $"Variables d'environnement relues : {changed} changées.");
    }

    /// <summary>
    /// Dessine une image sans rien montrer, puis libère tout. Windows charge ainsi Direct3D au démarrage, et le premier Alt + Espace
    /// est aussi rapide que les suivants.
    /// </summary>
    public void Rehearse()
    {
        if (IsOpen || _asleep) return;
        var start = Stopwatch.GetTimestamp();
        try
        {
            PlaceWindow();
            using var renderer = new Renderer(_window, _pixelWidth, _pixelHeight, _scale, _software);
            _session.Show();
            _scene.Restart();
            float width = _pixelWidth / _scale, height = _pixelHeight / _scale;
            _scene.Advance(width, height, FirstFrameMs, false);
            SceneConstants.Write(_constants, _scene, _pixelWidth, _pixelHeight, _scale);
            renderer.Begin(_constants);
            _text.Attach(renderer.Drawing, renderer.Brush);
            SceneText.Draw(_text, _session, _scene, width, height, 0, false, null);
            renderer.End(show: false);
            FinishFrame(renderer);
        }
        catch (Exception e)
        {
            AppFiles.Log($"Répétition abandonnée : {e.Message}");
        }
        _session.Hide();
        _text.Trim();
        GC.Collect();
        AppFiles.Log($"Prêt à s'ouvrir vite : répétition en {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms · mémoire privée {ProcessMeter.PrivateMegabytes():0.0} Mo");
    }

    /// <summary>Ferme la scène tout de suite et libère toute la partie graphique.</summary>
    public void Close()
    {
        _moving = false;
        ForgetStorage();
        _folderView.Forget();
        _engine.SetWindows(SearchList.Empty);
        _windowsKnown = _control = _shift = _alt = false;
        _session.Hide();
        _typed.Add(_editor.Text);
        _editor.Clear();
        if (_renderer is not { } renderer) return;
        _renderer = null;
        _mouseX = _mouseY = -1;
        FinishFrame(renderer);
        PInvoke.ShowWindow(_window, SHOW_WINDOW_CMD.SW_HIDE);
        _text.Trim();
        renderer.Dispose();
        LeakedReferences = renderer.LeakedReferences;
        GC.Collect();
        var fluidity = double.IsFinite(_slowestRate) ? $"animation la plus lente {_slowestRate:0} images/s · " : "";
        AppFiles.Log($"Fermeture · {fluidity}mémoire privée {ProcessMeter.PrivateMegabytes():0.0} Mo · références graphiques restantes {LeakedReferences}");
    }

    private static void FinishFrame(Renderer renderer)
    {
        try
        {
            if (!renderer.Finish()) AppFiles.Log("La carte graphique n'a pas fini sa dernière image à temps.");
        }
        catch (Exception e)
        {
            // Carte graphique perdue : il n'y a plus rien à attendre, on libère quand même.
            AppFiles.Log($"Dernière image abandonnée : {e.Message}");
        }
    }

    /// <summary>Remplace la saisie, comme si elle venait du clavier.</summary>
    public void Type(string text)
    {
        _editor.Clear();
        foreach (var c in text) _editor.Append(c);
        QueryChanged();
    }

    /// <summary>Contrôle automatique : comme Ctrl + flèche gauche.</summary>
    public void PreviousWord()
    {
        if (_editor.Move(right: false, word: true)) StartMotion();
    }

    /// <summary>Contrôle automatique : comme Ctrl gardé enfoncé, ou relâché.</summary>
    public void HoldControl(bool down) => Handle(down ? PInvoke.WM_KEYDOWN : PInvoke.WM_KEYUP, (nuint)VIRTUAL_KEY.VK_CONTROL, 0);

    /// <summary>Contrôle automatique : comme la touche Entrée.</summary>
    public void Validate() => Launch();

    /// <summary>Contrôle automatique : comme un mouvement de souris, en pixels de l'écran.</summary>
    public void MoveMouse(int x, int y) => Handle(PInvoke.WM_MOUSEMOVE, 0, y << 16 | x & 0xFFFF);

    /// <summary>Contrôle automatique : comme un clic, en pixels de l'écran.</summary>
    public void ClickAt(int x, int y) => Handle(PInvoke.WM_LBUTTONDOWN, 0, y << 16 | x & 0xFFFF);

    public void PressEscape()
    {
        _session.Escape();
        _typed.Add(_editor.Text);
        _editor.Clear();
        if (_session.Mode == SceneMode.Hidden) Close();
        else StartMotion();
    }

    public void Dispose()
    {
        Close();
        ReleaseHotkey();
        _clipboard.Stop();
        if (!_isolated) _tray.Dispose();
        PInvoke.DeregisterShellHookWindow(_window);
        PInvoke.DestroyWindow(_window);
        _text.Dispose();
        s_current = null;
    }

    private static bool Pump()
    {
        MSG message;
        while (PInvoke.PeekMessage(&message, default, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE))
        {
            if (message.message == PInvoke.WM_QUIT) return false;
            PInvoke.TranslateMessage(&message);
            PInvoke.DispatchMessage(&message);
        }
        return true;
    }

    private void WaitAndDraw()
    {
        if (_renderer is not { } renderer) return;
        var ready = renderer.FrameReady;
        var result = PInvoke.MsgWaitForMultipleObjectsEx(1, &ready, 100, QUEUE_STATUS_FLAGS.QS_ALLINPUT,
            MSG_WAIT_FOR_MULTIPLE_OBJECTS_EX_FLAGS.MWMO_INPUTAVAILABLE);
        // Sinon, un message attend et passe d'abord, ou l'écran est éteint et il n'y a rien à dessiner.
        if (result != WAIT_EVENT.WAIT_OBJECT_0) return;

        try
        {
            DrawFrame(Stopwatch.GetElapsedTime(_lastFrame).TotalMilliseconds);
        }
        catch (Exception e)
        {
            RecoverGraphics(e);
        }
    }

    private void DrawFrame(double elapsedMs, byte[]? capture = null)
    {
        if (_renderer is not { } renderer) return;
        _lastFrame = Stopwatch.GetTimestamp();
        float width = _pixelWidth / _scale, height = _pixelHeight / _scale;
        // La scène a pu glisser sous une souris immobile.
        if (_mouseX >= 0) _scene.Hovered = HitUnderMouse();
        _moving = _scene.Advance(width, height, elapsedMs, _reducedMotion);
        SceneConstants.Write(_constants, _scene, _pixelWidth, _pixelHeight, _scale);

        renderer.Begin(_constants);
        _text.Attach(renderer.Drawing, renderer.Brush);
        SceneText.Draw(_text, _session, _scene, width, height, _editor.Caret, Numbered, _showMeasures ? _measures : _settingsNotice ?? _notice ?? Welcome());
        renderer.End(capture);
        FramesDrawn++;
        _motionFrames++;

        if (_moving || _motionFrames < 10) return;
        var rate = _motionFrames / Stopwatch.GetElapsedTime(_motionStart).TotalSeconds;
        _slowestRate = Math.Min(_slowestRate, rate);
        _measures = $"{_openMeasures} · dernière animation {rate:0} images/s";
    }

    /// <summary>Indice affiché en orbite tant que rien n'a jamais été lancé.</summary>
    private string? Welcome() => !_isolated && _usage.IsEmpty && _session.Mode == SceneMode.Orbit ? "Tape ? pour voir tout ce qui marche" : null;

    /// <summary>Relance l'affichage. La scène s'arrêtera d'elle-même une fois stable.</summary>
    private void StartMotion()
    {
        if (_moving || !IsOpen) return;
        _moving = true;
        _motionFrames = 0;
        _motionStart = _lastFrame = Stopwatch.GetTimestamp();
    }

    /// <summary>La carte graphique peut disparaître, par exemple pendant une mise à jour du pilote. Une seule reprise, puis on ferme.</summary>
    private void RecoverGraphics(Exception cause)
    {
        AppFiles.Log($"Affichage interrompu : {cause}");
        var tooSoon = _lastFailure != 0 && Stopwatch.GetElapsedTime(_lastFailure).TotalSeconds < 5;
        _lastFailure = Stopwatch.GetTimestamp();
        _text.Trim();
        _renderer?.Dispose();
        if (tooSoon)
        {
            Close();
            return;
        }
        try
        {
            _renderer = new(_window, _pixelWidth, _pixelHeight, _scale, _software);
            _moving = false;
            StartMotion();
        }
        catch (Exception e)
        {
            AppFiles.Log($"Reprise impossible : {e}");
            Close();
        }
    }

    /// <summary>Endort le lanceur si un jeu tourne : scène fermée et raccourci rendu. Le réveille quand le jeu est fini.</summary>
    private void CheckGames()
    {
        // La nouvelle liste de jeux compte avant tout, le nouveau raccourci seulement une fois sûr qu'aucun jeu ne tourne.
        var changed = ChangedSettings();
        if (changed is not null) _games.Use(new GameGuard(changed.Games));
        var running = _games.IsGameRunning();
        if (running)
        {
            if (!_asleep) AppFiles.Log("Jeu détecté : veille, raccourci rendu à Windows.");
            var fell = !_asleep;
            _asleep = true;
            _reading.Cancel();
            Close();
            ReleaseHotkey();
            if (changed is not null)
            {
                var filesBefore = _settings.Files;
                (_settings, _commandsStale) = (changed, true);
                ForgetFilesIfAsked(filesBefore);
            }
            if (fell) ApplyRest();
            return;
        }
        var woke = _asleep;
        if (woke) AppFiles.Log("Plus de jeu : réveil.");
        _asleep = false;
        if (changed is not null) Apply(changed);
        if (woke) ApplyRest();
        if (!_hotkeyActive) _hotkeyActive = TakeHotkey(_settings.Hotkey);
    }

    /// <summary>
    /// PowerToys Run et d'autres prennent aussi Alt + Espace. Plutôt que de refuser de démarrer, le lanceur prend un raccourci de secours et le dit.
    /// Le fichier de réglages ne change pas : le raccourci choisi est réessayé au prochain démarrage.
    /// </summary>
    private bool TakeSpare()
    {
        if (_isolated) return false;
        var wanted = _settings.Hotkey;
        foreach (var spare in Hotkey.Spares)
        {
            if (spare == wanted || !TakeHotkey(spare)) continue;
            (_hotkeyActive, _settings) = (true, _settings with { Hotkey = spare });
            _settingsNotice = $"{wanted.Label} est déjà pris par une autre application. En attendant : {spare.Label}. Tape « reglages » pour en choisir un autre.";
            AppFiles.Log(_settingsNotice);
            return true;
        }
        return false;
    }

    private bool TakeHotkey(Hotkey hotkey) =>
        PInvoke.RegisterHotKey(_window, HotkeyId, (HOT_KEY_MODIFIERS)hotkey.Modifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT, hotkey.Key);

    /// <summary>Réglages modifiés depuis la dernière lecture, ou null. Aucune surveillance : la date est comparée quand une fenêtre change.</summary>
    private LauncherSettings? ChangedSettings()
    {
        if (_isolated) return null;
        var date = AppFiles.SettingsChangedAt();
        if (date == _settingsDate || AppFiles.ReadSettings() is not { } json) return null;
        _settingsDate = date;
        var next = _settings.Update(json);
        _settingsNotice = next.Warning is null ? null : $"{next.Warning} Les réglages précédents restent actifs.";
        AppFiles.Log(_settingsNotice ?? $"Réglages relus : {next.Hotkey.Label}, {next.Games.Count} jeux.");
        return next;
    }

    /// <summary>Change de raccourci. S'il est déjà pris par une autre application, l'ancien est gardé.</summary>
    private void Apply(LauncherSettings next)
    {
        var (previous, filesBefore) = (_settings.Hotkey, _settings.Files);
        _settings = next;
        _commandsStale = true;
        ForgetFilesIfAsked(filesBefore);
        if (next.Hotkey == previous) return;
        ReleaseHotkey();
        _hotkeyActive = TakeHotkey(next.Hotkey);
        if (!_hotkeyActive)
        {
            _settings = next with { Hotkey = previous };
            _settingsNotice = $"{next.Hotkey.Label} est déjà pris par une autre application. {previous.Label} reste actif.";
            AppFiles.Log(_settingsNotice);
        }
        ShowTray();
    }

    /// <summary>Recherche de fichiers coupée : les noms quittent la mémoire tout de suite. Rallumée : ils seront relus à l'ouverture.</summary>
    private void ForgetFilesIfAsked(bool before)
    {
        if (_settings.Files == before) return;
        _files = _recent = SearchList.Empty;
        _engine.SetFiles(_files);
        _engine.SetRecent(_recent);
        _appsRead = 0;
    }

    /// <summary>En veille, le presse-papiers n'est plus écouté non plus.</summary>
    private void ApplyRest()
    {
        if (_isolated) return;
        if (_asleep) _clipboard.Stop();
        else _clipboard.Start();
        ShowTray();
    }

    private void ShowTray()
    {
        if (!_tray.Show(_asleep ? "En veille : un jeu tourne" : _settings.Hotkey.Label)) AppFiles.Log("Icône refusée : la barre des tâches n'est pas prête.");
    }

    /// <summary>Lit les scénarios et reconstruit les planètes. Appelé au démarrage, puis quand le fichier change.</summary>
    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_catalog), nameof(_engine), nameof(_session), nameof(_scene))]
    private void LoadCommands()
    {
        // La date d'abord : un fichier modifié pendant la lecture sera relu à la prochaine ouverture.
        var date = _isolated ? default : AppFiles.ScenariosChangedAt();
        var read = _isolated ? ScenarioFile.Parse(AppFiles.DefaultScenarios) : AppFiles.LoadScenarios();
        _scenariosDate = read is null ? default : date;
        // Fichier verrouillé un instant, par l'éditeur ou l'antivirus : les planètes en place restent, et il sera relu à la prochaine ouverture.
        if (read is null && _catalog is not null && _engine is not null && _session is not null && _scene is not null) return;
        var loaded = read ?? ScenarioFile.Parse(AppFiles.DefaultScenarios);
        foreach (var error in loaded.Errors) AppFiles.Log(error);
        _notice = loaded.Errors.Count == 0 ? null : string.Join(" · ", loaded.Errors);
        _commandsStale = false;
        var catalog = new CommandCatalog(loaded.Scenarios);
        _catalog = catalog;
        _engine = new(catalog.Planets, _usage, catalog.Extras, new WebSearch(_settings.Search, _settings.Sites), Copied, _folderView);
        _engine.SetApps(_apps);
        _engine.SetFiles(_files);
        _engine.SetRecent(_recent);
        _session = new(_engine, _usage, ContentsOf, FromMachine);
        _scene = new(_session, _usage);
    }

    /// <summary>Dernier texte copié, ou null.</summary>
    private string? Copied() => _history.Items.Count > 0 ? _history.Items[0] : null;

    /// <summary>Réponses qui viennent du PC : le dernier texte copié, le réseau, le matériel. Lues seulement quand on les demande.</summary>
    private IReadOnlyList<PlanetItem>? FromMachine(string query)
    {
        if (QrAnswers.For(query, Copied()) is { } code) return code;
        if (TextTools.Asks(query)) return Copied() is { } text ? TextTools.For(text) : null;
        if (_isolated) return null;
        if (NetworkAnswers.Asks(query)) return NetworkAnswers.Read();
        return ComputerAnswers.Asks(query) ? ComputerAnswers.Focus(ComputerProbe.Read(), query) : null;
    }

    private IReadOnlyList<PlanetItem>? ContentsOf(LauncherCommand command) => _catalog.ActionOf(command) switch
    {
        CommandAction.CopyItem => _history.Items.Select(PlanetItem.FromClipboard).ToList(),
        CommandAction.Storage => _storage ?? StorageReport.Pending,
        CommandAction.Build build => !_builds.TryGetValue(command.Id, out var last) || last.Step != build.Step && last.Result is not null ? BuildReport.Ready(build.Step)
            : last.Result ?? BuildReport.Running(last.Since),
        _ => null
    };

    /// <summary>
    /// Compile le projet de la planète ouverte. La compilation continue si la scène se ferme : son résultat attend dans la planète.
    /// Une seule à la fois par planète.
    /// </summary>
    private void StartBuild()
    {
        if (_isolated || _session.Selected is not { } planet || _catalog.ActionOf(planet) is not CommandAction.Build build
            || _builds.TryGetValue(planet.Id, out var last) && last.Result is null) return;
        _builds[planet.Id] = (build.Step, DateTime.Now, null);
        _usage.Record(planet.Id);
        AppFiles.SaveUsage(_usage.ToJson());
        var window = _window;
        ActionRunner.OnShellThread(() =>
        {
            var report = BuildRunner.Run(build.Step);
            _builds[planet.Id] = (build.Step, report.At, report.ToItems());
            _finished = planet;
            // Ni le projet ni ses erreurs n'entrent dans le journal.
            AppFiles.Log($"Compilation finie en {report.Took.TotalSeconds:0.0} s, code {report.ExitCode}, {report.Errors} erreur(s).");
            PInvoke.PostMessage(window, BuildReadyMessage, default, default);
        }, AppFiles.Log);
        if (_session.Refresh()) StartMotion();
    }

    /// <summary>Une compilation finie pendant que la scène est fermée : un avis de Windows le dit. Jamais pendant un jeu.</summary>
    private void TellBuild()
    {
        if (_asleep || _finished is not { } planet || !_builds.TryGetValue(planet.Id, out var last) || last.Result is not { } result) return;
        AppFiles.Log(_tray.Tell(planet.Name, $"{result[0].Name}. Clique pour voir le résultat.") ? "Avis de compilation affiché." : "Avis de compilation refusé par Windows.");
    }

    /// <summary>Un clic sur l'avis ouvre la planète qui a compilé.</summary>
    private void OpenFinished()
    {
        Open();
        if (!IsOpen || _finished is not { } planet || _engine.Planets.Concat(_catalog.Extras).FirstOrDefault(p => p.Id == planet.Id) is not { } shown) return;
        Type(shown.Key);
        if (_session.Selected?.Id != shown.Id) return;
        _session.Enter();
        FollowSession();
    }

    /// <summary>Mesure le disque la première fois qu'on entre dans la planète. S'arrête dès que la scène se ferme, donc dès qu'un jeu démarre.</summary>
    private void MeasureStorage()
    {
        if (_isolated || _storage is not null || _storageScan is not null || !_session.IsInside
            || _session.Selected is not { } planet || _catalog.ActionOf(planet) is not CommandAction.Storage) return;
        var scan = _storageScan = new();
        var window = _window;
        ActionRunner.OnShellThread(() =>
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            var start = Stopwatch.GetTimestamp();
            try
            {
                foreach (var report in StorageProbe.Measure(scan.Token))
                {
                    var items = report.ToItems();
                    lock (_storageGate)
                    {
                        // Sous le même verrou que l'oubli : un résultat ne peut pas arriver après la fermeture.
                        scan.Token.ThrowIfCancellationRequested();
                        _storage = items;
                    }
                    var step = report.Complete ? "Disque mesuré" : report.Programs.Count == 0 ? "Dossier personnel mesuré" : $"Gros programmes pesés : {report.Programs.Count}";
                    AppFiles.Log($"{step} en {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms");
                    PInvoke.PostMessage(window, StorageReadyMessage, default, default);
                }
            }
            catch (OperationCanceledException)
            {
                AppFiles.Log("Mesure du disque arrêtée.");
            }
        }, AppFiles.Log);
    }

    private void ForgetStorage()
    {
        lock (_storageGate)
        {
            _storageScan?.Cancel();
            (_storageScan, _storage) = (null, null);
        }
    }

    /// <summary>Relit le menu Démarrer et les noms de fichiers en arrière-plan, seulement quand la scène est ouverte.</summary>
    /// <param name="lifetime">Âge à partir duquel la dernière lecture ne suffit plus.</param>
    private void RefreshApps(TimeSpan lifetime)
    {
        if (_readingApps || _appsRead != 0 && Stopwatch.GetElapsedTime(_appsRead) < lifetime) return;
        _readingApps = true;
        var window = _window;
        var withFiles = _settings.Files && !_isolated;
        if (_reading.IsCancellationRequested) _reading = new();
        var stop = _reading.Token;
        ActionRunner.OnShellThread(() =>
        {
            var start = Stopwatch.GetTimestamp();
            try
            {
                _freshApps = SearchList.From(StartMenu.Read());
                AppFiles.Log($"Menu Démarrer lu : {_freshApps.Count} applis en {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms");
                if (!withFiles) return;
                Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
                start = Stopwatch.GetTimestamp();
                var recent = new List<LauncherCommand>();
                _freshFiles = SearchList.From(FileIndex.Read(PersonalFolders.All, stop, recent));
                _freshRecent = SearchList.From(recent);
                AppFiles.Log($"Fichiers personnels lus : {_freshFiles.Count} noms en {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms");
            }
            catch (OperationCanceledException)
            {
                AppFiles.Log("Lecture des fichiers arrêtée.");
            }
            finally
            {
                PInvoke.PostMessage(window, AppsReadyMessage, default, default);
            }
        }, AppFiles.Log);
    }

    private void ReleaseHotkey()
    {
        if (_hotkeyActive) PInvoke.UnregisterHotKey(_window, HotkeyId);
        _hotkeyActive = false;
    }

    private RectI PlaceWindow()
    {
        var monitor = PInvoke.MonitorFromWindow(PInvoke.GetForegroundWindow(), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        MONITORINFO info = default;
        info.cbSize = (uint)sizeof(MONITORINFO);
        if (!PInvoke.GetMonitorInfo(monitor, &info)) throw new InvalidOperationException("Écran introuvable.");
        var bounds = info.rcMonitor;
        uint dpiX = 96, dpiY = 96;
        if (ForcedSize is null) PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, &dpiX, &dpiY).ThrowOnFailure();
        (_pixelWidth, _pixelHeight) = ForcedSize ?? (bounds.right - bounds.left, bounds.bottom - bounds.top);
        var windows = ForcedSize is null ? dpiX / 96f : ForcedScale;
        _scale = windows * SceneLayout.Fit(_pixelWidth / windows, _pixelHeight / windows);
        return new(bounds.left, bounds.top, _pixelWidth, _pixelHeight);
    }

    private readonly record struct RectI(int X, int Y, int Width, int Height);

    private static bool AnimationsEnabled()
    {
        BOOL enabled = true;
        PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETCLIENTAREAANIMATION, 0, &enabled, default);
        return enabled;
    }

    private void QueryChanged()
    {
        // À la première lettre, pas à l'ouverture : la scène s'affiche d'abord.
        if (!_isolated && !_windowsKnown && _editor.Text.Length > 0)
        {
            _engine.SetWindows(SearchList.From(WindowList.Read(_games)));
            _windowsKnown = true;
        }
        _session.Type(_editor.Text);
        // Un fichier téléchargé il y a une minute doit y être : la liste est relue, puis se complète toute seule.
        if (!_isolated && SearchEngine.AsksRecent(_session.Meaning)) RefreshApps(TimeSpan.FromSeconds(15));
        StartMotion();
    }

    /// <param name="control">Ctrl : montre un fichier dans son dossier au lieu de l'ouvrir.</param>
    /// <param name="shift">Avec Ctrl : lance une appli en administrateur.</param>
    private void Launch(bool control = false, bool shift = false)
    {
        _typed.Add(_editor.Text);
        if (_session.Answer is { } answer)
        {
            if (_session.AnswerUse == ItemUse.Try)
            {
                Type(answer);
                return;
            }
            Copy(answer, _session.AnswerUse == ItemUse.CopySecret);
            Close();
            return;
        }
        var item = _session.SelectedItem;
        if (item?.Value == BuildReport.Start)
        {
            StartBuild();
            return;
        }
        if (_session.Launch() is not { } command)
        {
            // Entrée sur une planète qui n'a encore rien compilé compile tout de suite. Sinon, elle montre d'abord le dernier résultat.
            if (item is null && _session.SelectedItem?.Value == BuildReport.Start && !_builds.ContainsKey(_session.Selected!.Id)) StartBuild();
            // Une planète qui contient des textes vient de s'ouvrir : la saisie est effacée.
            FollowSession();
            return;
        }
        switch (_catalog.ActionOf(command))
        {
            case CommandAction.NotConfigured:
                // La scène reste là : il suffit de finir la phrase.
                _session.Show();
                Type($"{command.Key} = ");
                return;
            case CommandAction.Assign change:
                Assign(change);
                return;
        }
        if (!_isolated) AppFiles.SaveUsage(_usage.ToJson());
        // L'appli lancée pourra passer devant, même si la scène est déjà cachée.
        PInvoke.AllowSetForegroundWindow(AnyProcess);
        Close();
        if (!_isolated && control && shift && _catalog.ActionOf(command) is CommandAction.Terminal elevated)
        {
            _runner.Terminal(elevated.Line, admin: true);
            return;
        }
        if (!_isolated && control && !shift && _catalog.ActionOf(command) is CommandAction.OpenPath { Target: [_, ':', '\\', _, ..] } place)
        {
            _runner.Reveal(place.Target.TrimEnd('\\'));
            return;
        }
        if (!_isolated && control && _catalog.ActionOf(command) is CommandAction.Open open)
        {
            if (command.IsFile)
            {
                _runner.Reveal(open.Target);
                return;
            }
            // Une page de réglages n'a pas de version administrateur.
            if (shift && !open.Target.StartsWith("ms-", StringComparison.OrdinalIgnoreCase))
            {
                _runner.OpenAsAdmin(command.Name, open.Target);
                return;
            }
        }
        Execute(command, item);
    }

    /// <summary>Règle une planète, puis la montre avec ce qu'elle ouvre maintenant. Remplacer des étapes demande une confirmation.</summary>
    private void Assign(CommandAction.Assign change)
    {
        var current = _engine.Planets.Concat(_catalog.Extras).FirstOrDefault(c => c.IsScenario && c.Key.Equals(change.Key, StringComparison.OrdinalIgnoreCase));
        if (!change.Add && current is { Details.Count: > 0 })
        {
            Close();
            if (!_isolated) ActionRunner.OnShellThread(() =>
            {
                if (ActionRunner.Ask($"Remplacer ce que fait « {current.Name} » ?\n\nAvant :\n{string.Join('\n', current.Details)}\n\nAprès :\n{change.Summary}")) Save(change);
                else AppFiles.Log($"{current.Name} : gardé tel quel.");
            }, AppFiles.Log);
            return;
        }
        if (!_isolated && !Save(change))
        {
            Close();
            return;
        }
        var before = _scene;
        LoadCommands();
        _session.Show();
        if (_engine.Planets.FirstOrDefault(p => p.Key.Equals(change.Key, StringComparison.OrdinalIgnoreCase)) is { } planet) _session.Select(planet);
        _windowsKnown = false;
        _editor.Clear();
        _scene.Resume(before);
        StartMotion();

        static bool Save(CommandAction.Assign change)
        {
            var saved = AppFiles.Assign(change);
            AppFiles.Log(saved ? $"Scénario enregistré : {change.Key}" : $"Scénario non enregistré : {change.Key}");
            if (!saved) ActionRunner.OnShellThread(() => ActionRunner.Tell(
                "Le fichier des scénarios n'a pas été modifié : il est illisible ou bloqué.\n\nTape « scenarios » pour l'ouvrir et corriger la faute."), AppFiles.Log);
            return saved;
        }
    }

    private void Execute(LauncherCommand command, PlanetItem? item)
    {
        if (_isolated) return;
        switch (_catalog.ActionOf(command))
        {
            case CommandAction.Valorant:
                _runner.OpenValorant();
                break;
            case CommandAction.CopyItem when item is not null:
                Copy(item.Value);
                break;
            case CommandAction.Storage when item is not null:
                _runner.OpenStorageItem(item.Value);
                break;
            case CommandAction.Build when item is not null:
                _runner.OpenCode(item.Value);
                break;
            case CommandAction.Open open:
                _runner.Open(command.Name, open.Target);
                break;
            case CommandAction.Terminal terminal:
                _runner.Terminal(terminal.Line, admin: false);
                break;
            case CommandAction.OpenPath path:
                _runner.OpenPath(path.Target);
                break;
            case CommandAction.RemoteDesktop remote:
                _runner.RemoteDesktop(remote.Host);
                break;
            case CommandAction.SwitchTo other:
                _runner.SwitchTo(other.Window);
                break;
            case CommandAction.CloseWindows close:
                _runner.CloseWindows(close.Windows);
                break;
            case CommandAction.Volume volume:
                _runner.Volume(volume.Percent, volume.Relative);
                break;
            case CommandAction.Browse web:
                _runner.Browse(web.Address);
                break;
            case CommandAction.Note note:
                if (AppFiles.AddNote(note.Text)) break;
                Copy(note.Text);
                ActionRunner.OnShellThread(() => ActionRunner.Tell($"La note n'a pas pu être enregistrée dans :\n{AppFiles.NotesPath}\n\nElle est copiée : tu peux la coller ailleurs."), AppFiles.Log);
                break;
            case CommandAction.Edit edit:
                if (edit.File == OwnFile.Notes) AppFiles.EnsureNotes();
                _runner.Edit(edit.File switch
                {
                    OwnFile.Scenarios => AppFiles.ScenariosPath,
                    OwnFile.Settings => AppFiles.SettingsPath,
                    OwnFile.Notes => AppFiles.NotesPath,
                    _ => AppFiles.JournalPath
                });
                break;
            case CommandAction.Power power:
                _runner.Power(command.Name, power.Action);
                break;
            case CommandAction.RunScenario run:
                if (run.Scenario.TextToCopy is { } ready) Copy(ready);
                if (!run.Scenario.IsText) _runner.RunScenario(run.Scenario);
                break;
        }
    }

    private void Copy(string text, bool secret = false)
    {
        if (!_isolated && !_clipboard.Write(text, secret)) AppFiles.Log("Copie impossible : une autre application bloque le presse-papiers.");
    }

    private void Explore()
    {
        if (_session.Completion is { } folder)
        {
            Type(folder);
            return;
        }
        _session.Enter();
        FollowSession();
    }

    /// <summary>Aligne le champ de saisie sur la session, puis redessine.</summary>
    private void FollowSession()
    {
        if (_session.Query.Length == 0) _editor.Clear();
        MeasureStorage();
        StartMotion();
    }

    private void MenuChoice(uint choice)
    {
        switch (choice)
        {
            case MenuOpen:
                Open();
                break;
            case MenuStartup:
                StartupSetting.Set(!StartupSetting.IsEnabled);
                AppFiles.Log($"Démarrage avec Windows : {(StartupSetting.IsEnabled ? "activé" : "désactivé")}");
                break;
            case MenuScenarios:
                _runner.Edit(AppFiles.ScenariosPath);
                break;
            case MenuSettings:
                _runner.Edit(AppFiles.SettingsPath);
                break;
            case MenuClearClipboard:
                if (ActionRunner.Ask("Effacer tout l'historique du presse-papiers ?")) _history.Clear();
                break;
            case MenuQuit:
                PInvoke.PostQuitMessage(0);
                break;
        }
    }

    private void TrayClick(uint mouse)
    {
        if (mouse == PInvoke.WM_LBUTTONUP) Open();
        else if (mouse == TrayIcon.TipClicked) OpenFinished();
        else if (mouse == PInvoke.WM_RBUTTONUP)
            _tray.ShowMenu(
            [
                new(MenuOpen, $"Ouvrir\t{_settings.Hotkey.Label}", Default: true, Enabled: !_asleep),
                MenuEntry.Separator,
                new(MenuScenarios, "Modifier les scénarios"),
                new(MenuSettings, "Modifier les réglages"),
                new(MenuStartup, "Démarrer avec Windows", Checked: StartupSetting.IsEnabled),
                new(MenuClearClipboard, "Effacer l'historique du presse-papiers", Enabled: _history.Items.Count > 0),
                MenuEntry.Separator,
                new(MenuVersion, $"Version {AppVersion.Label}", Enabled: false),
                new(MenuQuit, "Quitter")
            ]);
    }

    private void Click(SceneHit hit)
    {
        switch (hit.Kind)
        {
            case HitKind.Launch:
                Launch();
                return;
            case HitKind.Explore:
                Explore();
                return;
            case HitKind.Back:
                PressEscape();
                return;
            case HitKind.Row:
                if (_session.SelectRow(hit.Index))
                {
                    Launch();
                    return;
                }
                break;
            case HitKind.Planet:
                var planet = _scene.Planets[hit.Index];
                var horizon = _session.Mode == SceneMode.Horizon;
                var again = planet == _session.SelectedPlanet;
                _editor.Clear();
                _session.Type("");
                _session.Select(planet);
                if (horizon || again) _session.Enter();
                MeasureStorage();
                break;
            default:
                return;
        }
        StartMotion();
    }

    private void KeyDown(VIRTUAL_KEY key)
    {
        var typing = _session.Query.Length > 0;
        switch (key)
        {
            case VIRTUAL_KEY.VK_ESCAPE:
                PressEscape();
                break;
            case VIRTUAL_KEY.VK_RETURN:
                Launch(_control, _shift);
                break;
            case VIRTUAL_KEY.VK_CONTROL:
                if (!_control) StartMotion(); // les numéros des lignes apparaissent
                _control = true;
                break;
            case VIRTUAL_KEY.VK_MENU:
                _alt = true;
                StartMotion();
                break;
            case >= VIRTUAL_KEY.VK_1 and <= VIRTUAL_KEY.VK_7 when Numbered:
                LaunchRow(key - VIRTUAL_KEY.VK_1);
                break;
            case >= VIRTUAL_KEY.VK_NUMPAD1 and <= VIRTUAL_KEY.VK_NUMPAD7 when Numbered:
                LaunchRow(key - VIRTUAL_KEY.VK_NUMPAD1);
                break;
            case VIRTUAL_KEY.VK_SHIFT:
                _shift = true;
                break;
            case VIRTUAL_KEY.VK_TAB:
                Explore();
                break;
            case VIRTUAL_KEY.VK_UP or VIRTUAL_KEY.VK_DOWN when Numbered:
                if ((key == VIRTUAL_KEY.VK_UP ? _typed.Previous(_editor.Text) : _typed.Next()) is { } earlier) Type(earlier);
                break;
            case VIRTUAL_KEY.VK_DOWN:
            case VIRTUAL_KEY.VK_RIGHT when !typing:
                _session.Move(1);
                StartMotion();
                break;
            case VIRTUAL_KEY.VK_UP:
            case VIRTUAL_KEY.VK_LEFT when !typing:
                _session.Move(-1);
                StartMotion();
                break;
            case VIRTUAL_KEY.VK_NEXT:
            case VIRTUAL_KEY.VK_PRIOR:
                _session.Page(key == VIRTUAL_KEY.VK_NEXT ? 1 : -1);
                StartMotion();
                break;
            case VIRTUAL_KEY.VK_LEFT:
            case VIRTUAL_KEY.VK_RIGHT:
                if (_editor.Move(key == VIRTUAL_KEY.VK_RIGHT, _control)) StartMotion();
                break;
            case VIRTUAL_KEY.VK_HOME:
                if (_editor.MoveToStart()) StartMotion();
                break;
            case VIRTUAL_KEY.VK_END:
                if (_editor.MoveToEnd()) StartMotion();
                break;
            case VIRTUAL_KEY.VK_DELETE:
                if (_editor.Delete()) QueryChanged();
                break;
            case VIRTUAL_KEY.VK_F3:
                _showMeasures = !_showMeasures;
                StartMotion();
                break;
        }
    }

    /// <summary>Vrai tant que Ctrl est enfoncé seul. AltGr, sur un clavier français, est un Ctrl et un Alt : il doit continuer à écrire @ ou #.</summary>
    private bool Numbered => _control && !_alt;

    /// <summary>Ctrl + un chiffre : valide cette ligne sans la choisir d'abord.</summary>
    private void LaunchRow(int row)
    {
        if (_session.Mode != SceneMode.Horizon || row >= _session.Rows.Count) return;
        _session.SelectRow(row);
        Launch();
    }

    /// <summary>Ctrl + C : copie le chemin, l'adresse ou le texte de la ligne choisie, puis ferme.</summary>
    private void CopyRow()
    {
        if (_session.Mode != SceneMode.Horizon || _session.AnswerUse == ItemUse.Try) return;
        var text = _session.Answer ?? (_session.IsInside ? _session.SelectedItem?.Full ?? _session.SelectedItem?.Value : _session.Rows.Count > 0 && _session.Selected is { } selected ? _catalog.TextOf(selected) : null);
        if (string.IsNullOrEmpty(text)) return;
        Copy(text, _session.AnswerUse == ItemUse.CopySecret);
        Close();
    }

    private void Character(char c)
    {
        const char controlC = '\x03';
        if (c == controlC)
        {
            CopyRow();
            return;
        }
        const char backspace = '\b', controlBackspace = '\x7F', controlV = '\x16';
        var changed = c switch
        {
            backspace => _editor.Backspace(),
            controlBackspace => _editor.DeleteWord(),
            controlV => !_isolated && _editor.Paste(_clipboard.Read() ?? ""),
            _ => _editor.Append(c)
        };
        if (changed) QueryChanged();
    }

    /// <summary>Un cran de molette déplace la sélection d'une ligne. Une molette fine envoie des fractions de cran.</summary>
    private void Wheel(int delta)
    {
        const int notch = 120; // WHEEL_DELTA
        if (Math.Sign(delta) != Math.Sign(_wheel)) _wheel = 0;
        _wheel += delta;
        var steps = _wheel / notch;
        if (steps == 0) return;
        _wheel -= steps * notch;
        _session.Move(-steps);
        StartMotion();
    }

    private void ShellEvent(uint code, nint window)
    {
        // Les autres signaux, comme un titre qui change, n'annoncent jamais un jeu.
        var created = code == PInvoke.HSHELL_WINDOWCREATED;
        var activated = code == PInvoke.HSHELL_WINDOWACTIVATED;
        var destroyed = code == PInvoke.HSHELL_WINDOWDESTROYED;
        if (window == (nint)_window.Value) return;
        if (created || activated || destroyed && (_asleep || !_hotkeyActive)) CheckGames();
    }

    private SceneHit HitUnderMouse() =>
        SceneLayout.HitTest(_mouseX, _mouseY, _pixelWidth / _scale, _pixelHeight / _scale, _session, _scene);

    /// <summary>Éclaire ce qui se trouve sous la souris. Ne redessine que si la cible change.</summary>
    private void Hover()
    {
        var hit = HitUnderMouse();
        PInvoke.SetCursor(PInvoke.LoadCursor(default, hit.Kind == HitKind.None ? PInvoke.IDC_ARROW : PInvoke.IDC_HAND));
        if (hit == _scene.Hovered) return;
        _scene.Hovered = hit;
        var track = new TRACKMOUSEEVENT { cbSize = (uint)sizeof(TRACKMOUSEEVENT), dwFlags = TRACKMOUSEEVENT_FLAGS.TME_LEAVE, hwndTrack = _window };
        PInvoke.TrackMouseEvent(&track);
        StartMotion();
    }

    /// <summary>Traite un message. Retourne faux s'il faut laisser Windows faire.</summary>
    private bool Handle(uint message, nuint wParam, nint lParam)
    {
        if (message == _shellMessage)
        {
            ShellEvent((uint)wParam & 0x7FFF, lParam);
            return true;
        }
        if (message == _taskbarMessage)
        {
            // L'explorateur Windows a redémarré : l'icône est à remettre. L'écoute des fenêtres aussi, par prudence : la veille en jeu en dépend.
            if (_isolated) return true;
            PInvoke.DeregisterShellHookWindow(_window);
            AppFiles.Log(PInvoke.RegisterShellHookWindow(_window) ? "Barre des tâches relancée : icône et écoute remises." : "Barre des tâches relancée : écoute des fenêtres refusée.");
            ShowTray();
            CheckGames();
            return true;
        }
        switch (message)
        {
            case PInvoke.WM_CLIPBOARDUPDATE:
                if (!_asleep && _clipboard.Read(_history.MaxLength) is { } copied) _history.Add(copied);
                return true;
            case AppsReadyMessage:
                // Lecture coupée par un jeu : elle est à refaire dès la prochaine ouverture.
                (_readingApps, _appsRead) = (false, _reading.IsCancellationRequested ? 0 : Stopwatch.GetTimestamp());
                _apps = _freshApps ?? _apps;
                _files = _settings.Files ? _freshFiles ?? _files : SearchList.Empty;
                _recent = _settings.Files ? _freshRecent ?? _recent : SearchList.Empty;
                (_freshApps, _freshFiles, _freshRecent) = (null, null, null);
                _engine.SetApps(_apps);
                _engine.SetFiles(_files);
                _engine.SetRecent(_recent);
                // Quelques lettres ont pu être tapées pendant la lecture : leurs résultats se complètent.
                if (_session.Refresh()) StartMotion();
                return true;
            case BuildReadyMessage when !IsOpen:
                TellBuild();
                return true;
            case StorageReadyMessage or BuildReadyMessage:
                if (_session.Refresh()) StartMotion();
                return true;
            case TrayMessage:
                TrayClick((uint)lParam & 0xFFFF);
                return true;
            case PInvoke.WM_COMMAND:
                MenuChoice((uint)wParam & 0xFFFF);
                return true;
            case PInvoke.WM_HOTKEY:
                if (IsOpen) Close();
                else Open();
                return true;
            case OpenMessage: // l'exécutable vient d'être relancé
                Open();
                return true;
            case QuitMessage:
                PInvoke.PostQuitMessage(0);
                return true;
            case PInvoke.WM_CLOSE: // Alt + F4 ferme la scène, pas le lanceur
                Close();
                return true;
            case PInvoke.WM_ACTIVATE when (wParam & 0xFFFF) == 0:
            case PInvoke.WM_DISPLAYCHANGE:
                Close();
                return false;
            case PInvoke.WM_SETTINGCHANGE:
                // Relu à la prochaine ouverture, pas ici : rien ne doit travailler pendant un jeu.
                if (lParam != 0 && new string((char*)lParam) == "Environment") _environmentStale = true;
                return false;
            case PInvoke.WM_DPICHANGED: // taille et échelle sont déjà choisies à l'ouverture
                return true;
            case PInvoke.WM_SYSCHAR:
            case PInvoke.WM_SYSCOMMAND when (wParam & 0xFFF0) == PInvoke.SC_KEYMENU:
                // Relâcher Alt après Alt + Espace ouvrirait un menu invisible qui avalerait la première lettre tapée.
                return true;
        }
        if (!IsOpen) return false;
        switch (message)
        {
            case PInvoke.WM_KEYDOWN when (VIRTUAL_KEY)wParam == VIRTUAL_KEY.VK_RETURN && (lParam & 1 << 30) != 0:
                // Entrée gardée enfoncée : ce qui vient de s'ouvrir ne doit pas être validé dans la foulée.
                return true;
            case PInvoke.WM_KEYDOWN:
                KeyDown((VIRTUAL_KEY)wParam);
                return true;
            case PInvoke.WM_SYSKEYDOWN when (VIRTUAL_KEY)wParam == VIRTUAL_KEY.VK_MENU:
                _alt = true;
                return false;
            case PInvoke.WM_KEYUP:
            case PInvoke.WM_SYSKEYUP: // AltGr, sur un clavier français, est un Ctrl et un Alt : le Ctrl peut être relâché sous cette forme
                // Suivies par les messages de notre fenêtre : l'état du clavier n'est jamais demandé à Windows.
                if ((VIRTUAL_KEY)wParam == VIRTUAL_KEY.VK_CONTROL)
                {
                    _control = false;
                    StartMotion();
                }
                if ((VIRTUAL_KEY)wParam == VIRTUAL_KEY.VK_MENU) _alt = false;
                if ((VIRTUAL_KEY)wParam == VIRTUAL_KEY.VK_SHIFT) _shift = false;
                return true;
            case PInvoke.WM_CHAR:
                Character((char)wParam);
                return true;
            case PInvoke.WM_MOUSEMOVE:
            case PInvoke.WM_LBUTTONDOWN:
                _mouseX = (short)(lParam & 0xFFFF) / _scale;
                _mouseY = (short)(lParam >> 16 & 0xFFFF) / _scale;
                Hover();
                if (message == PInvoke.WM_LBUTTONDOWN) Click(HitUnderMouse());
                return true;
            case PInvoke.WM_MOUSEWHEEL:
                Wheel((short)(wParam >> 16 & 0xFFFF));
                return true;
            case PInvoke.WM_MOUSELEAVE: // souris partie sur un autre écran
                _mouseX = _mouseY = -1;
                Hover();
                return true;
            default:
                return false;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WindowProcedure(HWND window, uint message, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            if (s_current is { } current && current._window == window && current.Handle(message, wParam.Value, lParam.Value)) return default;
        }
        catch (Exception e)
        {
            // Une exception ne doit pas traverser Windows : elle tuerait le lanceur sans explication.
            AppFiles.Log($"Erreur : {e}");
            s_current?.Close();
        }
        return PInvoke.DefWindowProc(window, message, wParam, lParam);
    }
}
