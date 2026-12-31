namespace BlackOrbital.Core;

/// <summary>
/// Fait vivre la scène : orbite, plongée, horizon. Il lit <see cref="LauncherSession"/> et calcule où dessiner, sans rien dessiner.
/// Portage direct de la logique du prototype.
/// </summary>
public sealed class SceneAnimator(LauncherSession session, UsageTracker usage)
{
    public const int MaxPlanets = 7;
    public const int CoreIndex = 7;
    public const float FieldOfView = 1.9f;

    private const double TimeConstantMs = 150;
    // L'ancien texte s'efface d'abord, le nouveau attend que la planète ait bougé : les deux ne se lisent jamais l'un sur l'autre.
    private const double TextOutMs = 90, TextInMs = 140, TextWaits = .35;
    private const double StillGap = 0.0015;
    private const double SelectedSize = 0.9;
    private const double ArrivalTurn = 1.4, ArrivalSize = 0.72;

    /// <summary>Position de la caméra, puis ses axes avant et haut.</summary>
    public static readonly (double X, double Y, double Z) Eye = (0, 2.1, 8.5), Forward, Up;

    static SceneAnimator()
    {
        var length = Math.Sqrt(2.2 * 2.2 + 8.5 * 8.5);
        Forward = (0, -2.2 / length, -8.5 / length);
        Up = (0, 8.5 / length, -2.2 / length);
    }

    private readonly LauncherCommand[] _planets = session.Planets.Take(MaxPlanets).ToArray();
    private readonly PlanetState[] _states = new PlanetState[MaxPlanets];
    private readonly double[] _rows = new double[SceneLayout.MaxRows];
    private readonly List<SceneBody> _bodies = new(MaxPlanets + 1);
    private readonly double[] _accent = new double[3];
    private double _rotation = -ArrivalTurn, _light, _dive, _focusX = double.NaN, _orbitText = 1, _horizonText;
    private readonly double[] _rowHover = new double[SceneLayout.MaxRows];
    private readonly double[] _buttons = new double[3];
    private double _gap, _tint;
    private Rgb _tintColor;

    private struct PlanetState
    {
        public double Size, Dim, Hot, Slot, Hover;
    }

    public IReadOnlyList<LauncherCommand> Planets => _planets;

    /// <summary>Astres triés du plus lointain au plus proche, dans l'ordre attendu par le shader.</summary>
    public IReadOnlyList<SceneBody> Bodies => _bodies;

    /// <summary>0 : orbite. 1 : horizon. Entre les deux : plongée.</summary>
    public float Dive => (float)_dive;
    public float Light => (float)_light;
    public float Rotation => (float)_rotation;
    public float FocusX => (float)_focusX;
    public float OrbitTextOpacity => (float)_orbitText;
    public float HorizonTextOpacity => (float)_horizonText;
    public Rgb Accent => new((float)_accent[0], (float)_accent[1], (float)_accent[2]);
    public (float X, float Y) Center { get; private set; }
    public float Scale { get; private set; }

    /// <summary>Largeur de l'anneau par rapport à un cercle : un écran large a de la place sur les côtés.</summary>
    public float Stretch { get; private set; } = 1;

    /// <summary>Ce qui se trouve sous la souris. L'éclairage suit en douceur au prochain <see cref="Advance"/>.</summary>
    public SceneHit Hovered { get; set; }

    /// <summary>De 0 à 1, à quel point un élément réagit à la souris.</summary>
    public float HoverHeat(HitKind kind, int index = 0) => (float)(kind switch
    {
        HitKind.Planet => _states[index].Hover,
        HitKind.Row => _rowHover[index],
        HitKind.Launch or HitKind.Explore or HitKind.Back => _buttons[ButtonIndex(kind)],
        _ => 0
    });

    /// <summary>De 0 (ligne normale) à 1 (ligne choisie).</summary>
    public float RowHeat(int row) => (float)_rows[row];

    /// <summary>Repart d'une scène noire. Les planètes finissent leur tour en arrivant. À appeler à chaque ouverture.</summary>
    public void Restart()
    {
        _light = _dive = _horizonText = _tint = 0;
        _orbitText = 1;
        _focusX = double.NaN;
        Array.Clear(_rows);
        Array.Clear(_rowHover);
        Array.Clear(_buttons);
        Hovered = default;
        var selected = SelectedIndex();
        _rotation = -selected * Math.Tau / Math.Max(1, _planets.Length) - ArrivalTurn;
        SetAccent(selected);
        for (var i = 0; i < _planets.Length; i++)
        {
            var on = i == selected;
            _states[i] = new() { Size = (on ? SelectedSize : OrbitSize(i)) * ArrivalSize, Dim = 1, Hot = on ? 1 : 0, Slot = SlotOf(i, selected) };
        }
    }

