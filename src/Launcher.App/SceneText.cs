using BlackOrbital.Core;

namespace BlackOrbital.App;

/// <summary>Pose tous les textes et boutons par-dessus la scène, aux emplacements donnés par <see cref="SceneLayout"/>.</summary>
internal static class SceneText
{
    private static readonly Rgb White = new(1, 1, 1), Black = new(0, 0, 0);
    private static readonly Rgb Soft = Rgb.Parse("#B4B4B4"), Hint = Rgb.Parse("#C4C4C4"), Label = Rgb.Parse("#D0D0D0");
    private static readonly Rgb Idle = Rgb.Parse("#A6A6A6"), Border = Rgb.Parse("#5C5C5C");

    private const float RowRise = 14;

    /// <param name="caret">Place du curseur dans la saisie.</param>
    /// <param name="numbered">Vrai pour montrer le numéro de chaque ligne, tant que Ctrl est enfoncé.</param>
    public static void Draw(TextPainter painter, LauncherSession session, SceneAnimator scene, float width, float height, int caret, bool numbered, string? notice)
    {
        DrawLabels(painter, session, scene);
        DrawSearch(painter, session, scene, width, height, caret);
        DrawOrbit(painter, session, scene, width, height);
        DrawHorizon(painter, session, scene, width, height, numbered);
        if (notice is not null)
            painter.Write(notice, TextStyle.Regular, 13, new(16, height - 28, width - 32, 18), TextAlign.Left, Soft, 1);
    }

    private static void DrawLabels(TextPainter painter, LauncherSession session, SceneAnimator scene)
    {
        var opacity = Math.Clamp(1 - scene.Dive * 3, 0, 1);
        foreach (var body in scene.Bodies)
        {
            if (body.Index == SceneAnimator.CoreIndex || scene.Planets[body.Index] == session.SelectedPlanet) continue;
            var top = body.LabelBelow ? body.Y + body.Radius + 5 : body.Y - body.Radius - 24;
            painter.Write(scene.Planets[body.Index].Key, TextStyle.Regular, 14, new(body.X - 80, top, 160, 19), TextAlign.Center,
                Mix(Label, White, body.Hover), opacity);
        }
    }

    private static void DrawSearch(TextPainter painter, LauncherSession session, SceneAnimator scene, float width, float height, int place)
    {
        var area = SceneLayout.Search(width, height, scene.Dive);
        var size = SceneLayout.SearchSize(width);
        var text = session.Query;
        const string placeholder = "Que veux-tu faire ?";
        float caret;
        if (text.Length == 0)
        {
            painter.Write(placeholder, TextStyle.Search, size, area, TextAlign.Center, Hint, 1);
            caret = area.X + (area.Width - painter.Measure(placeholder, TextStyle.Search, size)) / 2 - 6;
        }
        else
        {
            // Au-delà de la largeur du champ, la fin du texte reste visible, ou l'endroit où l'on écrit.
            var length = painter.Measure(text, TextStyle.Search, size);
            var before = place >= text.Length ? length : painter.Measure(text[..place], TextStyle.Search, size);
            var x = length <= area.Width ? area.X + (area.Width - length) / 2
                : Math.Min(area.X, Math.Max(area.Right - length, area.X + area.Width * .2f - before));
            painter.Clip(new(area.X, area.Y - 8, area.Width, area.Height + 16));
            painter.Write(text, TextStyle.Search, size, new(x, area.Y, length, area.Height), TextAlign.Left, White, 1);
            painter.Unclip();
            caret = x + before + (place >= text.Length ? 3 : -1);
        }
        // Le curseur ne clignote pas : un clignotement obligerait à redessiner sans fin.
        painter.Fill(new(caret, area.Y + area.Height * .14f, 2, area.Height * .72f), White, 1);
    }

