using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool TryCommandStructureBounds(GridPosition tile,out Rectangle bounds)
    {
        bounds=default;
        var marker=new CritterSnapshot(default,CritterSpecies.Ape,tile,1,1,false,false,false);
        if(!TryCommandUnitScreenPosition(marker,out _))return false;
        if(!_view3D)
        {
            var location=MapLocation2D(tile);
            bounds=new(MapOffsetX+WrappedScreenX(location.X)*TileSize,
                MapOffsetY+(location.Y-_cameraY)*TileSize,TileSize,TileSize);
            bounds.Inflate(2,2);return true;
        }
        var (view,projection)=Matrices3D();var viewport=Viewport3D();
        var structure=_world.GetApeStructure(tile);
        var farm=structure is ApeStructureKind.Farm or ApeStructureKind.BlightedFarm or ApeStructureKind.RicePaddy or ApeStructureKind.Aquaculture;
        var height=TileHeight3D(tile);var water=WaterElevation3D(tile);
        var top=water is {} elevation?Math.Max(height,ThreeDGeometry.ColumnHeight(elevation)):height;
        var baseHeight=structure is ApeStructureKind.NavalDistrict?ThreeDGeometry.HarborHeight(height,water):IsIce3D(tile)?top+.035f:height;
        var x=_world.Body is WorldBody.Nexus || IsPlanetoid3D?tile.X:tile.X+MathF.Round((_focus3D.X-tile.X)/_world.Width)*_world.Width;
        var p=new Vector3(x+.5f,baseHeight+StructureTileLift3D,tile.Y+.5f);
        var scale=(farm?1:SpriteScale3D)*(IsWalkingCamera?WalkingSpriteScale3D:1);
        Span<Vector3> corners=stackalloc Vector3[4];
        if(farm)
        {
            var half=scale*.5f;
            corners[0]=WorldPoint3D(p+new Vector3(-half,0,-half),tile);corners[1]=WorldPoint3D(p+new Vector3(half,0,-half),tile);
            corners[2]=WorldPoint3D(p+new Vector3(half,0,half),tile);corners[3]=WorldPoint3D(p+new Vector3(-half,0,half),tile);
        }
        else
        {
            var visibleHeight=HasBottomAlignedBuildingSprite(tile)||_world.GetWolfDenCharges(tile) is not null?1f:
                structure is not null?.75f:0;
            var center=visibleHeight>0?WorldPoint3D(p with{Y=baseHeight})+SurfaceUp3D(p.X,p.Z)*(scale*.5f*visibleHeight):
                WorldPoint3D(p)+SurfaceUp3D(p.X,p.Z)*(scale*.5f);
            var camera=Matrix.Invert(view);var right=camera.Right*(scale*.5f);var up=camera.Up*(scale*.5f);
            corners[0]=center-right+up;corners[1]=center+right+up;corners[2]=center+right-up;corners[3]=center-right-up;
        }
        var minimum=new Vector2(float.MaxValue);var maximum=new Vector2(float.MinValue);
        foreach(var corner in corners)
        {
            var point=viewport.Project(corner,projection,view,Matrix.Identity);
            if(point.Z<0 || point.Z>1)return false;
            minimum=Vector2.Min(minimum,new(point.X,point.Y));maximum=Vector2.Max(maximum,new(point.X,point.Y));
        }
        bounds=new((int)MathF.Floor(minimum.X),(int)MathF.Floor(minimum.Y),Math.Max(1,(int)MathF.Ceiling(maximum.X-minimum.X)),Math.Max(1,(int)MathF.Ceiling(maximum.Y-minimum.Y)));
        bounds.Inflate(2,2);return bounds.Intersects(viewport.Bounds);
    }
    // Shared by the renderer and command markers: swimmers must not be lifted to the water surface.
    private float CritterSpriteHeight3D(CritterSnapshot critter)
    {
        var tile=critter.Position;
        var height=TileHeight3D(tile);
        var stands=ThreeDGeometry.StandsOnIce(CritterHabitats.GetHabitat(critter.Species));
        if(_world.HasRoadBridge(tile) && stands)
            height=ThreeDGeometry.RoadHeight(height,WaterElevation3D(tile),shallowsBridge:true);
        if(IsIce3D(tile) && WaterElevation3D(tile) is {} surface && stands)
            height=Math.Max(height,ThreeDGeometry.ColumnHeight(surface)+.035f);
        if(WaterElevation3D(tile) is {} water && IsSurfaceSailor3D(critter))
            height=Math.Max(height,ThreeDGeometry.ColumnHeight(water)+.035f);
        var spriteHeight=height+.025f;
        if(!IsIce3D(tile) && !_world.HasRoadBridge(tile) && IsSurfaceSailor3D(critter) &&
            CritterHabitats.GetHabitat(critter.Species) is not CritterHabitat.Flier && WaterElevation3D(tile) is {} waterline)
            spriteHeight=Math.Max(TileHeight3D(tile)+.025f,ThreeDGeometry.ColumnHeight(waterline)-.12f);
        if(critter.Species is CritterSpecies.Plankton && WaterElevation3D(tile) is {} planktonSurface)
            spriteHeight=Math.Max(TileHeight3D(tile)+.001f,ThreeDGeometry.ColumnHeight(planktonSurface)+(IsIce3D(tile)?0:.015f));
        if(_mapView is not MapView.Nutrient && ShouldFlattenUnderWaterCover3D(critter))
            spriteHeight=ThreeDGeometry.ColumnHeight(WaterElevation3D(tile)!.Value);
        return spriteHeight;
    }

    private void CommandCritterQuad3D(CritterSnapshot critter,Matrix view,Span<Vector3> corners)
    {
        var tile=critter.Position;
        var x=_world.Body is WorldBody.Nexus || IsPlanetoid3D?tile.X:
            tile.X+MathF.Round((_focus3D.X-tile.X)/_world.Width)*_world.Width;
        var p=new Vector3(x+.5f,CritterSpriteHeight3D(critter),tile.Y+.5f);
        var besideCube=StandsBesideFrozenCube(critter);
        if(besideCube)
        {
            var offset=ThreeDGeometry.FrozenCubeNeighbor(critter.Id);
            p+=new Vector3(offset.X,0,offset.Z);
        }
        else
        {
            var offset=ThreeDGeometry.CritterOffset(critter.Id);
            p+=new Vector3(offset.X,0,offset.Z);
        }
        var scale=SpriteScale3D*(IsWalkingCamera?WalkingSpriteScale3D:1);
        var half=scale*.5f;
        var flat=(_mapView is not MapView.Nutrient && ShouldFlattenUnderWaterCover3D(critter)) ||
            critter.Species is CritterSpecies.Plankton or CritterSpecies.Trilobite or CritterSpecies.SeaScorpion;
        if(flat)
        {
            corners[0]=WorldPoint3D(p+new Vector3(-half,0,-half),tile);
            corners[1]=WorldPoint3D(p+new Vector3(half,0,-half),tile);
            corners[2]=WorldPoint3D(p+new Vector3(half,0,half),tile);
            corners[3]=WorldPoint3D(p+new Vector3(-half,0,half),tile);
            return;
        }
        var camera=Matrix.Invert(view);
        var center=WorldPoint3D(p)+SurfaceUp3D(p.X,p.Z)*half;
        var right=camera.Right*half;var up=camera.Up*half;
        if(besideCube)
        {
            var side=ThreeDGeometry.FrozenCubeNeighbor(critter.Id);
            var origin=WorldPoint3D(p,tile);
            var tangent=WorldPoint3D(p+new Vector3(side.RightX,0,side.RightZ),tile)-origin;
            var frame=ThreeDGeometry.FrozenNeighborFrame(Numerics(origin),Numerics(SurfaceUp3D(p.X,p.Z)),Numerics(tangent),scale);
            center=Framework(frame.Center);right=Framework(frame.Right);up=Framework(frame.Up);
        }
        corners[0]=center-right+up;corners[1]=center+right+up;
        corners[2]=center+right-up;corners[3]=center-right-up;
    }

    private bool TryCommandCritterProjection(CritterSnapshot critter,out Vector2 center,out float depth,out Rectangle bounds)
    {
        center=default;depth=0;bounds=default;
        var (view,projection)=Matrices3D();var viewport=Viewport3D();
        Span<Vector3> corners=stackalloc Vector3[4];CommandCritterQuad3D(critter,view,corners);
        var worldCenter=(corners[0]+corners[1]+corners[2]+corners[3])*.25f;
        var projected=viewport.Project(worldCenter,projection,view,Matrix.Identity);
        if(projected.Z<0 || projected.Z>1)return false;
        center=new(projected.X,projected.Y);depth=-Vector3.Transform(worldCenter,view).Z;
        var minimum=new Vector2(float.MaxValue);var maximum=new Vector2(float.MinValue);
        foreach(var point in corners)
        {
            var screen=viewport.Project(point,projection,view,Matrix.Identity);
            if(screen.Z<0 || screen.Z>1)return false;
            minimum=Vector2.Min(minimum,new(screen.X,screen.Y));maximum=Vector2.Max(maximum,new(screen.X,screen.Y));
        }
        bounds=new((int)MathF.Floor(minimum.X),(int)MathF.Floor(minimum.Y),
            Math.Max(1,(int)MathF.Ceiling(maximum.X-minimum.X)),Math.Max(1,(int)MathF.Ceiling(maximum.Y-minimum.Y)));
        return bounds.Intersects(viewport.Bounds);
    }

    private CritterId CommandCritterAtAim(Point pointer)
    {
        PickTile3D(pointer.X,pointer.Y,out var terrainDepth,ignoreIceCover:true);
        var closest=float.PositiveInfinity;var selected=default(CritterId);
        // Use current snapshots, not stale dense indices from the previous render frame.
        foreach(var visible in _visibleCritters3D.Values)
        {
            if(!_world.TryGetCritter(visible.Id,out var unit) || unit.IsHeld || _world.CanCommandSettlementUnit(unit.Id) ||
                !TryCommandCritterProjection(unit,out _,out var depth,out var bounds) || !bounds.Contains(pointer) ||
                depth>=closest)continue;
            if(depth>terrainDepth+.1f)continue;
            selected=unit.Id;closest=depth;
        }
        return selected;
    }
}