    /// <summary>Reprend là où en était une autre scène, quand les planètes viennent d'être relues : rien ne saute à l'écran.</summary>
    public void Resume(SceneAnimator before)
    {
        if (before._planets.Length != _planets.Length)
        {
            Restart();
            return;
        }
        (_rotation, _light, _dive, _focusX, _orbitText, _horizonText) =
            (before._rotation, before._light, before._dive, before._focusX, before._orbitText, before._horizonText);
        before._states.CopyTo(_states, 0);
        before._rows.CopyTo(_rows, 0);
        before._accent.CopyTo(_accent, 0);
        Hovered = before.Hovered;
    }

    /// <summary>Avance la scène. Retourne faux quand plus rien ne bouge : il ne faut alors plus rien dessiner.</summary>
    /// <param name="width">Largeur en pixels logiques.</param>
    /// <param name="height">Hauteur en pixels logiques.</param>
    /// <param name="elapsedMs">Temps depuis l'image précédente.</param>
    /// <param name="reducedMotion">Vrai si Windows demande de couper les animations : tout arrive tout de suite.</param>
    public bool Advance(float width, float height, double elapsedMs, bool reducedMotion)
    {
        _bodies.Clear();
        if (width <= 0 || height <= 0) return false;
        elapsedMs = Math.Clamp(elapsedMs, 0, 50);
        var f = reducedMotion ? 1 : 1 - Math.Exp(-elapsedMs / TimeConstantMs);
        double textOut = reducedMotion ? 1 : elapsedMs / TextOutMs, textIn = reducedMotion ? 1 : elapsedMs / TextInMs;
        _gap = 0;

        double w = width, h = height;
        var horizon = session.Mode == SceneMode.Horizon;
        var selected = SelectedIndex();
        var count = Math.Max(1, _planets.Length);

        var turn = Wrap(-selected * Math.Tau / count - _rotation);
        _rotation += turn * f;
        _gap = Math.Max(_gap, Math.Abs(turn) * (1 - f));
        Ease(ref _dive, horizon ? 1 : 0, f);
        Ease(ref _light, 1, f);
        if (horizon) Ramp(ref _orbitText, 0, textOut);
        else if (_dive < 1 - TextWaits) Ramp(ref _orbitText, 1, textIn);
        if (!horizon) Ramp(ref _horizonText, 0, textOut);
        else if (_dive > TextWaits) Ramp(ref _horizonText, 1, textIn);

        if (session.Tint is { } tint) _tintColor = tint;
        Ease(ref _tint, session.Tint is null ? 0 : 1, f);
        var target = session.Tint ?? AccentOf(selected);
        Ease(ref _accent[0], target.R, f);
        Ease(ref _accent[1], target.G, f);
        Ease(ref _accent[2], target.B, f);

        if (double.IsNaN(_focusX)) _focusX = w / 2;
        var length = session.Query.Length;
        Ease(ref _focusX, w / 2 + Math.Min(length * Math.Min(13, w * .02), w * .3), f, 60);

        for (var i = 0; i < _rows.Length; i++) Ease(ref _rows[i], i == session.SelectedRow ? 1 : 0, f);
        for (var i = 0; i < _rowHover.Length; i++) Ease(ref _rowHover[i], Hovered == new SceneHit(HitKind.Row, i) ? 1 : 0, f);
        for (var i = 0; i < _buttons.Length; i++) Ease(ref _buttons[i], ButtonIndex(Hovered.Kind) == i ? 1 : 0, f);

        Place(w, h, selected, f);
        return _gap > StillGap;
    }