    private static void DrawOrbit(TextPainter painter, LauncherSession session, SceneAnimator scene, float width, float height)
    {
        var opacity = scene.OrbitTextOpacity;
        if (opacity <= 0 || session.Selected is not { } selected) return;
        painter.Write(selected.Name, TextStyle.Title, SceneLayout.TitleSize(width), SceneLayout.Title(width, height), TextAlign.Center, White, opacity);
        painter.Write(selected.Description, TextStyle.Regular, SceneLayout.DescriptionSize, SceneLayout.Description(width, height),
            TextAlign.Center, Soft, opacity);
        var launch = SceneLayout.Launch(width, height);
        painter.FillPill(launch, Mix(scene.Accent, White, .3f * scene.HoverHeat(HitKind.Launch)), opacity);
        painter.Write(selected.Verb, TextStyle.Bold, 17, launch, TextAlign.Center, Black, opacity);
        var explore = SceneLayout.Explore(width, height);
        painter.FillPill(explore, Black, opacity);
        painter.StrokePill(explore, Mix(Border, White, scene.HoverHeat(HitKind.Explore)), opacity);
        painter.Write("Explorer", TextStyle.Medium, 17, explore, TextAlign.Center, White, opacity);
    }

    private static void DrawHorizon(TextPainter painter, LauncherSession session, SceneAnimator scene, float width, float height, bool numbered)
    {
        var opacity = scene.HorizonTextOpacity;
        if (opacity <= 0) return;
        painter.Write("Revenir en orbite", TextStyle.Regular, 16, SceneLayout.Back(width, height), TextAlign.Center,
            Mix(Soft, White, scene.HoverHeat(HitKind.Back)), opacity);
        // Pendant le retour en orbite, les résultats sont déjà vides : il ne reste rien d'autre à écrire.
        if (session.Mode != SceneMode.Horizon) return;

        var pane = SceneLayout.Pane(width, height);
        if (session.Calculation is { } value)
        {
            var size = SceneLayout.ResultSize(width);
            painter.Write(Calculator.Format(value), TextStyle.Title, size, new(20, pane.Y, width - 40, size * 1.15f), TextAlign.Center, White, opacity);
            painter.Write(session.Continued is { } whole ? $"{whole}  ·  Entrée pour copier" : "Entrée pour copier le résultat", TextStyle.Regular, 17, new(20, pane.Y + size * 1.15f + 12, width - 40, 24), TextAlign.Center, Soft, opacity);
        }
        else if (session.Rows.Count > 0)
        {
            // Les lignes montent de quelques pixels en apparaissant, puis ne bougent plus.
            var rise = RowRise * (1 - opacity) * (1 - opacity);
            for (var i = 0; i < session.Rows.Count; i++)
            {
                var row = SceneLayout.Row(width, height, scene, i).Down(rise);
                DrawRow(painter, session.Rows[i], row, scene.RowHeat(i), scene.HoverHeat(HitKind.Row, i), opacity);
                if (numbered) painter.Write($"{i + 1}", TextStyle.Bold, 15, new(row.X - 44, row.Y, 28, row.Height), TextAlign.Right, White, opacity);
            }
            var last = SceneLayout.Row(width, height, scene, session.Rows.Count - 1);
            if (session.Qr is { } qr) DrawQr(painter, qr, last.Down(rise), SceneLayout.Back(width, height).Y, opacity);
            else if (session.Whole is { } whole)
                DrawWhole(painter, whole, last.Down(session.Position is null ? rise : rise + 20), SceneLayout.Back(width, height).Y, opacity);
            if (session.Position is { } position && last.Bottom + 28 <= height)
                painter.Write(position, TextStyle.Regular, 14, new(pane.X, last.Bottom + 8, pane.Width, 20), TextAlign.Right, Soft, opacity);
        }
        else if (session.Query.Trim().Length == 0 && session.Selected is { } inside)
        {
            var size = SceneLayout.InsideTitleSize(width);
            painter.Write(inside.Name, TextStyle.Title, size, new(pane.X, pane.Y, pane.Width, size * 1.2f), TextAlign.Left, White, opacity);
            painter.Write(inside.Description, TextStyle.Regular, 16, new(pane.X, pane.Y + size * 1.2f + 6, pane.Width, 22), TextAlign.Left, Soft, opacity);
            var y = pane.Y + size * 1.2f + 44;
            foreach (var detail in inside.Details ?? [])
            {
                if (y + 28 > pane.Bottom) break;
                painter.Write(detail, TextStyle.Medium, 18, new(pane.X, y, pane.Width, 26), TextAlign.Left, White, opacity);
                y += 32;
            }
        }
        else
        {
            painter.Write("Rien à ce nom. Tape ? pour voir tout ce qui marche.", TextStyle.Regular, 18, new(pane.X, pane.Y + 12, pane.Width, 26),
                TextAlign.Center, Soft, opacity);
        }
    }

