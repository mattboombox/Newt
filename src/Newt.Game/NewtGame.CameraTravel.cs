using Microsoft.Xna.Framework;
namespace Newt.Game;
public sealed partial class NewtGame
{
    private Matrix? _systemArrivalOverviewView;
    private float _systemOverviewRoll;
    private void ReorientSystemOverview()
    {
        _systemCameraYaw=0;
        _systemCameraPitch=1.05f;
        _systemOverviewRoll=0;
    }
    private Vector3 CanonicalSceneDirection(Vector3 direction)
    {
        var axes=SystemSceneAxes();
        return new(Vector3.Dot(direction,axes.East),Vector3.Dot(direction,axes.Up),Vector3.Dot(direction,axes.South));
    }
    private Vector3 CanonicalScenePoint(Vector3 point)=>_systemActiveSlot<0?point:
        SystemCanonicalWorld(_systemActiveSlot)+CanonicalSceneDirection(point-SystemWorldSphere().Center)/SystemSceneScale;
    private void ConfigureSmoothArrival(Vector3 overviewEye,Vector3 overviewForward,Vector3 overviewUp)
    {
        if(!IsPlanetoid3D || _world.IsShellWorld)return;
        var approach=Vector3.Normalize(SystemScenePoint(overviewEye)-SystemWorldSphere().Center);
        if(!IsWalkingCamera)
        {
            var atlas=Newt.Simulation.PlanetoidLayout.AtlasPosition(Numerics(approach),Newt.Simulation.PlanetoidLayout.FaceSize(_world.Width));
            _focus3D=new(atlas.X,atlas.Y);_pitch3D=MathHelper.PiOver2;
            var (east,_,south)=SurfaceFrame3D(_focus3D.X,_focus3D.Y);
            var up=SystemSceneDirection(overviewUp);
            _yaw3D=MathF.Atan2(-Vector3.Dot(up,east),-Vector3.Dot(up,south));
        }
        else
        {
            for(var attempt=0;attempt<64;attempt++)
            {
                var point=WorldPoint3D(new(_focus3D.X,0,_focus3D.Y));
                if(Vector3.Dot(Vector3.Normalize(point),approach)>0.2f)break;
                ResetSystemWorldCamera();
            }
            var (east,up,south)=SurfaceFrame3D(_focus3D.X,_focus3D.Y);
            var forward=SystemSceneDirection(overviewForward);
            _pitch3D=MathF.Asin(Math.Clamp(-Vector3.Dot(forward,up),-1,1));
            _yaw3D=MathF.Atan2(-Vector3.Dot(forward,east),-Vector3.Dot(forward,south));
        }
    }
    private void FocusSystemWorld(int slot, bool immediate = false)
    {
        ReorientSystemOverview();
        _systemStarSelected = false;
        _systemSelectedSlot = _systemFocusSlot = slot;
        _systemZoomInWheelUnits = 0;
        _systemTransferCenter = null;
        if (immediate) _systemFocusCenter = SystemCanonicalWorld(slot);
    }
    private void AlignSystemOverviewToDeparture()
    {
        // Return at the normal overview distance instead of retaining the
        // close-up zoom used to enter the world.
        _systemCameraZoom = 1;
        FocusSystemWorld(_systemActiveSlot, immediate: true);
    }
}
