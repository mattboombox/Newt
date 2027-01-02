using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _platformEditorOpen;
    private bool EditingStarterPlatforms=>SystemHasStarter && SetupOrbitSlot==SystemStarterSlot;
    private void RandomizePlatformEditor()
    {
        _menuPlatformSettings=StartingWorldEnvironment.RandomPlatforms(Random.Shared,Random.Shared.Next(1,6),EditingStarterPlatforms);
        _menuAtmosphere=StartingWorldEnvironment.Atmosphere(Random.Shared,EditingStarterPlatforms);
    }
    private void PrepareStarterPlatforms(Random random)
    {
        _generationGasPlatforms=true;_generationPlatformMapType=WorldMapType.Continents;
        _generationPlatformSettings=StartingWorldEnvironment.RandomPlatforms(random,FloatingPlatformLayout.CountForSeed(_seed),true);
        _generationAtmosphere=AtmosphereKind.Normal;_generationMoisture=WorldMoisture.Normal;
        _generationLifeLevel=LifeLevel.Complex;_generationSeasonsEnabled=false;_generationUniformClimate=false;
        _generationArtificialStar=false;
    }
    private static FloatingPlatformSettings[] RandomPlatformSettings(Random random,int count)=>Enumerable.Range(0,count)
        .Select(_=>new FloatingPlatformSettings(ProceduralMenuMapTypes[random.Next(ProceduralMenuMapTypes.Length)],
            WorldMoistureSettings.Levels[random.Next(1,WorldMoistureSettings.Levels.Length)])).ToArray();
    private void PrepareNaturalPlatforms(Random random)
    {
        _generationGasPlatforms=true;_generationPlatformMapType=WorldMapType.Continents;
        _generationPlatformSettings=RandomPlatformSettings(random,FloatingPlatformLayout.CountForSeed(_seed));
        _generationAtmosphere=AtmosphereKind.Normal;_generationMoisture=WorldMoisture.Normal;
        _generationLifeLevel=LifeLevel.Complex;_generationUniformClimate=false;_generationSeasonsEnabled=false;
    }
    private Rectangle PlatformEditorButtonBounds=>new(GetSetupMenuBounds().Right-204,GetSetupMenuBounds().Y+14,152,26);
    private const int PlatformEditorWidth=720;
    private Rectangle PlatformEditorBounds=>new(Math.Min(GetSetupMenuBounds().Right+12,Math.Max(0,GraphicsDevice.Viewport.Width-PlatformEditorWidth)),
        Math.Clamp(GetSetupMenuBounds().Y,0,Math.Max(0,MapViewportHeight-394)),PlatformEditorWidth,394);
    private Rectangle PlatformEditorCloseBounds=>new(PlatformEditorBounds.Right-36,PlatformEditorBounds.Y+12,24,24);
    private Rectangle PlatformRandomizeBounds=>new(PlatformEditorBounds.Right-142,PlatformEditorBounds.Bottom-36,124,26);
    private Rectangle PlatformAirBounds(bool next)=>new(PlatformEditorBounds.X+(next?456:252),PlatformEditorBounds.Y+52,26,28);
    private Rectangle PlatformCountBounds(bool next)=>new(PlatformEditorBounds.X+(next?632:560),PlatformEditorBounds.Y+52,26,28);
    private Rectangle PlatformChoiceBounds(int platform,int column,bool next)
    {
        var panel=PlatformEditorBounds;
        var start=column switch{0=>76,1=>332,_=>518};
        var end=column switch{0=>298,1=>480,_=>676};
        return new(panel.X+(next?end:start),panel.Y+130+platform*44,26,28);
    }
    private void EnsurePlatformEditorSettings()
    {
        var count=_menuPlatformSettings?.Length??FloatingPlatformLayout.CountForSeed(_seed);
        ResizePlatformSettings(count);
    }
    private void ResizePlatformSettings(int count)
    {
        count=Math.Clamp(count,1,5);
        if(_menuPlatformSettings?.Length==count)return;
        var previous=_menuPlatformSettings;
        _menuPlatformSettings=Enumerable.Range(0,count).Select(i=>previous is not null && i<previous.Length?previous[i]:
            new FloatingPlatformSettings(_menuPlatformMapType,_menuMoisture)).ToArray();
    }
    private void HandlePlatformEditor(KeyboardState keyboard,MouseState mouse)
    {
        _uiMouseCaptured=true;EnsurePlatformEditorSettings();
        var clicked=mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released;
        if(WasPressed(keyboard,Keys.Escape) || WasPressed(keyboard,Keys.Enter) ||
            clicked && PlatformEditorCloseBounds.Contains(mouse.Position))
        {_platformEditorOpen=false;return;}
        if(!clicked)return;
        if(PlatformRandomizeBounds.Contains(mouse.Position)){RandomizePlatformEditor();return;}
        foreach(var next in new[]{false,true})
            if(PlatformCountBounds(next).Contains(mouse.Position))
            {ResizePlatformSettings(_menuPlatformSettings!.Length+(next?1:-1));return;}
        foreach(var next in new[]{false,true})
            if(PlatformAirBounds(next).Contains(mouse.Position))
            {_menuAtmosphere=(AtmosphereKind)Mod((int)_menuAtmosphere+(next?1:-1),Enum.GetValues<AtmosphereKind>().Length);return;}
        for(var platform=0;platform<_menuPlatformSettings!.Length;platform++)
        for(var column=0;column<3;column++)
        foreach(var next in new[]{false,true})
        {
            if(!PlatformChoiceBounds(platform,column,next).Contains(mouse.Position))continue;
            CyclePlatformSetting(platform,column,next?1:-1);return;
        }
    }
    private void CyclePlatformSetting(int platform,int column,int direction)
    {
        EnsurePlatformEditorSettings();var choice=_menuPlatformSettings![platform];
        var temperatures=WorldTemperatureSettings.Levels;
        var temperatureIndex=choice.Temperature is {} temperature?Array.IndexOf(temperatures,temperature)+1:0;
        var nextIndex=Mod(temperatureIndex+direction,temperatures.Length+1);
        _menuPlatformSettings[platform]=column switch
        {
            0=>choice with{MapType=ProceduralMenuMapTypes[Mod(Array.IndexOf(ProceduralMenuMapTypes,choice.MapType)+direction,ProceduralMenuMapTypes.Length)]},
            1=>choice with{Moisture=WorldMoistureSettings.Step(choice.Moisture,direction,wrap:true)},
            _=>choice with{Temperature=nextIndex==0?null:temperatures[nextIndex-1]},
        };
    }
    private void DrawPlatformEditor()
    {
        EnsurePlatformEditorSettings();var panel=PlatformEditorBounds;
        DrawUiPanel(panel);DrawUiCloseButton(PlatformEditorCloseBounds);
        _spriteBatch!.DrawString(_hudFont!,"FLOATING PLATFORMS",new Vector2(panel.X+18,panel.Y+16),UiAccent);
        _spriteBatch.DrawString(_hudFont!,"Air (all platforms)",new Vector2(panel.X+24,panel.Y+58),UiAccent);
        _spriteBatch.DrawString(_hudFont!,_menuAtmosphere.ToString(),new Vector2(panel.X+300,panel.Y+58),UiText);
        foreach(var next in new[]{false,true})DrawSystemButton(PlatformAirBounds(next),next?">":"<");
        _spriteBatch.DrawString(_hudFont!,"Count",new Vector2(panel.X+498,panel.Y+58),UiAccent);
        _spriteBatch.DrawString(_hudFont!,_menuPlatformSettings!.Length.ToString(),new Vector2(panel.X+602,panel.Y+58),UiText);
        foreach(var next in new[]{false,true})DrawSystemButton(PlatformCountBounds(next),next?">":"<");
        _spriteBatch.DrawString(_hudFont!,"Map type",new Vector2(panel.X+150,panel.Y+100),UiAccent);
        _spriteBatch.DrawString(_hudFont!,"Moisture",new Vector2(panel.X+370,panel.Y+100),UiAccent);
        _spriteBatch.DrawString(_hudFont!,"Temperature",new Vector2(panel.X+552,panel.Y+100),UiAccent);
        for(var platform=0;platform<_menuPlatformSettings!.Length;platform++)
        {
            var y=panel.Y+135+platform*44;var choice=_menuPlatformSettings![platform];
            _spriteBatch.DrawString(_hudFont!,$"P{platform+1}",new Vector2(panel.X+24,y),UiText);
            _spriteBatch.DrawString(_hudFont!,GetMapTypeName(choice.MapType),new Vector2(panel.X+114,y),UiText);
            _spriteBatch.DrawString(_hudFont!,WorldMoistureSettings.Name(choice.Moisture),new Vector2(panel.X+370,y),UiText);
            _spriteBatch.DrawString(_hudFont!,choice.Temperature?.ToString()??"World",new Vector2(panel.X+552,y),UiText);
            for(var column=0;column<3;column++)foreach(var next in new[]{false,true})
                DrawSystemButton(PlatformChoiceBounds(platform,column,next),next?">":"<");
        }
        _spriteBatch.DrawString(_hudFont!,"Changes apply when the world is generated.",new Vector2(panel.X+18,panel.Bottom-30),UiMuted);
        DrawSystemButton(PlatformRandomizeBounds,"Randomize");
    }
}
