namespace BlackOrbital.Core;

/// <summary>Remplit le bloc de constantes du shader, dans l'ordre exact du cbuffer de Scene.hlsl.</summary>
public static class SceneConstants
{
    public const int FloatCount = 156;
    private const int BodyStart = 28, Slots = 8;

    /// <param name="target">Au moins <see cref="FloatCount"/> valeurs.</param>
    /// <param name="scene">Scène à dessiner.</param>
    /// <param name="pixelWidth">Largeur en pixels réels.</param>
    /// <param name="pixelHeight">Hauteur en pixels réels.</param>
    /// <param name="pixelScale">Pixels réels par pixel logique, par exemple 1,25.</param>
    public static void Write(Span<float> target, SceneAnimator scene, float pixelWidth, float pixelHeight, float pixelScale)
    {
        target = target[..FloatCount];
        target.Clear();
        (target[0], target[1], target[2], target[3]) = (pixelWidth, pixelHeight, scene.Center.X, scene.Center.Y);
        (target[4], target[5], target[6], target[7]) = (scene.Scale, pixelScale, scene.Light, scene.Rotation);
        (target[8], target[9], target[10], target[11]) = (SceneAnimator.FieldOfView, scene.Dive, scene.FocusX, scene.Stretch);
        Vector(target[12..], SceneAnimator.Eye);
        Vector(target[16..], SceneAnimator.Forward);
        Vector(target[20..], SceneAnimator.Up);
        Color(target[24..], scene.Accent);

        for (var i = 0; i < Math.Min(Slots, scene.Bodies.Count); i++)
        {
            var body = scene.Bodies[i];
            var position = target[(BodyStart + i * 4)..];
            (position[0], position[1], position[2], position[3]) = (body.X, body.Y, body.Radius, body.Depth);
            Color(target[(BodyStart + (Slots + i) * 4)..], body.Color);
            Color(target[(BodyStart + (Slots * 2 + i) * 4)..], body.Second);
            target[BodyStart + (Slots * 2 + i) * 4 + 3] = body.Hover;
            var state = target[(BodyStart + (Slots * 3 + i) * 4)..];
            (state[0], state[1], state[2], state[3]) = (body.Hot, body.Dim, body.Glow, body.Index);
        }
    }

    private static void Vector(Span<float> target, (double X, double Y, double Z) value) =>
        (target[0], target[1], target[2]) = ((float)value.X, (float)value.Y, (float)value.Z);

    private static void Color(Span<float> target, Rgb value) => (target[0], target[1], target[2]) = (value.R, value.G, value.B);
}
