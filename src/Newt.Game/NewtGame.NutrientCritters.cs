using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private const float NutrientCritterOpacity = 0.6f;
    private readonly Dictionary<Texture2D, Texture2D> _nutrientCritterSprites = [];

    private Texture2D NutrientCritterSprite(Texture2D original)
    {
        if (_nutrientCritterSprites.TryGetValue(original, out var gray)) return gray;
        var pixels = new Color[original.Width * original.Height];
        original.GetData(pixels);
        for (var i = 0; i < pixels.Length; i++)
        {
            var pixel = pixels[i];
            var value = (byte)((pixel.R * 77 + pixel.G * 150 + pixel.B * 29) / 256);
            pixels[i] = new Color(value, value, value, pixel.A);
        }
        gray = new Texture2D(GraphicsDevice, original.Width, original.Height);
        gray.SetData(pixels);
        _nutrientCritterSprites.Add(original, gray);
        return gray;
    }
}
