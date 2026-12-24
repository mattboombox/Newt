using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private MapView _mapView;
    private bool _specialViewOpen;
    private static readonly MapView?[] MapViewTabs = [.. Enum.GetValues<MapView>().Select(view => (MapView?)view), null];
    private bool MapViewActive => MapViewScale.IsDataView(_mapView);
    private bool EconomyMapView => _mapView is MapView.Economy;
    private bool RadiationMapView => _mapView is MapView.Radiation;
    private bool DataViewShowsObjects => _mapView is MapView.Nutrient or MapView.Economy or MapView.Radiation;
    private bool SettlementObjectsMapView => EconomyMapView || RadiationMapView;
    private Color RadOverlayColor(Color color)
    {
        if(!RadiationMapView)return color;
        var gray=(byte)((color.R*77+color.G*150+color.B*29)/256);
        return new Color(gray,gray,gray,(byte)(color.A*0.65f));
    }
    private Texture2D RadOverlaySprite(Texture2D sprite) => RadiationMapView?NutrientCritterSprite(sprite):sprite;
    private Color RadSpriteTint => Color.White*(RadiationMapView && !_drawing3DAtlas?0.65f:1f);
    private (MapView View, long ClimateRevision) _chunkMapViewSettings;

    private static bool IsMapViewTool(WorldTool tool) => tool is WorldTool.SpecialView or WorldTool.NormalView or
        WorldTool.TemperatureView or WorldTool.ElevationView or WorldTool.MoistureView or WorldTool.NutrientView or WorldTool.EconomyView;

    private void ActivateMapViewTool()
    {
        if (CurrentTool is WorldTool.WorldSettings)
        {
            ToggleWorldSettings();
            return;
        }
        if (CurrentTool is WorldTool.PopulationChart)
        {
            if (_populationWindowMode is not (1 or 2 or 3)) _populationWindowMode = 1;
            _hudHidden = false;
            return;
        }
        if (CurrentTool is WorldTool.MarketHistory)
        {
            ToggleMarketHistory();
            return;
        }
        if (!IsMapViewTool(CurrentTool)) return;
        _specialViewOpen = true;
        if (CurrentTool is WorldTool.SpecialView)
        {
            CycleMapView();
            return;
        }
        _mapView = CurrentTool switch
        {
            WorldTool.TemperatureView => MapView.Temperature,
            WorldTool.ElevationView => MapView.Elevation,
            WorldTool.MoistureView => MapView.Moisture,
            WorldTool.NutrientView => MapView.Nutrient,
            WorldTool.EconomyView => MapView.Economy,
            _ => MapView.Normal,
        };
    }

    private void CycleMapView(int step = 1)
    {
        _specialViewOpen = true;
        _mapView = MapViewScale.Next(_mapView, step);
    }

    private Color MapViewColor(float amount)
    {
        var (r, g, b) = MapViewScale.Color(_mapView, amount);
        return new Color(r, g, b);
    }

    private Color MapViewColor(GridPosition tile)
    {
        var (r, g, b) = MapViewScale.TileColor(_mapView, _world, tile);
        return new Color(r, g, b);
    }

    private void DrawMapViewWaterMarks2D(GridPosition tile, Rectangle bounds)
    {
        if (!MapViewActive) return;
        if (_world.GetSurfaceWater(tile) is SurfaceWaterKind.River && _world.GetSurfaceCover(tile) is not SurfaceCover.Lava)
        {
            var width = Math.Max(1, bounds.Width / 3);
            var centerX = bounds.X + bounds.Width / 2;
            var centerY = bounds.Y + bounds.Height / 2;
            Draw(centerX - width / 2, centerY - width / 2, width, width);
            DrawRiverConnections(_world.GetRiverConnections(tile), bounds.X, bounds.Y, centerX, centerY, width, Color.Black);
        }
        var edges = MapViewScale.CoastlineOutline(_world, tile);
        edges |= MapViewScale.LakeOutline(_world, tile);
        edges |= MapViewScale.IceOutline(_world, tile);
        var thickness = Math.Max(1, bounds.Width / 12);
        if ((edges & RiverConnection.North) != 0) Draw(bounds.X, bounds.Y, bounds.Width, thickness);
        if ((edges & RiverConnection.South) != 0) Draw(bounds.X, bounds.Bottom - thickness, bounds.Width, thickness);
        if ((edges & RiverConnection.West) != 0) Draw(bounds.X, bounds.Y, thickness, bounds.Height);
        if ((edges & RiverConnection.East) != 0) Draw(bounds.Right - thickness, bounds.Y, thickness, bounds.Height);

        void Draw(int x, int y, int width, int height) =>
            _spriteBatch!.Draw(_pixel!, new Rectangle(x, y, width, height), Color.Black);
    }

    private Color MapViewWaterSheetColor(GridPosition tile)
    {
        var (r, g, b, a) = MapViewScale.SurfaceOverlay(_mapView, IsIce3D(tile),
            _world.GetSurfaceWater(tile) is SurfaceWaterKind.FreshwaterLake,
            MapViewScale.TileColor(_mapView, _world, tile));
        return new Color(r, g, b, a);
    }

    private void DrawMapViewWaterSheet2D(GridPosition tile, Rectangle bounds)
    {
        if (WaterElevation3D(tile) is not { } surface || _world.GetElevation(tile) >= surface) return;
        var color = MapViewWaterSheetColor(tile);
        if (color.A > 0)
            _spriteBatch!.Draw(_pixel!, bounds, new Color(color.R, color.G, color.B) * (color.A / 255f));
    }

    private void AddMapViewWaterMarks3D(GridPosition tile, int x, int y, float height,
        List<VertexPositionColor> vertices, bool terrain)
    {
        if (!MapViewActive) return;
        var edges = MapViewScale.CoastlineOutline(_world, tile);
        edges |= MapViewScale.LakeOutline(_world, tile);
        edges |= MapViewScale.IceOutline(_world, tile);
        const float thickness = 0.08f;
        height += 0.004f;
        if (_world.GetSurfaceWater(tile) is SurfaceWaterKind.River && _world.GetSurfaceCover(tile) is not SurfaceCover.Lava)
        {
            foreach (var rect in MapViewScale.RiverChannelRectangles(_world.GetRiverConnections(tile)))
                Quad(x + rect.Left, y + rect.Top, x + rect.Right, y + rect.Bottom);
        }
        // Water sheets stay invisible in data views, but their shore outlines
        // belong at the ocean/lake surface rather than down on the exposed bed.
        if (WaterElevation3D(tile) is { } waterLevel)
            height = ThreeDGeometry.ColumnHeight(waterLevel) + 0.004f;
        if ((edges & RiverConnection.North) != 0) Quad(x, y, x + 1, y + thickness);
        if ((edges & RiverConnection.South) != 0) Quad(x, y + 1 - thickness, x + 1, y + 1);
        if ((edges & RiverConnection.West) != 0) Quad(x, y, x + thickness, y + 1);
        if ((edges & RiverConnection.East) != 0) Quad(x + 1 - thickness, y, x + 1, y + 1);

        if (EconomyMapView)
        {
            var boundary = _world.GetSettlementTerritoryEdges(tile);
            var color = SettlementBorderColor(tile);
            if ((boundary & RiverConnection.North) != 0) Quad(x, y, x + 1, y + thickness, color);
            if ((boundary & RiverConnection.South) != 0) Quad(x, y + 1 - thickness, x + 1, y + 1, color);
            if ((boundary & RiverConnection.West) != 0) Quad(x, y, x + thickness, y + 1, color);
            if ((boundary & RiverConnection.East) != 0) Quad(x + 1 - thickness, y, x + 1, y + 1, color);
        }

        void Quad(float left, float top, float right, float bottom, Color? tint = null)
        {
            var color = tint ?? Color.Black;
            var a = Point(left, top);
            var b = Point(right, top);
            var c = Point(right, bottom);
            var d = Point(left, bottom);
            vertices.AddRange([new(a, color), new(b, color), new(c, color),
                new(a, color), new(c, color), new(d, color)]);
        }

        Vector3 Point(float px, float py)
        {
            var point = new Vector3(px, height, py);
            return terrain ? WorldPoint3D(point, new GridPosition(x, y)) : point;
        }
    }

    private Rectangle MapViewChartBounds => PositionViewPanel(ViewPanel.Special, new Rectangle(WarChartX,
        Math.Max(0, MapViewportHeight - WarChartHeight - (_mapView is MapView.Economy ? 42 : 0) - 12),
        WarChartWidth, WarChartHeight + (_mapView is MapView.Economy ? 42 : 0)));

    private Rectangle MapViewTabBounds(MapView? view)
    {
        var panel = MapViewChartBounds;
        var count = MapViewTabs.Length;
        var index = Array.IndexOf(MapViewTabs, view);
        var left = panel.X + index * panel.Width / count;
        var right = panel.X + (index + 1) * panel.Width / count;
        return new(left, Math.Max(0, panel.Y - 26), Math.Max(1, right - left - 2), 26);
    }

    private void SelectMapViewTab(MouseState mouse)
    {
        foreach (var view in MapViewTabs)
            if (MapViewTabBounds(view).Contains(mouse.Position))
            {
                _mapView = view ?? MapView.Normal;
                _specialViewOpen = view.HasValue;
                // Keep the close click captured after its panel disappears.
                _uiMouseCaptured = true;
                return;
            }
    }

    private bool IsPointerOverMapViewChart(MouseState mouse) => _specialViewOpen &&
        (MapViewChartBounds.Contains(mouse.Position) ||
            MapViewTabs.Any(view => MapViewTabBounds(view).Contains(mouse.Position)));

    private void DrawMapViewChart()
    {
        if (!_specialViewOpen || _spriteBatch is null || _pixel is null || _hudFont is null) return;
        var bounds = MapViewChartBounds;
        var tabMouse = Mouse.GetState();
        foreach (var view in MapViewTabs)
        {
            var tab = MapViewTabBounds(view);
            var active = view.HasValue && view.Value == _mapView;
            var hover = tab.Contains(tabMouse.Position);
            _spriteBatch.Draw(_pixel, tab, active ? UiSelected :
                hover ? UiHover : MenuBackgroundColor);
            var label = view switch
            {
                null => "X",
                MapView.Normal => "Reg",
                MapView.Temperature => "Tmp",
                MapView.Elevation => "Elv",
                MapView.Moisture => "Mst",
                MapView.Nutrient => "Nut",
                MapView.Economy => "Eco",
                MapView.Orbital => "Orb",
                MapView.Radiation => "Rad",
                _ => view.Value.ToString()[..1],
            };
            var size = _hudFont.MeasureString(label);
            // Point-sampled font strokes can disappear at half-pixel positions.
            // Use whole pixels and the full line height for consistent tab padding.
            var textPosition = new Vector2(
                tab.X + (tab.Width - (int)MathF.Ceiling(size.X)) / 2,
                tab.Y + (tab.Height - _hudFont.LineSpacing) / 2);
            _spriteBatch.DrawString(_hudFont, label,
                textPosition,
                active ? UiText : UiMuted);
            if (active) _spriteBatch.Draw(_pixel, new Rectangle(tab.X, tab.Y, tab.Width, 2), UiAccent);
        }
        DrawUiPanel(bounds);
        DrawEconomyRouteHover(bounds);
        if (_mapView is MapView.Economy && EconomyHoveredVillage is not null)
        {
            DrawEconomyHover(bounds);
            return;
        }
        if (_mapView is MapView.Economy && !_settlementHoverFromPopulationChart && _hoveredSettlement is not null)
        {
            DrawSettlementHover(bounds);
            return;
        }
        var title = _mapView is MapView.Normal ? "Regular view" : $"{_mapView} view";
        DrawText(title, bounds.X + 12, bounds.Y + 8, UiAccent);
        var hint = "F: cycle";
        DrawText(hint, bounds.Right - 12 - _hudFont.MeasureString(hint).X, bounds.Y + 8, UiMuted);
        if (_mapView is MapView.Orbital)
        {
            var others = _systemWorlds.Where((world, slot) => world is not null && slot != _systemActiveSlot).Count();
            DrawText($"Star: {SystemStarDescription}", bounds.X + 12, bounds.Y + 34, UiText);
            DrawText($"Other worlds: {others}", bounds.X + 12, bounds.Y + 54, UiMuted);
            DrawText($"Neighboring systems: {GalaxyGeometry.Neighbors(_galaxyLinks,_currentGalaxySystem).Count()}", bounds.X + 12, bounds.Y + 74, UiMuted);
            return;
        }
        if (_mapView is MapView.Normal)
        {
            DrawText("Regular terrain and critters", bounds.X + 12, bounds.Y + 34, Color.White);
            return;
        }
        if (_mapView is MapView.Economy)
        {
            DrawText("Hover a village or member", bounds.X + 12, bounds.Y + 34, Color.White);
            DrawText("Food", bounds.X + 12, bounds.Y + 54, EconomyFoodColor);
            var foodWidth = _hudFont.MeasureString("Food").X;
            DrawText(" / Wood", bounds.X + 12 + foodWidth, bounds.Y + 54, EconomyWoodColor);
            DrawText(": production/min", bounds.X + 12 + _hudFont.MeasureString("Food / Wood").X,
                bounds.Y + 54, new Color(170, 193, 208));
            DrawText("Wealth: taxes + markets", bounds.X + 12, bounds.Y + 74, Color.Gold);
            DrawText(" - upkeep", bounds.X + 12 + _hudFont.MeasureString("Wealth: taxes + markets").X,
                bounds.Y + 74, EconomyUpkeepColor);
            return;
        }
        var graph = new Rectangle(bounds.X + 12, bounds.Y + 36, bounds.Width - 24,
            _mapView is MapView.Nutrient ? Math.Max(1, (bounds.Width - 24) / (MapViewScale.NutrientScaleMaximum + 1)) : 22);
        if (_mapView is MapView.Nutrient)
        {
            for (var nutrition = 0; nutrition <= MapViewScale.NutrientScaleMaximum; nutrition++)
            {
                var band = MapViewScale.NutrientBand(graph.Width, nutrition);
                _spriteBatch.Draw(_pixel, new Rectangle(graph.X + band.Left, graph.Y, band.Width, graph.Height),
                    MapViewColor(MapViewScale.Normalize(MapView.Nutrient, nutrition)));
                var tickX = graph.X + band.Left;
                if (nutrition == MapViewScale.MaximumNaturalNutrition ||
                    nutrition == MapViewScale.MaximumNaturalNutrition + 1)
                {
                    for (var dashY = graph.Y - 2; dashY < graph.Bottom + 2; dashY += 6)
                        _spriteBatch.Draw(_pixel, new Rectangle(tickX, dashY, 1, Math.Min(3, graph.Bottom + 2 - dashY)), Color.Black);
                }
                else _spriteBatch.Draw(_pixel, new Rectangle(tickX, graph.Y - 2, 1, graph.Height + 4), Color.Black);
            }
        }
        else
            for (var x = 0; x < graph.Width; x++)
                _spriteBatch.Draw(_pixel, new Rectangle(graph.X + x, graph.Y, 1, graph.Height),
                    MapViewColor(x / (float)Math.Max(1, graph.Width - 1)));
        if (_mapView is MapView.Temperature)
        {
            DrawThreshold(ClimateSystem.FreezingThreshold);
            DrawThreshold(ClimateSystem.ColdThreshold);
            DrawThreshold(ClimateSystem.HotThreshold);
            DrawThreshold(1f);
        }
        else if (_mapView is MapView.Radiation)
        {
            DrawThreshold(RadiationSystem.WastelandThreshold);
            DrawThreshold(RadiationSystem.BarrenThreshold);
        }
        else if (_mapView is MapView.Moisture)
        {
            DrawThreshold(ClimateSystem.ParchedThreshold);
            DrawThreshold(ClimateSystem.DryThreshold);
            DrawThreshold(ClimateSystem.WetThreshold);
        }
        else if (_mapView is MapView.Elevation)
        {
            DrawThreshold(-0.45f); // Trench / canyon.
            DrawThreshold(-0.20f); // Canyon / lowlands.
            DrawThreshold(0f);     // Lowlands / plains.
            DrawThreshold(TerrainClassifier.HillsElevationThreshold);
            DrawThreshold(TerrainClassifier.HighlandsElevationThreshold);
            DrawThreshold(TerrainClassifier.MountainElevationThreshold);
            DrawThreshold(_world.SeaLevel - TerrainClassifier.DeepOceanDepthThreshold);
            DrawThreshold(_world.SeaLevel);
        }
        var low = _mapView switch { MapView.Moisture => $"Parched <{ClimateSystem.ParchedThreshold:0.00}", MapView.Temperature => "Freezing 0",
            MapView.Nutrient => "Empty 0", MapView.Radiation => "Safe 0", _ => "Trench -1" };
        var high = _mapView switch { MapView.Moisture => "Wet 1", MapView.Temperature => "Very hot 1.2",
            MapView.Nutrient => $"Rich {MapViewScale.NutrientScaleMaximum}+", MapView.Radiation => "Extreme 100", _ => "Mountain 2" };
        DrawText(low, graph.X, graph.Bottom + 3, Color.White);
        DrawText(high, graph.Right - _hudFont.MeasureString(high).X, graph.Bottom + 3, Color.White);
        if (_mapView is MapView.Elevation)
        {
            var zeroX = graph.X + (graph.Width - 1) / 3f;
            DrawText("Plains 0", zeroX - _hudFont.MeasureString("Plains 0").X / 2, graph.Bottom + 3, Color.White);
        }
        var mouse = Mouse.GetState();
        var overUi = mouse.Y >= MapViewportHeight || IsPointerOverMapViewChart(mouse) ||
            IsPointerOverWarCharts(mouse) ||
            (_toolMenuOpen && (ToolCategoryMenuBounds.Contains(mouse.Position) || ToolChoiceMenuBounds.Contains(mouse.Position))) ||
            IsPointerOverCritterpedia(mouse) ||
            (PopulationChartVisible && _populationUiBounds.Contains(mouse.Position)) ||
            (MarketHistoryVisible && _marketHistoryUiBounds.Contains(mouse.Position)) ||
            (WarHistoryVisible && _warHistoryUiBounds.Contains(mouse.Position)) ||
            (_controlsWindowOpen && _controlsUiBounds.Contains(mouse.Position)) || _setupMenuOpen;
        if (!overUi && ScreenToWorld(mouse.X, mouse.Y) is { } tile)
        {
            var value = MapViewScale.Value(_mapView, _world, tile);
            var amount = MapViewScale.Normalize(_mapView, value);
            var markerX = graph.X + (_mapView is MapView.Nutrient
                ? MapViewScale.NutrientBand(graph.Width, (int)value).Center
                : (int)MathF.Round(amount * (graph.Width - 1)));
            if (_mapView is MapView.Nutrient)
            {
                // Bracket the unit's center without concealing its solid/dashed tick.
                _spriteBatch.Draw(_pixel, new Rectangle(markerX - 3, graph.Y - 5, 7, 3), Color.Black);
                _spriteBatch.Draw(_pixel, new Rectangle(markerX - 2, graph.Y - 4, 5, 1), Color.White);
                _spriteBatch.Draw(_pixel, new Rectangle(markerX - 3, graph.Bottom + 2, 7, 3), Color.Black);
                _spriteBatch.Draw(_pixel, new Rectangle(markerX - 2, graph.Bottom + 3, 5, 1), Color.White);
            }
            else
            {
                _spriteBatch.Draw(_pixel, new Rectangle(markerX - 2, graph.Y - 3, 5, graph.Height + 6), Color.Black);
                _spriteBatch.Draw(_pixel, new Rectangle(markerX - 1, graph.Y - 3, 2, graph.Height + 6), Color.White);
            }
            var level = _mapView switch
            {
                MapView.Temperature => value > 1f ? "Very hot" : _world.GetTemperatureBand(tile).ToString(),
                MapView.Moisture => _world.GetMoistureBand(tile).ToString(),
                MapView.Elevation => value < -0.45f ? "Trench" : value < -0.20f ? "Canyon" :
                    value <= 0 ? "Lowlands" : value <= TerrainClassifier.HillsElevationThreshold ? "Plains" :
                    value <= TerrainClassifier.HighlandsElevationThreshold ? "Hills" :
                    value <= TerrainClassifier.MountainElevationThreshold ? "Highlands" : "Mountain",
                _ => "",
            };
            var detail = _mapView is MapView.Radiation
                ? $"Radiation {(int)value} (base {_world.BackgroundRadiation}, terrain {_world.GetSurfaceRadiation(tile)}, contamination {_world.GetNuclearContamination(tile)})"
                : _mapView is MapView.Nutrient
                ? $"{value:0} / {_world.GetTileNutritionCapacity(tile)} nutrients" : $"{value:0.000} {level}";
            DrawText($"Tile ({tile.X}, {tile.Y})   {detail}", bounds.X + 12, bounds.Bottom - 20, Color.White);
        }
        else DrawText("Hover a tile to inspect", bounds.X + 12, bounds.Bottom - 20, UiMuted);

        void DrawText(string text, float x, float y, Color color) =>
            _spriteBatch.DrawString(_hudFont, text, new Vector2(x, y), color);

        void DrawThreshold(float value)
        {
            var x = graph.X + (int)MathF.Round(MapViewScale.Normalize(_mapView, value) * (graph.Width - 1));
            _spriteBatch.Draw(_pixel, new Rectangle(x, graph.Y - 2, 1, graph.Height + 4), Color.Black);
        }
    }
}
