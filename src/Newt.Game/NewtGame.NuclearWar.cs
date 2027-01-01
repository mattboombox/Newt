using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private Texture2D? _nuclearBomberSprite, _nuclearBomberFlashSprite;
    private Texture2D? _nuclearPirateSprite, _nuclearPirateFlashSprite;

    private bool StartSelectedWar(GridPosition attacker, GridPosition defender, bool bloodWar) =>
        CurrentTool is WorldTool.NuclearWar ? _world.TryStartNuclearWar(attacker, defender)
            : _world.TryStartApeWar(attacker, defender, bloodWar);

    private void ShowNuclearWarDetonation(GridPosition tile)
    {
        PlayImpactSound();
        _nuclearBlooms.Add(new(_world, tile, 1));
    }

    private void ShowNuclearWarMissile(NuclearWarMissile strike)
    {
        var from = MapLocation2D(strike.Source);
        var to = MapLocation2D(strike.Target);
        var mapOrigin = new Vector2(from.X + 0.5f, from.Y + 0.5f);
        var mapTarget = new Vector2(to.X + 0.5f, to.Y + 0.5f);
        if (WrapsMapX) mapTarget.X += MathF.Round((mapOrigin.X - mapTarget.X) / MapWidth2D) * MapWidth2D;
        var origin = new Vector3(mapOrigin, ProjectileSurfaceHeight(strike.Source) + 0.8f);
        var target = new Vector3(mapTarget, ProjectileSurfaceHeight(strike.Target) + 0.035f);
        var up = Vector3.UnitZ;
        if (_view3D)
        {
            origin = ProjectileTarget3D(strike.Source);
            target = ProjectileTarget3D(strike.Target);
            var local = LocalPoint3D(origin);
            up = SurfaceUp3D(local.X, local.Z);
            origin += up * 0.8f;
        }
        var radius = _view3D && IsPlanetoid3D ? PlanetoidGeometry.Radius(_world.Width) : 0;
        var flight = new GuidedMissileFlight(Numerics(origin), Numerics(up), Numerics(target), radius, preciseGuidance: true);
        // Measure the cosmetic path once, then synchronize it to simulation time.
        // Rendering never applies damage, even when a frame skips the entire flight.
        var probe = new GuidedMissileFlight(Numerics(origin), Numerics(up), Numerics(target), radius, preciseGuidance: true);
        while (!probe.Arrived && probe.Age < 60) probe.Advance(0.1f);
        var duration = (strike.ImpactTick - strike.LaunchTick) / (float)SimulationWorld.TicksPerSecond;
        _rifleShots.Add(new(strike.Target, _view3D, origin, target, mapOrigin, mapTarget, new(0, shockwave: true))
        {
            Missile = flight, NuclearMegatons = 1, WarMissile = strike,
            WarFlightScale = probe.Age / duration,
        });
        try
        {
            if (_missileSounds.Count > 0)
                _missileSounds[Random.Shared.Next(_missileSounds.Count)].Play(0.8f, 0, 0);
        }
        catch (NoAudioHardwareException) { }
    }
}
