using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly InactivityAutoSpeed _idleAutoSpeed=new();
    private void UpdateIdleAutoSpeed(double seconds,KeyboardState keyboard,MouseState mouse)
    {
        var eligible=!_paused && !_systemViewOpen && !_setupMenuOpen && !_world.IsMapTypeTransitioning;
        var hasInput=IsActive && (keyboard.GetPressedKeyCount()>0 || keyboard!=_previousKeyboard ||
            mouse!=_previousMouse || mouse.LeftButton is ButtonState.Pressed || mouse.RightButton is ButtonState.Pressed ||
            mouse.MiddleButton is ButtonState.Pressed || mouse.XButton1 is ButtonState.Pressed || mouse.XButton2 is ButtonState.Pressed);
        if(_idleAutoSpeed.Advance(seconds,eligible,hasInput))_simulationSpeedGuard.Enabled=true;
    }
}
