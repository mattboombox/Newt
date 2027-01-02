using Newt.Simulation;

namespace Newt.Game;

/// <summary>Shared finite-map geometry, independent of the graphics device.</summary>
internal static class ThreeDGeometry
{
    internal const float CursorLightRadius = 2.5f;
    internal const float CursorLightBrightness = 0.88f;
    internal static float CursorLightBoost(float brightness, float distanceSquared)
    {
        var falloff = Math.Clamp(1 - Math.Max(0, distanceSquared) / (CursorLightRadius * CursorLightRadius), 0, 1);
        return Math.Max(0, CursorLightBrightness - brightness) * falloff * falloff;
    }

    internal const float TunnelHeight = 1f;

    internal static GridPosition Neighbor(SimulationWorld world, GridPosition tile, GridPosition direction) =>
        world.Body is WorldBody.Planetoid
            ? PlanetoidLayout.Offset(tile, direction.X, direction.Y, PlanetoidLayout.FaceSize(world.Width))
            : new(world.Body is WorldBody.Nexus ? tile.X + direction.X :
                WrapTile(tile.X + direction.X, world.Width), tile.Y + direction.Y);

    internal static GridPosition DirectionToNeighbor(SimulationWorld world, GridPosition tile, GridPosition neighbor) =>
        new GridPosition[] { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) }
            .First(direction => Neighbor(world, tile, direction) == neighbor);

    internal static GridPosition[] TunnelRoute(SimulationWorld world, RoadTunnelEntrance mouth)
    {
        if (world.GetRoadTunnelExit(mouth.Road, mouth.Mountain) != mouth.Exit) return [];
        var route = new List<GridPosition> { mouth.Road, mouth.Mountain };
        while (route.Count <= mouth.Length + 1)
        {
            var current = route[^1];
            var next = new GridPosition[] { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) }
                .Select(direction => Neighbor(world, current, direction))
                .Where(world.Contains).Where(tile => tile != route[^2])
                .Where(tile => tile == mouth.Exit || world.GetRoadTunnelPathEntrances(tile)
                    .Any(entry => entry.Road == mouth.Road && entry.Exit == mouth.Exit)).ToArray();
            if (next.Length != 1) return [];
            route.Add(next[0]);
            if (next[0] == mouth.Exit) return route.ToArray();
        }
        return [];
    }

    internal static float TunnelFloor(SimulationWorld world, RoadTunnelEntrance mouth, float progress) =>
        ColumnHeight(world.GetElevation(mouth.Road)) +
        (ColumnHeight(world.GetElevation(mouth.Exit)) - ColumnHeight(world.GetElevation(mouth.Road))) *
            Math.Clamp(progress, 0, 1) + 0.01f;

    internal static GridPosition TunnelOpeningDirection(SimulationWorld world, RoadTunnelEntrance mouth)
    {
        foreach (var direction in new GridPosition[] { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) })
        {
            var next = world.Body is WorldBody.Planetoid
                ? PlanetoidLayout.Offset(mouth.Mountain, direction.X, direction.Y, PlanetoidLayout.FaceSize(world.Width))
                : new GridPosition(world.Body is WorldBody.Nexus ? mouth.Mountain.X + direction.X :
                    (mouth.Mountain.X + direction.X + world.Width) % world.Width, mouth.Mountain.Y + direction.Y);
            if (next == mouth.Road) return direction;
        }
        return new(0, 1);
    }

    internal static (GridPosition Exit, float Yaw)? PlayerTunnelTravel(SimulationWorld world,
        GridPosition from, GridPosition to, float eyeHeight, float walkingEyeHeight, bool flying, float yaw)
    {
        if (flying || from == to || Math.Abs(eyeHeight - walkingEyeHeight) > 0.4f ||
            world.GetRoadTunnelExit(from, to) is not { } exit) return null;
        var entry = world.GetRoadTunnelEntrances(to).First(mouth => mouth.Road == from);
        var other = new GridPosition[] { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) }
            .Select(direction => world.Body is WorldBody.Planetoid
                ? PlanetoidLayout.Offset(exit, direction.X, direction.Y, PlanetoidLayout.FaceSize(world.Width))
                : new GridPosition(world.Body is WorldBody.Nexus ? exit.X + direction.X :
                    (exit.X + direction.X + world.Width) % world.Width, exit.Y + direction.Y))
            .Where(world.Contains).SelectMany(world.GetRoadTunnelEntrances)
            .First(mouth => mouth.Road == exit && mouth.Exit == from);
        var entryFace = TunnelOpeningDirection(world, entry);
        var exitFace = TunnelOpeningDirection(world, other);
        var rotation = MathF.Atan2(-exitFace.X, -exitFace.Y) - MathF.Atan2(entryFace.X, entryFace.Y);
        var turned = yaw + rotation;
        return (exit, MathF.Atan2(MathF.Sin(turned), MathF.Cos(turned)));
    }

    internal const float CritterSpriteScale = 0.729f;
    internal const float PlayerFallAcceleration = 40f;
    internal const float PlayerTerminalFallSpeed = 24f;

    internal static float HarborHeight(float bedHeight, float? waterElevation) => waterElevation is { } water
        ? Math.Max(bedHeight, ColumnHeight(water) + 0.035f) : bedHeight;

    internal static float ShipwreckHeight(float bedHeight, float? waterElevation, float sinkProgress)
    {
        var surfaceHeight = waterElevation is { } water ? Math.Max(bedHeight, ColumnHeight(water)) : bedHeight;
        return surfaceHeight + (bedHeight - surfaceHeight) * Math.Clamp(sinkProgress, 0, 1) + 0.012f;
    }

    internal static float PlayerGravityScale(SimulationWorld world)=>world.IsShellWorld || world.IsRingHabitat ||
        world.Body is WorldBody.Nexus || world.FloatingPlatforms is not null?1:
        Math.Clamp(world.Body is WorldBody.Planetoid?world.Width/(float)WorldPreset.PlanetoidStandard.Width:
            MathF.Sqrt(world.Width*(float)world.Height/(WorldPreset.Standard.Width*(float)WorldPreset.Standard.Height)),.25f,4);
    internal static float PlayerGravity(SimulationWorld world)=>PlayerFallAcceleration*PlayerGravityScale(world);
    internal static string PlayerGravityName(SimulationWorld world)=>PlayerGravityScale(world) switch
    {<.9f=>"Low",<=1.1f=>"Normal",<4=>"High",_=>"Crushing"};
    internal static System.Numerics.Vector3 WorldGravityUp(SimulationWorld world,System.Numerics.Vector3 surfaceUp,
        System.Numerics.Vector3 velocity,bool guidedArrival)=>guidedArrival && (world.IsShellWorld || world.IsRingHabitat) && velocity.LengthSquared()>1e-12f
        ?-System.Numerics.Vector3.Normalize(velocity):surfaceUp;
    internal static System.Numerics.Vector3 CaptureWorldLaunchVelocity(System.Numerics.Vector3 before,System.Numerics.Vector3 after,
        System.Numerics.Vector3 up,float verticalSpeed,float seconds,float maximumWalkingSpeed)
    {
        if(seconds<=0)return System.Numerics.Vector3.Zero;
        var measured=(after-before)/seconds;
        // Step-up/ground-following corrections are not an impulse from a jet or jump.
        var horizontal=measured-up*System.Numerics.Vector3.Dot(measured,up);
        if(horizontal.LengthSquared()>maximumWalkingSpeed*maximumWalkingSpeed)
            horizontal=System.Numerics.Vector3.Normalize(horizontal)*maximumWalkingSpeed;
        return horizontal+up*verticalSpeed;
    }
    internal static System.Numerics.Vector3 AdvanceWorldVelocity(System.Numerics.Vector3 velocity,System.Numerics.Vector3 thrust,
        System.Numerics.Vector3 up,float gravity,float seconds,bool boosted,bool braking,float maximumSpeed)
    {
        seconds=Math.Clamp(seconds,0,.1f);
        if(braking)
        {
            // X is a positional flight brake: cancel gravity while its jets
            // bleed off momentum, then remain stationary until released.
            velocity*=MathF.Exp(-SystemFlightGeometry.FlightBrakingRate*seconds);
            return velocity.LengthSquared()<.0025f?System.Numerics.Vector3.Zero:velocity;
        }
        var vertical=Math.Clamp(System.Numerics.Vector3.Dot(thrust,up),-1,1);
        var horizontal=thrust-up*vertical;
        if(horizontal.LengthSquared()>1)horizontal=System.Numerics.Vector3.Normalize(horizontal);
        var acceleration=boosted?96f:24f;
        velocity+=(horizontal*acceleration+up*(vertical*(gravity+acceleration)-gravity))*seconds;
        if(velocity.LengthSquared()>maximumSpeed*maximumSpeed)velocity=System.Numerics.Vector3.Normalize(velocity)*maximumSpeed;
        return velocity;
    }
    internal static (float Distance, float Velocity) AdvancePlayerFall(float velocity, float seconds,float gravityScale=1)
    {
        var acceleration=PlayerFallAcceleration*gravityScale;
        velocity = Math.Clamp(velocity, 0, PlayerTerminalFallSpeed);
        var acceleratingTime = Math.Min(seconds, (PlayerTerminalFallSpeed - velocity) / acceleration);
        var distance = velocity * acceleratingTime + 0.5f * acceleration * acceleratingTime * acceleratingTime;
        return (distance + PlayerTerminalFallSpeed * (seconds - acceleratingTime),
            Math.Min(PlayerTerminalFallSpeed, velocity + acceleration * seconds));
    }

    internal static (float X, float Z, float RightX, float RightZ) FrozenCubeNeighbor(CritterId id) =>
        (id.Value & 3) switch
        {
            0 => (0.40f, 0, 0, 1),
            1 => (0, 0.40f, -1, 0),
            2 => (-0.40f, 0, 0, -1),
            _ => (0, -0.40f, 1, 0),
        };

    internal static (System.Numerics.Vector3 Center, System.Numerics.Vector3 Right, System.Numerics.Vector3 Up)
        FrozenNeighborFrame(System.Numerics.Vector3 foot, System.Numerics.Vector3 up,
            System.Numerics.Vector3 tangent, float fullSize)
    {
        up = System.Numerics.Vector3.Normalize(up);
        tangent -= up * System.Numerics.Vector3.Dot(tangent, up);
        var half = fullSize * 0.5f;
        return (foot + up * half, System.Numerics.Vector3.Normalize(tangent) * half, up * half);
    }

    internal static (float X, float Z) CritterOffset(CritterId id)
    {
        // Reserve a gap at tile edges even when adjacent critters lean together.
        var limit = MathF.Min(0.11f, (1f - CritterSpriteScale) * 0.5f);
        var hash = unchecked((uint)id.Value * 747796405u + 2891336453u);
        hash = unchecked(((hash >> (int)((hash >> 28) + 4)) ^ hash) * 277803737u);
        hash = (hash >> 22) ^ hash;
        return (((hash & 0xffff) / 65535f * 2f - 1f) * limit,
            ((hash >> 16) / 65535f * 2f - 1f) * limit);
    }

    private const float GroundRunSpeed = 24f;
    private const float VerticalSpeedBoost = 4f;

    internal static float ColumnHeight(float elevation) => 0.25f + (elevation + 1) * 4;

    internal const float MegaWallClearance = 0.8f;
    internal const float MegaWallMaximumSlope = 0.3f;

    internal static Dictionary<GridPosition, float> MegaWallHeights(SimulationWorld world)
    {
        var heights = new Dictionary<GridPosition, float>();
        var pending = new PriorityQueue<GridPosition, float>();
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            var wall = new GridPosition(x, y);
            if (world.GetTerrain(wall) is not Terrain.MegaWall) continue;
            var height = Math.Max(ColumnHeight(SimulationWorld.MegaWallElevation),
                ColumnHeight(world.HasOceans ? world.SeaLevel : SimulationWorld.MinimumGroundElevation) + MegaWallClearance);
            foreach (var (neighbor, _) in Neighbors(wall))
            {
                if (world.GetTerrain(neighbor) is Terrain.MegaWall || world.IsAtmosphericTile(neighbor) ||
                    world.Body is WorldBody.Nexus && !NexusLayout.Contains(world, neighbor)) continue;
                var ground = TunnelPathHeight(world, neighbor);
                var water = WaterElevation(world.GetSurfaceTerrain(neighbor), world.GetSurfaceWater(neighbor),
                    world.HasOceans, world.SeaLevel, world.GetWaterSurfaceElevation(neighbor));
                if (water is { } surface) ground = Math.Max(ground, ColumnHeight(surface));
                height = Math.Max(height, ground + MegaWallClearance);
            }
            heights[wall] = height;
            pending.Enqueue(wall, -height);
        }
        // Limit the slope along connected walls without lowering mountain clearance.
        while (pending.TryDequeue(out var wall, out var priority))
        {
            if (-priority < heights[wall]) continue;
            foreach (var (neighbor, distance) in Neighbors(wall))
            {
                if (!heights.TryGetValue(neighbor, out var previous)) continue;
                var height = heights[wall] - MegaWallMaximumSlope * distance;
                if (height <= previous + 0.00001f) continue;
                heights[neighbor] = height;
                pending.Enqueue(neighbor, -height);
            }
        }
        return heights;

        IEnumerable<(GridPosition Tile, float Distance)> Neighbors(GridPosition tile)
        {
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var neighbor = world.Body is WorldBody.Planetoid
                    ? PlanetoidLayout.Offset(tile, dx, dy, PlanetoidLayout.FaceSize(world.Width))
                    : new GridPosition(world.Body is WorldBody.Nexus ? tile.X + dx : WrapTile(tile.X + dx, world.Width), tile.Y + dy);
                if (world.Contains(neighbor) && neighbor != tile)
                    yield return (neighbor, dx != 0 && dy != 0 ? MathF.Sqrt(2) : 1);
            }
        }
    }

    internal static float TunnelOpeningHeight(SimulationWorld world, GridPosition mountain, float floor) =>
        TunnelHeight;
    internal static bool PlatformCloudCellAllowed(SimulationWorld world,int x,int y,int cloudFaceSize)
    {
        if(world.FloatingPlatforms is not {} platforms)return true;
        var scale=PlanetoidLayout.FaceSize(world.Width)/(float)cloudFaceSize;
        var left=(int)MathF.Floor(x*scale);var top=(int)MathF.Floor(y*scale);
        var right=(int)MathF.Ceiling((x+1)*scale-.0001f);var bottom=(int)MathF.Ceiling((y+1)*scale-.0001f);
        for(var ty=top;ty<bottom;ty++)for(var tx=left;tx<right;tx++)
        {
            var tile=new GridPosition(tx,ty);
            if(!platforms.Contains(tile) || world.GetTerrain(tile) is Terrain.MegaWall)return false;
        }
        return true;
    }

    internal static float TunnelPathHeight(SimulationWorld world, GridPosition tile)
    {
        var height = ColumnHeight(world.GetElevation(tile));
        foreach (var mouth in world.GetRoadTunnelPathEntrances(tile))
        {
            height = Math.Max(height, ColumnHeight(world.GetElevation(mouth.Mountain)));
            height = Math.Max(height, ColumnHeight(world.GetElevation(mouth.Road)) + TunnelHeight + 0.03f);
        }
        return height;
    }

    internal static float BlackSkyHeight => 5 * ColumnHeight(SimulationWorld.MaximumGroundElevation);

    internal static float PlanetoidSkyPhase(float sunElevation, bool afternoon)
    {
        var angle = MathF.Acos(Math.Clamp(sunElevation, -1, 1)) / MathF.PI;
        return (afternoon, angle <= 0.5f) switch
        {
            (true, true) => 0.14f + 0.52f * angle,
            (false, true) => (1.14f - 0.52f * angle) % 1f,
            (true, false) => 0.40f + 0.47f * (angle - 0.5f),
            _ => 0.88f - 0.49f * (angle - 0.5f),
        };
    }

    internal static float SkyBlackBlend(float eyeHeight, WorldBody body)
    {
        if (body is WorldBody.ONeillCylinder)
            return 0;

        var fadeStart = ColumnHeight(SimulationWorld.MaximumGroundElevation);
        var progress = Math.Clamp((eyeHeight - fadeStart) / (BlackSkyHeight - fadeStart), 0, 1);
        return progress * progress * (3 - 2 * progress);
    }

    internal static bool BoardSpaceView(int width, int depth, float x, float height, float z) =>
        height < 0 || x < 0 || x >= width || z < 0 || z >= depth;

    internal static float BoardDistanceSkyBlackBlend(float distance, float radius)
    {
        var progress = Math.Clamp(distance / Math.Max(1, radius) - 2, 0, 1);
        return progress * progress * (3 - 2 * progress);
    }

    internal static bool NexusSpaceView(SimulationWorld world, float x, float height, float z) =>
        world.Body is WorldBody.Nexus && (height < 0 ||
            !NexusLayout.Contains(world, new GridPosition((int)MathF.Floor(x), (int)MathF.Floor(z))) ||
            SkyBlackBlend(height, WorldBody.Nexus) >= 1);

    internal static float NexusMaximumPetalLift(float radius) => radius * 0.08f;

    internal static float NexusPetalLift(float offsetX, float offsetY, float radius)
    {
        var distanceSquared = (offsetX * offsetX + offsetY * offsetY) / (radius * radius);
        var bend = Math.Clamp((distanceSquared - 0.25f) / 0.75f, 0f, 1f);
        return NexusMaximumPetalLift(radius) * bend * bend;
    }

    internal static float UnderwaterTintOpacity(float eyeHeight, float? waterHeight) =>
        waterHeight is { } surface ? Math.Clamp((surface - eyeHeight) / 0.15f, 0, 1) * 0.28f : 0;

    // Pull the chase camera toward its target before terrain can obscure the player.
    // The caller supplies solid-surface checks in either flat or curved world space.
    internal static System.Numerics.Vector3 ThirdPersonCameraPosition(
        System.Numerics.Vector3 target, System.Numerics.Vector3 lookDirection, float distance,
        Func<System.Numerics.Vector3, bool> blocked)
    {
        var offset = -System.Numerics.Vector3.Normalize(lookDirection) * distance;
        var steps = Math.Max(1, (int)MathF.Ceiling(distance / 0.05f));
        var previous = target;
        for (var i = 1; i <= steps; i++)
        {
            var position = target + offset * (i / (float)steps);
            if (blocked(position)) return previous;
            previous = position;
        }
        return previous;
    }

    internal static float FirstPersonSwimmingHeight(float current, float ground, float? waterSurface,
        bool rising, float seconds, float eyeOffset = 1.2f, float? ceiling = null, bool fastSink = false,
        bool boosted = false)
    {
        var standing = ground + eyeOffset;
        if (waterSurface is not { } water)
            return Math.Max(current + (standing - current) * (1 - MathF.Exp(-12 * seconds)), ground + 0.15f);
        var target = rising ? Math.Max(standing, water + eyeOffset * 0.75f) : standing;
        if (ceiling is { } limit) target = Math.Min(target, limit);
        var speed = rising ? 0.8f : fastSink ? 1.2f : 0.4f;
        if (boosted && (rising || fastSink)) speed *= VerticalSpeedBoost;
        var distance = speed * seconds;
        var floor = ceiling is null ? standing : ground + 0.15f;
        var result = Math.Max(floor, current + Math.Clamp(target - current, -distance, distance));
        return ceiling is { } top ? Math.Min(result, top) : result;
    }

    internal static (float Height, bool Flying) FirstPersonFlightHeight(float current, float ground,
        float? waterSurface, bool flying, bool rising, bool fastSink, float seconds, float maximumHeight,
        float eyeOffset = 1.2f, float? iceCeiling = null, bool boosted = false, float? fallingDistance = null,float flightSpeedScale=1,bool controlledDescent=false)
    {
        var standing = ground + eyeOffset;
        var landingHeight = waterSurface is { } water
            ? Math.Max(standing, water + eyeOffset * 0.75f)
            : standing;
        if (iceCeiling is not null ||
            (!flying && (!rising || waterSurface is not null && current < landingHeight) &&
                !(fallingDistance is not null && current > landingHeight + 0.001f)))
        {
            return (FirstPersonSwimmingHeight(current, ground, waterSurface, rising, seconds,
                eyeOffset, iceCeiling, fastSink, boosted), false);
        }

        var speed = rising ? WorldFlightThrustSpeed(boosted,flightSpeedScale) : controlledDescent
            ? -WorldFlightThrustSpeed(boosted,flightSpeedScale) : fastSink ? -6f : -2f;
        if (boosted && fastSink && !rising && !controlledDescent) speed *= VerticalSpeedBoost;
        var change = !rising && !controlledDescent && fallingDistance is { } fall ? -fall : speed * seconds;
        var height = Math.Clamp(current + change,
            landingHeight, Math.Max(landingHeight, maximumHeight));
        return (height, height > landingHeight);
    }

    // Keep the eye clear of the axis, where the two camera frames share the same position.
    internal static float RingFlightCeiling(int width) => RingGeometry.Radius(width) - 0.1f;

    internal static float? RingFlightCrossing(float x, int width, float previousHeight, float height)
    {
        var ceiling = RingFlightCeiling(width);
        return previousHeight < ceiling && height >= ceiling ? WrapCamera(x + width / 2f, width) : null;
    }

    internal enum IceEntry { Above, Below, Blocked }

    internal static IceEntry FirstPersonIceEntry(float eye, float bed, float surface,
        bool walkingOnIce, bool alreadyUnderIce)
    {
        if (!alreadyUnderIce && (walkingOnIce || eye >= surface + 0.035f))
            return IceEntry.Above;
        // Leave clearance for the camera's near plane below the slab's underside.
        var ceiling = surface - 0.06f;
        return eye <= ceiling && bed + 0.15f <= ceiling ? IceEntry.Below : IceEntry.Blocked;
    }

    internal readonly record struct ConnectionSideSegment(
        int FaceX, int FaceY, int TargetX, int TargetY, float Start, float End, RiverConnection Connection);

    internal static readonly (RiverConnection Flag, int X, int Y)[] ConnectionDirections =
    [
        (RiverConnection.North, 0, -1), (RiverConnection.NorthEast, 1, -1),
        (RiverConnection.East, 1, 0), (RiverConnection.SouthEast, 1, 1),
        (RiverConnection.South, 0, 1), (RiverConnection.SouthWest, -1, 1),
        (RiverConnection.West, -1, 0), (RiverConnection.NorthWest, -1, -1),
    ];

    internal static float RiverSideBottom(float targetHeight, float adjacentHeight, float? waterElevation) =>
        Math.Max(Math.Max(targetHeight, adjacentHeight),
            waterElevation is { } water ? ColumnHeight(water) : float.MinValue);

    internal static (int X, int Y) BeachwardWaveDirection(
        RiverConnection beaches, RiverConnection ocean, RiverConnection shallows)
    {
        // Where two banks flank a shallow inlet, carry the swell inland along the channel.
        for (var i = 0; i < ConnectionDirections.Length; i += 2)
        {
            var (flag, dx, dy) = ConnectionDirections[i];
            var opposite = ConnectionDirections[(i + 4) % 8].Flag;
            var banks = ConnectionDirections[(i + 2) % 8].Flag | ConnectionDirections[(i + 6) % 8].Flag;
            if ((shallows & flag) != 0 && (ocean & opposite) != 0 && (beaches & banks) == banks)
                return (dx, dy);
        }

        var bestDirection = (0, 0);
        var bestScore = -1;
        for (var i = 0; i < ConnectionDirections.Length; i++)
        {
            var (flag, dx, dy) = ConnectionDirections[i];
            if ((beaches & flag) == 0)
                continue;

            // Prefer the nearest beach. At a corner, let the ocean-facing edge win,
            // then prefer the edge with more beach continuing to either side.
            var score = dx == 0 || dy == 0 ? 8 : 0;
            var opposite = ConnectionDirections[(i + 4) % 8].Flag;
            if ((ocean & opposite) != 0) score += 4;
            if ((beaches & ConnectionDirections[(i + 7) % 8].Flag) != 0) score++;
            if ((beaches & ConnectionDirections[(i + 1) % 8].Flag) != 0) score++;
            if (score <= bestScore)
                continue;

            bestScore = score;
            bestDirection = (dx, dy);
        }
        return bestDirection;
    }

    internal static IEnumerable<ConnectionSideSegment> ConnectionSideSegments(RiverConnection connections)
    {
        const float width = 1f / 3;
        foreach (var (flag, dx, dy) in ConnectionDirections)
        {
            if ((connections & flag) == 0) continue;
            if (dx == 0 || dy == 0)
                yield return new(dx, dy, dx, dy, 0.5f - width / 2, 0.5f + width / 2, flag);
            else
            {
                // Diagonal top artwork reaches a corner along both adjoining faces.
                yield return new(dx, 0, dx, dy, dy < 0 ? 0 : 1 - width, dy < 0 ? width : 1, flag);
                yield return new(0, dy, dx, dy, dx < 0 ? 0 : 1 - width, dx < 0 ? width : 1, flag);
            }
        }
    }

    internal static float RoadHeight(float bedHeight, float? waterElevation, bool shallowsBridge) =>
        shallowsBridge && waterElevation is { } water
            // Ice sheets sit 0.035 above the water; keep decks above the sheet.
            ? Math.Max(bedHeight + 0.01f, ColumnHeight(water) + 0.045f)
            : bedHeight + 0.01f;

    internal static float RoadSideBottom(float targetHeight, float adjacentHeight,
        float? waterElevation, bool targetIsBridge) =>
        Math.Max(RoadHeight(targetHeight, waterElevation, targetIsBridge), adjacentHeight);

    internal static System.Numerics.Vector2 SunDirection(float skyPhase)
    {
        // Dawn at .88, noon at .14, sunset at .40, matching the sky palette.
        var daylight = (skyPhase + 0.12f) % 1f;
        var angle = daylight <= 0.52f
            ? daylight / 0.52f * MathF.PI
            : MathF.PI + (daylight - 0.52f) / 0.48f * MathF.PI;
        return new System.Numerics.Vector2(MathF.Cos(angle), MathF.Sin(angle));
    }

    // Match the vertical world span of the 2D view with the 45-degree 3D lens.
    internal static float OverheadDistance(int viewportHeight, int pixelsPerTile) =>
        viewportHeight / (2 * MathF.Tan(MathF.PI / 8) * pixelsPerTile);

    internal static float MaximumZoomDistance(int viewportHeight, int minimumPixelsPerTile) =>
        Math.Max(180, OverheadDistance(viewportHeight, minimumPixelsPerTile));

    internal static float MaximumWorldOrbitDistance(SimulationWorld world)
    {
        if (world.IsRingHabitat) return RingGeometry.MaximumOrbitDistance(world.Width, world.Height);
        if (world.Body is WorldBody.Planetoid) return Math.Max(180, (PlanetoidGeometry.Radius(world.Width) + 14) * 8);
        return Math.Max(180, 4 * MathF.Sqrt((float)world.Width * world.Width + (float)world.Height * world.Height));
    }

    internal static float FarClipDistance(float cameraDistance) => Math.Max(180, cameraDistance) * 2.2f;

    internal const int RenderDistanceLevels = 4;

    internal static float FullWorldRenderDistance(int width, int length, bool cylindrical, float cameraDistance = 0)
    {
        var crossSpan = cylindrical ? RingGeometry.Radius(width) * 2 : width;
        return MathF.Sqrt((float)length * length + crossSpan * crossSpan) + cameraDistance + 16f;
    }

    internal static float WorldRenderDistance(SimulationWorld world, float minimumRange, int level,
        float cameraDistance = 0)
    {
        var fullRange = FullWorldRenderDistance(world.Width, world.Height, world.IsRingHabitat, cameraDistance);
        if (world.Body == WorldBody.Nexus)
            fullRange += NexusMaximumPetalLift(NexusLayout.Radius(world));
        if (world.Body == WorldBody.Planetoid)
            fullRange = 2 * (PlanetoidGeometry.Radius(world.Width) + 32f) + cameraDistance;
        return RenderDistance(Math.Max(minimumRange, fullRange), level);
    }

    internal static float RenderDistance(float maximum, int level)
    {
        return maximum / (1 << Math.Clamp(level, 0, RenderDistanceLevels - 1));
    }

    internal static System.Numerics.Vector3 LookDirection(float yaw, float pitch) => new(
        -MathF.Sin(yaw) * MathF.Cos(pitch), -MathF.Sin(pitch), -MathF.Cos(yaw) * MathF.Cos(pitch));

    internal static System.Numerics.Vector2 WalkingStep(float yaw, float forward, float right, float seconds, bool running)
    {
        var movement = new System.Numerics.Vector2(-MathF.Sin(yaw), -MathF.Cos(yaw)) * forward +
            new System.Numerics.Vector2(MathF.Cos(yaw), -MathF.Sin(yaw)) * right;
        if (movement.LengthSquared() > 1) movement = System.Numerics.Vector2.Normalize(movement);
        return movement * Math.Clamp(seconds, 0, 0.1f) * (running ? GroundRunSpeed : 3.5f);
    }

    internal static int NearestZoomIndex(float pixelsPerTile, ReadOnlySpan<int> levels)
    {
        var best = 0;
        var error = float.MaxValue;
        for (var i = 0; i < levels.Length; i++)
        {
            var difference = Math.Abs(MathF.Log(levels[i] / Math.Max(0.001f, pixelsPerTile)));
            if (difference < error) { error = difference; best = i; }
        }
        return best;
    }

    internal static float WrapCamera(float focus, int size) => (focus % size + size) % size;

    internal static int WrapTile(int coordinate, int size) => (coordinate % size + size) % size;

    internal static bool PlayerCanEnterNexusTile(SimulationWorld world, GridPosition tile) =>
        NexusLayout.ContainsAirspace(world, tile);

    internal static bool PlayerUsesOpenAirMovement(SimulationWorld world, GridPosition tile) =>
        world.Contains(tile) && (ShellWorldLayout.IsOpening(world,tile) || world.Body == WorldBody.Nexus && !NexusLayout.Contains(world, tile));

    internal static bool PlayerOutsideHabitat(SimulationWorld world, float x, float y) =>
        world.IsShellWorld?ShellWorldLayout.IsOpening(world,new((int)MathF.Floor(x),(int)MathF.Floor(y))):world.Body is WorldBody.Nexus
            ? !world.Contains(new((int)MathF.Floor(x), (int)MathF.Floor(y))) ||
                !NexusLayout.Contains(world, new((int)MathF.Floor(x), (int)MathF.Floor(y)))
            : world.Body is not WorldBody.Planetoid && (y < 0 || y >= world.Height);

    internal const float PlayerSystemFallHeight = -64;
    internal const float PlayerSystemFlightHeight = 512;
    internal const float CylinderFlightExitClearance = 8;
    internal static bool PlayerLeavesCylinder(SimulationWorld world,float axialPosition,float eyeHeight) =>
        world.Body is WorldBody.ONeillCylinder &&
        (axialPosition < -CylinderFlightExitClearance || axialPosition > world.Height+CylinderFlightExitClearance ||
            eyeHeight < -CylinderFlightExitClearance);
    internal const float WorldThrusterJumpClearance=2;
    internal static bool WorldThrustersVisible(bool flying,bool submerged,float eyeHeight,float ground,
        float? waterSurface,float eyeOffset,bool accelerating,bool falling,bool outsideHabitat=false)=>flying && !submerged && accelerating && !falling &&
        (outsideHabitat || eyeHeight-eyeOffset-Math.Max(ground,waterSurface??ground)>WorldThrusterJumpClearance);
    internal static float FarthestWorldArrivalHeight(SimulationWorld world,float nexusLift=0)
    {
        // Scale entry clearance with the body instead of using the exit ceiling.
        var radius=world.IsRingHabitat?RingGeometry.Radius(world.Width):PlanetoidGeometry.Radius(world.Width);
        if(world.IsShellWorld || world.IsRingHabitat)return -Math.Clamp(radius*.15f,4,24);
        var height=world.Body is WorldBody.Planetoid?Math.Clamp(radius*.15f,16,96):32;
        return Math.Max(0,height-(world.Body is WorldBody.Nexus?nexusLift:0));
    }
    internal static System.Numerics.Vector2 InsetBoardFlightPosition(System.Numerics.Vector2 position,int width,int height)
    {
        var insetX=Math.Min(24,width*.25f);var insetY=Math.Min(24,height*.25f);
        return new(Math.Clamp(position.X,insetX,width-insetX),Math.Clamp(position.Y,insetY,height-insetY));
    }
    internal static float AdvanceExteriorArrivalHeight(float height,bool rising,bool descending,float seconds,bool boosted,float scale)=>
        height+(rising?1:descending?-1:0)*WorldFlightThrustSpeed(boosted,scale)*Math.Clamp(seconds,0,.1f);

    internal static float? FlightSurfaceContact(float before,float next,float ground,bool exterior)=>
        exterior?before<-.1f && next>=-.1f?-.1f:null:
        before>=ground && next<=ground?ground:null;

    internal const float WorldFlightAccelerationSeconds=5;
    internal const float MaximumWorldFlightSpeedScale=10;
    internal static float AdvanceWorldFlightAcceleration(float elapsed,bool airborne,bool moving,float seconds)=>
        airborne && moving?Math.Min(WorldFlightAccelerationSeconds,elapsed+Math.Clamp(seconds,0,.1f)):0;
    internal static float WorldFlightSpeedScale(float elapsed)=>1+
        Math.Clamp(elapsed/WorldFlightAccelerationSeconds,0,1)*(MaximumWorldFlightSpeedScale-1);
    internal static float WorldFlightThrustSpeed(bool boosted,float scale)=>(boosted?GroundRunSpeed:6f)*scale;
    internal static float PlayerOpenAirHeight(float current, bool rising, float seconds, float maximumHeight, bool boosted,float flightSpeedScale=1) =>
        rising ? Math.Min(Math.Max(current, maximumHeight), current + WorldFlightThrustSpeed(boosted,flightSpeedScale)*seconds) : current;
    internal static System.Numerics.Vector2 PlayerSpawnPosition(SimulationWorld world,
        System.Numerics.Vector2 position)
    {
        if(world.FloatingPlatforms is {} platforms)
        {
            var current=new GridPosition((int)MathF.Floor(position.X),(int)MathF.Floor(position.Y));
            if(platforms.Contains(current) && world.GetTerrain(current) is not Terrain.MegaWall)return position;
            var direction=PlanetoidLayout.Direction(position.X,position.Y,PlanetoidLayout.FaceSize(world.Width),
                PlanetoidLayout.FaceAt(position.X,position.Y,PlanetoidLayout.FaceSize(world.Width)));
            var center=platforms.Centers.MaxBy(center=>System.Numerics.Vector3.Dot(direction,platforms.DirectionAt(center)));
            return new(center.X+.5f,center.Y+.5f);
        }
        var tile = new GridPosition((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y));
        if (world.Body is not WorldBody.Nexus || NexusLayout.Contains(world, tile))
            return position;

        var nearest = float.MaxValue;
        var spawn = position;
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            if (!NexusLayout.Contains(world, new GridPosition(x, y))) continue;
            var candidate = new System.Numerics.Vector2(x + 0.5f, y + 0.5f);
            var distance = System.Numerics.Vector2.DistanceSquared(candidate, position);
            if (distance >= nearest) continue;
            nearest = distance;
            spawn = candidate;
        }
        return spawn;
    }

    internal static int FirstVisibleCopy(int tile, int minimum, int size) =>
        tile + (int)Math.Ceiling((minimum - tile) / (double)size) * size;

    internal static int FirstVisibleChunkCopy(int start, int length, int minimum, int size) =>
        FirstVisibleCopy(start + length - 1, minimum, size) - length + 1;

    internal static (int Left, int Right) SingleMapSpan(int left, int right, float focus, int width)
    {
        if (right - left <= width) return (left, right);
        var start = Math.Clamp((int)MathF.Floor(focus) - width / 2, left, right - width);
        return (start, start + width);
    }

    internal static bool IsIce(Terrain terrain, SurfaceWaterKind water, Biome biome) =>
        terrain == Terrain.Ice || water == SurfaceWaterKind.FreshwaterLake && biome is Biome.Arctic or Biome.FrozenLake;

    internal static float? WaterElevation(Terrain terrain, SurfaceWaterKind water,
        bool hasOceans, float seaLevel, float? lakeLevel) =>
        water == SurfaceWaterKind.FreshwaterLake ? lakeLevel : hasOceans && terrain is
            Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice ? seaLevel : null;

    internal static bool StandsOnIce(CritterHabitat habitat) => habitat is
        CritterHabitat.LandDweller or CritterHabitat.Flier or CritterHabitat.LandAndWaterDweller;

    internal static bool FlattensUnderWaterCover(CritterHabitat habitat, bool surfaceSailor,
        bool ice, bool bridge, float clearance) =>
        !surfaceSailor && !StandsOnIce(habitat) && (bridge || ice && clearance < 1f);

    internal static bool IsSurfaceSailor(CritterSpecies species, bool colonist, bool pirate, bool veteran) =>
        colonist || pirate || veteran || species is CritterSpecies.Custodian or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or
            CritterSpecies.ApeTraderSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeChieftain or
            CritterSpecies.ApeBomber or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeRoyalGuard;

    internal static (System.Numerics.Vector3 Right, System.Numerics.Vector3 Up) BillboardBasis(
        System.Numerics.Vector3 towardCamera, System.Numerics.Vector3 fallbackRight)
    {
        var normal = towardCamera.LengthSquared() > 0.000001f
            ? System.Numerics.Vector3.Normalize(towardCamera) : System.Numerics.Vector3.UnitZ;
        var right = System.Numerics.Vector3.Cross(System.Numerics.Vector3.UnitY, normal);
        if (right.LengthSquared() < 0.000001f) right = fallbackRight;
        right = System.Numerics.Vector3.Normalize(right);
        return (right, System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(normal, right)));
    }

    // Returns the first visible face, including sides of taller columns.
    internal static float? IntersectColumn(float ox, float oy, float oz,
        float dx, float dy, float dz, int x, int y, float height)
    {
        var near = 0f;
        var far = float.PositiveInfinity;
        bool Slab(float origin, float direction, float minimum, float maximum)
        {
            if (Math.Abs(direction) < 0.000001f) return origin >= minimum && origin <= maximum;
            var a = (minimum - origin) / direction;
            var b = (maximum - origin) / direction;
            near = Math.Max(near, Math.Min(a, b));
            far = Math.Min(far, Math.Max(a, b));
            return near <= far;
        }
        return Slab(ox, dx, x, x + 1) && Slab(oy, dy, 0, height) && Slab(oz, dz, y, y + 1)
            ? near : null;
    }
}
