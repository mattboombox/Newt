using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _warHistoryOpen;
    private bool WarHistoryVisible => !_hudHidden && _warHistoryOpen;
    private bool _autoWarCharts = true;
    private Rectangle _warHistoryUiBounds, _warHistoryCloseBounds, _autoWarChartsBounds;
    private int _warHistoryScroll, _warHistoryMaximumScroll;
    private long _warHistoryLastId;
    private readonly List<(Rectangle Bounds, GridPosition Village, int Id)> _warHistoryLinks = [];

    private void ToggleWarHistory()
    {
        _warHistoryOpen = !_warHistoryOpen;
        _warHistoryScroll = 0;
        _warHistoryLinks.Clear();
        _hudHidden = false;
    }

    private void HandleWarHistoryClick(MouseState mouse)
    {
        _uiMouseCaptured = true;
        if (_warHistoryCloseBounds.Contains(mouse.Position)) _warHistoryOpen = false;
        else if (_autoWarChartsBounds.Contains(mouse.Position))
        {
            _autoWarCharts = !_autoWarCharts;
            UpdateWarCharts();
        }
        else
            foreach (var link in _warHistoryLinks)
                if (link.Bounds.Contains(mouse.Position) && _world.GetPopulationSettlementId(link.Village) == link.Id)
                {
                    MoveCameraFromChart(link.Village);
                    return;
                }
    }

    private void ScrollWarHistory(MouseState mouse)
    {
        var steps = (mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue) / 120;
        _warHistoryScroll = Math.Clamp(_warHistoryScroll - steps * 3, 0, _warHistoryMaximumScroll);
    }

    private void DrawWarHistoryWindow()
    {
        _warHistoryLinks.Clear();
        var history = _world.WarHistory;
        var latest = history.Count > 0 ? history[^1].Id : 0;
        if (_warHistoryScroll > 0 && latest > _warHistoryLastId)
            _warHistoryScroll += (int)Math.Min(history.Count, latest - _warHistoryLastId);
        _warHistoryLastId = latest;
        const int header = 84, footer = 28, rowHeight = 46;
        var rows = Math.Max(1, Math.Min(12, (MapViewportHeight - header - footer - 24) / rowHeight));
        _warHistoryMaximumScroll = Math.Max(0, history.Count - rows);
        _warHistoryScroll = Math.Clamp(_warHistoryScroll, 0, _warHistoryMaximumScroll);
        var bounds = PositionViewPanel(ViewPanel.WarHistory, new Rectangle(Math.Max(12, GraphicsDevice.Viewport.Width - 772),
            52, Math.Min(760, GraphicsDevice.Viewport.Width - 24),
            header + Math.Min(rows, Math.Max(1, history.Count)) * rowHeight + footer));
        _warHistoryUiBounds = bounds;
        DrawUiPanel(bounds);
        Draw("WAR HISTORY", bounds.X + 14, bounds.Y + 10, UiAccent);
        Draw($"{history.Count} conflicts - newest first", bounds.X + 14, bounds.Y + 32, UiMuted);
        _warHistoryCloseBounds = new(bounds.Right - 32, bounds.Y + 8, 24, 24);
        DrawUiCloseButton(_warHistoryCloseBounds);
        _autoWarChartsBounds = new(bounds.X + 10, bounds.Y + 54, bounds.Width - 20, 24);
        _spriteBatch!.Draw(_pixel!, _autoWarChartsBounds,
            _autoWarChartsBounds.Contains(Mouse.GetState().Position) ? UiHover : MenuBackgroundColor);
        Draw($"{(_autoWarCharts ? "[x]" : "[ ]")} Auto war charts", bounds.X + 14, bounds.Y + 58, UiAccent);
        if (history.Count == 0) Draw("No conflicts yet.", bounds.X + 14, bounds.Y + header, UiMuted);
        for (var row = 0; row < rows && row + _warHistoryScroll < history.Count; row++)
        {
            var entry = history[history.Count - 1 - row - _warHistoryScroll];
            var y = bounds.Y + header + row * rowHeight;
            var title = $"{entry.Conflict}: {entry.Attacker} / {entry.Defender}";
            var scale = Math.Min(1f, (bounds.Width - 28) / Math.Max(1f, _hudFont!.MeasureString(title).X));
            var x = bounds.X + 14f;
            Part(entry.Conflict + ": ", UiAccent);
            Settlement(entry.Attacker, entry.AttackerPosition, entry.AttackerSettlementId);
            Part(" / ", UiText);
            Settlement(entry.Defender, entry.DefenderPosition, entry.DefenderSettlementId);
            var years = entry.EndYear is { } end && end != entry.StartYear
                ? $"Years {entry.StartYear}-{end}" : $"Year {entry.StartYear}";
            var detail = entry.EndYear is null ? $"{years} | In progress"
                : $"{years} | {entry.Casualties:N0} casualties | {entry.Result}";
            Draw(detail, bounds.X + 14, y + 19, entry.EndYear is null ? UiMuted : UiText);

            void Part(string text, Color tint)
            {
                _spriteBatch.DrawString(_hudFont, text, new Vector2(x, y), tint, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
                x += _hudFont.MeasureString(text).X * scale;
            }
            void Settlement(string name, GridPosition? position, int? id)
            {
                var alive = position is { } village && id is { } identity && _world.GetPopulationSettlementId(village) == identity;
                var size = _hudFont.MeasureString(name) * scale;
                var link = new Rectangle((int)x, y, (int)MathF.Ceiling(size.X), (int)MathF.Ceiling(size.Y));
                if (alive) _warHistoryLinks.Add((link, position!.Value, id!.Value));
                Part(name, alive ? link.Contains(Mouse.GetState().Position) ? UiText : UiAccent : UiMuted);
            }
        }
        Draw("Click a settlement to focus. Scroll for older conflicts.", bounds.X + 14, bounds.Bottom - 22, UiMuted);

        void Draw(string text, int x, int y, Color tint)
        {
            var scale = Math.Min(1f, (bounds.Width - 28) / Math.Max(1f, _hudFont!.MeasureString(text).X));
            _spriteBatch!.DrawString(_hudFont, text, new Vector2(x, y), tint,
                0, Vector2.Zero, scale, SpriteEffects.None, 0);
        }
    }
}
