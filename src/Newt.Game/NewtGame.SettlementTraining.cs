using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _commandTrainingOpen;
    private GridPosition? _commandTrainingSite;
    private long _commandTrainingTick=-1;
    private int _commandFertility;
    private int _commandUnemployed;
    private double _commandNetFood,_commandNetWood,_commandNetWealth;
    private IReadOnlyList<SettlementRecruitmentOption> _commandTrainingOptions=[];
    private Rectangle CommandAutoBirthBounds=>new(10,MapViewportHeight+98,CommandHudBounds.Width-20,22);
    private Rectangle CommandTrainingPanel=>new(8,Math.Max(52,MapViewportHeight-160),Math.Min(500,GraphicsDevice.Viewport.Width-16),152);
    private Rectangle CommandTrainingChoice(int index)=>new(CommandTrainingPanel.X+8+index%4*(CommandTrainingPanel.Width-16)/4,
        CommandTrainingPanel.Y+24+index/4*60,(CommandTrainingPanel.Width-16)/4-4,56);

    private void RefreshCommandTraining()
    {
        if(_commandTrainingTick==_world.Tick)return;
        if(_world.CommandedSettlement is not {} village)return;
        if(_commandTrainingSite is not {} site || _world.GetApeStructureVillage(site)!=village ||
            _world.GetApeStructure(site) is not (ApeStructureKind.Village or ApeStructureKind.ResidentialDistrict))
            _commandTrainingSite=village;
        _commandTrainingOptions=_world.GetSettlementRecruitmentOptions(_commandTrainingSite.Value);
        _commandFertility=_world.GetSettlementAvailableFertility();
        _commandUnemployed=_world.GetApeVillageUnemployedCount(village);
        var tribute=_world.GetApeVillageTributePerMinute(village);
        _commandNetFood=_world.GetApeVillageFoodPerMinute(village)+tribute.Food-_world.GetApeVillageExpectedFoodConsumptionPerMinute(village);
        _commandNetWood=_world.GetApeVillageWoodPerMinute(village)+tribute.Wood;
        _commandNetWealth=_world.GetApeVillageWealthIncome(village)+tribute.Wealth-_world.GetApeVillageWealthUpkeep(village);
        _commandTrainingTick=_world.Tick;
    }
    private void OpenCommandTraining(GridPosition site)
    {
        _commandTrainingSite=site;_commandTrainingTick=-1;_commandTrainingOpen=true;
        _commandBuildingsOpen=false;_commandBuilding=null;_commandDragging=false;
    }
    private static (string Name,CritterSpecies Species) CommandRecruitAppearance(SettlementRecruitKind kind)=>kind switch
    {
        SettlementRecruitKind.Ape=>("Ape",CritterSpecies.Ape),
        SettlementRecruitKind.Warrior=>("Warrior",CritterSpecies.ApeWarrior),
        SettlementRecruitKind.Sailor=>("Sailor",CritterSpecies.ApeSailor),
        SettlementRecruitKind.Scholar=>("Scholar",CritterSpecies.ApeScholar),
        SettlementRecruitKind.Trader=>("Trader",CritterSpecies.ApeTrader),
        SettlementRecruitKind.Chief=>("Chief",CritterSpecies.ApeChieftain),
        _=>("Trader guard",CritterSpecies.ApeWarrior),
    };
    private bool HandleCommandTrainingClick(Point point)
    {
        if(CommandAutoBirthBounds.Contains(point))
        {
            _world.SetSettlementAutoReproduction(!_world.SettlementAutoReproduction);
            _commandStatus=_world.SettlementAutoReproduction?"Automatic reproduction enabled":"Automatic reproduction disabled";
            return true;
        }
        if(!_commandTrainingOpen || !CommandTrainingPanel.Contains(point))return false;
        RefreshCommandTraining();
        for(var i=0;i<_commandTrainingOptions.Count;i++)if(CommandTrainingChoice(i).Contains(point))
        {
            _world.TryQueueSettlementTraining(_commandTrainingOptions[i].Kind,_commandTrainingSite!.Value,out _commandStatus);
            _commandTrainingTick=-1;break;
        }
        return true;
    }
    private bool RefundCommandTraining(Point point)
    {
        if(!_commandTrainingOpen)return false;
        RefreshCommandTraining();
        for(var i=0;i<_commandTrainingOptions.Count;i++)
            if(CommandTrainingChoice(i).Contains(point) && _world.TryCancelSettlementTraining(_commandTrainingOptions[i].Kind,out _commandStatus))
            {_commandTrainingTick=-1;return true;}
        return false;
    }
    private void DrawCommandTraining()
    {
        if(!_commandTrainingOpen)return;
        RefreshCommandTraining();DrawUiPanel(CommandTrainingPanel);
        var siteName=_world.GetApeStructure(_commandTrainingSite!.Value) is ApeStructureKind.ResidentialDistrict?"HOUSING":"VILLAGE";
        DrawCommandText($"TRAIN / {siteName} | Fertility {_commandFertility} | Unemployed {_commandUnemployed}",CommandTrainingPanel.X+10,CommandTrainingPanel.Y+8,UiAccent);
        for(var i=0;i<_commandTrainingOptions.Count;i++)
        {
            var option=_commandTrainingOptions[i];var rect=CommandTrainingChoice(i);
            var (name,species)=CommandRecruitAppearance(option.Kind);
            DrawSystemButton(rect,"");
            var training=_world.GetSettlementTrainingProgress(option.Kind);
            if(training.Progress>0)_spriteBatch!.Draw(_pixel!,new Rectangle(rect.X+1,rect.Y+1,
                (int)((rect.Width-2)*training.Progress),rect.Height-2),UiAccent*.3f);
            DrawCritterIcon(species,new(rect.Center.X-16,rect.Y+4,32,32));
            if(training.Count>0)
            {
                var queued=training.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var size=_hudFont!.MeasureString(queued);
                _spriteBatch!.Draw(_pixel!,new Rectangle(rect.Right-(int)size.X-8,rect.Y+2,(int)size.X+6,16),MenuBackgroundColor);
                _spriteBatch.DrawString(_hudFont,queued,new(rect.Right-size.X-5,rect.Y+4),UiText);
            }
            var count=$"{option.Count}/{option.Capacity}";
            _spriteBatch!.DrawString(_hudFont!,count,new(rect.Center.X-_hudFont!.MeasureString(count).X/2,rect.Y+38),UiMuted);
            if(rect.Contains(Mouse.GetState().Position))
                DrawCommandTrainingTooltip(option,name);
        }
    }
    private void DrawCommandTrainingTooltip(SettlementRecruitmentOption option,string name)
    {
        var parts=CommandCostParts(name,option.Food,option.Wood,option.Wealth);
        var width=(int)MathF.Ceiling(Math.Max(parts.Sum(part=>_hudFont!.MeasureString(part.Text).X),
            option.Available?0:_hudFont!.MeasureString(option.Reason).X))+16;
        var height=option.Available?25:43;
        var tooltip=new Rectangle(Math.Clamp(CommandTrainingPanel.X,0,Math.Max(0,GraphicsDevice.Viewport.Width-width)),
            CommandTrainingPanel.Y-height-2,width,height);
        DrawUiPanel(tooltip);var x=(float)tooltip.X+8;
        foreach(var part in parts)
        {
            _spriteBatch!.DrawString(_hudFont!,part.Text,new(x,tooltip.Y+6),part.Tint);
            x+=_hudFont!.MeasureString(part.Text).X;
        }
        if(!option.Available)DrawCommandText(option.Reason,tooltip.X+8,tooltip.Y+23,UiMuted);
    }
}
