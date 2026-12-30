using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private const float SettlementWildlifeOpacity = 0.7f;
    private GridPosition? _hoveredSettlement;
    private CritterId? _hoveredConstructionWorker;
    private bool _settlementHoverFromPopulationChart;

    private bool IsHighlightedSettlementCenter(GridPosition tile) =>
        !_capturingScreenShot && (_hoveredSettlement == tile || _hoveredWarCenters.Contains(tile));

    private bool IsHoveredSettlementMember(CritterSnapshot critter) =>
        !_capturingScreenShot && (_hoveredConstructionWorker == critter.Id ||
            _hoveredSettlement is { } owner && _world.GetSettlementMemberHome(critter.Id) == owner);

    private static Color SettlementViewColor(SettlementFaction faction, int settlementId = 0)
    {
        var (r, g, b) = MapViewScale.SettlementColor(faction, settlementId);
        return new Color(r, g, b);
    }

    private bool IsSettlementCritter(CritterSnapshot critter) =>
        critter.IsColonist || critter.Species is CritterSpecies.Ape or CritterSpecies.ApeSailor or
            CritterSpecies.ApeWarrior or CritterSpecies.ApeChieftain or CritterSpecies.ApeScholar or
            CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeLudditePriest or
            CritterSpecies.ApeBomber or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or
            CritterSpecies.ApeBishop or CritterSpecies.ApeRoyalGuard or CritterSpecies.Vampire ||
        _world.GetSettlementMemberFaction(critter.Id) is not SettlementFaction.None || IsInfrastructureCritter(critter);

    private bool IsSettlementBuilding(GridPosition tile) =>
        _world.GetTerraformBuilding(tile) is not null || _world.GetSettlementBuildingFaction(tile) is not SettlementFaction.None || IsInfrastructureBuilding(tile);

    private Color SettlementCritterColor(CritterSnapshot critter) =>
        critter.IsColonist && critter.Species is not CritterSpecies.Vampire ? new Color(155, 155, 155) :
        _world.GetSettlementMemberFaction(critter.Id) is { } faction && faction is not SettlementFaction.None
            ? SettlementViewColor(faction, _world.GetSettlementMemberHome(critter.Id) is { } home
                ? _world.GetVampireLairId(home) ?? _world.GetApeVillageId(home) ?? 0 : 0) : new Color(155, 155, 155);

    private void DrawSettlementBuildings2D(int screenX, int screenY, GridPosition tile)
    {
        DrawShipwreck(screenX, screenY, tile);
        if(!RadiationMapView)
        {
            DrawSettlementBorder2D(screenX, screenY, tile);
            DrawInfrastructureConnections2D(screenX, screenY, tile);
        }
        DrawTunnelEntrances2D(screenX, screenY, tile);
        if (!IsSettlementBuilding(tile)) return;
        DrawTerraformBuilding(screenX,screenY,tile);
        DrawApeStructure(screenX, screenY, tile);
        if (_world.IsWolfDenAtWar(tile)) DrawWolfDen(screenX, screenY, tile);
        if(_world.GetMegaSpiderWebFood(tile) is not null)DrawMegaSpiderWeb(screenX,screenY,tile);
        DrawNecropolis(screenX, screenY, tile);
        DrawTeleporter(screenX, screenY, tile);
        if (!RadiationMapView && IsHighlightedSettlementCenter(tile)) DrawSettlementHighlight(screenX, screenY);
    }

    private void DrawSettlementHighlight(int screenX, int screenY, Color? highlightColor = null)
    {
        var color = highlightColor ?? Color.White;
        var bounds = new Rectangle(MapOffsetX + screenX * TileSize, MapOffsetY + screenY * TileSize, TileSize, TileSize);
        const int edge = 1;
        _spriteBatch!.Draw(_pixel!, new Rectangle(bounds.X, bounds.Y, bounds.Width, edge), color);
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X, bounds.Bottom - edge, bounds.Width, edge), color);
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X, bounds.Y, edge, bounds.Height), color);
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.Right - edge, bounds.Y, edge, bounds.Height), color);
    }

    private Color SettlementBorderColor(GridPosition tile) => new(MapViewColor(tile).ToVector3() * 0.76f);

    private void DrawSettlementBorder2D(int screenX, int screenY, GridPosition tile)
    {
        var edges = _world.GetSettlementTerritoryEdges(tile);
        if (edges is RiverConnection.None) return;
        var bounds = new Rectangle(MapOffsetX + screenX * TileSize, MapOffsetY + screenY * TileSize, TileSize, TileSize);
        var thickness = Math.Max(1, TileSize / 12);
        var color = SettlementBorderColor(tile);
        if ((edges & RiverConnection.North) != 0) Line(bounds.X, bounds.Y, bounds.Width, thickness);
        if ((edges & RiverConnection.South) != 0) Line(bounds.X, bounds.Bottom - thickness, bounds.Width, thickness);
        if ((edges & RiverConnection.West) != 0) Line(bounds.X, bounds.Y, thickness, bounds.Height);
        if ((edges & RiverConnection.East) != 0) Line(bounds.Right - thickness, bounds.Y, thickness, bounds.Height);
        void Line(int x, int y, int width, int height) =>
            _spriteBatch!.Draw(_pixel!, new Rectangle(x, y, width, height), color);
    }

    private void UpdateSettlementHover()
    {
        _hoveredSettlement = null;
        _hoveredConstructionWorker = null;
        _settlementHoverFromPopulationChart = false;
        if (_mapView is not (MapView.Normal or MapView.Orbital or MapView.Economy or MapView.Nutrient or MapView.Radiation) || _setupMenuOpen) return;
        var mouse = Mouse.GetState();
        if (IsPointerOverCritterpedia(mouse)) return;
        if (MarketHistoryVisible && _marketHistoryUiBounds.Contains(mouse.Position)) return;
        if (WarHistoryVisible && _warHistoryUiBounds.Contains(mouse.Position)) return;
        if (mouse.Y >= MapViewportHeight || IsPointerOverMapViewChart(mouse) || IsPointerOverWarCharts(mouse) ||
            (!_hudHidden && _toolMenuOpen && (ToolCategoryMenuBounds.Contains(mouse.Position) || ToolChoiceMenuBounds.Contains(mouse.Position))) ||
            (_controlsWindowOpen && _controlsUiBounds.Contains(mouse.Position))) return;
        if (PopulationChartVisible && _populationUiBounds.Contains(mouse.Position))
        {
            if (_populationWindowMode == 3)
                foreach (var link in _villagePopulationLinks)
                    if (link.Bounds.Contains(mouse.Position) && _world.GetPopulationSettlementId(link.Position) == link.VillageId)
                    {
                        _hoveredSettlement = link.Position;
                        _settlementHoverFromPopulationChart = true;
                        break;
                    }
            return;
        }
        if (ScreenToWorld(mouse.X, mouse.Y) is { } tile)
        {
            _hoveredConstructionWorker = _world.GetApeConstructionSite(tile)?.Lumberjack;
            if (EconomyMapView) _hoveredSettlement = _world.GetSettlementHoverOwner(tile);
        }
    }

    private void DrawSettlementHover(Rectangle bounds)
    {
        if (!EconomyMapView || _settlementHoverFromPopulationChart || _hoveredSettlement is not { } owner ||
            _spriteBatch is null || _pixel is null || _hudFont is null) return;
        var label = _world.GetPredatorCullName(owner) is {} predatorCull ? predatorCull :
            _world.GetVampireLairId(owner) is { } lair ? $"Vampire lair #{lair}" :
            _world.GetNecropolis(owner) is { } necropolis
            ? $"Necropolis (Lich #{necropolis.Lich.Value})" : _world.GetApeSettlementName(owner);
        var size = _hudFont.MeasureString(label);
        _spriteBatch.Draw(_pixel, new Rectangle(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, 2),
            SettlementViewColor(_world.GetSettlementBuildingFaction(owner), _world.GetVampireLairId(owner) ?? _world.GetApeVillageId(owner) ?? 0));
        _spriteBatch.DrawString(_hudFont, label, new Vector2(bounds.X + 12, bounds.Y + 10), Color.White,
            0, Vector2.Zero, Math.Min(1f, (bounds.Width - 24) / Math.Max(1f, size.X)),
            Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0);
        var population=$"{_world.GetSettlementPopulation(owner):N0} residents";
        if(_world.HasVampireLair(owner))population+=$" / Blood {_world.GetVampireLairBlood(owner)}/{SimulationWorld.VampireLairBloodCapacity}";
        _spriteBatch.DrawString(_hudFont, population,
            new Vector2(bounds.X + 12, bounds.Y + 34), Color.White);
    }
}
