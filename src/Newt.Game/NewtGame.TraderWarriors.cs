using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly Dictionary<(bool Sailor, bool Veteran), (Texture2D Sprite, Texture2D Flash)> _traderWarriorSprites = [];

    private void LoadTraderWarriorSprites()
    {
        foreach (var (sailor, veteran, file) in new[]
        {
            (false, false, "ape-warrior-trader.png"),
            (false, true, "ape-warrior-trader-veteran.png"),
            (true, false, "ape-trader-sailor-warrior.png"),
            (true, true, "ape-trader-sailor-warrior-veteran.png"),
        })
            if (TryLoadCritterSprite(file, out var sprite, out var flash))
                _traderWarriorSprites[(sailor, veteran)] = (sprite, flash);
    }

    private (Texture2D Sprite, Texture2D Flash)? TraderWarriorSprites(CritterSnapshot critter)
    {
        if (!_world.IsTraderWarrior(critter.Id)) return null;
        var sailor = IsWaterTile(critter.Position) &&
            !(IsIce3D(critter.Position) && ThreeDGeometry.StandsOnIce(CritterHabitats.GetHabitat(critter.Species)));
        if(AlbinoTraderWarriorSprites(critter,sailor) is {} albino)return albino;
        return _traderWarriorSprites.TryGetValue((sailor, critter.IsVeteranWarrior), out var pair) ? pair : null;
    }

    private (Texture2D Sprite, Texture2D Flash)? AlbinoTraderWarriorSprites(CritterSnapshot critter,bool sailor)
    {
        if(!critter.IsAlbinoApe)return null;
        var role=(sailor?"trader-sailor-warrior":"warrior-trader")+(critter.IsVeteranWarrior?"-veteran":"");
        return _albinoJobSprites.TryGetValue(role,out var pair)?pair:null;
    }
}
