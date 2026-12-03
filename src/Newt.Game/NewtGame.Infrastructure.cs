using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static readonly Color InfrastructureRoadColor = new(255, 217, 95);
    private static readonly Color InfrastructureBridgeColor = new(190, 153, 61);
    private static readonly Color InfrastructureSeaColor = new(72, 217, 247);
    private static readonly Color InfrastructureTunnelColor = new(255, 143, 72);
    private SimulationWorld? _infrastructureWorld;
    private long _infrastructureTick = -1, _infrastructureRevision = -1;
    private IReadOnlyDictionary<GridPosition, InfrastructureConnections> _infrastructureConnections =
        new Dictionary<GridPosition, InfrastructureConnections>();
    private IReadOnlySet<CritterId> _infrastructureAttackers = new HashSet<CritterId>();

    private InfrastructureConnections InfrastructureAt(GridPosition tile)
    {
        if (_infrastructureWorld != _world || _infrastructureTick != _world.Tick ||
            _infrastructureRevision != _world.TransportRevision)
        {
            _infrastructureWorld = _world;
            _infrastructureTick = _world.Tick;
            _infrastructureRevision = _world.TransportRevision;
            _infrastructureConnections = _world.GetInfrastructureConnections();
            _infrastructureAttackers = _world.GetTraderAttackers();
        }
        return _infrastructureConnections.GetValueOrDefault(tile);
    }

    private bool IsInfrastructureCritter(CritterSnapshot critter)
    {
        InfrastructureAt(critter.Position);
        return critter.Species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor ||
            _world.IsTraderWarrior(critter.Id) || _infrastructureAttackers.Contains(critter.Id);
    }

    private bool IsInfrastructureAttacker(CritterSnapshot critter) =>
        critter.Species is not (CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor) &&
        !_world.IsTraderWarrior(critter.Id) && _infrastructureAttackers.Contains(critter.Id);

    private Color InfrastructureRoadTint(GridPosition tile) =>
        _world.HasRoadBridge(tile) ? InfrastructureBridgeColor : InfrastructureRoadColor;

    private bool IsInfrastructureBuilding(GridPosition tile) =>
        _world.GetApeStructure(tile) is ApeStructureKind.Village or ApeStructureKind.Market or ApeStructureKind.NavalDistrict ||
        _world.GetApeConstructionSite(tile) is { Structure: ApeStructureKind.Market or ApeStructureKind.NavalDistrict } ||
        _world.HasTeleporter(tile);

    private void DrawInfrastructure2D(int screenX, int screenY, GridPosition tile)
    {
        var bounds = new Rectangle(MapOffsetX + screenX * TileSize, MapOffsetY + screenY * TileSize, TileSize, TileSize);
        if (_world.GetApeConstructionSite(tile) is { } construction)
        {
            var size = Math.Max(2, TileSize * 3 / 4);
            var inset = (TileSize - size) / 2;
            DrawConstructionSprite(bounds.X + inset, bounds.Y + inset, size, construction.Progress,
                IsInfrastructureBuilding(tile) ? 1f : 0.18f);
        }
        else if (IsInfrastructureBuilding(tile))
        {
            DrawApeStructure(screenX, screenY, tile);
            DrawTeleporter(screenX, screenY, tile);
        }
        else if (_world.GetApeStructure(tile) is not null || _world.HasNecropolis(tile) ||
            _world.HasVampireLair(tile) || _world.GetWolfDenCharges(tile) is not null || _world.IsCustodianFabricator(tile))
            _spriteBatch!.Draw(_pixel!, new Rectangle(bounds.X + TileSize / 4, bounds.Y + TileSize / 4,
                Math.Max(1, TileSize / 2), Math.Max(1, TileSize / 2)), Color.White * 0.18f);
        var connections = InfrastructureAt(tile);
        Draw(_world.GetRoadConnections(tile), InfrastructureRoadTint(tile));
        Draw(connections.Sea, InfrastructureSeaColor);
        Draw(connections.Tunnel, InfrastructureTunnelColor);

        void Draw(RiverConnection directions, Color color)
        {
            if (directions == RiverConnection.None) return;
            var width = Math.Max(1, TileSize / 5);
            var cx = bounds.Center.X;
            var cy = bounds.Center.Y;
            _spriteBatch!.Draw(_pixel!, new Rectangle(cx - width / 2, cy - width / 2, width, width), color);
            DrawRiverConnections(directions, bounds.X, bounds.Y, cx, cy, width, color);
        }
    }

    private void AddInfrastructure3D(GridPosition tile, int x, int y, float height)
    {
        var connections = InfrastructureAt(tile);
        Draw(_world.GetRoadConnections(tile), InfrastructureRoadTint(tile));
        Draw(connections.Sea, InfrastructureSeaColor);
        Draw(connections.Tunnel, InfrastructureTunnelColor);
        AddConnectionSides3D(x, y, height + 0.065f, connections.Tunnel, InfrastructureTunnelColor, road: true);

        void Draw(RiverConnection directions, Color color)
        {
            if (directions == RiverConnection.None) return;
            foreach (var rect in MapViewScale.RiverChannelRectangles(directions))
            {
                var a = Point(rect.Left, rect.Top);
                var b = Point(rect.Right, rect.Top);
                var c = Point(rect.Right, rect.Bottom);
                var d = Point(rect.Left, rect.Bottom);
                _terrainVertices3D.AddRange([new(a, color), new(b, color), new(c, color),
                    new(a, color), new(c, color), new(d, color)]);
            }
        }

        Vector3 Point(float px, float py) => WorldPoint3D(new Vector3(x + px, height + 0.065f, y + py), new GridPosition(x, y));
    }
}
