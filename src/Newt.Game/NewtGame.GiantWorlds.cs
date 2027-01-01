using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static readonly Color[][] ThickCloudTints=
    [
        [new(65,150,200),new(70,175,155),new(105,190,205)],
        [new(95,175,195),new(110,185,165),new(140,195,210)],
        [new(125,175,180),new(135,185,155),new(155,180,205)],
        [new(200,180,150),new(180,160,185),new(160,190,185)],
        [new(220,145,85),new(205,125,100),new(225,175,110)],
        [new(230,110,55),new(210,85,65),new(235,145,65)],
        [new(240,75,35),new(220,65,50),new(240,115,40)],
    ];
    private void CollectGasGiantBursts3D()
    {
        for(var index=0;index<_world.ActiveImpactWaveCount;index++)
        {
            var wave=_world.GetImpactWave(index);var radius=(int)MathF.Ceiling(wave.CurrentRadius+1);
            for(var y=-radius;y<=radius;y++)for(var x=-radius;x<=radius;x++)
            {
                var distance=MathF.Sqrt(x*x+y*y);
                if(MathF.Abs(distance-wave.CurrentRadius)>0.8f)continue;
                var tile=PlanetoidLayout.Offset(wave.Center,x,y,PlanetoidLayout.FaceSize(_world.Width));
                AddShockwaveCell3D(tile,tile.X,tile.Y,SimulationWorld.GasGiantNavigationHeight,wave);
            }
        }
    }
    private Color GiantSurfaceColor(GridPosition tile)
    {
        if(_world.Body is not WorldBody.Planetoid)
        {
            var longitude=MathHelper.TwoPi*(tile.X+0.5f)/_world.Width;
            var latitude=(0.5f-(tile.Y+0.5f)/_world.Height)*MathHelper.Pi;
            return GiantCloudBandColor(tile,new System.Numerics.Vector3(MathF.Cos(latitude)*MathF.Cos(longitude),MathF.Sin(latitude),MathF.Cos(latitude)*MathF.Sin(longitude)),_world.GasGiantHost);
        }
        var direction=PlanetoidLayout.Direction(tile.X+0.5f,tile.Y+0.5f,PlanetoidLayout.FaceSize(_world.Width),
            PlanetoidLayout.FaceAt(tile.X,tile.Y,PlanetoidLayout.FaceSize(_world.Width)));
        return GiantCloudBandColor(tile,direction,_world.GasGiantHost);
    }
    private Color GiantCloudBandColor(GridPosition tile,System.Numerics.Vector3 direction,SimulationWorld? sourceWorld=null)
    {
        var world=sourceWorld??_world;
        var latitude=MathF.Asin(Math.Clamp(direction.Y,-1,1));
        var wave=MathF.Sin(latitude*28+0.7f*MathF.Sin(direction.X*5+direction.Z*3));
        var sample=StoneColors.SampleAtmosphere(world,tile);
        var baseColor=new Color(sample.R,sample.G,sample.B);
        var temperature=world.EffectiveTemperature;
        var tints=ThickCloudTints[Array.IndexOf(WorldTemperatureSettings.Levels,temperature)];
        var tint=tints[(int)(world.Seed%3)];
        var strength=temperature is TemperatureBand.Temperate?0.25f:0.55f;
        baseColor=Color.Lerp(baseColor,tint,strength);
        return ScaleColor(baseColor,0.85f+0.22f*(wave*0.5f+0.5f));
    }
}
