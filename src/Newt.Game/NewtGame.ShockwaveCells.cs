using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly List<VertexPositionColor> _shockwaveWaterVertices3D = [];
    private static bool IsArrivalWave(WaveKind kind) =>
        kind is WaveKind.TeleportArrival or WaveKind.NecromancyArrival or WaveKind.BanishArrival;

    private Color ShockwaveCellColor(GridPosition tile, ImpactWaveSnapshot wave)
    {
        var color = wave.IsComet ? new Color(145, 220, 255, 185) : wave.Kind is WaveKind.Tsunami
            ? new Color(GetOceanColor(_world.GetTemperatureBand(tile)), 90)
            : MagicWaveColor(wave.Kind) ?? (wave.Kind switch
            {
                WaveKind.NecromancyArrival => new Color(195, 215, 125, 210),
                WaveKind.MassTeleport or WaveKind.TeleportArrival => new Color(115, 100, 240, 210),
                _ => new Color(255, 222, 145, 185),
            });
        return RadOverlayColor(color * (IsArrivalWave(wave.Kind) ? 1 - wave.CurrentRadius : 1));
    }

    private void AddShockwaveCell3D(GridPosition owner, int x, int y, float floor, ImpactWaveSnapshot wave)
    {
        var water = wave.Kind is WaveKind.Tsunami;
        var vertices = water ? _shockwaveWaterVertices3D : _shockwaveLightVertices3D;
        var color = ShockwaveCellColor(owner, wave);
        if (water && UsePlanetoidDaylight3D)
        {
            var brightness = PlanetoidTileBrightness3D(owner, AlignedSystemSunDirection());
            color = new Color((byte)(color.R * brightness), (byte)(color.G * brightness), (byte)(color.B * brightness), color.A);
        }
        if (!water) color *= 0.65f;
        Vector3 Point(float dx, float dy, float dz) => WorldPoint3D(new(x + dx, floor + dy, y + dz), owner);
        var a = Point(0, 0, 0); var b = Point(1, 0, 0); var c = Point(1, 0, 1); var d = Point(0, 0, 1);
        var e = Point(0, 1, 0); var f = Point(1, 1, 0); var g = Point(1, 1, 1); var h = Point(0, 1, 1);
        Face(a, b, f, e); Face(b, c, g, f); Face(c, d, h, g); Face(d, a, e, h); Face(e, f, g, h); Face(a, d, c, b);
        void Face(Vector3 first, Vector3 second, Vector3 third, Vector3 fourth) =>
            vertices.AddRange([new(first, color), new(second, color), new(third, color), new(first, color), new(third, color), new(fourth, color)]);
    }
}
