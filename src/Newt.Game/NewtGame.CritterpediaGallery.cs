using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _critterpediaShowSprites;
    private CritterSpecies? _critterpediaTabSpecies;
    private Rectangle _critterpediaSpritesTab, _critterpediaInfoTab, _critterpediaGalleryBounds;
    private int _critterpediaGalleryScroll, _critterpediaGalleryLimit;
    private readonly List<(Rectangle Bounds, int Index)> _critterpediaGalleryLinks = [];

    private bool HandleCritterpediaGalleryInput(MouseState mouse, bool pressed, int wheel)
    {
        if (pressed && _critterpediaSpritesTab.Contains(mouse.Position)) { _critterpediaShowSprites = true; return true; }
        if (pressed && _critterpediaInfoTab.Contains(mouse.Position)) { _critterpediaShowSprites = false; return true; }
        if (!_critterpediaShowSprites || !_critterpediaGalleryBounds.Contains(mouse.Position)) return false;
        _critterpediaGalleryScroll = Math.Clamp(_critterpediaGalleryScroll - wheel * 112, 0, _critterpediaGalleryLimit);
        if (pressed)
            foreach (var (bounds, index) in _critterpediaGalleryLinks)
                if (bounds.Contains(mouse.Position))
                {
                    SelectCritterpediaAppearance(_critterpediaSelection, index);
                    LocateCritterpediaAppearance(_critterpediaSelection, index);
                    break;
                }
        return true;
    }

    private void DrawCritterpediaTabs(Rectangle bounds, int count)
    {
        var width = Math.Max(1, (bounds.Width - 24) / 2);
        _critterpediaSpritesTab = new(bounds.X + 8, bounds.Y + 104, width, 24);
        _critterpediaInfoTab = new(_critterpediaSpritesTab.Right + 8, bounds.Y + 104, width, 24);
        _spriteBatch!.Draw(_pixel!, _critterpediaSpritesTab, _critterpediaShowSprites ? UiSelected : MenuBackgroundColor);
        _spriteBatch.Draw(_pixel!, _critterpediaInfoTab, _critterpediaShowSprites ? MenuBackgroundColor : UiSelected);
        Text($"Sprites ({count})", _critterpediaSpritesTab.X + 8, _critterpediaSpritesTab.Y + 5, UiAccent);
        Text("Details", _critterpediaInfoTab.X + 8, _critterpediaInfoTab.Y + 5, UiAccent);
    }

    private void DrawCritterpediaGallery(CritterSpecies species, Rectangle bounds)
    {
        var variants = CritterpediaVariants(species);
        _critterpediaGalleryBounds = new(bounds.X + 8, bounds.Y + 138, bounds.Width - 16, Math.Max(1, bounds.Height - 154));
        _critterpediaGalleryLinks.Clear();
        var area = _critterpediaGalleryBounds;
        var known = variants.Count(CritterpediaVariantSeen);
        Text($"{known}/{variants.Count} appearances seen", area.X, area.Y, UiMuted, area.Width - 16);
        const int rowHeight = 112;
        var columns = Math.Max(1, (area.Width - 12) / 104);
        var cellWidth = Math.Max(1, (area.Width - 12) / columns);
        var rows = (variants.Count + columns - 1) / columns;
        var content = new Rectangle(area.X, area.Y + 24, area.Width - 12, Math.Max(1, area.Height - 24));
        _critterpediaGalleryLimit = Math.Max(0, rows * rowHeight - content.Height);
        _critterpediaGalleryScroll = Math.Clamp(_critterpediaGalleryScroll, 0, _critterpediaGalleryLimit);
        var selected = _critterpediaVariantIndices.GetValueOrDefault(species);
        var order = Enumerable.Range(0, variants.Count).OrderByDescending(i => CritterpediaVariantSeen(variants[i])).ThenBy(i => i).ToArray();
        for (var slot = 0; slot < order.Length; slot++)
        {
            var i = order[slot];
            var cell = new Rectangle(content.X + slot % columns * cellWidth, content.Y + slot / columns * rowHeight - _critterpediaGalleryScroll,
                Math.Max(1, cellWidth - 6), rowHeight - 6);
            if (!content.Contains(cell)) continue;
            var variant = variants[i];
            var seen = CritterpediaVariantSeen(variant);
            _spriteBatch!.Draw(_pixel!, cell, i == selected && seen ? UiSelected : MenuBackgroundColor);
            var icon = new Rectangle(cell.Center.X - 22, cell.Y + 6, 44, 44);
            DrawCritterIcon(species, icon, variant.Sprite, seen ? Color.White : Color.Black);
            _critterpediaGalleryLinks.Add((cell, i));
            var words = (seen ? variant.Name : "???").Split(' ');
            var line = "";
            var lineNumber = 0;
            foreach (var word in words)
            {
                var next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && _hudFont!.MeasureString(next).X > cell.Width - 8)
                {
                    Text(line, cell.X + 4, cell.Y + 54 + lineNumber++ * 18, seen ? UiText : UiMuted, cell.Width - 8);
                    line = word;
                    if (lineNumber == 2) break;
                }
                else line = next;
            }
            Text(line, cell.X + 4, cell.Y + 54 + lineNumber * 18, seen ? UiText : UiMuted, cell.Width - 8);
        }
        if (_critterpediaGalleryLimit > 0)
        {
            var track = new Rectangle(area.Right - 5, content.Y, 3, content.Height);
            _spriteBatch!.Draw(_pixel!, track, UiBorder);
            var thumbHeight = Math.Max(12, content.Height * content.Height / Math.Max(1, rows * rowHeight));
            var thumbY = track.Y + (track.Height - thumbHeight) * _critterpediaGalleryScroll / _critterpediaGalleryLimit;
            _spriteBatch.Draw(_pixel!, new Rectangle(track.X, thumbY, 3, thumbHeight), UiAccent);
            Text("Wheel to scroll sprites", bounds.X + 8, bounds.Bottom - 13, UiMuted);
        }
    }
}
