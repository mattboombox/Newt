using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static string ArtificialStarName(int heat)=>heat switch{1=>"Red",2=>"Orange",3=>"Yellow",_=>"Blue"};
    private static Color ArtificialStarColor(int heat)=>heat switch
    {1=>new(255,85,55),2=>new(255,170,75),3=>new(255,238,173),_=>new(150,205,255)};
    private static float ArtificialStarRadius(float worldRadius,int heat)=>Math.Max(.8f,worldRadius*(.025f+.01f*heat));
    private bool ArtificialStarLightsWorld=>_world.HasArtificialStar &&
        SystemStarSettings.IsDarkHost(_systemStarType,_systemBinary,_systemCompanionType);

    private Vector3 ArtificialStarOrbitDirection(ulong seed)
    {
        var angle=(float)(SystemSceneSeconds*.12+seed%6283/1000.0);
        return Vector3.Transform(new Vector3(MathF.Cos(angle),0,MathF.Sin(angle)),Matrix.CreateRotationZ(.35f));
    }
    private Vector3 OrbitingArtificialStarPosition3D=>SystemWorldSphere().Center+
        SystemSceneDirection(ArtificialStarOrbitDirection(_world.Seed))*SystemWorldSphere().Radius*1.65f;
    private Vector3 ArtificialStarImagePosition3D(int slot)
    {
        if(slot==_systemActiveSlot)return OrbitingArtificialStarPosition3D;
        var saved=_systemWorlds[slot]!;
        var radius=SystemSceneGeometry.PhysicalWorldRadius(saved.Shape,saved.Preset);
        return SystemScenePoint(SystemCanonicalWorld(slot))+
            SystemSceneDirection(ArtificialStarOrbitDirection(saved.Seed))*radius*1.65f;
    }

    // A dark-host satellite stays luminous throughout its orbit. In a luminous
    // system its sprite follows the local daylight; the heat bonus never changes.
    private float OrbitingArtificialStarBrightness(Vector3 eye)
    {
        if(ArtificialStarLightsWorld || !_dayNightCycleEnabled || _capturingSystemPreview)return 1;
        var up=IsPlanetoid3D?Vector3.Normalize(eye-SystemWorldSphere().Center):Vector3.Up;
        var localSun=ThreeDGeometry.SunDirection(SkyPhase3D());
        var sun=_systemSunAligned?AlignedSystemSunDirection():new Vector3(localSun.X,localSun.Y,0);
        return SkyVisuals.OrbitingArtificialSunBrightness(Vector3.Dot(up,sun),false,true);
    }
    private (Color Sky,Vector3 Sun,float Dawn) ArtificialStarSky3D(Vector3 eye)
    {
        var direction=OrbitingArtificialStarPosition3D-SystemWorldSphere().Center;
        var sun=Vector3.Normalize(direction);
        var up=IsPlanetoid3D?Vector3.Normalize(eye-SystemWorldSphere().Center):Vector3.Up;
        var phase=ThreeDGeometry.PlanetoidSkyPhase(Math.Clamp(Vector3.Dot(up,sun),-1,1),false);
        return (GetDayNightSkyColor3D(phase),sun,0);
    }
    private void DrawOrbitingArtificialStarImage(int slot,Matrix view,Matrix projection,float opacity,bool nearHalf)
    {
        if(_systemWorlds[slot] is not {} saved || !saved.World.HasArtificialStar)return;
        var center=SystemScenePoint(SystemCanonicalWorld(slot));
        var position=ArtificialStarImagePosition3D(slot);
        var offset=position-center;
        var eye=Matrix.Invert(view).Translation;
        if((Vector3.Dot(offset,eye-center)>0)!=nearHalf)return;
        if(!ProjectCelestial(position,view,projection,out var screen,out var depth))return;
        var radius=ArtificialStarRadius(SystemSceneGeometry.PhysicalWorldRadius(saved.Shape,saved.Preset),saved.World.ArtificialStarHeat);
        // Match the live 32-pixel billboard, including its glow, rather than
        // shrinking it again to the cropped terrain thumbnail's radius.
        var size=CelestialImagePixels(radius,depth,projection)/32;
        var brightness=slot==_systemActiveSlot?OrbitingArtificialStarBrightness(eye):1;
        DrawSunSprite(screen,Math.Max(.2f,size),ArtificialStarColor(saved.World.ArtificialStarHeat)*(opacity*brightness));
    }
}
