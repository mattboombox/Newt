using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private int _galaxySystemCount = GalaxyGeometry.DefaultSystems, _galaxyEditorCount = GalaxyGeometry.DefaultSystems;
    private bool _galaxyEditorOpen;
    private GalaxyShape _galaxyShape = GalaxyGeometry.RandomShape(Random.Shared), _galaxyEditorShape=GalaxyShape.Irregular;
    private float GalaxyExtent => GalaxyGeometry.Extent(_galaxySystems?.Length ?? _galaxySystemCount, _galaxyShape);
    private Rectangle GalaxyCountButton(int index) => new(24 + index * 55, 104, 48, 26);
    private Rectangle GalaxyShapeBounds => new(24, 138, 324, 28);
    private Rectangle GalaxyApplyBounds => new(24, 174, 200, 28);
    private Rectangle GalaxyCancelBounds => new(236, 174, 112, 28);

    private void UpdateGalaxyEditor(KeyboardState keyboard, MouseState mouse)
    {
        if (WasPressed(keyboard, Keys.Escape)) { _galaxyEditorOpen = false; return; }
        var apply = WasPressed(keyboard, Keys.Enter);
        if (mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released)
        {
            if (GalaxyCancelBounds.Contains(mouse.Position)) { _galaxyEditorOpen = false; return; }
            int[] changes = [-100, -10, -1, 1, 10, 100];
            for (var i = 0; i < changes.Length; i++)
                if (GalaxyCountButton(i).Contains(mouse.Position))
                    _galaxyEditorCount = Math.Clamp(_galaxyEditorCount + changes[i], GalaxyGeometry.MinimumSystems, GalaxyGeometry.MaximumSystems);
            if (GalaxyShapeBounds.Contains(mouse.Position))
                _galaxyEditorShape = GalaxyGeometry.AvailableShapes[(Array.IndexOf(GalaxyGeometry.AvailableShapes,_galaxyEditorShape)+1)%GalaxyGeometry.AvailableShapes.Length];
            apply |= GalaxyApplyBounds.Contains(mouse.Position);
        }
        if (WasPressed(keyboard, Keys.Left)) _galaxyEditorCount = Math.Max(GalaxyGeometry.MinimumSystems, _galaxyEditorCount - 1);
        if (WasPressed(keyboard, Keys.Right)) _galaxyEditorCount = Math.Min(GalaxyGeometry.MaximumSystems, _galaxyEditorCount + 1);
        if (!apply) return;
        _galaxySystemCount = _galaxyEditorCount;
        _galaxyShape = _galaxyEditorShape;
        RegenerateGalaxy(useEditedSettings: true);
    }

    private void DrawGalaxyEditor()
    {
        _spriteBatch!.DrawString(_hudFont!, "EDIT GALAXY", new Vector2(24, 48), UiAccent);
        _spriteBatch.DrawString(_hudFont!, $"Systems: {_galaxyEditorCount} / {GalaxyGeometry.MaximumSystems}", new Vector2(24, 78), UiText);
        string[] labels = ["-100", "-10", "-1", "+1", "+10", "+100"];
        for (var i = 0; i < labels.Length; i++) DrawSystemButton(GalaxyCountButton(i), labels[i]);
        DrawSystemButton(GalaxyShapeBounds, "Shape: " + GalaxyGeometry.ShapeName(_galaxyEditorShape));
        DrawSystemButton(GalaxyApplyBounds, "Apply / regenerate");
        DrawSystemButton(GalaxyCancelBounds, "Cancel");
    }
}
