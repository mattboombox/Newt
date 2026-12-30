using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private SimulationWorld? _commandWorld;
    private readonly HashSet<CritterId> _commandSelection=[];
    private readonly HashSet<CritterId> _commandSelectionPreview=[];
    private bool IsCommandSelectionHighlighted(CritterId id)=>_commandSelection.Contains(id);
    private bool _commandDragging,_commandBuildingsOpen,_commandAddSelection;
    private Point _commandDragStart,_commandDragEnd;
    private ApeStructureKind? _commandBuilding;
    private GridPosition? _commandDestination;
    private GridPosition? _commandStructureTarget;
    private CritterId _commandTarget;
    private readonly Dictionary<SimulationWorld,Dictionary<int,long>> _settlementControlHistory=[];
    private long _settlementControlSequence;
    private string _commandStatus="Drag to select; right-click to move or attack";
    private static readonly (ApeStructureKind Kind,string Label)[] CommandBuildings=
    [ (ApeStructureKind.Farm,"Farm"),(ApeStructureKind.LumberCamp,"Lumber camp"),
      (ApeStructureKind.ResidentialDistrict,"Housing"),(ApeStructureKind.MilitaryDistrict,"Military district"),
      (ApeStructureKind.Library,"Library"),(ApeStructureKind.Market,"Market"),
      (ApeStructureKind.NavalDistrict,"Harbor"),(ApeStructureKind.Shanty,"Shanty"),
      (ApeStructureKind.Castle,"Castle"),(ApeStructureKind.LudditeTemple,"Luddite temple") ];
    private bool SettlementCommandActive=>ReferenceEquals(_commandWorld,_world) &&
        (_world.CommandedSettlement is not null || _world.CommandedCritter is not null);
    private Rectangle CommandHudBounds=>new(0,MapViewportHeight,GraphicsDevice.Viewport.Width/5,HudHeight);
    private Rectangle CommandEndBounds=>new(CommandHudBounds.Right-(CommandHudBounds.Width<300?80:114),MapViewportHeight+5,CommandHudBounds.Width<300?70:104,23);
    private Rectangle CommandActionBounds(int column)=>new(10+column*(CommandHudBounds.Width-20)/4,
        MapViewportHeight+70,(CommandHudBounds.Width-20)/4-4,24);
    private Rectangle CommandBuildPanel=>new(8,Math.Max(52,MapViewportHeight-164),Math.Min(300,GraphicsDevice.Viewport.Width-16),156);
    private Rectangle CommandBuildChoice(int index)=>new(CommandBuildPanel.X+8+index%5*(CommandBuildPanel.Width-16)/5,
        CommandBuildPanel.Y+50+index/5*48,(CommandBuildPanel.Width-16)/5-4,44);
    private bool IsPointerOverCommandPanel(Point point)=>SettlementCommandActive &&
        (CommandHudBounds.Contains(point) || _commandBuildingsOpen &&
            (_world.CommandedCritter is not null?CommandMagicPanel:CommandBuildPanel).Contains(point) ||
            _commandTrainingOpen && CommandTrainingPanel.Contains(point));
    private void BeginSettlementCommand(GridPosition position)
    {
        if(_heldCritterId.IsValid){_commandStatus="Put down the held critter first";return;}
        if(!_world.TryBeginCommandAt(position))return;
        if(_world.CommandedSettlement is {} village && _world.GetPopulationSettlementId(village) is {} villageId)
        {
            if(!_settlementControlHistory.TryGetValue(_world,out var history))_settlementControlHistory[_world]=history=[];
            history[villageId]=++_settlementControlSequence;
        }
        _commandTarget=default;
        _commandTrainingOpen=false;_commandTrainingSite=_world.CommandedSettlement;_commandTrainingTick=-1;
        _commandWorld=_world;_commandSelection.Clear();_commandBuilding=null;_commandBuildingsOpen=false;_commandDestination=null;
        if(_world.CommandedCritter is {} commanded)_commandSelection.Add(commanded);
        _commandDragging=false;_playerView=PlayerView.FreeCamera;_playerCursorFree=true;
        _firstPersonMouseReady=false;IsMouseVisible=true;_hudHidden=false;
        _toolMenuOpen=_viewMenuOpen=_setupMenuOpen=_worldSettingsOpen=false;
        CancelChartCameraPan();ResetToolRepeat();
        _commandStatus=_world.CommandedCritter is not null?"Right-click: move / attack":"Drag to select; right-click to move or attack";
    }
    private void EndSettlementCommandMode()
    {
        if(IsWalkingCamera && _commandWorld is not null)
        {
            _playerView=PlayerView.FreeCamera;_playerCursorFree=true;
            _firstPersonMouseReady=false;IsMouseVisible=true;
            _distance3D=Math.Clamp(28,6,MaximumDistance3D);_pitch3D=.85f;
        }
        _commandWorld?.EndSettlementCommand();_commandWorld=null;_commandSelection.Clear();
        _commandDragging=false;_commandBuildingsOpen=false;_commandBuilding=null;
        _commandDestination=null;_commandTarget=default;
        _commandTrainingOpen=false;_commandTrainingSite=null;_commandTrainingTick=-1;
    }
    private void ValidateSettlementCommandMode()
    {
        if(_commandWorld is null)return;
        if(!SettlementCommandActive){EndSettlementCommandMode();return;}
        _commandSelection.RemoveWhere(id=>!_world.CanCommandSettlementUnit(id));
        if(_world.CommandedCritter is null)
        {_playerView=PlayerView.FreeCamera;_playerCursorFree=true;}
        _hudHidden=false;
    }
    private bool HandleSettlementCommandPanel(MouseState mouse)
    {
        if(!SettlementCommandActive)return false;
        if((_controlsWindowOpen && _controlsUiBounds.Contains(mouse.Position)) || IsPointerOverCritterpedia(mouse) ||
            IsPointerOverWarCharts(mouse) || IsPointerOverMapViewChart(mouse) ||
            PopulationChartVisible && _populationUiBounds.Contains(mouse.Position) ||
            MarketHistoryVisible && _marketHistoryUiBounds.Contains(mouse.Position) ||
            WarHistoryVisible && _warHistoryUiBounds.Contains(mouse.Position))return false;
        var clicked=mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released;
        if(!IsPointerOverCommandPanel(mouse.Position))return false;
        if(mouse.RightButton is ButtonState.Pressed && _previousMouse.RightButton is ButtonState.Released)
        {if(!RefundCommandTraining(mouse.Position))CloseCommandTabs();return true;}
        if(clicked)
        {
            _commandDragging=false;
            if(CommandEndBounds.Contains(mouse.Position)){EndSettlementCommandMode();return true;}
            if(_world.CommandedCritter is not null){HandleIndividualCommandPanel(mouse.Position);return true;}
            if(HandleCommandTrainingClick(mouse.Position))return true;
            if(CommandActionBounds(0).Contains(mouse.Position))
            {
                _commandSelection.Clear();
                for(var i=0;i<_world.CritterCount;i++)
                {var c=_world.GetCritter(i);if(_world.CanCommandSettlementUnit(c.Id)&&SimulationWorld.IsSettlementMilitary(c.Species))_commandSelection.Add(c.Id);}
                _commandBuilding=null;
            }
            else if(CommandActionBounds(1).Contains(mouse.Position)){_commandBuildingsOpen=!_commandBuildingsOpen;_commandTrainingOpen=false;}
            else if(CommandActionBounds(2).Contains(mouse.Position))
            {
                if(_commandTrainingOpen)_commandTrainingOpen=false;
                else if(_world.CommandedSettlement is {} village)OpenCommandTraining(village);
            }
            else if(CommandActionBounds(3).Contains(mouse.Position))
            {
                _world.StopSettlementUnits(_commandSelection);_commandDestination=null;_commandTarget=default;
                _commandStatus="Selected units returned to normal behavior";
            }
            else if(_commandBuildingsOpen)
                for(var i=0;i<CommandBuildings.Length;i++)if(CommandBuildChoice(i).Contains(mouse.Position))
                { _commandBuilding=CommandBuildings[i].Kind;_commandStatus="Click a connected site; right-click cancels";break; }
        }
        return true;
    }
    private bool TryCommandUnitScreenPosition(CritterSnapshot critter,out Vector2 point)
    {
        if(!TryProjectCommandUnit(critter,out point,out var distance))return false;
        if(!_view3D)return true;
        PickTile3D((int)point.X,(int)point.Y,out var depth,ignoreIceCover:true);
        return !float.IsFinite(depth) || distance<=depth+1;
    }
    private bool TryProjectCommandUnit(CritterSnapshot critter,out Vector2 point,out float distance)
    {
        point=default;distance=0;
        if(!_view3D)
        {
            var location=MapLocation2D(critter.Position);
            point=new(MapOffsetX+(WrappedScreenX(location.X)+.5f)*TileSize,MapOffsetY+(location.Y-_cameraY+.5f)*TileSize);
            return point.Y>=0 && point.Y<MapViewportHeight && point.X>=0 && point.X<GraphicsDevice.Viewport.Width;
        }
        return TryCommandCritterProjection(critter,out point,out distance,out _);
    }
    private CritterId CommandTargetAt(Point pointer)
    {
        if(_view3D)return CommandCritterAtAim(pointer);
        var candidates=new List<(CritterSnapshot Critter,float Distance)>();
        for(var i=0;i<_world.CritterCount;i++)
        {
            if(_view3D && !_visibleCritters3D.ContainsKey(i))continue;
            var critter=_world.GetCritter(i);
            if(critter.IsHeld || _world.CanCommandSettlementUnit(critter.Id) || !TryProjectCommandUnit(critter,out var screen,out _))continue;
            var distance=Vector2.DistanceSquared(screen,pointer.ToVector2());
            if(distance<=100)candidates.Add((critter,distance));
        }
        foreach(var candidate in candidates.OrderBy(c=>c.Distance))
            if(TryCommandUnitScreenPosition(candidate.Critter,out _))return candidate.Critter.Id;
        return default;
    }
    private void CloseCommandTabs()
    {
        _commandBuilding=null;_commandBuildingsOpen=false;_commandTrainingOpen=false;_commandDragging=false;
    }
    private void HandleSettlementCommandWorldInput(MouseState mouse,KeyboardState keyboard)
    {
        if(WasPressed(keyboard,Keys.Escape)){CloseCommandTabs();return;}
        if(CommandCritterWalkingCamera && mouse.LeftButton is ButtonState.Pressed)
        {
            _commandDragging=false;
            var pointer=PlayerMouseCaptured?new Point(GraphicsDevice.Viewport.Width/2,MapViewportHeight/2):mouse.Position;
            var aimed=CommandCritterAtAim(pointer);
            if(aimed.IsValid && _world.RequestCommandCritterAttack(aimed))
            {_commandTarget=aimed;_commandDestination=null;_commandStatus="Attack queued; normal speed and melee range";}
            return;
        }
        if(mouse.RightButton is ButtonState.Pressed && _previousMouse.RightButton is ButtonState.Released)
        {
            _commandDragging=false;
            if(_commandBuilding is not null || _commandSelection.Count==0){CloseCommandTabs();return;}
            var tile=ScreenToWorld(mouse.X,mouse.Y);
            var target=CommandTargetAt(mouse.Position);
            if(target.IsValid && _world.TryGetCritter(target,out var targeted))tile=targeted.Position;
            if(tile is {} destination)
            {
                if(!target.IsValid && _world.TryGetCritterAt(destination,out var victim) && !_world.CanCommandSettlementUnit(victim.Id))target=victim.Id;
                var count=_world.OrderSettlementUnits(_commandSelection,destination,target);
                if(count>0)
                {
                    _commandDestination=destination;_commandTarget=target;
                    _commandStructureTarget=IsCommandAttackStructure(destination)?destination:null;
                }
                else CloseCommandTabs();
                var units=count==1?"unit":"units";
                _commandStatus=count==0?"No valid order for selected units":target.IsValid?$"{count} {units} attacking":$"{count} {units} moving";
            }
            else CloseCommandTabs();
            return;
        }
        if(mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released)
        {
            if(_commandBuilding is {} building)
            {
                if(ScreenToWorld(mouse.X,mouse.Y) is {} site)
                {
                    if(_world.CanPlaceSettlementConstruction(site,building,out _))
                        _world.ReleaseSettlementOrders(_commandSelection.Where(id=>_world.TryGetCritter(id,out var worker) && worker.Species is CritterSpecies.Ape));
                    _world.TryPlaceSettlementConstruction(site,building,out _commandStatus);
                }
                return;
            }
            if(ScreenToWorld(mouse.X,mouse.Y) is {} training && _world.CommandedSettlement is {} village &&
                _world.GetApeStructureVillage(training)==village &&
                _world.GetApeStructure(training) is ApeStructureKind.Village or ApeStructureKind.ResidentialDistrict &&
                !_world.TryGetCritterAt(training,out _))
            {OpenCommandTraining(training);return;}
            _commandDragging=true;_commandDragStart=_commandDragEnd=mouse.Position;
            _commandAddSelection=keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
        }
        if(!_commandDragging)return;
        _commandDragEnd=mouse.Position;
        if(mouse.LeftButton is not ButtonState.Released)return;
        UpdateCommandSelectionPreview();
        _commandDragging=false;
        _commandSelection.Clear();_commandSelection.UnionWith(_commandSelectionPreview);
        _commandStatus="Right-click to move; right-click a critter to attack";
        if(_world.CommandedCritter is not null &&
            (!TryIndividualCommandActionUnit(out var actionUnit) || actionUnit.Species is not CritterSpecies.Lich))
            _commandBuildingsOpen=false;
    }
    private void UpdateCommandSelectionPreview()
    {
        var box=CommandDragBounds;
        var candidates=new List<(CritterId Id,float Distance)>();
        var click=box.Width<6 && box.Height<6;
        for(var i=0;i<_world.CritterCount;i++)
        {
            CritterSnapshot critter;
            if(_view3D){if(!_visibleCritters3D.TryGetValue(i,out critter))continue;}
            else critter=_world.GetCritter(i);
            if(!_world.CanCommandSettlementUnit(critter.Id) || !TryCommandUnitScreenPosition(critter,out var projected))continue;
            var distance=Vector2.DistanceSquared(projected,_commandDragEnd.ToVector2());
            if(click?distance<=225:box.Contains(projected))candidates.Add((critter.Id,distance));
        }
        IEnumerable<CritterId> picked=click?candidates.OrderBy(c=>c.Distance).Take(1).Select(c=>c.Id):candidates.Select(c=>c.Id);
        var selected=_world.PrioritizeSettlementSelection(picked);
        _commandSelectionPreview.Clear();
        if(_commandAddSelection)_commandSelectionPreview.UnionWith(_commandSelection);
        if(_commandAddSelection && click)
        {
            foreach(var id in selected)
                if(!_commandSelectionPreview.Remove(id))_commandSelectionPreview.Add(id);
        }
        else
        {
            _commandSelectionPreview.UnionWith(selected);
        }
    }
    private Rectangle CommandDragBounds=>new(Math.Min(_commandDragStart.X,_commandDragEnd.X),Math.Min(_commandDragStart.Y,_commandDragEnd.Y),
        Math.Abs(_commandDragEnd.X-_commandDragStart.X)+1,Math.Abs(_commandDragEnd.Y-_commandDragStart.Y)+1);
    private void DrawCommandBox(Rectangle box,Color color)
    {
        _spriteBatch!.Draw(_pixel!,new Rectangle(box.X,box.Y,box.Width,1),color);
        _spriteBatch.Draw(_pixel!,new Rectangle(box.X,box.Bottom-1,box.Width,1),color);
        _spriteBatch.Draw(_pixel!,new Rectangle(box.X,box.Y,1,box.Height),color);
        _spriteBatch.Draw(_pixel!,new Rectangle(box.Right-1,box.Y,1,box.Height),color);
    }
    private void DrawSettlementCommandOverlay()
    {
        DrawUnitHighlightBoxes3D();
        if(!SettlementCommandActive)return;
        if(_commandDestination is null)_commandStructureTarget=null;
        if(_commandDragging)DrawCommandBox(CommandDragBounds,Color.White);
        if(_commandTarget.IsValid)
        {
            if(_world.TryGetCritter(_commandTarget,out var target))
            {
                if(_view3D)
                {
                    if(TryCommandUnitScreenPosition(target,out _) && TryCommandCritterProjection(target,out _,out _,out var bounds))
                    {bounds.Inflate(2,2);DrawCommandBox(bounds,Color.Red);}
                }
                else if(TryCommandUnitScreenPosition(target,out var screen))
                    DrawCommandBox(new((int)screen.X-12,(int)screen.Y-12,24,24),Color.Red);
            }
            else {_commandTarget=default;if(_commandStructureTarget is null)_commandDestination=null;}
        }
        if(_commandStructureTarget is {} structure)
        {
            if(IsCommandAttackStructure(structure))
            {
                if(TryCommandStructureBounds(structure,out var bounds))DrawCommandBox(bounds,Color.Red);
            }
            else {_commandStructureTarget=null;_commandDestination=null;}
        }
        else if(!_commandTarget.IsValid && _commandDestination is {} destination)DrawCommandDestination(destination);
        if(_world.CommandedCritter is not null){DrawIndividualCommandOverlay();return;}
        if(_commandBuilding is {} building && !CursorLightPointerOverUi() && ScreenToWorld(Mouse.GetState().X,Mouse.GetState().Y) is {} tile)
        {
            var valid=_world.CanPlaceSettlementConstruction(tile,building,out var reason);
            var tint=valid?new Color(130,215,165):new Color(230,120,110);
            var ghost=new CritterSnapshot(default,CritterSpecies.Ape,tile,1,1,false,false,false);
            if(TryCommandUnitScreenPosition(ghost,out var screen))
            {
                DrawApeStructureSprite(building,(int)screen.X-12,(int)screen.Y-20,24);
                DrawCommandBox(new((int)screen.X-13,(int)screen.Y-21,26,26),tint);
            }
            DrawCommandText(reason,CommandBuildPanel.X,CommandBuildPanel.Y-19,tint);
        }
        if(_commandBuilding is {} placing)DrawCommandPlacementCost(placing);
        DrawCommandTraining();
        if(_commandBuildingsOpen)
        {
            DrawUiPanel(CommandBuildPanel);DrawCommandText("CONSTRUCTION",CommandBuildPanel.X+10,CommandBuildPanel.Y+8,UiAccent);
            if(_world.CommandedSettlement is {} buildingVillage)
            {
                var food=$"Food {_world.GetApeVillageFood(buildingVillage)}";
                DrawCommandText(food,CommandBuildPanel.X+10,CommandBuildPanel.Y+28,EconomyFoodColor);
                DrawCommandText($" | Wood {_world.GetApeVillageWood(buildingVillage)}",CommandBuildPanel.X+10+(int)_hudFont!.MeasureString(food).X,CommandBuildPanel.Y+28,EconomyWoodColor);
            }
            for(var i=0;i<CommandBuildings.Length;i++)
            {
                var (kind,label)=CommandBuildings[i];var rect=CommandBuildChoice(i);
                DrawSystemButton(rect,"");
                DrawApeStructureSprite(kind,rect.Center.X-16,rect.Center.Y-16,32);
                if(rect.Contains(Mouse.GetState().Position))
                {
                    var parts=CommandCostParts(label,SimulationWorld.GetApeStructureFoodCost(kind),
                        SimulationWorld.GetApeStructureWoodCost(kind),SimulationWorld.GetApeStructureWealthCost(kind));
                    var width=(int)MathF.Ceiling(parts.Sum(part=>_hudFont!.MeasureString(part.Text).X))+16;
                    var bounds=new Rectangle(Math.Clamp(rect.X,0,Math.Max(0,GraphicsDevice.Viewport.Width-width)),CommandBuildPanel.Y-29,width,25);
                    DrawUiPanel(bounds);
                    var textX=(float)bounds.X+8;
                    foreach(var part in parts)
                    {
                        _spriteBatch!.DrawString(_hudFont!,part.Text,new Vector2(textX,bounds.Y+6),part.Tint);
                        textX+=_hudFont!.MeasureString(part.Text).X;
                    }
                }
            }
        }
    }
    private void DrawUnitHighlightBoxes3D()
    {
        if(!_view3D || _commandSelection.Count==0 && _hoveredWarMembers.Count==0 &&
            _hoveredSettlement is null && _hoveredConstructionWorker is null)return;
        foreach(var visible in _visibleCritters3D.Values)
        {
            if(!_world.TryGetCritter(visible.Id,out var critter) || critter.IsHeld ||
                !(IsCommandSelectionHighlighted(critter.Id) || _hoveredWarMembers.Contains(critter.Id) || IsHoveredSettlementMember(critter)) ||
                !TryCommandUnitScreenPosition(critter,out _) || !TryCommandCritterProjection(critter,out _,out _,out var bounds))continue;
            var color=_hoveringWarType && _hoveredWarMembers.Contains(critter.Id)
                ?_warTypeHoverTints.GetValueOrDefault(critter.Id,SettlementCritterColor(critter)):Color.White;
            color=_warHoverOutlineTints.GetValueOrDefault(critter.Id,color);
            bounds.Inflate(2,2);DrawCommandBox(bounds,color);
        }
    }
    private bool IsCommandAttackStructure(GridPosition tile)=>_world.CommandedSettlement is {} village &&
        (_world.GetWolfDenCharges(tile) is not null || _world.GetMegaSpiderWebFood(tile) is not null ||
            _world.GetApeStructure(tile) is not (null or ApeStructureKind.Ruin) &&
            _world.GetApeStructureVillage(tile) is {} owner && owner!=village);
    private void DrawCommandPlacementCost(ApeStructureKind building)
    {
        if(_world.CommandedSettlement is not {} village)return;
        var food=SimulationWorld.GetApeStructureFoodCost(building);
        var wood=SimulationWorld.GetApeStructureWoodCost(building);
        var wealth=SimulationWorld.GetApeStructureWealthCost(building);
        var affordable=_world.GetApeVillageFood(village)>=food && _world.GetApeVillageWood(village)>=wood &&
            _world.GetApeVillageWealth(village)>=wealth;
        var name=CommandBuildings.First(entry=>entry.Kind==building).Label;
        var parts=CommandCostParts(name,food,wood,wealth);
        var width=(int)MathF.Ceiling(parts.Sum(part=>_hudFont!.MeasureString(part.Text).X))+16;
        var bounds=new Rectangle(CommandBuildPanel.X,CommandBuildPanel.Y-58,width,25);
        DrawUiPanel(bounds);var x=(float)bounds.X+8;
        foreach(var part in parts)
        {
            _spriteBatch!.DrawString(_hudFont!,part.Text,new(x,bounds.Y+6),affordable?part.Tint:Color.Red);
            x+=_hudFont!.MeasureString(part.Text).X;
        }
    }
    private List<(string Text,Color Tint)> CommandCostParts(string name,int food,int wood,int wealth)
    {
        var parts=new List<(string Text,Color Tint)>{(name,UiText)};
        Add(food,"food",EconomyFoodColor);Add(wood,"wood",EconomyWoodColor);Add(wealth,"wealth",Color.Gold);
        return parts;
        void Add(int cost,string resource,Color tint)
        {
            if(cost<=0)return;
            parts.Add((parts.Count==1?": ":" | ",UiMuted));
            parts.Add(($"{cost} {resource}",tint));
        }
    }
    private void DrawCommandDestination(GridPosition tile)
    {
        var marker=new CritterSnapshot(default,CritterSpecies.Ape,tile,1,1,false,false,false);
        if(!TryCommandUnitScreenPosition(marker,out _))return;
        var corners=new Vector2[4];
        if(!_view3D)
        {
            var location=MapLocation2D(tile);
            var x=MapOffsetX+WrappedScreenX(location.X)*TileSize;
            var y=MapOffsetY+(location.Y-_cameraY)*TileSize;
            corners=[new(x,y),new(x+TileSize,y),new(x+TileSize,y+TileSize),new(x,y+TileSize)];
        }
        else
        {
            var (view,projection)=Matrices3D();var viewport=Viewport3D();
            var height=TileHeight3D(tile);
            if(WaterElevation3D(tile) is {} water)height=Math.Max(height,ThreeDGeometry.ColumnHeight(water));
            var x=_world.Body is WorldBody.Nexus?tile.X:tile.X+MathF.Round((_focus3D.X-tile.X)/_world.Width)*_world.Width;
            for(var i=0;i<4;i++)
            {
                var local=new Vector3(x+(i is 1 or 2?0.95f:0.05f),height+0.04f,tile.Y+(i>=2?0.95f:0.05f));
                var projected=viewport.Project(WorldPoint3D(local,tile),projection,view,Matrix.Identity);
                if(projected.Z<0 || projected.Z>1)return;
                corners[i]=new(projected.X,projected.Y);
            }
        }
        for(var i=0;i<4;i++)DrawSystemLine(corners[i],corners[(i+1)%4],Color.White);
    }
    private void DrawSettlementCommandHud()
    {
        if(_world.CommandedCritter is not null){DrawIndividualCommandHud();return;}
        if(_world.CommandedSettlement is not {} village)return;
        RefreshCommandTraining();
        var y=MapViewportHeight;
        var title=CommandHudBounds.Width<360?"COMMAND":$"COMMAND / {_world.GetApeSettlementName(village,false)}";
        while(title.Length>0 && _hudFont!.MeasureString(title).X>CommandEndBounds.X-44)title=title[..^1];
        DrawBuildingInspectionIcon(village,new Rectangle(10,y+5,18,18));
        DrawCommandText(title,34,y+8,UiAccent);DrawSystemButton(CommandEndBounds,CommandHudBounds.Width<300?"End":"End Command");
        var resources=new (string Text,Color Color)[]
            {($"F {_world.GetApeVillageFood(village)} ",EconomyFoodColor),
             ($"{_commandNetFood:+0.#;-0.#;0}",_commandNetFood<0?Color.Red:EconomyFoodColor),(" | ",UiMuted),
             ($"W {_world.GetApeVillageWood(village)} ",EconomyWoodColor),
             ($"{_commandNetWood:+0.#;-0.#;0}",_commandNetWood<0?Color.Red:EconomyWoodColor),(" | ",UiMuted),
             ($"$ {_world.GetApeVillageWealth(village)} ",Color.Gold),
             ($"{_commandNetWealth:+0.#;-0.#;0}",_commandNetWealth<0?Color.Red:Color.Gold)};
        var resourceX=10f;
        var resourceScale=Math.Min(1f,(CommandHudBounds.Width-20)/Math.Max(1,resources.Sum(part=>_hudFont!.MeasureString(part.Text).X)));
        foreach(var resource in resources)
        {
            _spriteBatch!.DrawString(_hudFont!,resource.Text,new Vector2(resourceX,y+30),resource.Color,0,Vector2.Zero,resourceScale,SpriteEffects.None,0);
            resourceX+=_hudFont!.MeasureString(resource.Text).X*resourceScale;
        }
        DrawCommandText($"Pop {_world.GetApeVillageResidentCount(village)} | Sel {_commandSelection.Count} | Fert {_commandFertility}",10,y+49,UiText);
        DrawSystemButton(CommandActionBounds(0),"Army");DrawSystemButton(CommandActionBounds(1),"Build");
        DrawSystemButton(CommandActionBounds(2),"Train");DrawSystemButton(CommandActionBounds(3),"Stop");
        DrawCommandToggle(CommandAutoBirthBounds,_world.SettlementAutoReproduction?"Auto repro: On":"Auto repro: Off");
        DrawCommandToggle(CommandAutoBuildBounds,_world.SettlementAutoBuild?"Auto build: On":"Auto build: Off");
        var text=_commandStatus;var max=CommandHudBounds.Width-20;
        while(text.Length>0 && _hudFont!.MeasureString(text).X>max)text=text[..^1];
        DrawCommandText(text,10,y+124,UiMuted);
    }
    private void DrawCommandText(string text,int x,int y,Color tint)=>
        _spriteBatch!.DrawString(_hudFont!,text,new Vector2(x,y),tint);
}
