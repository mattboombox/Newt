using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private void DrawOrbitalPaths3D(Matrix view, Matrix projection)
    {
        if (_mapView is not MapView.Orbital || !_systemSkyFrameValid || _systemActiveSlot < 0) return;
        var viewport = GraphicsDevice.Viewport;
        var orbitToClip = Matrix.CreateScale(SystemSceneScale) * SystemStarOrientation() *
            Matrix.CreateTranslation(SystemScenePoint(Vector3.Zero)) * view * projection;
        _spriteBatch!.Begin(samplerState: SamplerState.PointClamp, depthStencilState: DepthStencilState.None);
        for (var slot = 0; slot < SystemOrbitCount; slot++)
        {
            if(!SystemOrbitAvailable(slot) || _systemWorlds[slot] is null)continue;
            var radius = SystemOrbitGeometry.Radius(slot);
            var baseColor = SystemOrbitColor(slot, UiMuted);
            var color = baseColor * (slot == _systemActiveSlot ? 0.45f : 0.75f);
            var previous = Vector4.Transform(new Vector4(radius, 0, 0, 1), orbitToClip);
            for (var segment = 1; segment <= 256; segment++)
            {
                var angle = segment * MathHelper.TwoPi / 256;
                var next = Vector4.Transform(new Vector4(MathF.Cos(angle) * radius, 0, MathF.Sin(angle) * radius, 1), orbitToClip);
                var a = new System.Numerics.Vector4(previous.X, previous.Y, previous.Z, previous.W);
                var b = new System.Numerics.Vector4(next.X, next.Y, next.Z, next.W);
                if (OrbitalViewGeometry.ClipSegment(a, b, out var first, out var last))
                {
                    var from = new Vector2((first.X + 1) * viewport.Width / 2, (1 - first.Y) * viewport.Height / 2);
                    var to = new Vector2((last.X + 1) * viewport.Width / 2, (1 - last.Y) * viewport.Height / 2);
                    DrawSystemLine(from, to, color);
                }
                previous = next;
            }
        }
        DrawMoonOrbitalPaths3D(view*projection);
        _spriteBatch.End();
    }
}
