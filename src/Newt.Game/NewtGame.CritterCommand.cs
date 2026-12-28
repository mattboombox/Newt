using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private WaveKind? _commandSpell;
    private Rectangle CommandMagicPanel=>new(8,Math.Max(52,MapViewportHeight-202),Math.Min(300,GraphicsDevice.Viewport.Width-16),194);
    private Rectangle CommandMagicChoice(int index)=>new(CommandMagicPanel.X+8+index%2*(CommandMagicPanel.Width-16)/2,
        CommandMagicPanel.Y+28+index/2*39,(CommandMagicPanel.Width-16)/2-4,34);
    private Rectangle IndividualCommandAction(int index)=>new(10+index%2*(CommandHudBounds.Width-20)/2,
        MapViewportHeight+69+index/2*27,(CommandHudBounds.Width-20)/2-4,24);
    private static readonly (WaveKind Kind,string Name)[] CommandLichSpells=
    [(WaveKind.RaiseUndead,"Raise undead"),(WaveKind.Banish,"Banish"),(WaveKind.Rage,"Rage"),
     (WaveKind.Resurrect,"Resurrect"),(WaveKind.FlashFreeze,"Flash freeze"),(WaveKind.Cure,"Cure"),
     (WaveKind.VanquishUndead,"Vanquish undead"),(WaveKind.Fear,"Fear")];
    private void HandleIndividualCommandPanel(Point pointer)
    {
        if(IndividualCommandAction(0).Contains(pointer))
            _world.TryCommandReproduction(out _commandStatus);
        else if(IndividualCommandAction(1).Contains(pointer))
            _world.TryBuildCommandCritterHome(out _commandStatus);
        else if(IndividualCommandAction(2).Contains(pointer))
        {
            if(_world.CommandedCritter is {} id && _world.TryGetCritter(id,out var critter) && critter.Species is CritterSpecies.Lich)
                _commandBuildingsOpen=!_commandBuildingsOpen;
        }
        else if(IndividualCommandAction(3).Contains(pointer))
        {_world.StopSettlementUnits(_commandSelection);_commandDestination=null;_commandTarget=default;_commandSpell=null;}
        else if(_commandBuildingsOpen)
            for(var i=0;i<CommandLichSpells.Length;i++)
                if(CommandMagicChoice(i).Contains(pointer))
                {_commandSpell=CommandLichSpells[i].Kind;_commandStatus="Click a tile to cast; right-click cancels";_commandBuildingsOpen=false;break;}
    }
    private void DrawIndividualCommandHud()
    {
        if(_world.CommandedCritter is not {} id || !_world.TryGetCritter(id,out var critter))return;
        var y=MapViewportHeight;
        DrawCommandText("COMMAND",10,y+8,UiAccent);DrawSystemButton(CommandEndBounds,"End");
        DrawCommandText(GetCritterDisplayName(critter),10,y+30,UiText);
        DrawCommandText($"Energy {critter.Energy} | Fertility {critter.BirthsRemaining?.ToString()??"Unlimited"}",10,y+49,UiText);
        if(CritterNutritions.Get(critter.Species).CanReproduce)DrawSystemButton(IndividualCommandAction(0),"Reproduce");
        if(_world.CommandCritterBuilding is {} building)DrawSystemButton(IndividualCommandAction(1),building);
        if(critter.Species is CritterSpecies.Lich)DrawSystemButton(IndividualCommandAction(2),"Magic");
        DrawSystemButton(IndividualCommandAction(3),"Stop");
        var line="";var lineY=y+126;
        foreach(var word in _commandStatus.Split(' '))
        {
            var next=line.Length==0?word:line+" "+word;
            if(line.Length>0 && _hudFont!.MeasureString(next).X>CommandHudBounds.Width-20)
            {
                DrawCommandText(line,10,lineY,UiMuted);lineY+=14;line=word;
                if(lineY>y+140)break;
            }
            else line=next;
        }
        if(lineY<=y+140)DrawCommandText(line,10,lineY,UiMuted);
    }
    private void DrawIndividualCommandOverlay()
    {
        if(!_commandBuildingsOpen)return;
        DrawUiPanel(CommandMagicPanel);DrawCommandText("MAGIC",CommandMagicPanel.X+10,CommandMagicPanel.Y+8,UiAccent);
        for(var i=0;i<CommandLichSpells.Length;i++)
        {
            var bounds=CommandMagicChoice(i);DrawSystemButton(bounds,CommandLichSpells[i].Name);
        }
    }
}
