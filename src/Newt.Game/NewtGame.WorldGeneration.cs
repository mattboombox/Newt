using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private IEnumerator<WorldGenerationProgress>? _worldRegenerationSteps;
    private WorldGenerationProgress _worldRegenerationProgress=new(0,"Preparing world");
    private WorldGenerationProgress _worldWorkerProgress=new(0,"Preparing world");
    private bool _worldRegenerationNeedsDraw;
    private void BeginWorldRegeneration(bool directEdit,bool transform,bool editingVisitedWorld,bool editingWorld)
    {
        _worldRegenerationProgress=new(0,"Preparing world");_worldRegenerationNeedsDraw=true;
        _worldRegenerationSteps=RegenerateWorldStages(SetupGenerationOptions(),directEdit,transform,editingVisitedWorld,editingWorld).GetEnumerator();
        _setupMenuOpen=false;_uiMouseCaptured=true;_accumulator=TimeSpan.Zero;
        IsMouseVisible=true;
    }
    private IEnumerable<WorldGenerationProgress> RegenerateWorldStages(WorldGenerationOptions options,bool directEdit,
        bool transform,bool editingVisitedWorld,bool editingWorld)
    {
        yield return new(0,"Preparing world");
        if(directEdit)
        {
            yield return new(.15f,"Updating world environment");
            _world.ApplyEnvironmentSettings(options with{LifeLevel=_menuLifeLevel});
            _generationLifeLevel=_world.LifeLevel;_visitedEditNeedsClimateRefresh=false;
        }
        else
        {
            Volatile.Write(ref _worldWorkerProgress,new WorldGenerationProgress(0,"Preparing world"));
            // Only the new, unbound simulation is touched by the worker. The old
            // world, renderer, event subscriptions and UI remain on the game thread.
            var task=Task.Run(()=>
            {
                var generated=WorldGenerator.Generate(options,p=>Volatile.Write(ref _worldWorkerProgress,p with{Fraction=p.Fraction*.85f}));
                if(!transform)
                {
                    Volatile.Write(ref _worldWorkerProgress,new(.87f,"Settling the new world"));
                    generated.WarmUpGeneration(p=>Volatile.Write(ref _worldWorkerProgress,new(.87f+p*.09f,"Settling the new world")));
                }
                return generated;
            });
            while(!task.IsCompleted)yield return Volatile.Read(ref _worldWorkerProgress);
            var world=task.GetAwaiter().GetResult();
            if(transform)
            {
                yield return new(.88f,"Preparing terrain changes");
                BeginWorldTerrainTransition(world);
                while(_world.IsMapTypeTransitioning)
                {
                    yield return new(.9f+.06f*_world.MapTypeTransitionStep/SimulationWorld.MapTypeTransitionSteps,
                        $"Shaping terrain {_world.MapTypeTransitionStep+1} / {SimulationWorld.MapTypeTransitionSteps}");
                    _world.AdvanceMapTypeTransition();
                }
                _completeVisitedEditAfterTransition=false;
            }
            else
            {
                yield return new(.97f,"Preparing world view");
                if(editingVisitedWorld)GenerateVisitedWorldInPlace(world);
                else GenerateWorld(world,newlyGenerated:true);
            }
        }
        yield return new(.99f,"Preparing world image");
        if(editingVisitedWorld)CompleteVisitedWorldEdit();
        else if(_systemViewOpen && _systemCreatingSlot>=0)
        {
            if(editingWorld)
            {
                CompleteVisitedWorldEdit();_systemViewOpen=false;
                _systemVisitingSlot=-1;_systemTransition=0;
            }
            else CompleteSystemWorldCreation();
        }
        if(_galaxySystems is not null)StoreGalaxySystem();
        yield return new(1,"Ready");
    }
    private void AdvanceWorldRegeneration()
    {
        if(_worldRegenerationSteps is null || _worldRegenerationNeedsDraw)return;
        if(_worldRegenerationSteps.MoveNext())
        {
            _worldRegenerationProgress=_worldRegenerationSteps.Current;
            _worldRegenerationNeedsDraw=true;return;
        }
        _worldRegenerationSteps.Dispose();_worldRegenerationSteps=null;
        _waitingForInputRelease=true;_lastPerformanceUpdateTimestamp=0;ResetSpeedGuard();
        IsMouseVisible=!IsWalkingCamera || _playerCursorFree;
    }
    private void DrawWorldRegenerationProgress()
    {
        GraphicsDevice.Clear(Color.Black);
        if(_spriteBatch is null || _pixel is null || _hudFont is null)return;
        var width=Math.Min(500,GraphicsDevice.Viewport.Width-24);
        var panel=new Rectangle((GraphicsDevice.Viewport.Width-width)/2,Math.Max(12,(GraphicsDevice.Viewport.Height-146)/2),width,146);
        var progress=Math.Clamp(_worldRegenerationProgress.Fraction,0,1);
        _spriteBatch.Begin(samplerState:SamplerState.PointClamp);DrawUiPanel(panel);
        _spriteBatch.DrawString(_hudFont,"REGENERATING WORLD",new Vector2(panel.X+16,panel.Y+14),UiAccent);
        _spriteBatch.DrawString(_hudFont,_worldRegenerationProgress.Label,new Vector2(panel.X+16,panel.Y+46),UiText);
        var bar=new Rectangle(panel.X+16,panel.Y+80,panel.Width-32,18);
        _spriteBatch.Draw(_pixel,bar,UiMuted);
        _spriteBatch.Draw(_pixel,new Rectangle(bar.X+1,bar.Y+1,bar.Width-2,bar.Height-2),UiButton);
        var fill=(int)((bar.Width-2)*progress);
        if(fill>0)_spriteBatch.Draw(_pixel,new Rectangle(bar.X+1,bar.Y+1,fill,bar.Height-2),UiAccent);
        _spriteBatch.DrawString(_hudFont,$"{progress:P0}",new Vector2(panel.X+16,panel.Y+110),UiMuted);
        _spriteBatch.End();_worldRegenerationNeedsDraw=false;
    }
}
