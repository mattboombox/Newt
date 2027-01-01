using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private string WorldTickHudText => $"Tick {_world.Tick}  Y {_world.Year}";
    private float WorldTickHudWidth => _hudFont?.MeasureString(WorldTickHudText).X ?? WorldTickHudText.Length * 6;
    private float WorldHudContentWidth => Math.Max(1, GraphicsDevice.Viewport.Width / 5 - HudPadding * 2);
    private bool WorldSpeedHudWrapped => WorldTickHudWidth + 12 + 147 > WorldHudContentWidth;
    private float WorldSpeedHudScale => Math.Min(1f, WorldHudContentWidth / 147);
    private float WorldSpeedHudInset => WorldSpeedHudWrapped ? 0 : WorldTickHudWidth + 12;
    private Rectangle WorldSpeedButtonBounds(float offset, float width) => new(
        GraphicsDevice.Viewport.Width / 5 + HudPadding + (int)MathF.Round(WorldSpeedHudInset + offset * WorldSpeedHudScale),
        MapViewportHeight + (WorldSpeedHudWrapped ? 44 : 24), Math.Max(1, (int)MathF.Round(width * WorldSpeedHudScale)),
        Math.Max(1, (int)MathF.Round(20 * WorldSpeedHudScale)));
    private Rectangle SlowerHudBounds => WorldSpeedButtonBounds(0, 22);
    private Rectangle SpeedValueHudBounds => WorldSpeedButtonBounds(25, 48);
    private Rectangle FasterHudBounds => WorldSpeedButtonBounds(76, 22);
    private Rectangle AutoSpeedHudBounds => WorldSpeedButtonBounds(103, 44);

    private void AdjustSimulationSpeed(int direction)
    {
        if (direction < 0)
        {
            if (SimulationRates[_simulationRateIndex] == 0.25) _simulationRateIndex = 0;
            else if (_simulationSpeedGuard.Enabled) _simulationRateIndex = Array.IndexOf(SimulationRates, 1d);
            else _simulationRateIndex = Math.Max(0, _simulationRateIndex - 1);
        }
        else _simulationRateIndex = Math.Min(SimulationRates.Length - 1, _simulationRateIndex + 1);
        _simulationSpeedGuard.Enabled = false;
        ResetSpeedGuard();
    }

    private bool HandleWorldHudSpeedInput(MouseState mouse)
    {
        if (_hudHidden || _systemViewOpen) return false;
        var button = SlowerHudBounds.Contains(mouse.Position) ? -1 : FasterHudBounds.Contains(mouse.Position) ? 1 :
            AutoSpeedHudBounds.Contains(mouse.Position) ? 0 : SpeedValueHudBounds.Contains(mouse.Position) ? 3 : 2;
        if (button == 2) return false;
        if (mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released)
        {
            if (button == 3)
            {
                _paused = !_paused;
                _accumulator = TimeSpan.Zero;
            }
            else if (button == 0) _simulationSpeedGuard.Enabled = !_simulationSpeedGuard.Enabled;
            else if (button < 0 && _simulationRateIndex == 0)
            {
                _paused = true;
                _simulationSpeedGuard.Enabled = false;
                _accumulator = TimeSpan.Zero;
                ResetSpeedGuard();
            }
            else if (button > 0 && _paused)
            {
                _paused = false;
                _simulationSpeedGuard.Enabled = false;
                _accumulator = TimeSpan.Zero;
                ResetSpeedGuard();
            }
            else AdjustSimulationSpeed(button);
            _uiMouseCaptured = true;
        }
        return true;
    }

    private void DrawWorldHud(int hudY, int x, int width)
    {
        var left = x + HudPadding;
        var available = Math.Max(1, width - HudPadding * 2);
        DrawLine(_world.FloatingPlatforms is {} platforms?$"Floating platforms / {platforms.Centers.Count} habitats":$"{GetMapShapeName(_mapShape)} / {GetWorldSizeName(_preset)} / {GetMapTypeName(_mapType)}", 8, UiAccent);
        var speedScale = WorldSpeedHudScale;
        _spriteBatch!.DrawString(_hudFont!, WorldTickHudText,
            new Vector2(left, hudY + (WorldSpeedHudWrapped ? 26 : 28)), UiText,
            0, Vector2.Zero, Math.Min(1f, available / Math.Max(1f, WorldTickHudWidth)), SpriteEffects.None, 0);
        DrawSpeedButton(SlowerHudBounds, "<");
        DrawSpeedButton(FasterHudBounds, ">");
        DrawSpeedButton(AutoSpeedHudBounds, "Auto", _simulationSpeedGuard.Enabled);
        var rate = _paused ? "Paused" : $"{SimulationRates[_simulationRateIndex]:0.###}x";
        DrawSpeedButton(SpeedValueHudBounds, rate, _paused);
        var detailTop = WorldSpeedHudWrapped ? 72 : 52;
        DrawLine(_world.CritterCount == 0 ? _world.LifeLevel.ToString() : $"Critters {_world.CritterCount}  |  {_world.LifeLevel}", detailTop);
        var climate = GetWorldSeasonLine().Replace("Seasons ", "").Replace("Spring", "Spr").Replace("Summer", "Sum")
            .Replace("Winter", "Win").Replace("Engineered climate zones", "Engineered").Replace("Uniform climate", "Uniform");
        DrawLine($"{climate} | {ConfiguredWorldTemperature(_world)}{TerraformOffsetText(_world.TemperatureTerraformOffset)}{(_world.Atmosphere is AtmosphereKind.Thick ? " (+1 air)" : "")}", detailTop + 18);
        DrawLine(_world.IsGasGiant ? "Air Thick" : $"Air {_world.Atmosphere}{TerraformOffsetText(_world.AtmosphereTerraformOffset)} | Moist {(_world.FloatingPlatforms is null?WorldMoistureSettings.Name(_world.MoistureLevel):"Per platform")}", detailTop + 36);
        DrawLine($"Shield {_world.EffectiveMagneticShielding}{TerraformOffsetText(_world.ShieldingTerraformOffset)} | Rad {_world.BackgroundRadiation} | Grav {ThreeDGeometry.PlayerGravityScale(_world):0.##}", detailTop + 54);

        void DrawLine(string text, int y, Color? color = null)
        {
            var scale = Math.Min(1f, available / Math.Max(1f, _hudFont!.MeasureString(text).X));
            _spriteBatch!.DrawString(_hudFont!, text, new Vector2(left, hudY + y), color ?? UiText,
                0, Vector2.Zero, scale, SpriteEffects.None, 0);
        }
    }

    private void DrawSpeedButton(Rectangle bounds, string text, bool selected = false)
    {
        _spriteBatch!.Draw(_pixel!, bounds, UiBorder);
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - 2),
            selected ? UiSelected : bounds.Contains(Mouse.GetState().Position) ? UiHover : UiButton);
        var scale = WorldSpeedHudScale;
        var size = _hudFont!.MeasureString(text) * scale;
        _spriteBatch.DrawString(_hudFont, text, new Vector2(MathF.Round(bounds.Center.X - size.X / 2), bounds.Y + MathF.Round(4 * scale)),
            selected ? UiAccent : UiText, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }
}
