using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _platformEditorOpen;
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
    private Rectangle PlatformEditorBounds=>new(Math.Max(12,(GraphicsDevice.Viewport.Width-620)/2),
        Math.Max(12,(MapViewportHeight-334)/2),620,334);
    private Rectangle PlatformEditorCloseBounds=>new(PlatformEditorBounds.Right-36,PlatformEditorBounds.Y+12,24,24);
    private Rectangle PlatformChoiceBounds(int platform,int column,bool next)
    {
        var panel=PlatformEditorBounds;
        return new(panel.X+(column==0?next?312:96:next?572:368),panel.Y+80+platform*44,26,28);
    }
    private void EnsurePlatformEditorSettings()
    {
        var count=FloatingPlatformLayout.CountForSeed(_seed);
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
        for(var platform=0;platform<_menuPlatformSettings!.Length;platform++)
        for(var column=0;column<2;column++)
        foreach(var next in new[]{false,true})
        {
            if(!PlatformChoiceBounds(platform,column,next).Contains(mouse.Position))continue;
            CyclePlatformSetting(platform,column,next?1:-1);return;
        }
    }
    private void CyclePlatformSetting(int platform,int column,int direction)
    {
        EnsurePlatformEditorSettings();var choice=_menuPlatformSettings![platform];
        _menuPlatformSettings[platform]=column==0
            ?choice with{MapType=ProceduralMenuMapTypes[Mod(Array.IndexOf(ProceduralMenuMapTypes,choice.MapType)+direction,ProceduralMenuMapTypes.Length)]}
            :choice with{Moisture=WorldMoistureSettings.Step(choice.Moisture,direction,wrap:true)};
    }
    private void DrawPlatformEditor()
    {
        EnsurePlatformEditorSettings();var panel=PlatformEditorBounds;
        DrawUiPanel(panel);DrawUiCloseButton(PlatformEditorCloseBounds);
        _spriteBatch!.DrawString(_hudFont!,"FLOATING PLATFORMS",new Vector2(panel.X+18,panel.Y+16),UiAccent);
        _spriteBatch.DrawString(_hudFont!,"Map type",new Vector2(panel.X+160,panel.Y+50),UiAccent);
        _spriteBatch.DrawString(_hudFont!,"Moisture",new Vector2(panel.X+430,panel.Y+50),UiAccent);
        for(var platform=0;platform<_menuPlatformSettings!.Length;platform++)
        {
            var y=panel.Y+85+platform*44;var choice=_menuPlatformSettings![platform];
            _spriteBatch.DrawString(_hudFont!,$"P{platform+1}",new Vector2(panel.X+24,y),UiText);
            _spriteBatch.DrawString(_hudFont!,GetMapTypeName(choice.MapType),new Vector2(panel.X+134,y),UiText);
            _spriteBatch.DrawString(_hudFont!,WorldMoistureSettings.Name(choice.Moisture),new Vector2(panel.X+408,y),UiText);
            for(var column=0;column<2;column++)foreach(var next in new[]{false,true})
                DrawSystemButton(PlatformChoiceBounds(platform,column,next),next?">":"<");
        }
        _spriteBatch.DrawString(_hudFont!,"Changes apply when the world is generated.",new Vector2(panel.X+18,panel.Bottom-30),UiMuted);
    }
}
