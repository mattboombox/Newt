using Microsoft.Xna.Framework;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private void DrawConstructionSprite(int x, int y, int size, float progress, float opacity = 1f)
    {
        if (TryDrawBuildingSprite("construction-site", new(x, y, size, size), opacity)) return;
        var beam = Math.Max(1, size / 8);
        var timber = new Color(174, 126, 65) * opacity;
        var dark = new Color(95, 72, 45) * opacity;
        var bottom = y + size - beam;
        _spriteBatch!.Draw(_pixel!, new Rectangle(x, bottom, size, beam), dark);
        var stoneHeight = Math.Max(1, (int)(size * (0.12f + progress * 0.36f)));
        _spriteBatch.Draw(_pixel!, new Rectangle(x + size / 4, bottom - stoneHeight, Math.Max(1, size / 2), stoneHeight),
            new Color(125, 132, 130) * opacity);
        foreach (var postX in new[] { x + size / 8, x + size * 3 / 4 })
            _spriteBatch.Draw(_pixel!, new Rectangle(postX, y + beam, beam, Math.Max(1, size - beam)), timber);
        _spriteBatch.Draw(_pixel!, new Rectangle(x, y + beam, size, beam), timber);
        _spriteBatch.Draw(_pixel!, new Rectangle(x, y + size / 2, size, beam), timber);
        DrawPixelLine(new Point(x + beam, bottom), new Point(x + size - beam, y + beam), dark);
        _spriteBatch.Draw(_pixel!, new Rectangle(x + size / 2, bottom - beam, Math.Max(1, size / 3), beam),
            new Color(212, 175, 91) * opacity);
    }
}
