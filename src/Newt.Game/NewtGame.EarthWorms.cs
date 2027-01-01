using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private const float EarthWormBurrowSeconds=1.2f;
    private readonly record struct EarthWormBurrowVisual(SimulationWorld World,GridPosition From,double BornAt);
    private readonly Dictionary<CritterId,EarthWormBurrowVisual> _earthWormBurrows=[];
    private readonly List<CritterId> _expiredEarthWormBurrows=[];
    private double _earthWormBurrowSeconds;
    private int _earthWormDirtParticlesRemaining;

    private void ShowEarthWormBurrow(CritterId id,GridPosition from,GridPosition to)
    {
        // Fast simulation may move again before a visual finishes. Keep its sink
        // phase; the draw pass follows the live emergence position.
        if(_earthWormBurrows.TryGetValue(id,out var previous) && ReferenceEquals(previous.World,_world) &&
            _earthWormBurrowSeconds-previous.BornAt<EarthWormBurrowSeconds)
        {return;}
        // Off-screen effects must not consume slots needed by visible worms.
        // Track every visible burrow; only its optional particle detail is budgeted.
        var pose=new CritterSnapshot(id,CritterSpecies.EarthWorm,from,1,1,false,false,false);
        if(!TryEarthWormBurrowBounds(pose,out _) && !TryEarthWormBurrowBounds(pose with{Position=to},out _))return;
        _earthWormBurrows[id]=new(_world,from,_earthWormBurrowSeconds);
    }
    private bool IsEarthWormBurrowing(CritterSnapshot critter)=>critter.Species is CritterSpecies.EarthWorm && !critter.IsHeld &&
        _earthWormBurrows.TryGetValue(critter.Id,out var visual) && ReferenceEquals(visual.World,_world) &&
        _earthWormBurrowSeconds-visual.BornAt<EarthWormBurrowSeconds;

    private void UpdateEarthWormBurrows(float elapsed)
    {
        _earthWormBurrowSeconds+=elapsed;_expiredEarthWormBurrows.Clear();
        foreach(var (id,visual) in _earthWormBurrows)
            if(!ReferenceEquals(visual.World,_world) || _earthWormBurrowSeconds-visual.BornAt>=EarthWormBurrowSeconds ||
                !_world.TryGetCritter(id,out var worm) || worm.Species is not CritterSpecies.EarthWorm || worm.IsHeld)
                _expiredEarthWormBurrows.Add(id);
        foreach(var id in _expiredEarthWormBurrows)_earthWormBurrows.Remove(id);
    }

    private void DrawEarthWormBurrows()
    {
        if(_spriteBatch is null || _pixel is null || MapViewActive && !DataViewShowsObjects)return;
        _earthWormDirtParticlesRemaining=1024;
        if(_playerImpactTile is not null)
        {
            var age=(float)(_earthWormBurrowSeconds-_playerImpactAt);
            if(age>.6f)_playerImpactTile=null;
            else DrawPlayerFlightImpact(age);
        }
        foreach(var (id,visual) in _earthWormBurrows)
        {
            if(!_world.TryGetCritter(id,out var worm) || !IsEarthWormBurrowing(worm))continue;
            var age=(float)(_earthWormBurrowSeconds-visual.BornAt);
            // A normal crawl can follow the hop before a fast-speed effect ends.
            var tile=age<.6f?visual.From:worm.Position;
            var pose=worm with{Position=tile};
            if(TryEarthWormBurrowBounds(pose,out var bounds))
            {
                var visible=age<.32f?1-age/.32f:age<.6f?0:Math.Clamp((age-.6f)/.32f,0,1);
                var (sprite,_)=GetCritterDrawSprites(worm);
                if(sprite is not null && visible>0)
                {
                    var height=Math.Max(1,(int)(bounds.Height*visible));
                    var sourceHeight=Math.Clamp((int)(sprite.Height*visible),1,sprite.Height);
                    var destination=new Rectangle(bounds.X,bounds.Bottom-height,bounds.Width,height);
                    _spriteBatch.Draw(sprite,destination,new Rectangle(0,0,sprite.Width,sourceHeight),WithSpriteBrightness(Color.White,EarthWormBurrowBrightness(tile)));
                }
            }
            DrawEarthWormDirt(pose with{Position=visual.From},age);
            DrawEarthWormDirt(pose with{Position=worm.Position},age-.6f);
        }
    }
    private bool TryEarthWormBurrowBounds(CritterSnapshot pose,out Rectangle bounds)
    {
        bounds=default;
        if(!TryCommandUnitScreenPosition(pose,out _))return false;
        if(_view3D)return TryCommandCritterProjection(pose,out _,out _,out bounds);
        var location=MapLocation2D(pose.Position);
        bounds=new(MapOffsetX+WrappedScreenX(location.X)*TileSize,
            MapOffsetY+(location.Y-_cameraY)*TileSize,TileSize,TileSize);
        return true;
    }
    private void DrawEarthWormDirt(CritterSnapshot pose,float age)
    {
        if(age<0 || age>.6f || _earthWormDirtParticlesRemaining<=0 || !TryEarthWormBurrowBounds(pose,out var bounds))return;
        var progress=age/.6f;var size=Math.Clamp(bounds.Width/12,1,6);
        var tile=pose.Position;
        var brightness=EarthWormBurrowBrightness(tile);
        var (view,projection)=_view3D?Matrices3D():(Matrix.Identity,Matrix.Identity);
        for(var particle=0;particle<8 && _earthWormDirtParticlesRemaining>0;particle++)
        {
            _earthWormDirtParticlesRemaining--;
            var angle=particle*MathHelper.TwoPi/8;
            var spread=progress*.45f;
            var rise=WeatherVisuals.SpringRise(progress*.73f)*1.5f;
            Vector2 point;
            if(_view3D)
            {
                var x=IsPlanetoid3D || _world.Body is WorldBody.Nexus?tile.X:tile.X+MathF.Round((_focus3D.X-tile.X)/_world.Width)*_world.Width;
                var local=new Vector3(x+.5f+MathF.Cos(angle)*spread,TileHeight3D(tile)+.03f+rise,tile.Y+.5f+MathF.Sin(angle)*spread);
                var projected=Viewport3D().Project(WorldPoint3D(local,tile),projection,view,Matrix.Identity);
                if(projected.Z<0 || projected.Z>1)continue;
                point=new(projected.X,projected.Y);
            }
            else point=new(bounds.Center.X+MathF.Cos(angle)*spread*TileSize,
                bounds.Center.Y+(MathF.Sin(angle)*spread*.35f-rise)*TileSize);
            var color=particle%3==0?new Color(145,148,150):particle%2==0?new Color(116,79,47):new Color(83,58,39);
            _spriteBatch!.Draw(_pixel!,new Rectangle((int)point.X,(int)point.Y,size,size),WithSpriteBrightness(color,brightness)*(1-progress*.7f));
        }
    }
    private float EarthWormBurrowBrightness(GridPosition tile)
    {
        if(!_view3D)return 1;
        var (view,_)=Matrices3D();var eye=Matrix.Invert(view).Translation;
        var (_,sun,_)=SkyAtCamera3D(eye);
        var brightness=1f;
        if(UsePlanetoidDaylight3D)brightness=PlanetoidTileBrightness3D(tile,sun);
        else if(_dayNightCycleEnabled && !MapViewActive)
        {
            var up=_world.IsShellWorld?Matrix.Invert(view).Up:SurfaceUp3D(_focus3D.X,_focus3D.Y);
            brightness=_world.IsShellWorld || HasDarkHostCentralSun3D || _world.Body is WorldBody.ONeillCylinder?
                InternalWorldLightBrightness3D:MathHelper.SmoothStep(.34f,1,(Vector3.Dot(sun,up)+.28f)/.50f);
            brightness=MathHelper.Lerp(.34f,brightness,StellarDaylight3D);
        }
        return CursorLitBrightness(tile,brightness*ThickSurfaceBrightness3D);
    }
}
