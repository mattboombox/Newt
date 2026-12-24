using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private sealed class WarChartHistory
    {
        public readonly List<int> Attacking = [];
        public readonly List<int> Defending = [];
        public long NextSampleTick;
    }

    private const int WarChartHeight = 104;
    private const int WarChartGap = 8;
    private readonly Dictionary<long, WarChartHistory> _warCharts = [];
    private IReadOnlyList<ActiveApeWar> _activeWars = [];
    private IReadOnlyList<ActiveApeWar>? _warSummary;
    private SimulationWorld? _warSummaryWorld;
    private long _warSummaryTick = -1;
    private IReadOnlyList<ActiveApeWar> _visibleWarCharts = [];
    private readonly HashSet<long> _dismissedWarCharts = [];
    private readonly List<(Rectangle Bounds, long WarId)> _warChartCloseButtons = [];
    private readonly Dictionary<long, Point> _warChartPositions = [];
    private readonly Dictionary<long, Rectangle> _warChartBounds = [];
    private long? _draggingWarChart;
    private Point _warDragStart, _warDragOrigin;
    private bool _warDragMoved;

    private bool HandleWarChartDrag(MouseState mouse)
    {
        if (_hudHidden || _setupMenuOpen) return false;
        if (_draggingWarChart is { } id)
        {
            var delta = mouse.Position - _warDragStart;
            if (delta.X * delta.X + delta.Y * delta.Y > 16) _warDragMoved = true;
            if (_warDragMoved) _warChartPositions[id] = _warDragOrigin + delta;
            if (mouse.LeftButton == ButtonState.Released)
            {
                if (!_warDragMoved) HandleWarChartClick(mouse);
                _draggingWarChart = null;
            }
            _uiMouseCaptured = true;
            return true;
        }
        if (mouse.LeftButton != ButtonState.Pressed || _previousMouse.LeftButton != ButtonState.Released ||
            IsPointerOverMapViewChart(mouse) || MarketHistoryVisible && _marketHistoryUiBounds.Contains(mouse.Position) ||
            WarHistoryVisible && _warHistoryUiBounds.Contains(mouse.Position) ||
            _toolMenuOpen && (ToolCategoryMenuBounds.Contains(mouse.Position) || ToolChoiceMenuBounds.Contains(mouse.Position))) return false;
        foreach (var (war, bounds) in _warChartBounds.Reverse())
        {
            if (!bounds.Contains(mouse.Position)) continue;
            if (mouse.Y >= bounds.Y + 25 || mouse.X >= bounds.Right - 36) return false;
            _draggingWarChart = war;
            _warDragStart = mouse.Position;
            _warDragOrigin = bounds.Location;
            _warDragMoved = false;
            _uiMouseCaptured = true;
            return true;
        }
        return false;
    }
    private int _warChartScroll;
    private readonly HashSet<CritterId> _hoveredWarMembers = [];
    private readonly HashSet<GridPosition> _hoveredWarCenters = [];
    private readonly Dictionary<CritterId, Color> _warTypeHoverTints = [];
    private readonly Dictionary<CritterId, Color> _warHoverOutlineTints = [];
    private bool _hoveringWarType;
    private readonly List<(Rectangle Bounds, long WarId, bool? Attacking, bool Settlement)> _warChartLinks = [];

    private IReadOnlyList<CritterSnapshot> WarChartParticipants(long warId, bool? attacking) =>
        attacking is { } side ? _world.GetApeWarParticipants(warId, side) :
        _world.GetApeWarParticipants(warId, true).Concat(_world.GetApeWarParticipants(warId, false))
            .DistinctBy(member => member.Id).ToArray();

    private void HandleWarChartClick(MouseState mouse)
    {
        if (_hudHidden) return;
        var topChart = _warChartBounds.Reverse().FirstOrDefault(pair => pair.Value.Contains(mouse.Position)).Key;
        foreach (var button in _warChartCloseButtons)
            if (button.WarId == topChart && button.Bounds.Contains(mouse.Position))
            {
                _dismissedWarCharts.Add(button.WarId);
                _visibleWarCharts = _activeWars.Where(war => _autoWarCharts && !_dismissedWarCharts.Contains(war.Id)).ToArray();
                _warChartLinks.RemoveAll(link => link.WarId == button.WarId);
                _warChartScroll = Math.Clamp(_warChartScroll, 0, Math.Max(0, _visibleWarCharts.Count - VisibleWarChartCount));
                _uiMouseCaptured = true;
                return;
            }
        if (IsWalkingCamera) return;
        foreach (var link in _warChartLinks)
            if (link.WarId == topChart && link.Bounds.Contains(mouse.Position))
            {
                var war = _activeWars.FirstOrDefault(war => war.Id == link.WarId);
                if (!link.Settlement)
                {
                    var participants = WarChartParticipants(link.WarId, link.Attacking);
                    if (participants.Count > 0)
                    {
                        var participant = participants[Random.Shared.Next(participants.Count)];
                        MoveCameraFromChart(participant.Position);
                        break;
                    }
                }
                var destination = link.Attacking is false ? war?.DefenderPosition : war?.AttackerPosition;
                if (destination is { } tile) MoveCameraFromChart(tile);
                break;
            }
    }

    private int VisibleWarChartCount => Math.Max(1,
        (MapViewportHeight - 42 - (_specialViewOpen ? WarChartHeight + 12 : 0)) / (WarChartHeight + WarChartGap));
    private int WarChartWidth => Math.Max(1, Math.Min(380, GraphicsDevice.Viewport.Width - 24));
    private int WarChartX => GraphicsDevice.Viewport.Width - WarChartWidth - 12;

    private bool IsPointerOverWarCharts(MouseState mouse) => !_hudHidden &&
        _warChartBounds.Any(pair => pair.Value.Contains(mouse.Position) &&
            _visibleWarCharts.Any(war => war.Id == pair.Key));

    private void ScrollWarCharts(MouseState mouse)
    {
        var steps = (mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue) / 120;
        _warChartScroll = Math.Clamp(_warChartScroll - steps, 0,
            Math.Max(0, _visibleWarCharts.Count - VisibleWarChartCount));
    }

    private void UpdateWarCharts()
    {
        if (_warSummary is null || _warSummaryWorld != _world || _warSummaryTick != _world.Tick)
        {
            _warSummary = _world.GetActiveApeWars();
            _warSummaryWorld = _world;
            _warSummaryTick = _world.Tick;
        }
        _activeWars = _warSummary;
        var activeIds = _activeWars.Select(war => war.Id).ToHashSet();
        foreach (var id in _warChartPositions.Keys.Where(id => !activeIds.Contains(id)).ToArray())
            _warChartPositions.Remove(id);
        if (_draggingWarChart is { } dragging && !activeIds.Contains(dragging)) _draggingWarChart = null;
        _dismissedWarCharts.RemoveWhere(id => !activeIds.Contains(id));
        _visibleWarCharts = _activeWars.Where(war => _autoWarCharts && !_dismissedWarCharts.Contains(war.Id)).ToArray();
        foreach (var id in _warCharts.Keys.Where(id => !activeIds.Contains(id)).ToArray())
            _warCharts.Remove(id);
        foreach (var war in _activeWars)
        {
            if (!_warCharts.TryGetValue(war.Id, out var history))
            {
                history = new WarChartHistory { NextSampleTick = _world.Tick + PopulationSampleIntervalTicks };
                history.Attacking.Add(war.Armies.Attacking.StartingFighters);
                history.Defending.Add(war.Armies.Defending.StartingFighters);
                _warCharts.Add(war.Id, history);
            }
            if (_world.Tick < history.NextSampleTick) continue;
            AppendPopulationSample(history.Attacking, war.Armies.Attacking.Fighters);
            AppendPopulationSample(history.Defending, war.Armies.Defending.Fighters);
            history.NextSampleTick = _world.Tick + PopulationSampleIntervalTicks;
        }
        _warChartScroll = Math.Clamp(_warChartScroll, 0, Math.Max(0, _visibleWarCharts.Count - VisibleWarChartCount));
        _hoveredWarMembers.Clear();
        _hoveredWarCenters.Clear();
        _warTypeHoverTints.Clear();
        _warHoverOutlineTints.Clear();
        _hoveringWarType = false;
        if (!_hudHidden && !_setupMenuOpen && !_toolMenuOpen)
        {
            var mouse = Mouse.GetState();
            foreach (var link in _warChartLinks)
                if (!(WarHistoryVisible && _warHistoryUiBounds.Contains(mouse.Position)) &&
                    link.Bounds.Contains(mouse.Position) && _visibleWarCharts.Any(war => war.Id == link.WarId))
                {
                    foreach (var member in WarChartParticipants(link.WarId, link.Attacking))
                    {
                        _hoveredWarMembers.Add(member.Id);
                        if (_world.GetSettlementMemberFaction(member.Id) is SettlementFaction.Barbarian &&
                            _world.TryGetApeWarSide(member.Id, out var attackingSide) && !attackingSide)
                            _warHoverOutlineTints[member.Id] = new Color(41, 104, 204);
                        if (_world.GetSettlementMemberHome(member.Id) is { } home)
                            _hoveredWarCenters.Add(home);
                    }
                    var hoveredWar = _activeWars.First(war => war.Id == link.WarId);
                    _hoveringWarType = link.Attacking is null;
                    if (link.Attacking is not false) AddCenter(hoveredWar.AttackerPosition);
                    if (link.Attacking is not true) AddCenter(hoveredWar.DefenderPosition);
                    if (link.Attacking is null)
                        foreach (var attacking in new[] { true, false })
                            foreach (var member in _world.GetApeWarParticipants(link.WarId, attacking))
                                if (member.Species is not CritterSpecies.Wolf &&
                                    MapViewScale.WarHoverColor(_world.GetSettlementMemberFaction(member.Id), attacking) is { } tint)
                                    _warTypeHoverTints[member.Id] = new Color(tint.R, tint.G, tint.B);
                    break;
                }
        }

        void AddCenter(GridPosition? position)
        {
            if (position is not { } tile) return;
            // Lich war positions track the leader; highlight its necropolis when it has one.
            if (_world.TryGetCritterAt(tile, out var leader) && leader.Species is CritterSpecies.Lich &&
                _world.GetNecropolisPopulationHome(leader.Id) is { } necropolis)
                tile = necropolis;
            _hoveredWarCenters.Add(tile);
        }
    }

    private static Color WarArmyColor(ApeWarArmyStatus army, bool attacking, bool barbarian)
    {
        if (army.Wolves) return Color.Gray;
        if (barbarian && !attacking) return new Color(41, 104, 204);
        var color = barbarian ? new Color(195, 65, 65) : army.Undead ? new Color(113, 136, 81) : army.Culture switch
        {
            ApeCulture.Monarchy => new Color(130, 90, 200),
            ApeCulture.Luddite => new Color(65, 145, 75),
            _ => attacking ? new Color(195, 65, 65) : new Color(65, 110, 200),
        };
        return attacking ? new Color(color.ToVector3() * 0.85f) : color;
    }

    private void DrawWarCharts()
    {
        _warChartLinks.Clear();
        _warChartCloseButtons.Clear();
        _warChartBounds.Clear();
        if (_hudHidden || _spriteBatch is null || _pixel is null || _hudFont is null) return;
        var shown = Math.Min(_visibleWarCharts.Count - _warChartScroll, VisibleWarChartCount);
        for (var row = 0; row < shown; row++)
        {
            var war = _visibleWarCharts[row + _warChartScroll];
            var history = _warCharts[war.Id];
            var position = _warChartPositions.GetValueOrDefault(war.Id, new Point(WarChartX, 12 + row * (WarChartHeight + WarChartGap)));
            var bounds = new Rectangle(Math.Clamp(position.X, 0, Math.Max(0, GraphicsDevice.Viewport.Width - WarChartWidth)),
                Math.Clamp(position.Y, 0, Math.Max(0, MapViewportHeight - WarChartHeight)), WarChartWidth, WarChartHeight);
            _warChartBounds[war.Id] = bounds;
            DrawUiPanel(bounds);
            var heading = war.IsCivilWar
                ? $"{war.WarType} / {war.Attacker}"
                : $"{war.WarType} / {war.Attacker} / {war.Defender}";
            var close = new Rectangle(bounds.Right - 32, bounds.Y + 4, 24, 24);
            _warChartCloseButtons.Add((close, war.Id));
            DrawUiCloseButton(close);
            var headingScale = Math.Min(1f, (bounds.Width - 52) / Math.Max(1f, _hudFont.MeasureString(heading).X));
            var headingX = (float)bounds.X + 12;
            DrawSettlementLink(war.WarType, null, settlement: false);
            DrawHeadingText(" / ");
            DrawSettlementLink(war.Attacker, war.IsCivilWar ? null : true);
            if (!war.IsCivilWar)
            {
                DrawHeadingText(" / ");
                DrawSettlementLink(war.Defender, false);
            }
            var attacking = war.Armies.Attacking;
            var defending = war.Armies.Defending;
            var red = WarArmyColor(attacking, true,
                war.AttackerPosition is { } attackerTile && _world.IsBarbarianVillage(attackerTile));
            var blue = WarArmyColor(defending, false, war.DefenderPosition is { } defenderTile && _world.IsBarbarianVillage(defenderTile));
            DrawLegend(attacking, war.WarType == "Unification War" ? "Village" : "Attack", red, bounds.X + 12, true);
            DrawLegend(defending, war.WarType == "Unification War" ? "Village" : "Defend", blue, bounds.X + bounds.Width / 2, false);

            var graph = new Rectangle(bounds.X + 12, bounds.Y + 46, bounds.Width - 24, 46);
            var maximum = Math.Max(1, new[] { attacking.StartingFighters, defending.StartingFighters,
                attacking.Fighters, defending.Fighters, history.Attacking.Max(), history.Defending.Max() }.Max());
            _spriteBatch.Draw(_pixel, graph, UiInset);
            _spriteBatch.Draw(_pixel, new Rectangle(graph.X, graph.Bottom - 1, graph.Width, 1), new Color(65, 76, 84));
            if (attacking.StopAt == defending.StopAt)
                DrawMinimum(attacking.StopAt, UiMuted);
            else
            {
                DrawMinimum(attacking.StopAt, red);
                DrawMinimum(defending.StopAt, blue);
            }
            DrawSeries(history.Attacking, attacking.Fighters, red);
            DrawSeries(history.Defending, defending.Fighters, blue);

            void DrawLegend(ApeWarArmyStatus army, string name, Color color, int x, bool attackingSide)
            {
                var text = $"{name} {army.Fighters:N0}{(army.PopulationTarget ? " pop" : "")}";
                var textSize = _hudFont.MeasureString(text);
                var linkBounds = Rectangle.Intersect(bounds,
                    new Rectangle(x, bounds.Y + 25, 16 + (int)MathF.Ceiling(textSize.X),
                        Math.Max(16, (int)MathF.Ceiling(textSize.Y))));
                _warChartLinks.Add((linkBounds, war.Id, attackingSide, false));
                _spriteBatch.Draw(_pixel, new Rectangle(x, bounds.Y + 29, 10, 10), color);
                _spriteBatch.DrawString(_hudFont, text,
                    new Vector2(x + 16, bounds.Y + 26),
                    linkBounds.Contains(Mouse.GetState().Position) ? Color.White : UiAccent);
            }

            void DrawHeadingText(string text)
            {
                _spriteBatch.DrawString(_hudFont, text, new Vector2(headingX, bounds.Y + 8), UiAccent,
                    0, Vector2.Zero, headingScale, SpriteEffects.None, 0);
                headingX += _hudFont.MeasureString(text).X * headingScale;
            }

            void DrawSettlementLink(string text, bool? attackingSide, bool settlement = true)
            {
                var size = _hudFont.MeasureString(text) * headingScale;
                var linkBounds = new Rectangle((int)headingX, bounds.Y + 7, (int)MathF.Ceiling(size.X),
                    Math.Max(16, (int)MathF.Ceiling(size.Y)));
                _warChartLinks.Add((linkBounds, war.Id, attackingSide, settlement));
                _spriteBatch.DrawString(_hudFont, text, new Vector2(headingX, bounds.Y + 8),
                    linkBounds.Contains(Mouse.GetState().Position) ? Color.White : UiAccent,
                    0, Vector2.Zero, headingScale, SpriteEffects.None, 0);
                headingX += size.X;
            }

            int GraphY(int value) => graph.Bottom - 2 - (int)MathF.Round(value / (float)maximum * (graph.Height - 3));

            void DrawMinimum(int value, Color color)
            {
                var y = GraphY(value);
                for (var x = graph.X; x < graph.Right; x += 7)
                    _spriteBatch.Draw(_pixel, new Rectangle(x, y, Math.Min(4, graph.Right - x), 1), color);
            }

            void DrawSeries(IReadOnlyList<int> samples, int current, Color color)
            {
                var previous = new Point(graph.X, GraphY(samples[0]));
                for (var i = 1; i <= samples.Count; i++)
                {
                    var value = i == samples.Count ? current : samples[i];
                    var next = new Point(graph.X + i * (graph.Width - 1) / samples.Count, GraphY(value));
                    DrawPixelLine(previous, next, color);
                    previous = next;
                }
            }
        }
        if (_activeWars.Count > VisibleWarChartCount)
            _spriteBatch.DrawString(_hudFont, $"Wars {_warChartScroll + 1}-{_warChartScroll + shown}/{_activeWars.Count}  Scroll for more",
                new Vector2(WarChartX + 12, 12 + shown * (WarChartHeight + WarChartGap)), UiText);
    }
}
