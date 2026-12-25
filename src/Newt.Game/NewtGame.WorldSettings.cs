using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private void ApplyWorldTool(WorldTool tool, bool increase)
    {
        var direction = increase ? 1 : -1;
        switch (tool)
        {
            case WorldTool.SeaLevel:
                if (_world.HasOceans) Geology.ChangeSeaLevel(_world, direction * Geology.SeaLevelEditStep);
                break;
            case WorldTool.Temperature: ClimateSystem.AdjustGlobalTemperature(_world, direction * ClimateSystem.GlobalClimateEditStep); break;
            case WorldTool.Atmosphere:
                var atmospheres=new[]{AtmosphereKind.None,AtmosphereKind.Trace,AtmosphereKind.Thin,AtmosphereKind.Normal,AtmosphereKind.Thick};
                var level=Array.IndexOf(atmospheres,_world.Atmosphere);
                _world.SetAtmosphere(atmospheres[Math.Clamp(level+direction,0,atmospheres.Length-1)]);
                _generationAtmosphere=_world.Atmosphere;
                ResetPrecipitation3D();
                break;
            case WorldTool.Moisture: _world.SetMoistureLevel(WorldMoistureSettings.Step(_world.MoistureLevel,direction)); break;
            case WorldTool.EvolutionChance: _world.AdjustEvolutionChance(direction); break;
            case WorldTool.Sentience: _world.SentienceEnabled = _sentienceEnabled = increase; break;
            case WorldTool.Seasons: SeasonSystem.SetEnabled(_world, increase); break;
            case WorldTool.DayNightCycle: _dayNightCycleEnabled = increase; break;
            case WorldTool.Life: CycleWorldLife(direction); break;
        }
    }

    private bool _worldSettingsOpen, _draggingWorldSettings;
    private Point? _worldSettingsPosition;
    private Point _worldSettingsDragOffset;
    private static readonly WorldTool[] WorldSettingsRows = [WorldTool.EvolutionChance, WorldTool.Sentience, WorldTool.DayNightCycle];

    private Rectangle WorldSettingsBounds
    {
        get
        {
            var width = Math.Min(350, GraphicsDevice.Viewport.Width - 24);
            var height = 66 + WorldSettingsRows.Length * 34;
            var point = _worldSettingsPosition ?? new Point((GraphicsDevice.Viewport.Width - width) / 2,
                Math.Max(0, (MapViewportHeight - height) / 2));
            return new(Math.Clamp(point.X, 0, Math.Max(0, GraphicsDevice.Viewport.Width - width)),
                Math.Clamp(point.Y, 0, Math.Max(0, MapViewportHeight - height)), width, height);
        }
    }

    private void ToggleWorldSettings()
    {
        if(SettlementCommandActive)return;
        _worldSettingsOpen = !_worldSettingsOpen;
        _hudHidden = false;
        ResetToolRepeat();
    }

    private bool HandleWorldSettingsInput(MouseState mouse)
    {
        if (!_worldSettingsOpen || _hudHidden || _setupMenuOpen) return false;
        if (!_draggingWorldSettings && (ViewMenuIconBounds.Contains(mouse.Position) ||
            _viewMenuOpen && ViewMenuBounds.Contains(mouse.Position))) return false;
        if (_controlsWindowOpen && _controlsUiBounds.Contains(mouse.Position)) return false;
        if (_toolMenuOpen && (ToolCategoryMenuBounds.Contains(mouse.Position) || ToolChoiceMenuBounds.Contains(mouse.Position))) return false;
        var bounds = WorldSettingsBounds;
        if (_draggingWorldSettings)
        {
            _worldSettingsPosition = mouse.Position - _worldSettingsDragOffset;
            if (mouse.LeftButton == ButtonState.Released) _draggingWorldSettings = false;
            _uiMouseCaptured = true;
            return true;
        }
        if (!bounds.Contains(mouse.Position)) return false;
        var clicked = mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
        if (clicked)
        {
            _uiMouseCaptured = true;
            if (new Rectangle(bounds.Right - 36, bounds.Y + 14, 24, 24).Contains(mouse.Position))
                _worldSettingsOpen = false;
            else if (mouse.Y < bounds.Y + 48)
            {
                _draggingWorldSettings = true;
                _worldSettingsDragOffset = mouse.Position - bounds.Location;
            }
            else
                for (var row = 0; row < WorldSettingsRows.Length; row++)
                {
                    var area = new Rectangle(bounds.X + 18, bounds.Y + 56 + row * 34, bounds.Width - 36, 30);
                    if (!area.Contains(mouse.Position)) continue;
                    if (WorldSettingsRows[row] is WorldTool.EvolutionChance)
                    {
                        if (new Rectangle(bounds.X + 160, area.Y, 30, 30).Contains(mouse.Position)) ChangeWorldSetting(WorldSettingsRows[row], -1);
                        else if (new Rectangle(bounds.Right - 52, area.Y, 30, 30).Contains(mouse.Position)) ChangeWorldSetting(WorldSettingsRows[row], 1);
                    }
                    else ChangeWorldSetting(WorldSettingsRows[row], 1);
                    break;
                }
        }
        return true;
    }

    private void ChangeWorldSetting(WorldTool tool, int direction)
    {
        switch (tool)
        {
            case WorldTool.SeaLevel:
                if (_world.HasOceans) Geology.ChangeSeaLevel(_world, direction * Geology.SeaLevelEditStep);
                break;
            case WorldTool.Temperature: ClimateSystem.AdjustGlobalTemperature(_world, direction * ClimateSystem.GlobalClimateEditStep); break;
            case WorldTool.Atmosphere:
                var atmospheres=new[]{AtmosphereKind.None,AtmosphereKind.Trace,AtmosphereKind.Thin,AtmosphereKind.Normal,AtmosphereKind.Thick};
                var level=Array.IndexOf(atmospheres,_world.Atmosphere);
                _world.SetAtmosphere(atmospheres[Math.Clamp(level+direction,0,atmospheres.Length-1)]);
                _generationAtmosphere=_world.Atmosphere;
                ResetPrecipitation3D();
                break;
            case WorldTool.Moisture: _world.SetMoistureLevel(WorldMoistureSettings.Step(_world.MoistureLevel,direction)); break;
            case WorldTool.EvolutionChance: _world.AdjustEvolutionChance(direction); break;
            case WorldTool.Sentience:
                _sentienceEnabled = !_world.SentienceEnabled;
                _world.SentienceEnabled = _sentienceEnabled;
                break;
            case WorldTool.Seasons: SeasonSystem.SetEnabled(_world, !_world.SeasonsEnabled); break;
            case WorldTool.DayNightCycle: _dayNightCycleEnabled = !_dayNightCycleEnabled; break;
            case WorldTool.Life:
                CycleWorldLife(direction);
                break;
        }
    }

    private void CycleWorldLife(int direction)
    {
        LifeSystem.SetLevel(_world,(LifeLevel)Mod((int)_world.LifeLevel+direction,3));
        _lifeEnabled=_world.LifeEnabled;_generationLifeLevel=_world.LifeLevel;
    }

    private string WorldSettingValue(WorldTool tool) => tool switch
    {
        WorldTool.SeaLevel => _world.HasOceans ? $"{_world.SeaLevel:0.00}" : "No oceans",
        WorldTool.Temperature => $"{_world.GlobalTemperatureOffset:+0.00;-0.00;0.00}",
        WorldTool.Moisture => $"{_world.MoistureLevel}",
        WorldTool.EvolutionChance => $"{_world.EvolutionChancePercent:0.0}%",
        WorldTool.Sentience => _world.SentienceEnabled ? "On" : "Off",
        WorldTool.Seasons => _world.IsRingHabitat || _world.Body is WorldBody.Nexus ? "Fixed climate" : _world.SeasonsEnabled ? "On" : "Off",
        WorldTool.DayNightCycle => _dayNightCycleEnabled ? "On" : "Off",
        WorldTool.Life => _world.LifeLevel.ToString(),
        _ => "",
    };

    private void DrawWorldSettings()
    {
        if (!_worldSettingsOpen || _hudHidden || _spriteBatch is null || _pixel is null || _hudFont is null) return;
        var bounds = WorldSettingsBounds;
        DrawUiPanel(bounds);
        _spriteBatch.DrawString(_hudFont, "WORLD TOOLS", new Vector2(bounds.X + 24, bounds.Y + 20), UiAccent);
        DrawUiCloseButton(new Rectangle(bounds.Right - 36, bounds.Y + 14, 24, 24));
        for (var row = 0; row < WorldSettingsRows.Length; row++)
        {
            var tool = WorldSettingsRows[row];
            var area = new Rectangle(bounds.X + 18, bounds.Y + 56 + row * 34, bounds.Width - 36, 30);
            if (area.Contains(Mouse.GetState().Position)) _spriteBatch.Draw(_pixel, area, UiHover);
            _spriteBatch.DrawString(_hudFont, GetToolName(tool), new Vector2(bounds.X + 26, area.Y + 4), Color.White);
            if (WorldSettingsRows[row] is WorldTool.EvolutionChance)
                foreach (var next in new[] { false, true })
                {
                    var arrow = new Rectangle(next ? bounds.Right - 52 : bounds.X + 160, area.Y, 30, 30);
                    _spriteBatch.Draw(_pixel, arrow, UiButton);
                    _spriteBatch.DrawString(_hudFont, next ? ">" : "<", new Vector2(arrow.X + 9, arrow.Y + 4), Color.White);
                }
            else
                _spriteBatch.Draw(_pixel, new Rectangle(bounds.X + 198, area.Y, bounds.Width - 250, 30), UiButton);
            _spriteBatch.DrawString(_hudFont, WorldSettingValue(tool), new Vector2(bounds.X + 198, area.Y + 4), Color.White);
        }
    }
}
