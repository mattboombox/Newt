using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private Rectangle CommandMagicPanel=>new(8,Math.Max(52,MapViewportHeight-116),Math.Min(300,GraphicsDevice.Viewport.Width-16),108);
    private Rectangle CommandMagicChoice(int index)=>new(CommandMagicPanel.X+8+index%2*(CommandMagicPanel.Width-16)/2,
        CommandMagicPanel.Y+28+index/2*39,(CommandMagicPanel.Width-16)/2-4,34);
    private Rectangle IndividualCommandAction(int index)=>new(10+index%2*(CommandHudBounds.Width-20)/2,
        MapViewportHeight+69+index/2*27,(CommandHudBounds.Width-20)/2-4,24);
    private void HandleIndividualCommandPanel(Point pointer)
    {
        if(IndividualCommandAction(3).Contains(pointer))
        {_world.StopSettlementUnits(_commandSelection);_commandDestination=null;_commandTarget=default;return;}
        if(!TryIndividualCommandActionUnit(out var unit))return;
        if(IndividualCommandAction(unit.Species is CritterSpecies.Lich?0:2).Contains(pointer))
        {
            if(SimulationWorld.SupportsCommandFeeding(unit.Species))_world.TryFeedCommandUnit(unit.Id,out _commandStatus);
        }
        else if(IndividualCommandAction(0).Contains(pointer))
        {if(unit.Id==_world.CommandedCritter && CritterNutritions.Get(unit.Species).CanReproduce)_world.TryCommandReproduction(out _commandStatus);}
        else if(IndividualCommandAction(1).Contains(pointer))
        {if(unit.Id==_world.CommandedCritter && _world.CommandCritterBuilding is not null)_world.TryBuildCommandCritterHome(out _commandStatus);}
        else if(IndividualCommandAction(2).Contains(pointer))
        {
            if(unit.Species is CritterSpecies.Lich)
                _commandBuildingsOpen=!_commandBuildingsOpen;
        }
        else if(_commandBuildingsOpen && unit.Species is CritterSpecies.Lich)
        {
            if(CommandMagicChoice(0).Contains(pointer))_world.TryCommandSummonUndead(out _commandStatus);
            else if(CommandMagicChoice(1).Contains(pointer))_world.SetCommandRaiseRuins(!_world.CommandRaiseRuins);
            else if(CommandMagicChoice(2).Contains(pointer))_world.TryCommandHealLich(out _commandStatus);
        }
    }
    private bool TryIndividualCommandActionUnit(out CritterSnapshot unit)
    {
        unit=default;
        if(_world.CommandedCritter is not {} leader)return false;
        var selected=_commandSelection.Count==1?_commandSelection.First():_commandSelection.Contains(leader)?leader:default;
        return _world.CanCommandSettlementUnit(selected) && _world.TryGetCritter(selected,out unit);
    }
    private CritterSnapshot IndividualCommandHudCritter(CritterSnapshot leader)
    {
        if(_commandSelection.Count==1)
        {
            var selected=_commandSelection.First();
            if(_world.CanCommandSettlementUnit(selected) && _world.TryGetCritter(selected,out var critter))return critter;
        }
        return leader;
    }
    private void DrawIndividualCommandHud()
    {
        if(_world.CommandedCritter is not {} id || !_world.TryGetCritter(id,out var critter))return;
        var y=MapViewportHeight;
        DrawCommandText("COMMAND",10,y+8,UiAccent);DrawSystemButton(CommandEndBounds,"End");
        var displayed=IndividualCommandHudCritter(critter);
        var details=displayed.Species is CritterSpecies.Lich
            ? $"Kills {_world.GetLichNecropolis(displayed.Id)?.StoredKills??_world.GetLichKills(displayed.Id)}"
            : $"Fertility {displayed.BirthsRemaining?.ToString()??"Unlimited"}";
        var name=$"{GetCritterDisplayName(displayed)} | {details}";
        DrawCritterIcon(displayed.Species,new Rectangle(10,y+27,18,18),GetCritterDrawSprites(displayed).Sprite);
        var scale=Math.Min(1f,(CommandHudBounds.Width-44)/Math.Max(1,_hudFont!.MeasureString(name).X));
        _spriteBatch!.DrawString(_hudFont!,name,new Vector2(34,y+30),UiText,0,Vector2.Zero,scale,SpriteEffects.None,0);
        DrawCommandText($"Energy {displayed.Energy} / {displayed.MaximumEnergy} | Damage {_world.GetCritterCombatDamage(displayed.Id)}",10,y+49,UiText);
        if(TryIndividualCommandActionUnit(out var unit))
        {
            if(unit.Id==id && CritterNutritions.Get(unit.Species).CanReproduce)DrawSystemButton(IndividualCommandAction(0),"Reproduce");
            if(unit.Id==id && _world.CommandCritterBuilding is {} building)DrawSystemButton(IndividualCommandAction(1),building);
            if(unit.Species is CritterSpecies.Lich)DrawSystemButton(IndividualCommandAction(2),"Magic");
            if(SimulationWorld.SupportsCommandFeeding(unit.Species))
                DrawSystemButton(IndividualCommandAction(unit.Species is CritterSpecies.Lich?0:2),"Feed");
        }
        if(_commandSelection.Count>0)DrawSystemButton(IndividualCommandAction(3),"Stop");
        if(_commandStatus=="Feeding requested")_commandStatus=_world.CommandFeedingStatus;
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
        if(!_commandBuildingsOpen || !TryIndividualCommandActionUnit(out var unit) || unit.Species is not CritterSpecies.Lich)
        {_commandBuildingsOpen=false;return;}
        DrawUiPanel(CommandMagicPanel);DrawCommandText("MAGIC",CommandMagicPanel.X+10,CommandMagicPanel.Y+8,UiAccent);
        DrawSystemButton(CommandMagicChoice(0),"Summon undead");
        DrawSystemButton(CommandMagicChoice(1),_world.CommandRaiseRuins?"Raise ruins: On":"Raise ruins: Off");
        if(_world.CommandedCritter is {} id && _world.TryGetCritter(id,out var lich) &&
            _world.GetLichNecropolis(id) is {} home && home.Position==lich.Position)
            DrawSystemButton(CommandMagicChoice(2),"Heal (10 kills)");
    }
}
