using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static readonly Color UiBorder = new(76, 91, 102);
    private static readonly Color UiAccent = new(126, 190, 213);
    private static readonly Color UiText = Color.White;
    private static readonly Color UiMuted = new(175, 184, 190);
    private static readonly Color UiButton = new(40, 56, 68);
    private static readonly Color UiHover = new(48, 68, 82);
    private static readonly Color UiSelected = new(48, 83, 102);
    private static readonly Color UiInset = new(31, 39, 45);

    private void DrawUiPanel(Rectangle bounds)
    {
        _spriteBatch!.Draw(_pixel!, bounds, UiBorder);
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X + 1, bounds.Y + 1,
            Math.Max(1, bounds.Width - 2), Math.Max(1, bounds.Height - 2)), MenuBackgroundColor);
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), UiAccent);
    }

    private void DrawUiCloseButton(Rectangle bounds)
    {
        if (bounds.Contains(Mouse.GetState().Position)) _spriteBatch!.Draw(_pixel!, bounds, UiHover);
        _spriteBatch!.DrawString(_hudFont!, "X", new Vector2(bounds.X + 6, bounds.Y + 3), UiText);
    }
}
