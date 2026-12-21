using GBX.NET;
using GBX.NET.Engines.Control;
using GBX.NET.Engines.Game;

namespace ClipInput;

internal static class MediaTracker
{
    public static CControlEffectSimi CreateCenteredEffect(bool interpolated = false)
    {
        return CControlEffectSimi.Create()
            .WithCentered(true)
            .WithKeys(new List<CControlEffectSimi.Key>())
            .ForTMF()
            .WithIsInterpolated(interpolated)
            .Build();
    }

    public static CGameCtnMediaBlockTriangles2D CreateTriangles2D(Vec4[] vertices, Int3[] triangles)
    {
        return CGameCtnMediaBlockTriangles2D.Create()
            .WithVertices(vertices)
            .WithTriangles(triangles)
            .WithKeys(new List<CGameCtnMediaBlockTriangles.Key>())
            .ForTMF()
            .Build();
    }

    public static List<CControlEffectSimi.Key> GetEffectKeys(CGameCtnMediaBlock block)
    {
        return block switch
        {
            CGameCtnMediaBlockText { Effect.Keys: { } keys } => keys,
            CGameCtnMediaBlockImage { Effect.Keys: { } keys } => keys,
            _ => throw new InvalidOperationException($"{block.GetType().Name} has no effect keys.")
        };
    }
}
