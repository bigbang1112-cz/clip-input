using GBX.NET.Engines.Control;
using GBX.NET.Engines.Game;
using GBX.NET.Inputs;
using TmEssentials;

namespace ClipInput.Builders;

abstract class BlockBuilder
{
    private readonly IReadOnlyCollection<IInput> inputs;
    private readonly ClipInputConfig config;

    public BlockBuilder(IReadOnlyCollection<IInput> inputs, ClipInputConfig config)
    {
        this.inputs = inputs;
        this.config = config;
    }

    public abstract IEnumerable<CGameCtnMediaBlock> BuildBlocks(TimeInt32? blockEndTime, TimeInt32? inputEndTime);

    protected TimeSingle GetFirstInputTime()
    {
        var firstInputTime = inputs.FirstOrDefault()?.Time.ToTimeSingle() ?? TimeSingle.Zero;

        if (firstInputTime > TimeSingle.Zero)
        {
            return TimeSingle.Zero;
        }
        
        return firstInputTime;
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="block"></param>
    /// <param name="time">Actual time without an applied <see cref="ClipInputConfig.StartOffset"/>.</param>
    /// <exception cref="NotSupportedException"></exception>
    protected void CloseState(CGameCtnMediaBlock block, TimeSingle time)
    {
        // Ends the previous section with the properties of the latest key

        switch (block)
        {
            case CGameCtnMediaBlockTriangles trianglesBlock:
                trianglesBlock.Keys.Add(new CGameCtnMediaBlockTriangles.Key(trianglesBlock)
                {
                    Time = time + config.StartOffset,
                    Positions = trianglesBlock.Keys.Last().Positions // Takes the latest key
                });
                break;
            case CGameCtnMediaBlockImage or CGameCtnMediaBlockText:
                CloneSimiKey(time, MediaTracker.GetEffectKeys(block));
                break;
            default:
                throw new NotSupportedException("This MediaTracker block is not supported");
        }
    }

    private void CloneSimiKey(TimeSingle time, List<CControlEffectSimi.Key> keys)
    {
        var lastKey = keys[^1];

        keys.Add(new CControlEffectSimi.Key()
        {
            Time = time + config.StartOffset,
            Depth = lastKey.Depth,
            Opacity = lastKey.Opacity,
            Position = lastKey.Position,
            Rotation = lastKey.Rotation,
            Scale = lastKey.Scale,
            ColorBlend = lastKey.ColorBlend,
            Color = lastKey.Color
        });
    }
}
