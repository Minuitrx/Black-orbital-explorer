namespace BlackOrbital.Core;

/// <summary>Une planète prête à dessiner. <see cref="Index"/> vaut <see cref="SceneAnimator.CoreIndex"/> pour l'astre central.</summary>
public readonly record struct SceneBody(
    int Index,
    float X,
    float Y,
    float Radius,
    float Depth,
    float Hot,
    float Dim,
    float Glow,
    Rgb Color,
    Rgb Second,
    bool LabelBelow,
    float Hover,
    double Order);
