namespace BlackOrbital.Core;

public enum HitKind { None, Planet, Launch, Explore, Row, Back }

public readonly record struct SceneHit(HitKind Kind, int Index = -1);

/// <summary>Place les textes et les boutons, et dit ce qui se trouve sous la souris. Mêmes proportions que le prototype.</summary>
public static class SceneLayout
{
    public const int MaxRows = LauncherSession.MaxRows;
    public const float RowSmall = 18, RowLarge = 26, DescriptionSize = 17, ButtonHeight = 48;
    private const float LaunchWidth = 112, ExploreWidth = 120, ButtonGap = 12, RowGap = 2, BackWidth = 190;

    /// <summary>
    /// Agrandissement à ajouter à celui de Windows. Les textes ont une taille fixe jusqu'à 1920 x 1080 ; au-delà, un écran réglé sur 100 % les
    /// rendrait minuscules à côté de la scène, qui le remplit. Tout grandit donc ensemble.
    /// </summary>
    /// <param name="width">Largeur de l'écran, une fois divisée par l'échelle de Windows.</param>
    /// <param name="height">Hauteur, de même.</param>
    public static float Fit(float width, float height) => Math.Clamp(Math.Min(width / 1920, height / 1080), 1, 3);

    public static float HorizonY(float height) => Math.Max(170, Math.Min(height * .305f, 250));
    public static float SearchSize(float width) => Math.Clamp(width * .04f, 30, 50);
    public static float TitleSize(float width) => Math.Clamp(width * .042f, 24, 52);
    public static float InsideTitleSize(float width) => Math.Clamp(width * .03f, 22, 34);
    public static float ResultSize(float width) => Math.Clamp(width * .09f, 48, 104);

    public static RectF Search(float width, float height, float dive)
    {
        var bar = SearchSize(width) * 1.25f;
        float orbit = Math.Max(26, height * .055f), horizon = HorizonY(height) - bar - 34;
        var column = Math.Min(760, width - 40);
        return new((width - column) / 2, orbit + (horizon - orbit) * dive, column, bar);
    }

    public static RectF Launch(float width, float height) =>
        new((width - LaunchWidth - ButtonGap - ExploreWidth) / 2, ButtonsY(height), LaunchWidth, ButtonHeight);

    public static RectF Explore(float width, float height)
    {
        var launch = Launch(width, height);
        return new(launch.Right + ButtonGap, launch.Y, ExploreWidth, ButtonHeight);
    }

    public static RectF Description(float width, float height)
    {
        const float line = DescriptionSize * 1.4f;
        return new(20, ButtonsY(height) - 20 - line, width - 40, line);
    }

    public static RectF Title(float width, float height)
    {
        var line = TitleSize(width) * 1.15f;
        return new(20, Description(width, height).Y - 10 - line, width - 40, line);
    }

    /// <summary>Colonne des résultats, sous l'arc de l'horizon.</summary>
    public static RectF Pane(float width, float height)
    {
        float column = Math.Min(560, width - 40), top = HorizonY(height) + 48;
        return new((width - column) / 2, top, column, Math.Max(0, Back(width, height).Y - top));
    }

    public static RectF Row(float width, float height, SceneAnimator animator, int row)
    {
        var pane = Pane(width, height);
        var y = pane.Y;
        for (var i = 0; i < row; i++) y += RowHeight(animator, i) + RowGap;
        return new(pane.X, y, pane.Width, RowHeight(animator, row));
    }

    public static RectF Back(float width, float height) => new((width - BackWidth) / 2, height - 18 - ButtonHeight, BackWidth, ButtonHeight);

    public static SceneHit HitTest(float x, float y, float width, float height, LauncherSession session, SceneAnimator animator)
    {
        if (session.Mode == SceneMode.Hidden) return default;
        if (session.Mode == SceneMode.Horizon)
        {
            for (var i = 0; i < session.Rows.Count; i++)
                if (Row(width, height, animator, i).Contains(x, y)) return new(HitKind.Row, i);
            if (Back(width, height).Contains(x, y)) return new(HitKind.Back);
        }
        else
        {
            if (Launch(width, height).Contains(x, y)) return new(HitKind.Launch);
            if (Explore(width, height).Contains(x, y)) return new(HitKind.Explore);
        }

        // Du plus proche au plus lointain : la planète de devant gagne.
        for (var i = animator.Bodies.Count - 1; i >= 0; i--)
        {
            var body = animator.Bodies[i];
            if (body.Index == SceneAnimator.CoreIndex) continue;
            if (session.Mode == SceneMode.Horizon && animator.Planets[body.Index] == session.SelectedPlanet) continue;
            float reach = Math.Max(22, body.Radius), dx = x - body.X, dy = y - body.Y;
            if (dx * dx + dy * dy <= reach * reach) return new(HitKind.Planet, body.Index);
        }
        return default;
    }

    private static float RowHeight(SceneAnimator animator, int row) => 48 + 28 * animator.RowHeat(row);

    private static float ButtonsY(float height) => height - Math.Clamp(height * .055f, 28, 46) - ButtonHeight;
}
