namespace Newt.Simulation;

public static class WorldTemperatureSettings
{
    public static readonly TemperatureBand[] Levels=[TemperatureBand.Subzero,TemperatureBand.Freezing,
        TemperatureBand.Cold,TemperatureBand.Temperate,TemperatureBand.Hot,TemperatureBand.Scorching,TemperatureBand.Infernal];
    public static float Offset(TemperatureBand temperature)=>temperature switch
    {TemperatureBand.Subzero=>-1f,TemperatureBand.Freezing=>-0.5f,TemperatureBand.Cold=>-0.25f,
        TemperatureBand.Hot=>0.25f,TemperatureBand.Scorching=>0.75f,TemperatureBand.Infernal=>1f,_=>0};
    public static float Uniform(TemperatureBand temperature)=>temperature switch
    {TemperatureBand.Subzero=>0.02f,TemperatureBand.Freezing=>0.1f,TemperatureBand.Cold=>0.25f,
        TemperatureBand.Hot=>0.85f,TemperatureBand.Scorching=>1f,TemperatureBand.Infernal=>1.2f,_=>0.5f};
    public static TemperatureBand FromOffset(float offset)=>offset<=-0.9f?TemperatureBand.Subzero:
        offset<=-0.4f?TemperatureBand.Freezing:offset< -0.1f?TemperatureBand.Cold:
        offset>=0.9f?TemperatureBand.Infernal:offset>=0.6f?TemperatureBand.Scorching:offset>0.1f?TemperatureBand.Hot:TemperatureBand.Temperate;
    public static TemperatureBand FromUniform(float temperature)=>temperature<0.06f?TemperatureBand.Subzero:
        temperature>=1.1f?TemperatureBand.Infernal:temperature>=0.95f?TemperatureBand.Scorching:ClimateSystem.ClassifyTemperature(temperature);
}
