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
    private int _warHistoryLastLineCount;
    private readonly List<(Rectangle Bounds, GridPosition Village, int Id)> _warHistoryLinks = [];
    private readonly List<(Rectangle Bounds, long WarId)> _warHistoryToggleLinks = [];
    private long? _expandedWarHistoryId;
    private SimulationWorld? _warHistoryExpansionWorld;

    private void ToggleWarHistory()
    {
        _warHistoryOpen = !_warHistoryOpen;
        _warHistoryScroll = 0;
        _warHistoryLinks.Clear();
        _warHistoryToggleLinks.Clear();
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
        {
            foreach (var link in _warHistoryToggleLinks)
                if (link.Bounds.Contains(mouse.Position))
                {
                    _expandedWarHistoryId = _expandedWarHistoryId == link.WarId ? null : link.WarId;
                    return;
                }
            foreach (var link in _warHistoryLinks)
                if (link.Bounds.Contains(mouse.Position) && _world.GetPopulationSettlementId(link.Village) == link.Id)
                {
                    MoveCameraFromChart(link.Village);
                    return;
                }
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
        _warHistoryToggleLinks.Clear();
        var history = _world.WarHistory;
        if (_warHistoryExpansionWorld != _world)
        {
            _warHistoryExpansionWorld = _world;
            _expandedWarHistoryId = null;
        }
        if (!history.Any(entry => entry.Id == _expandedWarHistoryId)) _expandedWarHistoryId = null;
        var lines = history.Reverse().SelectMany(entry =>
            Enumerable.Range(0, entry.Id == _expandedWarHistoryId ? 3 + entry.Villages.Count : 1)
                .Select(line => (Entry: entry, Line: line))).ToArray();
        var latest = history.Count > 0 ? history[^1].Id : 0;
        if (_warHistoryScroll > 0 && latest > _warHistoryLastId)
            _warHistoryScroll += Math.Max(0, lines.Length - _warHistoryLastLineCount);
        _warHistoryLastId = latest;
        _warHistoryLastLineCount = lines.Length;
        const int header = 84, footer = 28, rowHeight = 21, defaultTop = 92;
        var rows = Math.Max(1, Math.Min(30, (MapViewportHeight - defaultTop - header - footer - 12) / rowHeight));
        _warHistoryMaximumScroll = Math.Max(0, lines.Length - rows);
        _warHistoryScroll = Math.Clamp(_warHistoryScroll, 0, _warHistoryMaximumScroll);
        var bounds = PositionViewPanel(ViewPanel.WarHistory, new Rectangle(Math.Max(12, GraphicsDevice.Viewport.Width - 772),
            defaultTop, Math.Min(760, GraphicsDevice.Viewport.Width - 24),
            header + Math.Min(rows, Math.Max(1, lines.Length)) * rowHeight + footer));
        _warHistoryUiBounds = bounds;
        DrawUiPanel(bounds);
        Draw("WAR HISTORY", bounds.X + 14, bounds.Y + 10, UiAccent);
        Draw($"Grand war death toll: {_world.WarDeathToll:N0}   |   {history.Count} conflicts - newest first",
            bounds.X + 14, bounds.Y + 32, UiText);
        _warHistoryCloseBounds = new(bounds.Right - 32, bounds.Y + 8, 24, 24);
        DrawUiCloseButton(_warHistoryCloseBounds);
        _autoWarChartsBounds = new(bounds.X + 10, bounds.Y + 54, bounds.Width - 20, 24);
        _spriteBatch!.Draw(_pixel!, _autoWarChartsBounds,
            _autoWarChartsBounds.Contains(Mouse.GetState().Position) ? UiHover : MenuBackgroundColor);
        Draw($"{(_autoWarCharts ? "[x]" : "[ ]")} Auto war charts", bounds.X + 14, bounds.Y + 58, UiAccent);
        if (history.Count == 0) Draw("No conflicts yet.", bounds.X + 14, bounds.Y + header, UiMuted);
        for (var row = 0; row < rows && row + _warHistoryScroll < lines.Length; row++)
        {
            var (entry, line) = lines[row + _warHistoryScroll];
            var unification = entry.Conflict == "Unification War";
            var y = bounds.Y + header + row * rowHeight;
            var expanded = entry.Id == _expandedWarHistoryId;
            if (line == 0)
            {
                var toggleBounds = new Rectangle(bounds.X + 10, y, bounds.Width - 20, rowHeight);
                _warHistoryToggleLinks.Add((toggleBounds, entry.Id));
                if (expanded || toggleBounds.Contains(Mouse.GetState().Position))
                    _spriteBatch.Draw(_pixel!, toggleBounds, expanded ? UiSelected : UiHover);
            }
            if (line == 2 + entry.Villages.Count) continue;
            if (line == 1)
            {
                var years = entry.EndYear is { } end && end != entry.StartYear
                    ? $"Years {entry.StartYear}-{end}" : $"Year {entry.StartYear}";
                Draw($"{years} | {entry.Casualties:N0} casualties | {entry.Result}",
                    bounds.X + 14, y, entry.EndYear is null ? UiMuted : UiText);
                continue;
            }
            var village = line >= 2 ? entry.Villages[line - 2] : null;
            var suffix = village is null ? "" :
                $" | {village.Participants:N0} participated | {village.Casualties:N0} lost";
            if (village is not null)
            {
                var recruitment = Resources(0, village.RecruitmentWood, village.RecruitmentWealth);
                var gains = Resources(village.GainedFood, village.GainedWood, village.GainedWealth);
                if (recruitment.Length > 0) suffix += " | Recruit: " + recruitment;
                if (!unification && gains.Length > 0) suffix += " | Gained: " + gains;
            }
            var summary = $" | Year {entry.StartYear} | {entry.Casualties:N0} lost | {entry.Result}";
            var prefix = expanded ? "- " : "+ ";
            var title = village is null ? $"{prefix}{entry.Conflict}: {entry.Attacker} / {entry.Defender}{summary}" :
                $"{(unification ? "" : village.Attacking ? "Attack " : "Defend ")}{village.Name}{suffix}";
            var scale = Math.Min(1f, (bounds.Width - 28) / Math.Max(1f, _hudFont!.MeasureString(title).X));
            var x = bounds.X + 14f;
            if (village is null)
            {
                Part(prefix + entry.Conflict + ": ", UiAccent);
                Settlement(entry.Attacker, entry.AttackerPosition, entry.AttackerSettlementId);
                Part(" / ", UiText);
                Settlement(entry.Defender, entry.DefenderPosition, entry.DefenderSettlementId);
                Part(summary, UiText);
            }
            else
            {
                if (!unification) Part(village.Attacking ? "Attack " : "Defend ", UiMuted);
                Settlement(village.Name, village.Position, village.SettlementId);
                Part(suffix, UiText);
            }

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
                if (alive && line >= 2) _warHistoryLinks.Add((link, position!.Value, id!.Value));
                Part(name, alive ? link.Contains(Mouse.GetState().Position) ? UiText : UiAccent : UiMuted);
            }
        }
        Draw("Click a war for details. Click a settlement in details to focus.", bounds.X + 14, bounds.Bottom - 22, UiMuted);

        void Draw(string text, int x, int y, Color tint)
        {
            var scale = Math.Min(1f, (bounds.Width - 28) / Math.Max(1f, _hudFont!.MeasureString(text).X));
            _spriteBatch!.DrawString(_hudFont, text, new Vector2(x, y), tint,
                0, Vector2.Zero, scale, SpriteEffects.None, 0);
        }

        static string Resources(int food, int wood, int wealth)
        {
            var parts = new List<string>();
            if (food > 0) parts.Add($"{food:N0}F");
            if (wood > 0) parts.Add($"{wood:N0}W");
            if (wealth > 0) parts.Add($"{wealth:N0}$");
            return string.Join(" + ", parts);
        }
    }
}