    /// <summary>Un texte trop long pour sa ligne s'affiche en entier dessous : on doit pouvoir tout lire avant de valider.</summary>
    private static void DrawWhole(TextPainter painter, string text, RectF row, float bottom, float opacity)
    {
        const float size = 16.5f; // une taille à part : ce texte est le seul à revenir à la ligne
        if (!text.Contains('\n') && painter.Measure(text, TextStyle.Medium, SceneLayout.RowLarge) <= row.Width - 140) return;
        painter.WriteBlock(text, TextStyle.Regular, size, new(row.X, row.Bottom + 14, row.Width, bottom - row.Bottom - 28), White, opacity);
    }

    /// <summary>Un QR code sous la liste, sur fond blanc : beaucoup de téléphones ne lisent pas l'inverse.</summary>
    private static void DrawQr(TextPainter painter, QrCode code, RectF row, float bottom, float opacity)
    {
        const float most = 420;
        var side = Math.Min(Math.Min(most, row.Width), bottom - row.Bottom - 40);
        if (side > 80) painter.WriteCode(code, new(row.X + (row.Width - side) / 2, row.Bottom + 20, side, side), White, Black, opacity);
    }

    private static void DrawRow(TextPainter painter, SceneRow content, RectF row, float heat, float hover, float opacity)
    {
        const float pillHeight = 38, descriptionHeight = 20;
        var pillWidth = Math.Max(86, painter.Measure(content.Action, TextStyle.Bold, 15) + 32);
        var size = SceneLayout.RowSmall + (SceneLayout.RowLarge - SceneLayout.RowSmall) * heat;
        float nameHeight = size * 1.2f, column = row.Width - (pillWidth + 16) * heat;
        var top = row.Y + (row.Height - nameHeight - (descriptionHeight + 3) * heat) / 2;
        var ink = Mix(Idle, White, Math.Max(heat, hover));
        painter.Write(content.Name, TextStyle.Medium, SceneLayout.RowLarge, new(row.X, top, column, nameHeight), TextAlign.Left, ink, opacity,
            size / SceneLayout.RowLarge, shorten: true);
        if (content.Match.Length > 0 && Math.Max(heat, hover) < .99f)
        {
            // Le même texte, en blanc, visible seulement là où sont les lettres tapées.
            var zoom = size / SceneLayout.RowLarge;
            float from = painter.Measure(content.Name[..content.Match.Start], TextStyle.Medium, SceneLayout.RowLarge) * zoom,
                to = painter.Measure(content.Name[..(content.Match.Start + content.Match.Length)], TextStyle.Medium, SceneLayout.RowLarge) * zoom;
            painter.Clip(new(row.X + from, top - 4, Math.Max(0, Math.Min(to, column) - from), nameHeight + 8));
            painter.Write(content.Name, TextStyle.Medium, SceneLayout.RowLarge, new(row.X, top, column, nameHeight), TextAlign.Left, White, opacity,
                zoom, shorten: true);
            painter.Unclip();
        }
        painter.Write(content.Description, TextStyle.Regular, 15, new(row.X, top + nameHeight + 3, column, descriptionHeight), TextAlign.Left, Soft,
            opacity * heat, shorten: true);
        if (content.Aside.Length > 0 && heat < 1)
        {
            // Le nom garde la place dont il a besoin, le repère prend le reste.
            var used = painter.Measure(content.Name, TextStyle.Medium, SceneLayout.RowLarge) * size / SceneLayout.RowLarge + 24;
            if (row.Width - used > 60)
                painter.Write(content.Aside, TextStyle.Regular, 15, new(row.X + used, top, row.Width - used, nameHeight), TextAlign.Right,
                    Mix(Idle, White, hover), opacity * Math.Max(0, 1 - heat * 2), shorten: true);
        }
        if (content.Share > 0)
            painter.Fill(new(row.X, row.Bottom - 2, row.Width * Math.Min(content.Share, 1), 2), Rgb.Parse(content.Color), opacity * (.45f + .55f * heat));
        var pill = new RectF(row.Right - pillWidth, row.Y + (row.Height - pillHeight) / 2, pillWidth, pillHeight);
        painter.FillPill(pill, Mix(Rgb.Parse(content.Color), White, .3f * hover), opacity * heat);
        painter.Write(content.Action, TextStyle.Bold, 15, pill, TextAlign.Center, Black, opacity * heat);
    }

    private static Rgb Mix(Rgb a, Rgb b, float t) => new(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
}
