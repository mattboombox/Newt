using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    [Flags]
    private enum WorldEffect
    {
        None = 0, Clouds = 1, Rivers = 2, Waves = 4, Planets = 8, Stars = 16, Twilight = 32
    }

    private static readonly (string Label, WorldEffect Effect)[] GraphicsRows =
    [
        ("< Graphics", WorldEffect.None),
        ("3D render distance", WorldEffect.None),
        ("Clouds, rain & snow", WorldEffect.Clouds),
        ("River effects", WorldEffect.Rivers),
        ("Shore waves", WorldEffect.Waves),
        ("Planets & moons", WorldEffect.Planets),
        ("Background stars", WorldEffect.Stars),
        ("Twilight glow", WorldEffect.Twilight),
        ("Restore defaults", WorldEffect.None),
        ("Potato mode", WorldEffect.None)
    ];

    private static readonly string[] DistanceLabels = ["Full", "1/2", "1/4", "1/8"];
    private bool _graphicsMenu;
    private WorldEffect _disabledEffects;
    private bool _customDistance;
    private (WorldEffect Disabled, bool Custom, int Distance)? _beforePotato;
    private bool WorldGraphicsActive => !_systemViewOpen && !_galaxyViewOpen &&
        !_capturingSystemPreview && !_drawingSystemDeparture && !_setupMenuOpen;

    private bool ShowEffect(WorldEffect effect) =>
        (_disabledEffects & effect) == 0 || !WorldGraphicsActive;

    private void ClickGraphicsRow(int row)
    {
        if (row == 0) { _graphicsMenu = false; return; }
        if (row == GraphicsRows.Length - 1)
        {
            if (_beforePotato is { } previous)
            {
                (_disabledEffects, _customDistance, _renderDistanceLevel3D) = previous;
                _beforePotato = null;
                return;
            }
            _beforePotato = (_disabledEffects, _customDistance, _renderDistanceLevel3D);
            foreach (var setting in GraphicsRows) _disabledEffects |= setting.Effect;
            _customDistance = true;
            _renderDistanceLevel3D = ThreeDGeometry.RenderDistanceLevels - 1;
            return;
        }
        _beforePotato = null;
        if (row == 1)
        {
            var next = (RenderDistanceLevel3D + 1) % ThreeDGeometry.RenderDistanceLevels;
            _customDistance = true;
            _renderDistanceLevel3D = next;
            return;
        }
        var effect = GraphicsRows[row].Effect;
        if (effect != WorldEffect.None) { _disabledEffects ^= effect; return; }

        _disabledEffects = WorldEffect.None;
        _customDistance = false;
        _renderDistanceLevel3D = 0;
        _megaCylinderRenderDistanceLevel3D = 0;
        _megaCylinderFirstPersonDistanceLevel3D = 1;
    }

    private void DrawGraphicsMenu()
    {
        if (_spriteBatch is null || _pixel is null || _hudFont is null) return;
        var bounds = ViewMenuBounds;
        DrawUiPanel(bounds);
        var pointer = Mouse.GetState().Position;
        for (var row = 0; row < GraphicsRows.Length; row++)
        {
            var (label, effect) = GraphicsRows[row];
            var item = new Rectangle(bounds.X + 1, bounds.Y + row * 30 + 2, bounds.Width - 2, 27);
            var potato = row == GraphicsRows.Length - 1;
            var enabled = potato ? _beforePotato.HasValue : effect != WorldEffect.None && ShowEffect(effect);
            var value = row == 1 ? DistanceLabels[RenderDistanceLevel3D] :
                !potato && effect == WorldEffect.None ? "" : enabled ? "On" : "Off";
            _spriteBatch.Draw(_pixel, item, item.Contains(pointer) ? UiHover : MenuBackgroundColor);
            _spriteBatch.DrawString(_hudFont, label, new Vector2(item.X + 10, item.Y + 6),
                row == 0 ? UiAccent : UiText);
            if (value.Length > 0)
                _spriteBatch.DrawString(_hudFont, value,
                    new Vector2(item.Right - 10 - _hudFont.MeasureString(value).X, item.Y + 6),
                    enabled || row == 1 ? UiAccent : UiText);
        }
    }
}
