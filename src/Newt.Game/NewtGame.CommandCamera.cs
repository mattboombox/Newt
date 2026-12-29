using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool CommandCritterWalkingCamera=>IsWalkingCamera && SettlementCommandActive && _world.CommandedCritter is not null;

    private void InitializeCommandCritterCamera()
    {
        if(_world.CommandedCritter is not {} id || !_world.TryGetCritter(id,out var unit))return;
        _focus3D=new(unit.Position.X+.5f,unit.Position.Y+.5f);
        _firstPersonEyeHeight=InitialFirstPersonEyeHeight(_focus3D);
        _firstPersonEyeHeight=InitialCommandCritterEyeHeight(unit);
        _world.SetCommandCritterMovement(default(GridPosition));
        _commandDragging=false;
        _commandStatus="WASD: move; left click: attack";
    }

    private void HandleCommandCritterWalking(KeyboardState keyboard,float seconds)
    {
        if(_world.CommandedCritter is not {} id || !_world.TryGetCritter(id,out var unit))return;
        var forward=(keyboard.IsKeyDown(Keys.W)?1:0)-(keyboard.IsKeyDown(Keys.S)?1:0);
        var right=(keyboard.IsKeyDown(Keys.D)?1:0)-(keyboard.IsKeyDown(Keys.A)?1:0);
        var step=ThreeDGeometry.WalkingStep(_yaw3D,forward,right,1,false);
        var direction=new Vector2(step.X,step.Y);
        if(IsPlanetoid3D && direction.LengthSquared()>0)
        {
            // Input is relative to the smoothed camera, even while it crosses an atlas seam.
            var (east,_,south)=CommandCameraFrame(_focus3D);
            var (tileEast,_,tileSouth)=PlanetoidGeometry.Frame(unit.Position.X+.5f,unit.Position.Y+.5f,_world.Width);
            var heading=east*direction.X+south*direction.Y;
            direction=new(System.Numerics.Vector3.Dot(heading,tileEast),System.Numerics.Vector3.Dot(heading,tileSouth));
        }
        var angle=MathF.Atan2(direction.Y,direction.X);
        var octant=(int)MathF.Round(angle/(MathF.PI/4));
        var requested=direction.LengthSquared()<.0001f?default:
            new GridPosition((int)MathF.Round(MathF.Cos(octant*MathF.PI/4)),(int)MathF.Round(MathF.Sin(octant*MathF.PI/4)));
        _world.SetCommandCritterMovement(requested);

        // Only camera state is interpolated. The simulation critter remains on whole tiles.
        var target=new Vector2(unit.Position.X+.5f,unit.Position.Y+.5f);
        var amount=1-MathF.Exp(-16*seconds);
        if(IsPlanetoid3D)
        {
            var (east,up,south)=CommandCameraFrame(_focus3D);
            var (_,targetUp,_)=CommandCameraFrame(target);
            var nextUp=System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Lerp(up,targetUp,amount));
            // Shell frames face inward; the atlas mapping always takes the outward normal.
            var atlas=PlanetoidLayout.AtlasPosition(_world.IsShellWorld?-nextUp:nextUp,PlanetoidLayout.FaceSize(_world.Width));
            var position=new Vector2(atlas.X,atlas.Y);
            var (nextEast,_,nextSouth)=CommandCameraFrame(position);
            var heading=-east*MathF.Sin(_yaw3D)-south*MathF.Cos(_yaw3D);
            var axis=System.Numerics.Vector3.Cross(up,nextUp);
            if(axis.LengthSquared()>.00000001f)
                heading=System.Numerics.Vector3.Transform(heading,System.Numerics.Quaternion.CreateFromAxisAngle(
                    System.Numerics.Vector3.Normalize(axis),MathF.Acos(Math.Clamp(System.Numerics.Vector3.Dot(up,nextUp),-1,1))));
            _yaw3D=MathF.Atan2(-System.Numerics.Vector3.Dot(heading,nextEast),-System.Numerics.Vector3.Dot(heading,nextSouth));
            _focus3D=position;
        }
        else
        {
            if(_world.Body is not WorldBody.Nexus)
                target.X+=MathF.Round((_focus3D.X-target.X)/_world.Width)*_world.Width;
            _focus3D=Vector2.Lerp(_focus3D,target,amount);
        }
        var height=InitialCommandCritterEyeHeight(unit);
        _firstPersonEyeHeight=MathHelper.Lerp(_firstPersonEyeHeight,height,amount);
        _firstPersonFlying=false;_firstPersonFallVelocity=0;_playerBelowWorld=false;
    }

    private (System.Numerics.Vector3 East,System.Numerics.Vector3 Up,System.Numerics.Vector3 South) CommandCameraFrame(Vector2 point)
        =>_world.IsShellWorld?ShellGeometry.Frame(point.X,point.Y,_world.Width):PlanetoidGeometry.Frame(point.X,point.Y,_world.Width);

    private float InitialCommandCritterEyeHeight(CritterSnapshot unit)
    {
        var tile=unit.Position;
        var stands=ThreeDGeometry.StandsOnIce(CritterHabitats.GetHabitat(unit.Species));
        var water=WaterElevation3D(tile);
        var swimming=water is not null && !IsSurfaceSailor3D(unit) &&
            !(stands && (IsIce3D(tile) || _world.HasRoadBridge(tile)));
        _firstPersonUnderIce=swimming && IsIce3D(tile);
        var height=CritterSpriteHeight3D(unit)+FirstPersonEyeOffset;
        return swimming?Math.Min(height,ThreeDGeometry.ColumnHeight(water!.Value)-.08f):height;
    }
}
