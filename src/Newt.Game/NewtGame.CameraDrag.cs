using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _rightCameraDragging;
    private Vector2 _rightCameraRemainder;

    private bool ToolUsesRightClick=>SettlementCommandActive || WorldToolOrder.Contains(CurrentTool) ||
        IsMapViewTool(CurrentTool) || TerraformToolKind(CurrentTool) is not null || CurrentTool is
        WorldTool.WorldSettings or WorldTool.ScreenShot or WorldTool.Inspect or WorldTool.AltSprite or
        WorldTool.Laser or WorldTool.Nuke or WorldTool.GuidedMissiles or
        WorldTool.Elevation or WorldTool.SeaLevel or WorldTool.OceanSeed or WorldTool.Temperature or
        WorldTool.Moisture or WorldTool.EvolutionChance or WorldTool.Seasons or WorldTool.Sentience or
        WorldTool.DayNightCycle or WorldTool.Life or WorldTool.NaturalEvents or WorldTool.Evolve or
        WorldTool.River or WorldTool.WolfDen or WorldTool.Necropolis or WorldTool.Teleporter or
        WorldTool.Stone or WorldTool.Lava or WorldTool.Road or WorldTool.War or WorldTool.BloodWar or
        WorldTool.NuclearWar or WorldTool.CivilWar;

    private void HandleWorldCameraDrag(MouseState mouse,bool pointerBlocked)
    {
        if(pointerBlocked || IsWalkingCamera || ToolUsesRightClick ||
            mouse.RightButton is ButtonState.Released || mouse.LeftButton is ButtonState.Pressed ||
            mouse.MiddleButton is ButtonState.Pressed)
        {_rightCameraDragging=false;_rightCameraRemainder=Vector2.Zero;return;}
        if(_previousMouse.RightButton is ButtonState.Released)
        {
            _rightCameraDragging=mouse.Y>=0 && mouse.Y<MapViewportHeight;
            _rightCameraRemainder=Vector2.Zero;
            if(_rightCameraDragging){CancelChartCameraPan();_inspectedCritterId=default;}
            return;
        }
        if(!_rightCameraDragging)return;
        var delta=new Vector2(mouse.X-_previousMouse.X,mouse.Y-_previousMouse.Y);
        if(_view3D)
        {
            var right=new Vector2(MathF.Cos(_yaw3D),-MathF.Sin(_yaw3D));
            var forward=new Vector2(-MathF.Sin(_yaw3D),-MathF.Cos(_yaw3D));
            var scale=2*_distance3D*MathF.Tan(ViewFieldOfView3D/2)/Math.Max(1,MapViewportHeight);
            MoveCameraOnMap3D((-right*delta.X+forward*delta.Y/Math.Max(.25f,MathF.Sin(_pitch3D)))*scale);
            WrapCamera3D();
        }
        else
        {
            _rightCameraRemainder-=delta/TileSize;
            var x=(int)_rightCameraRemainder.X;var y=(int)_rightCameraRemainder.Y;
            _rightCameraRemainder-=new Vector2(x,y);
            _cameraX=ConstrainCameraX(_cameraX+x);_cameraY=ConstrainCameraY(_cameraY+y);
        }
    }
}
