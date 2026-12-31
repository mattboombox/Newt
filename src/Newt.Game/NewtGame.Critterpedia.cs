using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _critterpediaOpen;
    private bool CritterpediaVisible => _critterpediaOpen && !_hudHidden && !_systemViewOpen;
    private readonly HashSet<CritterSpecies> _discoveredCritters = [];
    private CritterSpecies _critterpediaSelection = CritterSpecies.Plankton;
    private Rectangle _critterpediaBounds, _critterpediaTreeBounds, _critterpediaDetailsBounds;
    private Rectangle _critterpediaCloseBounds, _critterpediaCountBounds;
    private Rectangle _critterpediaPortraitBounds;
    private readonly Dictionary<CritterSpecies, Rectangle> _critterpediaNodes = [];
    private Vector2 _critterpediaScroll;
    private Vector2 _critterpediaScrollLimit;
    private int _critterpediaDetailScroll, _critterpediaDetailLimit;
    private Point? _critterpediaPan;
    private float _critterpediaZoom = 1f;
    private Rectangle _critterpediaFitBounds;
    private bool _critterpediaExpanded;
    private Rectangle _critterpediaExpandBounds;
    private Rectangle CritterpediaWindowBounds
    {
        get
        {
            if (!_critterpediaExpanded)
                return PositionViewPanel(ViewPanel.Critterpedia, new Rectangle(100, 60,
                    Math.Min(1180, GraphicsDevice.Viewport.Width - 24), Math.Min(680, MapViewportHeight - 64)));
            var top = ViewMenuIconBounds.Bottom + 12;
            return new Rectangle(12, top, GraphicsDevice.Viewport.Width - 24, MapViewportHeight - top - 12);
        }
    }
    private int CritterpediaDetailsWidth(int width) => Math.Min(_critterpediaExpanded ? 520 : 370, width * 2 / 5);
    private SimulationWorld? _critterpediaObservedWorld;
    private readonly Dictionary<CritterSpecies, long> _critterpediaObservedTotals = [];

    private void ToggleCritterpedia()
    {
        _critterpediaOpen = !_critterpediaOpen;
        if (_critterpediaOpen)
        {
            _critterpediaShowSprites = CritterpediaVariants(_critterpediaSelection).Count > 1;
            _critterpediaTabSpecies = _critterpediaSelection;
            // Start at readable size; fitting every branch remains optional.
            _critterpediaZoom = 1f;
            var selected = Critterpedia.Nodes.First(n => n.Species == _critterpediaSelection);
            var bounds = CritterpediaWindowBounds;
            var treeWidth = bounds.Width - CritterpediaDetailsWidth(bounds.Width) - 30;
            _critterpediaScroll = new(Math.Max(0, selected.Depth * 200 - treeWidth / 2 + 88),
                Math.Max(0, selected.Row * 76 - (bounds.Height - 88) / 2 + 28));
        }
    }

    private void FitCritterpediaTree()
    {
        var bounds = CritterpediaWindowBounds;
        var height = bounds.Height;
        var treeWidth = bounds.Width - CritterpediaDetailsWidth(bounds.Width) - 46;
        _critterpediaZoom = Math.Clamp(Math.Min(treeWidth / (Critterpedia.Nodes.Max(n => n.Depth) * 200f + 192),
            (height - 104) / (Critterpedia.Nodes.Max(n => n.Row) * 76f + 72)), 0.2f, 1f);
        _critterpediaScroll = Vector2.Zero;
    }

    private bool IsPointerOverCritterpedia(MouseState mouse) =>
        CritterpediaVisible && _critterpediaBounds.Contains(mouse.Position);

    private static string CritterpediaName(CritterSpecies species) => GetCritterDisplayName(species);
    private int CritterpediaCurrentCount(CritterSpecies species) => _world.GetBiologicalSpeciesCount(species);
    private long CritterpediaHistoricalCount(CritterSpecies species) => _world.GetHistoricalSpeciesCount(species);
    private void DiscoverPresentCritters()
    {
        // Species counters avoid scanning thousands of individual critters.
        if (_world is null || _systemViewOpen || _galaxyViewOpen || _systemGenerationSteps is not null) return;
        foreach (var species in Critterpedia.Entries)
        {
            var total = CritterpediaHistoricalCount(species);
            if (CritterpediaCurrentCount(species) > 0 ||
                ReferenceEquals(_critterpediaObservedWorld, _world) && total > _critterpediaObservedTotals.GetValueOrDefault(species))
                _discoveredCritters.Add(species);
            _critterpediaObservedTotals[species] = total;
        }
        _critterpediaObservedWorld = _world;
    }

    private bool HandleCritterpediaInput(MouseState mouse)
    {
        if (!CritterpediaVisible) { _critterpediaPan = null; return false; }
        if (_critterpediaPan is { } previous)
        {
            if (mouse.LeftButton == ButtonState.Released) _critterpediaPan = null;
            else
            {
                var delta = mouse.Position - previous;
                _critterpediaScroll = Vector2.Clamp(_critterpediaScroll - new Vector2(delta.X, delta.Y), Vector2.Zero, _critterpediaScrollLimit);
                _critterpediaPan = mouse.Position;
            }
            return true;
        }
        if (!IsPointerOverCritterpedia(mouse)) return false;
        var pressed = mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
        var wheel = (mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue) / 120;
        if (pressed && _critterpediaCloseBounds.Contains(mouse.Position)) _critterpediaOpen = false;
        else if (pressed && _critterpediaExpandBounds.Contains(mouse.Position)) _critterpediaExpanded = !_critterpediaExpanded;
        else if (pressed && _critterpediaFitBounds.Contains(mouse.Position)) FitCritterpediaTree();
        else if (pressed && _critterpediaPortraitBounds.Contains(mouse.Position))
        {
            CycleCritterpediaAppearance(_critterpediaSelection);
            LocateCritterpediaAppearance(_critterpediaSelection, _critterpediaVariantIndices.GetValueOrDefault(_critterpediaSelection));
        }
        else if (pressed && _critterpediaCountBounds.Contains(mouse.Position) &&
            _discoveredCritters.Contains(_critterpediaSelection) && !IsWalkingCamera)
        {
            if (_populationClickCycle.Find(_world, Critterpedia.BaseSpecies(_critterpediaSelection), PopulationCounts.Selection.BiologicalSpecies) is { } target)
                MoveCameraFromChart(target.Position);
        }
        else if (HandleCritterpediaGalleryInput(mouse, pressed, wheel)) { }
        else if (_critterpediaTreeBounds.Contains(mouse.Position))
        {
            if (wheel != 0)
            {
                var anchor = new Vector2(mouse.X - _critterpediaTreeBounds.X, mouse.Y - _critterpediaTreeBounds.Y);
                var oldZoom = _critterpediaZoom;
                _critterpediaZoom = Math.Clamp(oldZoom * MathF.Pow(1.2f, wheel), 0.2f, 1.5f);
                _critterpediaScroll = Vector2.Max(Vector2.Zero, (_critterpediaScroll + anchor) * (_critterpediaZoom / oldZoom) - anchor);
            }
            if (pressed)
            {
                var clicked = false;
                foreach (var (species, bounds) in _critterpediaNodes)
                    if (_critterpediaTreeBounds.Contains(bounds) && bounds.Contains(mouse.Position))
                    {
                        if (_critterpediaSelection == species) CycleCritterpediaAppearance(species);
                        _critterpediaSelection = species;
                        _critterpediaDetailScroll = 0;
                        _critterpediaGalleryScroll = 0;
                        _critterpediaShowSprites = CritterpediaVariants(species).Count > 1;
                        _critterpediaTabSpecies = species;
                        clicked = true;
                        break;
                    }
                if (!clicked) _critterpediaPan = mouse.Position;
            }
        }
        else if (_critterpediaDetailsBounds.Contains(mouse.Position))
            _critterpediaDetailScroll = Math.Clamp(_critterpediaDetailScroll - wheel * 3, 0, _critterpediaDetailLimit);
        _uiMouseCaptured = mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed;
        return true;
    }

    private void DrawCritterpedia()
    {
        if (!CritterpediaVisible) return;
        DiscoverPresentCritters();
        _critterpediaBounds = CritterpediaWindowBounds;
        var bounds = _critterpediaBounds;
        var width = bounds.Width;
        var height = bounds.Height;
        DrawUiPanel(bounds);
        _critterpediaCloseBounds = new(bounds.Right - 32, bounds.Y + 8, 24, 24);
        DrawUiCloseButton(_critterpediaCloseBounds);
        _critterpediaExpandBounds = new(bounds.Right - 62, bounds.Y + 8, 24, 24);
        _spriteBatch!.Draw(_pixel!, _critterpediaExpandBounds,
            _critterpediaExpandBounds.Contains(Mouse.GetState().Position) ? UiHover : UiSelected);
        if (_critterpediaExpanded) Outline(new Rectangle(_critterpediaExpandBounds.X + 8, _critterpediaExpandBounds.Y + 5, 11, 10));
        var expandIcon = new Rectangle(_critterpediaExpandBounds.X + 5, _critterpediaExpandBounds.Y + (_critterpediaExpanded ? 9 : 6),
            _critterpediaExpanded ? 11 : 14, _critterpediaExpanded ? 10 : 12);
        _spriteBatch.Draw(_pixel!, expandIcon, MenuBackgroundColor);
        Outline(expandIcon);
        _critterpediaFitBounds = new(bounds.Right - 150, bounds.Y + 8, 78, 24);
        _spriteBatch!.Draw(_pixel!, _critterpediaFitBounds, UiSelected);
        Text("Fit tree", _critterpediaFitBounds.X + 10, _critterpediaFitBounds.Y + 5, UiAccent);
        Text("CRITTERPEDIA  /  TREE OF LIFE", bounds.X + 14, bounds.Y + 12, UiAccent);
        Text($"{_discoveredCritters.Count}/{Critterpedia.Entries.Length} discovered  |  Drag tree to pan; wheel to zoom",
            bounds.X + 14, bounds.Y + 34, UiMuted);
        var detailsWidth = CritterpediaDetailsWidth(width);
        _critterpediaTreeBounds = new(bounds.X + 10, bounds.Y + 58, width - detailsWidth - 30, height - 88);
        _critterpediaDetailsBounds = new(_critterpediaTreeBounds.Right + 12, bounds.Y + 58, detailsWidth, height - 88);
        Text("Solid: evolution    Dotted: related species", bounds.X + 14, bounds.Bottom - 22, UiMuted);
        var tree = _critterpediaTreeBounds;
        _critterpediaScrollLimit = new(Math.Max(0, Critterpedia.Nodes.Max(n => n.Depth) * 200 * _critterpediaZoom + 192 * _critterpediaZoom - tree.Width),
            Math.Max(0, Critterpedia.Nodes.Max(n => n.Row) * 76 * _critterpediaZoom + 72 * _critterpediaZoom - tree.Height));
        _critterpediaScroll = Vector2.Clamp(_critterpediaScroll, Vector2.Zero, _critterpediaScrollLimit);
        var undeadRow = Critterpedia.Nodes.Where(n => Critterpedia.IsUndead(n.Species)).Min(n => n.Row);
        var headingY = tree.Y + 8 + (int)(undeadRow * 76 * _critterpediaZoom) - (int)_critterpediaScroll.Y - 20;
        if (tree.Contains(new Rectangle(tree.X + 8, headingY, 90, 18)))
            Text("UNDEAD", tree.X + 8, headingY, UiAccent);
        _critterpediaNodes.Clear();
        foreach (var node in Critterpedia.Nodes)
            _critterpediaNodes[node.Species] = new(tree.X + 8 + (int)(node.Depth * 200 * _critterpediaZoom) - (int)_critterpediaScroll.X,
                tree.Y + 8 + (int)(node.Row * 76 * _critterpediaZoom) - (int)_critterpediaScroll.Y, Math.Max(6, (int)(176 * _critterpediaZoom)), Math.Max(4, (int)(56 * _critterpediaZoom)));
        foreach (var node in Critterpedia.Nodes)
        {
            if (Critterpedia.Parent(node.Species) is not { } parent) continue;
            var from = _critterpediaNodes[parent];
            var to = _critterpediaNodes[node.Species];
            var x = (from.Right + to.Left) / 2;
            var solid = CritterEvolution.TryGetDevolvedSpecies(node.Species, out _);
            Segment(from.Right, from.Center.Y, x, from.Center.Y, solid);
            Segment(x, from.Center.Y, x, to.Center.Y, solid);
            Segment(x, to.Center.Y, to.Left, to.Center.Y, solid);
        }
        foreach (var (species, node) in _critterpediaNodes)
        {
            // Whole nodes only, so sprites and labels never bleed outside the tree.
            if (!tree.Contains(node)) continue;
            _spriteBatch!.Draw(_pixel!, node, UiBorder);
            _spriteBatch.Draw(_pixel!, new Rectangle(node.X + 1, node.Y + 1, node.Width - 2, node.Height - 2),
                species == _critterpediaSelection ? UiSelected : MenuBackgroundColor);
            var known = _discoveredCritters.Contains(species);
            var appearance = known ? AnimatedCritterpediaAppearance(species, CritterpediaClock) : null;
            var appearanceKnown = appearance is not null && CritterpediaVariantSeen(appearance);
            DrawCritterIcon(Critterpedia.BaseSpecies(species), new(node.X + (int)(5 * _critterpediaZoom), node.Y + (int)(5 * _critterpediaZoom), Math.Max(1, (int)(40 * _critterpediaZoom)), Math.Max(1, (int)(40 * _critterpediaZoom))),
                icon: appearance?.Sprite, tint: appearanceKnown ? Color.White : Color.Black);
            Text(known ? CritterpediaName(species) : "???", node.X + (int)(50 * _critterpediaZoom), node.Y + (int)(21 * _critterpediaZoom), known ? UiText : UiMuted, Math.Max(1, (int)(120 * _critterpediaZoom)), _critterpediaZoom);
        }
        DrawCritterpediaDetails();

        void Outline(Rectangle rect)
        {
            _spriteBatch!.Draw(_pixel!, new Rectangle(rect.X, rect.Y, rect.Width, 1), UiAccent);
            _spriteBatch.Draw(_pixel!, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), UiAccent);
            _spriteBatch.Draw(_pixel!, new Rectangle(rect.X, rect.Y, 1, rect.Height), UiAccent);
            _spriteBatch.Draw(_pixel!, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), UiAccent);
        }

        void Segment(int x1, int y1, int x2, int y2, bool solid)
        {
            var rect = new Rectangle(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(1, Math.Abs(x2 - x1)), Math.Max(1, Math.Abs(y2 - y1)));
            rect = Rectangle.Intersect(rect, tree);
            if (rect.Width <= 0 || rect.Height <= 0) return;
            if (solid) _spriteBatch!.Draw(_pixel!, rect, UiMuted);
            else if (rect.Width > 1)
                for (var x = rect.Left; x < rect.Right; x += 6) _spriteBatch!.Draw(_pixel!, new Rectangle(x, rect.Y, Math.Min(3, rect.Right - x), 1), UiMuted);
            else
                for (var y = rect.Top; y < rect.Bottom; y += 6) _spriteBatch!.Draw(_pixel!, new Rectangle(rect.X, y, 1, Math.Min(3, rect.Bottom - y)), UiMuted);
        }
    }

    private void DrawCritterpediaDetails()
    {
        var bounds = _critterpediaDetailsBounds;
        var species = _critterpediaSelection;
        if (_critterpediaTabSpecies != species)
        {
            _critterpediaTabSpecies = species;
            _critterpediaShowSprites = CritterpediaVariants(species).Count > 1;
        }
        _critterpediaCountBounds = Rectangle.Empty;
        _critterpediaPortraitBounds = Rectangle.Empty;
        _critterpediaGalleryBounds = Rectangle.Empty;
        _critterpediaSpritesTab = _critterpediaInfoTab = Rectangle.Empty;
        _critterpediaGalleryLinks.Clear();
        if (!_discoveredCritters.Contains(species))
        {
            DrawCritterIcon(Critterpedia.BaseSpecies(species), new(bounds.X + 8, bounds.Y + 8, 48, 48), tint: Color.Black);
            Text("UNDISCOVERED", bounds.X + 8, bounds.Y + 70, UiAccent);
            Text("Visit a planet where this critter lives.", bounds.X + 8, bounds.Y + 94, UiMuted, bounds.Width - 16);
            return;
        }
        _critterpediaPortraitBounds = new(bounds.X + 8, bounds.Y, 40, 40);
        var appearance = AnimatedCritterpediaAppearance(species, CritterpediaClock);
        var appearanceSeen = CritterpediaVariantSeen(appearance);
        DrawCritterIcon(Critterpedia.BaseSpecies(species), _critterpediaPortraitBounds, appearance.Sprite, appearanceSeen ? Color.White : Color.Black);
        Text(CritterpediaName(species), bounds.X + 58, bounds.Y + 12, UiAccent, bounds.Width - 66);
        if (CritterpediaVariants(species).Count > 1)
            Text($"{(appearanceSeen ? appearance.Name : "???")} / click sprite", bounds.X + 58, bounds.Y + 30, UiMuted, bounds.Width - 66);
        var current = CritterpediaCurrentCount(species);
        _critterpediaCountBounds = new(bounds.X + 8, bounds.Y + 48, bounds.Width - 16, 24);
        Text($"Current population: {current:N0}" + (current > 0 && !IsWalkingCamera ? "  [locate]" : ""), bounds.X + 8, bounds.Y + 51, current > 0 ? UiAccent : UiMuted, bounds.Width - 16);
        Text($"World historical count: {CritterpediaHistoricalCount(species):N0}", bounds.X + 8, bounds.Y + 78, UiText, bounds.Width - 16);
        DrawCritterpediaTabs(bounds, CritterpediaVariants(species).Count);
        if (_critterpediaShowSprites) { DrawCritterpediaGallery(species, bounds); return; }
        var lines = new List<(string Text, Color Color)>();
        var nutrition = CritterNutritions.Get(Critterpedia.BaseSpecies(species));
        Add("DIET",GetCritterDiet(species)+(SimulationWorld.CanEatCarcasses(Critterpedia.BaseSpecies(species))?
            species is CritterSpecies.Ape?"\nCarcasses when without a village.":"\nCarcasses.":"\nDoes not eat carcasses."));
        Add("STATS", $"Size: {nutrition.BodySize}   Energy: {nutrition.MaximumEnergy}\n" +
            (species == CritterSpecies.SquidEgg ? "Speed: stationary" : $"Base speed: 1 tile / {SimulationWorld.GetSpeciesMovementSeconds(Critterpedia.BaseSpecies(species)):0.##}s") +
            "\n" +
            (nutrition.CanReproduce ? $"Reproduction energy: {nutrition.ReproductionThreshold}" : "Does not reproduce normally."));
        Add("UNIQUE TRAITS", Critterpedia.Traits(species));
        Add("PREDATORS", Names(Critterpedia.Species.Where(predator => SimulationWorld.SpeciesCanEat(predator, Critterpedia.BaseSpecies(species)))));
        Add("RELATIONS", Critterpedia.Parent(species) is { } parent ? $"From / related to: {KnownName(parent)}" : "Independent origin.");
        var evolves = Enumerable.Range(0, CritterEvolution.GetEvolvedSpeciesCount(species))
            .Select(branch => CritterEvolution.TryGetEvolvedSpecies(species, branch, out var child) ? KnownName(child) : "");
        if (evolves.Any()) Add("EVOLUTION", string.Join(", ", evolves));
        var startY = bounds.Y + 138;
        var visible = Math.Max(1, (bounds.Bottom - startY - 16) / 18);
        _critterpediaDetailLimit = Math.Max(0, lines.Count - visible);
        _critterpediaDetailScroll = Math.Clamp(_critterpediaDetailScroll, 0, _critterpediaDetailLimit);
        for (var i = 0; i < visible && i + _critterpediaDetailScroll < lines.Count; i++)
        {
            var line = lines[i + _critterpediaDetailScroll];
            Text(line.Text, bounds.X + 8, startY + i * 18, line.Color);
        }
        if (_critterpediaDetailLimit > 0) Text("Wheel over details to scroll", bounds.X + 8, bounds.Bottom - 13, UiMuted);

        string KnownName(CritterSpecies s) => _discoveredCritters.Contains(s) ? CritterpediaName(s) : "???";
        string Names(IEnumerable<CritterSpecies> source)
        {
            var values = source.ToArray();
            var known = values.Where(_discoveredCritters.Contains).Select(CritterpediaName).ToList();
            var unknown = values.Count(s => !_discoveredCritters.Contains(s));
            if (unknown > 0) known.Add($"{unknown} undiscovered");
            return known.Count == 0 ? "None" : string.Join(", ", known);
        }
        void Add(string heading, string body)
        {
            lines.Add((heading, UiAccent));
            foreach (var paragraph in body.Split('\n'))
            {
                var line = "";
                foreach (var word in paragraph.Split(' '))
                {
                    if (line.Length > 0 && _hudFont!.MeasureString(line + " " + word).X > bounds.Width - 20)
                    { lines.Add((line, UiText)); line = word; }
                    else line += (line.Length > 0 ? " " : "") + word;
                }
                lines.Add((line, UiText));
            }
            lines.Add(("", UiMuted));
        }
    }

    private void Text(string text, int x, int y, Color color, int maximumWidth = int.MaxValue, float maximumScale = 1f)
    {
        var scale = Math.Min(maximumScale, maximumWidth / Math.Max(1f, _hudFont!.MeasureString(text).X));
        _spriteBatch!.DrawString(_hudFont, text, new Vector2(x, y), color, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }
}
