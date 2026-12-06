using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private const int MarketHistoryWindowMode = 4;
    private int _marketHistoryScroll, _marketHistoryMaximumScroll;
    private long _marketHistoryLastSequence;
    private Rectangle _marketHistoryCloseBounds;
    private readonly List<(Rectangle Bounds, GridPosition Village, int Id)> _marketHistoryLinks = [];

    private void ToggleMarketHistory()
    {
        _populationWindowMode = _populationWindowMode == MarketHistoryWindowMode ? 0 : MarketHistoryWindowMode;
        _marketHistoryScroll = 0;
        _hudHidden = false;
        _populationLinks.Clear();
        _villagePopulationLinks.Clear();
        _marketHistoryLinks.Clear();
    }

    private void HandleMarketHistoryClick(MouseState mouse)
    {
        _uiMouseCaptured = true;
        if (_marketHistoryCloseBounds.Contains(mouse.Position))
        {
            _populationWindowMode = 0;
            return;
        }
        foreach (var link in _marketHistoryLinks)
            if (link.Bounds.Contains(mouse.Position) && _world.GetApeVillageId(link.Village) == link.Id)
            {
                MoveCameraFromChart(link.Village);
                return;
            }
    }

    private void ScrollMarketHistory(MouseState mouse)
    {
        var steps = (mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue) / 120;
        _marketHistoryScroll = Math.Clamp(_marketHistoryScroll - steps * 3, 0, _marketHistoryMaximumScroll);
    }

    private void DrawMarketHistoryWindow()
    {
        _marketHistoryLinks.Clear();
        var history = _world.MarketHistory;
        var latest = history.Count > 0 ? history[^1].Sequence : 0;
        if (_marketHistoryScroll > 0 && latest > _marketHistoryLastSequence)
            _marketHistoryScroll += (int)Math.Min(history.Count, latest - _marketHistoryLastSequence);
        _marketHistoryLastSequence = latest;
        const int header = 58, footer = 28, rowHeight = 46;
        var rows = Math.Max(1, Math.Min(12, (MapViewportHeight - header - footer - 24) / rowHeight));
        _marketHistoryMaximumScroll = Math.Max(0, history.Count - rows);
        _marketHistoryScroll = Math.Clamp(_marketHistoryScroll, 0, _marketHistoryMaximumScroll);
        var bounds = new Rectangle(12, 12, Math.Min(760, GraphicsDevice.Viewport.Width - 24),
            header + Math.Min(rows, Math.Max(1, history.Count)) * rowHeight + footer);
        _populationUiBounds = bounds;
        _spriteBatch!.Draw(_pixel!, bounds, new Color(76, 91, 102));
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4), MenuBackgroundColor);
        Draw("MARKET HISTORY", new(bounds.X + 14, bounds.Y + 10), Color.Gold);
        Draw($"{history.Count} recent trades - newest first", new(bounds.X + 14, bounds.Y + 32), Color.LightGray);
        _marketHistoryCloseBounds = new(bounds.Right - 32, bounds.Y + 8, 24, 24);
        Draw("X", new(_marketHistoryCloseBounds.X + 6, _marketHistoryCloseBounds.Y + 3), Color.White);
        if (history.Count == 0)
            Draw("No market transactions yet.", new(bounds.X + 14, bounds.Y + header), Color.LightGray);
        for (var row = 0; row < rows && row + _marketHistoryScroll < history.Count; row++)
        {
            var entry = history[history.Count - 1 - row - _marketHistoryScroll];
            var trade = entry.Trade;
            var y = bounds.Y + header + row * rowHeight;
            var detail = $" bought {trade.Amount} {(trade.Food ? "food" : "wood")} for {trade.Amount} wealth";
            Line(entry.BuyerName, "", detail, trade.Buyer, entry.BuyerId, y);
            Line(entry.SellerName, "from ", $". Year {entry.Year}.", trade.Seller, entry.SellerId, y + 19);
        }
        Draw("Click a settlement name to focus. Scroll for older trades.",
            new(bounds.X + 14, bounds.Bottom - 22), Color.LightGray,
            Math.Min(1, (bounds.Width - 28) / _hudFont!.MeasureString("Click a settlement name to focus. Scroll for older trades.").X));

        void Line(string name, string prefix, string suffix, GridPosition village, int id, int y)
        {
            var text = prefix + name + suffix;
            var scale = Math.Min(1, (bounds.Width - 28) / Math.Max(1, _hudFont!.MeasureString(text).X));
            var x = bounds.X + 14f;
            Draw(prefix, new(x, y), Color.White, scale);
            x += _hudFont.MeasureString(prefix).X * scale;
            var alive = _world.GetApeVillageId(village) == id;
            var nameSize = _hudFont.MeasureString(name) * scale;
            var link = new Rectangle((int)x, y, (int)MathF.Ceiling(nameSize.X), (int)MathF.Ceiling(nameSize.Y));
            Draw(name, new(x, y), alive ? link.Contains(Mouse.GetState().Position) ? Color.White : Color.SkyBlue : Color.Gray, scale);
            if (alive) _marketHistoryLinks.Add((link, village, id));
            Draw(suffix, new(x + nameSize.X, y), Color.White, scale);
        }
        void Draw(string text, Vector2 position, Color tint, float scale = 1) =>
            _spriteBatch.DrawString(_hudFont!, text, position, tint, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }
}
