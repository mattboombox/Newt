using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private SimulationWorld? _commandWorld;
    private readonly HashSet<CritterId> _commandSelection=[];
    private bool _commandDragging,_commandBuildingsOpen;
    private Point _commandDragStart,_commandDragEnd;
    private ApeStructureKind? _commandBuilding;
    private GridPosition? _commandDestination;
    private string _commandStatus="Drag to select; right-click to move or attack";
    private static readonly (ApeStructureKind Kind,string Label)[] CommandBuildings=
    [ (ApeStructureKind.Farm,"Farm"),(ApeStructureKind.LumberCamp,"Lumber camp"),
      (ApeStructureKind.ResidentialDistrict,"Housing"),(ApeStructureKind.MilitaryDistrict,"Military district"),
      (ApeStructureKind.Library,"Library"),(ApeStructureKind.Market,"Market"),
      (ApeStructureKind.NavalDistrict,"Harbor"),(ApeStructureKind.Shanty,"Shanty"),
      (ApeStructureKind.Castle,"Castle"),(ApeStructureKind.LudditeTemple,"Luddite temple") ];
    private bool SettlementCommandActive=>ReferenceEquals(_commandWorld,_world) && _world.CommandedSettlement is not null;
    private Rectangle CommandHudBounds=>new(0,MapViewportHeight,GraphicsDevice.Viewport.Width/5,HudHeight);
    private Rectangle CommandEndBounds=>new(CommandHudBounds.Right-(CommandHudBounds.Width<300?80:114),MapViewportHeight+5,CommandHudBounds.Width<300?70:104,23);
    private Rectangle CommandActionBounds(int column)=>new(10+column*(CommandHudBounds.Width-20)/3,
        MapViewportHeight+70,(CommandHudBounds.Width-20)/3-5,24);
    private Rectangle CommandBuildPanel=>new(8,Math.Max(52,MapViewportHeight-260),Math.Min(440,GraphicsDevice.Viewport.Width-16),252);
    private Rectangle CommandBuildChoice(int index)=>new(CommandBuildPanel.X+8+index%2*(CommandBuildPanel.Width-16)/2,
        CommandBuildPanel.Y+30+index/2*42,(CommandBuildPanel.Width-16)/2-5,39);
    private bool IsPointerOverCommandPanel(Point point)=>SettlementCommandActive &&
        (CommandHudBounds.Contains(point) || _commandBuildingsOpen && CommandBuildPanel.Contains(point));
    private void BeginSettlementCommand(GridPosition position)
    {
        if(_heldCritterId.IsValid){_commandStatus="Put down the held critter first";return;}
        if(!_world.TryBeginSettlementCommand(position))return;
        _commandWorld=_world;_commandSelection.Clear();_commandBuilding=null;_commandBuildingsOpen=false;_commandDestination=null;
        _commandDragging=false;_playerView=PlayerView.FreeCamera;_playerCursorFree=true;
        _firstPersonMouseReady=false;IsMouseVisible=true;_hudHidden=false;
        _toolMenuOpen=_viewMenuOpen=_setupMenuOpen=_worldSettingsOpen=false;
        CancelChartCameraPan();ResetToolRepeat();
        _commandStatus="Drag to select; right-click to move or attack";
    }
    private void EndSettlementCommandMode()
    {
        _commandWorld?.EndSettlementCommand();_commandWorld=null;_commandSelection.Clear();
        _commandDragging=false;_commandBuildingsOpen=false;_commandBuilding=null;
        _commandDestination=null;
    }
    private void ValidateSettlementCommandMode()
    {
        if(_commandWorld is null)return;
        if(!SettlementCommandActive){EndSettlementCommandMode();return;}
        _commandSelection.RemoveWhere(id=>!_world.CanCommandSettlementUnit(id));
        _playerView=PlayerView.FreeCamera;_playerCursorFree=true;_hudHidden=false;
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
        if(clicked)
        {
            _commandDragging=false;
            if(CommandEndBounds.Contains(mouse.Position)){EndSettlementCommandMode();return true;}
            if(CommandActionBounds(0).Contains(mouse.Position))
            {
                _commandSelection.Clear();
                for(var i=0;i<_world.CritterCount;i++)
                {var c=_world.GetCritter(i);if(_world.CanCommandSettlementUnit(c.Id)&&SimulationWorld.IsSettlementMilitary(c.Species))_commandSelection.Add(c.Id);}
                _commandBuilding=null;
            }
            else if(CommandActionBounds(1).Contains(mouse.Position))_commandBuildingsOpen=!_commandBuildingsOpen;
            else if(CommandActionBounds(2).Contains(mouse.Position))_world.StopSettlementUnits(_commandSelection);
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
        PickTile3D((int)point.X,(int)point.Y,out var depth);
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
        var (view,projection)=Matrices3D();
        var tile=critter.Position;var x=_world.Body is WorldBody.Nexus?tile.X:
            tile.X+MathF.Round((_focus3D.X-tile.X)/_world.Width)*_world.Width;
        var height=TileHeight3D(tile);
        if(WaterElevation3D(tile) is {} water)height=Math.Max(height,ThreeDGeometry.ColumnHeight(water));
        var position=WorldPoint3D(new Vector3(x+.5f,height+.5f,tile.Y+.5f),tile);
        var viewport=Viewport3D();var projected=viewport.Project(position,projection,view,Matrix.Identity);
        if(projected.Z<0 || projected.Z>1 || projected.X<0 || projected.X>=viewport.Width || projected.Y<0 || projected.Y>=viewport.Height)return false;
        point=new(projected.X,projected.Y);
        distance=-Vector3.Transform(position,view).Z;
        return true;
    }
    private CritterId CommandTargetAt(Point pointer)
    {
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
    private void HandleSettlementCommandWorldInput(MouseState mouse,KeyboardState keyboard)
    {
        if(WasPressed(keyboard,Keys.Escape)){_commandBuilding=null;_commandBuildingsOpen=false;_commandDragging=false;return;}
        if(mouse.RightButton is ButtonState.Pressed && _previousMouse.RightButton is ButtonState.Released)
        {
            _commandDragging=false;
            if(_commandBuilding is not null){_commandBuilding=null;return;}
            var tile=ScreenToWorld(mouse.X,mouse.Y);
            var target=CommandTargetAt(mouse.Position);
            if(target.IsValid && _world.TryGetCritter(target,out var targeted))tile=targeted.Position;
            if(tile is {} destination)
            {
                if(!target.IsValid && _world.TryGetCritterAt(destination,out var victim) && !_world.CanCommandSettlementUnit(victim.Id))target=victim.Id;
                var count=_world.OrderSettlementUnits(_commandSelection,destination,target);
                if(count>0)_commandDestination=destination;
                var units=count==1?"unit":"units";
                _commandStatus=count==0?"No valid order for selected units":target.IsValid?$"{count} {units} attacking":$"{count} {units} moving";
            }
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
            _commandDragging=true;_commandDragStart=_commandDragEnd=mouse.Position;
        }
        if(!_commandDragging)return;
        _commandDragEnd=mouse.Position;
        if(mouse.LeftButton is not ButtonState.Released)return;
        _commandDragging=false;
        var box=CommandDragBounds;
        var candidates=new List<(CritterId Id,float Distance)>();
        var click=box.Width<6 && box.Height<6;
        for(var i=0;i<_world.CritterCount;i++)
        {
            var critter=_world.GetCritter(i);
            if(!_world.CanCommandSettlementUnit(critter.Id) || !TryCommandUnitScreenPosition(critter,out var projected))continue;
            var distance=Vector2.DistanceSquared(projected,mouse.Position.ToVector2());
            if(click?distance<=225:box.Contains(projected))candidates.Add((critter.Id,distance));
        }
        IEnumerable<CritterId> picked=click?candidates.OrderBy(c=>c.Distance).Take(1).Select(c=>c.Id):candidates.Select(c=>c.Id);
        _commandSelection.Clear();_commandSelection.UnionWith(_world.PrioritizeSettlementSelection(picked));
        _commandStatus="Right-click to move; right-click a critter to attack";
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
        if(!SettlementCommandActive)return;
        if(_commandDragging)DrawCommandBox(CommandDragBounds,Color.White);
        if(_commandDestination is {} destination)
        {
            var marker=new CritterSnapshot(default,CritterSpecies.Ape,destination,1,1,false,false,false);
            if(TryCommandUnitScreenPosition(marker,out var screen))DrawCommandBox(new((int)screen.X-5,(int)screen.Y-5,10,10),UiAccent);
        }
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
        if(_commandBuildingsOpen)
        {
            DrawUiPanel(CommandBuildPanel);DrawCommandText("CONSTRUCTION",CommandBuildPanel.X+10,CommandBuildPanel.Y+8,UiAccent);
            for(var i=0;i<CommandBuildings.Length;i++)
            {
                var (kind,label)=CommandBuildings[i];var rect=CommandBuildChoice(i);
                DrawSystemButton(rect,label);
                DrawCommandText($"{SimulationWorld.GetApeStructureWoodCost(kind)} wood  {SimulationWorld.GetApeStructureFoodCost(kind)} food  {SimulationWorld.GetApeStructureWealthCost(kind)} wealth",
                    rect.X+6,rect.Y+22,UiMuted);
            }
        }
    }
    private void DrawSettlementCommandHud()
    {
        if(_world.CommandedSettlement is not {} village)return;
        var y=MapViewportHeight;
        var title=CommandHudBounds.Width<360?"COMMAND":$"COMMAND / {_world.GetApeSettlementName(village,false)}";
        while(title.Length>0 && _hudFont!.MeasureString(title).X>CommandEndBounds.X-20)title=title[..^1];
        DrawCommandText(title,10,y+8,UiAccent);DrawSystemButton(CommandEndBounds,CommandHudBounds.Width<300?"End":"End Command");
        DrawCommandText($"Food {_world.GetApeVillageFood(village)} | Wood {_world.GetApeVillageWood(village)} | $ {_world.GetApeVillageWealth(village)}",10,y+30,UiText);
        DrawCommandText($"Population {_world.GetApeVillageResidentCount(village)} | Selected {_commandSelection.Count}",10,y+49,UiText);
        DrawSystemButton(CommandActionBounds(0),"Army");DrawSystemButton(CommandActionBounds(1),"Build");DrawSystemButton(CommandActionBounds(2),"Stop");
        var text=_commandStatus;var max=CommandHudBounds.Width-20;
        while(text.Length>0 && _hudFont!.MeasureString(text).X>max)text=text[..^1];
        DrawCommandText(text,10,y+102,UiMuted);DrawCommandText("Drag: select | Right click: order",10,y+121,UiMuted);
    }
    private void DrawCommandText(string text,int x,int y,Color tint)=>
        _spriteBatch!.DrawString(_hudFont!,text,new Vector2(x,y),tint);
}
