using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private enum ViewPanel { Special, Population, Market, WarHistory, Critterpedia }
    private bool _viewMenuOpen, _playerCursorFree;
    private bool PlayerMouseCaptured => IsWalkingCamera && !_playerCursorFree &&
        !_setupMenuOpen && !_controlsWindowOpen;
    private readonly Dictionary<ViewPanel, Point> _viewPanelPositions = [];
    private ViewPanel? _draggingViewPanel;
    private Point _viewDragStart, _viewDragOrigin;
    private bool _viewDragMoved;
    private Rectangle ViewMenuIconBounds => new(12, 12, 30, 28);
    private Rectangle ControlsHelpButtonBounds => new(ViewMenuIconBounds.Right + 6, ViewMenuIconBounds.Y, 30, 28);
    private Rectangle ViewMenuBounds => _graphicsMenu && !_setupMenuOpen
        ? new(12, 44, 280, GraphicsRows.Length * 30)
        : new(12, 44, 230, _setupMenuOpen ? 210 : 240);

    private Rectangle PositionViewPanel(ViewPanel panel, Rectangle bounds)
    {
        var position = _viewPanelPositions.GetValueOrDefault(panel,
            new Point(bounds.X, panel is ViewPanel.Special or ViewPanel.Critterpedia ? bounds.Y : Math.Max(52, bounds.Y)));
        bounds.X = Math.Clamp(position.X, 0, Math.Max(0, GraphicsDevice.Viewport.Width - bounds.Width));
        bounds.Y = Math.Clamp(position.Y, panel is ViewPanel.Special ? 28 : 0,
            Math.Max(panel is ViewPanel.Special ? 28 : 0, MapViewportHeight - bounds.Height));
        return bounds;
    }

    private void HandlePlayerCursorToggle(MouseState mouse)
    {
        if (!IsWalkingCamera) return;
        if (mouse.MiddleButton == ButtonState.Pressed && _previousMouse.MiddleButton == ButtonState.Released)
        {
            _playerCursorFree = !_playerCursorFree;
            _firstPersonMouseReady = false;
            IsMouseVisible = _playerCursorFree;
        }
    }

    private bool HandleControlsHelpButtonInput(MouseState mouse)
    {
        if (_hudHidden || _systemViewOpen || _draggingControlsWindow || !ControlsHelpButtonBounds.Contains(mouse.Position)) return false;
        if (mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released)
        {
            _controlsWindowOpen = !_controlsWindowOpen;
            _uiMouseCaptured = true;
        }
        return true;
    }

    private bool HandleViewMenuInput(MouseState mouse)
    {
        if (_hudHidden) return false;
        if (HandleControlsHelpButtonInput(mouse)) return true;
        if (!_viewMenuOpen && !_setupMenuOpen && _controlsWindowOpen && _controlsUiBounds.Contains(mouse.Position)) return false;
        if (_draggingWarChart is not null && HandleWarChartDrag(mouse)) return true;
        var pressed = mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
        if (_draggingViewPanel is { } dragging)
        {
            var delta = mouse.Position - _viewDragStart;
            if (delta.X * delta.X + delta.Y * delta.Y > 16) _viewDragMoved = true;
            if (_viewDragMoved && dragging == ViewPanel.Critterpedia && _critterpediaExpanded)
            {
                var fraction = Math.Clamp((float)(_viewDragStart.X - _viewDragOrigin.X) / Math.Max(1, _critterpediaBounds.Width), 0, 1);
                var titleOffset = _viewDragStart.Y - _viewDragOrigin.Y;
                _critterpediaExpanded = false;
                var restored = CritterpediaWindowBounds;
                _viewDragOrigin = new Point(mouse.X - (int)(restored.Width * fraction), mouse.Y - titleOffset);
                _viewDragStart = mouse.Position;
                delta = Point.Zero;
            }
            if (_viewDragMoved) _viewPanelPositions[dragging] = _viewDragOrigin + delta;
            if (mouse.LeftButton == ButtonState.Released)
            {
                if (!_viewDragMoved && dragging is ViewPanel.Population) CyclePopulationChart();
                _draggingViewPanel = null;
            }
            _uiMouseCaptured = true;
            return true;
        }
        if (ViewMenuIconBounds.Contains(mouse.Position))
        {
            if (pressed)
            {
                _graphicsMenu = false;
                _viewMenuOpen = !_viewMenuOpen;
            }
            return true;
        }
        if (_viewMenuOpen)
        {
            if (ViewMenuBounds.Contains(mouse.Position))
            {
                if (pressed)
                {
                    var row = (mouse.Y - ViewMenuBounds.Y) / 30;
                    if (_graphicsMenu && !_setupMenuOpen) ClickGraphicsRow(row);
                    else if (row == 7) _graphicsMenu = true;
                    else if (row == 0)
                    {
                        _specialViewOpen = !_specialViewOpen;
                        if (!_specialViewOpen) _mapView = MapView.Normal;
                    }
                    else if (row == 1)
                        _populationWindowMode = _populationWindowMode is 1 or 2 or 3 ? 0 : 1;
                    else if (row == 2) ToggleMarketHistory();
                    else if (row == 3) ToggleWarHistory();
                    else if (row == 4)
                    {
                        if (_setupMenuOpen) CancelMapSelector();
                        else OpenSystemView();
                    }
                    else if (row == 6) { ToggleCritterpedia(); _viewMenuOpen = false; }
                    else if (_setupMenuOpen) CancelMapSelector();
                    else EditVisitedWorld();
                    _uiMouseCaptured = true;
                }
                return true;
            }
            if (pressed)
            {
                _viewMenuOpen = false;
                _uiMouseCaptured = true;
                return true;
            }
        }
        if (_setupMenuOpen) return false;
        if (CritterpediaVisible && pressed &&
            new Rectangle(_critterpediaBounds.X + 8, _critterpediaBounds.Y + 4,
                Math.Max(1, _critterpediaBounds.Width - 16), 48).Contains(mouse.Position) &&
            !_critterpediaCloseBounds.Contains(mouse.Position) && !_critterpediaExpandBounds.Contains(mouse.Position) &&
            !_critterpediaFitBounds.Contains(mouse.Position))
            return StartDrag(ViewPanel.Critterpedia, _critterpediaBounds);
        if (HandleCritterpediaInput(mouse)) return true;
        if (WarHistoryVisible && _warHistoryUiBounds.Contains(mouse.Position))
        {
            var bounds = _warHistoryUiBounds;
            if (pressed && new Rectangle(bounds.X + 8, bounds.Y + 4, Math.Max(1, bounds.Width - 44), 26).Contains(mouse.Position))
                return StartDrag(ViewPanel.WarHistory, bounds);
            if (pressed && mouse.ScrollWheelValue == _previousMouse.ScrollWheelValue) HandleWarHistoryClick(mouse);
            ScrollWarHistory(mouse);
            _uiMouseCaptured = mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed;
            return true;
        }
        if (HandleWarChartDrag(mouse)) return true;
        if (_specialViewOpen && IsPointerOverMapViewChart(mouse))
        {
            var bounds = MapViewChartBounds;
            if (pressed && new Rectangle(bounds.X, bounds.Y, bounds.Width, 28).Contains(mouse.Position))
                return StartDrag(ViewPanel.Special, bounds);
            return false;
        }
        if (MarketHistoryVisible && _marketHistoryUiBounds.Contains(mouse.Position))
        {
            var bounds = _marketHistoryUiBounds;
            if (pressed && new Rectangle(bounds.X + 8, bounds.Y + 4, Math.Max(1, bounds.Width - 44), 26).Contains(mouse.Position))
                return StartDrag(ViewPanel.Market, bounds);
            if (pressed && mouse.ScrollWheelValue == _previousMouse.ScrollWheelValue) HandleMarketHistoryClick(mouse);
            ScrollMarketHistory(mouse);
            _uiMouseCaptured = mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed;
            return true;
        }
        if (!pressed) return false;
        if (PopulationChartVisible)
        {
            var close = _populationCloseBounds;
            var header = new Rectangle(_populationUiBounds.X + 8, _populationUiBounds.Y + 4,
                Math.Max(1, _populationUiBounds.Width - 44), 26);
            if (header.Contains(mouse.Position) && !close.Contains(mouse.Position))
                return StartDrag(ViewPanel.Population, _populationUiBounds);
        }
        return false;

        bool StartDrag(ViewPanel panel, Rectangle bounds)
        {
            _draggingViewPanel = panel;
            _viewDragStart = mouse.Position;
            _viewDragOrigin = bounds.Location;
            _viewDragMoved = false;
            _uiMouseCaptured = true;
            return true;
        }
    }

    private void DrawViewMenu()
    {
        if (_hudHidden || _spriteBatch is null || _pixel is null || _hudFont is null) return;
        var icon = ViewMenuIconBounds;
        _spriteBatch.Draw(_pixel, icon, UiBorder);
        _spriteBatch.Draw(_pixel, new Rectangle(icon.X + 1, icon.Y + 1, icon.Width - 2, icon.Height - 2),
            _viewMenuOpen ? UiSelected : icon.Contains(Mouse.GetState().Position) ? UiHover : MenuBackgroundColor);
        for (var row = 0; row < 3; row++)
            _spriteBatch.Draw(_pixel, new Rectangle(icon.X + 6, icon.Y + 6 + row * 7, 18, 2), UiAccent);
        var help = ControlsHelpButtonBounds;
        _spriteBatch.Draw(_pixel, help, UiBorder);
        _spriteBatch.Draw(_pixel, new Rectangle(help.X + 1, help.Y + 1, help.Width - 2, help.Height - 2),
            help.Contains(Mouse.GetState().Position) ? UiHover : MenuBackgroundColor);
        var helpSize = _hudFont.MeasureString("?");
        _spriteBatch.DrawString(_hudFont, "?", new Vector2(help.Center.X - helpSize.X / 2, help.Center.Y - helpSize.Y / 2), UiAccent);
        if (!_viewMenuOpen) return;
        if (_graphicsMenu && !_setupMenuOpen) { DrawGraphicsMenu(); return; }
        string[] names = ["Special View", "Population Chart", "Market History", "War History", "System", "Edit World", "Critterpedia", "Graphics"];
        bool[] open = [_specialViewOpen, _populationWindowMode is 1 or 2 or 3,
            _marketHistoryOpen, _warHistoryOpen, false, _setupMenuOpen, _critterpediaOpen, false];
        var bounds = ViewMenuBounds;
        DrawUiPanel(bounds);
        for (var row = 0; row < bounds.Height / 30; row++)
        {
            var item = new Rectangle(bounds.X + 1, bounds.Y + row * 30 + 2, bounds.Width - 2, 27);
            _spriteBatch.Draw(_pixel, item, item.Contains(Mouse.GetState().Position)
                ? UiHover : open[row] ? UiSelected : MenuBackgroundColor);
            _spriteBatch.DrawString(_hudFont, row == 7 ? "Graphics >" : $"{(open[row] ? "[x]" : "[ ]")} {names[row]}",
                new Vector2(item.X + 10, item.Y + 6), open[row] ? UiAccent : UiText);
        }
    }
}
