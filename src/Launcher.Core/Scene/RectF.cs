namespace BlackOrbital.Core;

/// <summary>Rectangle en pixels logiques, donc avant la mise à l'échelle de l'écran.</summary>
public readonly record struct RectF(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;
    public float Bottom => Y + Height;
    public RectF Down(float distance) => this with { Y = Y + distance };
    public bool Contains(float x, float y) => x >= X && x < Right && y >= Y && y < Bottom;
}