    private void Place(double w, double h, int selected, double f)
    {
        var m = _dive;
        double horizonY = SceneLayout.HorizonY((float)h), bigRadius = Math.Max(w * 1.05, 560);
        var scale = Math.Min(w * .56, h * .54);
        double centerX = w / 2, centerY = h * (w < 600 ? .43 : .385);
        Center = ((float)centerX, (float)centerY);
        Scale = (float)scale;
        var stretch = Math.Clamp(w / (h * 1.3), 1, 1.35);
        Stretch = (float)stretch;
        var moon = Math.Max(9, Math.Min(w * .013, 16));

        for (var i = 0; i < _planets.Length; i++)
        {
            var on = i == selected;
            ref var state = ref _states[i];
            Ease(ref state.Size, on ? SelectedSize : OrbitSize(i), f);
            Ease(ref state.Dim, IsListed(i) ? 1 : .18, f);
            Ease(ref state.Hot, on ? 1 : 0, f);
            Ease(ref state.Slot, SlotOf(i, selected), f);
            Ease(ref state.Hover, Hovered == new SceneHit(HitKind.Planet, i) ? 1 : 0, f);

            var angle = Spread(i * Math.Tau / _planets.Length + _rotation);
            var orbit = Project(3 * stretch * Math.Sin(angle), 0, 3 * Math.Cos(angle), state.Size * (1 + .07 * state.Hover * (1 - state.Hot)), scale, centerX, centerY);
            var slotX = state.Slot * w;
            var moonY = horizonY + bigRadius - Math.Sqrt(Math.Max(0, bigRadius * bigRadius - slotX * slotX)) - moon * .45;
            var landedRadius = moon * Math.Pow(bigRadius / moon, state.Hot);
            var landedX = Mix(centerX + slotX, centerX, state.Hot);
            var landedTop = Mix(moonY - moon, horizonY, state.Hot);

            var radius = Math.Exp(Mix(Math.Log(orbit.Radius), Math.Log(landedRadius), m));
            var top = Mix(orbit.Y - orbit.Radius, landedTop, m);
            var glow = Math.Clamp((radius / orbit.Radius - 1.4) / 2.6, 0, 1) * m * state.Hot;
            var order = m < .25 ? -orbit.Depth : on ? 99 : -state.Hot;
            // En pleine plongée, la planète qu'on quitte s'assombrit : le texte arrive par-dessus.
            var leaving = on ? 1 : 1 - .85 * state.Hot * 4 * m * (1 - m);
            _bodies.Add(new(i, (float)Mix(orbit.X, landedX, m), (float)(top + radius), (float)radius, (float)(orbit.Depth - state.Size),
                (float)state.Hot, (float)(state.Dim * leaving), (float)glow, Tinted(Rgb.Parse(_planets[i].Color), 1, state.Hot), Tinted(Rgb.Parse(_planets[i].Glow), .55f, state.Hot),
                Math.Cos(angle) > 0, (float)state.Hover, order));
        }

        var core = Project(0, 0, 0, .78, scale, centerX, centerY);
        _bodies.Add(new(CoreIndex, (float)core.X, (float)core.Y, (float)(core.Radius * (1 - m)), (float)core.Depth, 0, -1, 0,
            default, default, false, 0, m < .25 ? -core.Depth : -98));
        _bodies.Sort(static (a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : a.Index.CompareTo(b.Index));
    }

    /// <summary>Mêle la couleur tapée à celle de l'horizon, sans toucher aux lunes.</summary>
    private Rgb Tinted(Rgb own, float strength, double hot)
    {
        var part = (float)(_tint * hot);
        return new(own.R + (_tintColor.R * strength - own.R) * part, own.G + (_tintColor.G * strength - own.G) * part, own.B + (_tintColor.B * strength - own.B) * part);
    }

    private static (double X, double Y, double Radius, double Depth) Project(
        double x, double y, double z, double size, double scale, double centerX, double centerY)
    {
        double dy = y - Eye.Y, dz = z - Eye.Z, depth = dy * Forward.Y + dz * Forward.Z;
        var zoom = scale * FieldOfView / depth;
        return (centerX + zoom * x, centerY - zoom * (dy * Up.Y + dz * Up.Z), zoom * size, depth);
    }

    private int SelectedIndex()
    {
        for (var i = 0; i < _planets.Length; i++) if (_planets[i] == session.SelectedPlanet) return i;
        return 0;
    }

    private bool IsListed(int planet)
    {
        if (session.Results.Count == 0) return true;
        foreach (var result in session.Results) if (result.Command == _planets[planet]) return true;
        return false;
    }

    private static int ButtonIndex(HitKind kind) => kind switch { HitKind.Launch => 0, HitKind.Explore => 1, HitKind.Back => 2, _ => -1 };

    private double OrbitSize(int planet) => usage.PlanetSize(_planets[planet].Id);

    private double SlotOf(int planet, int selected)
    {
        var count = _planets.Length;
        var around = (planet - selected + count) % count;
        var side = around <= count / 2.0 ? around : around - count;
        return Math.Sign(side) * (.13 + .108 * Math.Abs(side));
    }

    private Rgb AccentOf(int planet) => _planets.Length == 0 ? new(1, 1, 1) : Rgb.Parse(_planets[planet].Color);

    private void SetAccent(int planet)
    {
        var color = AccentOf(planet);
        (_accent[0], _accent[1], _accent[2]) = (color.R, color.G, color.B);
    }

    private void Ease(ref double value, double goal, double f, double unit = 1)
    {
        value += (goal - value) * f;
        _gap = Math.Max(_gap, Math.Abs(goal - value) / unit);
    }

    private void Ramp(ref double value, double goal, double step)
    {
        value = goal > value ? Math.Min(goal, value + step) : Math.Max(goal, value - step);
        _gap = Math.Max(_gap, Math.Abs(goal - value));
    }

    private static double Mix(double a, double b, double t) => a + (b - a) * t;

    /// <summary>
    /// Écarte les planètes sur les côtés, où la perspective les tasse : à intervalles égaux, les voisines se touchent. La planète choisie ne
    /// bouge pas, et la rotation reste continue.
    /// </summary>
    private static double Spread(double angle) => angle - .2 * Math.Sin(3 * angle) - .05 * Math.Sin(2 * angle);

    /// <summary>Ramène un angle entre -π et π, pour tourner par le chemin le plus court.</summary>
    private static double Wrap(double angle) => ((angle + Math.PI) % Math.Tau + Math.Tau) % Math.Tau - Math.PI;
}
