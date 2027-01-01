using GBX.NET.Engines.Game;
using GBX.NET.Inputs;
using TmEssentials;

namespace ClipInput.Builders;

abstract class GasBackBuilder<TDigital, TAnalog> : GasBuilderBase<TDigital, TAnalog> where TDigital : IInputState where TAnalog : IInputReal
{
    private readonly ClipInputConfig config;

    public GasBackBuilder(IReadOnlyCollection<IInput> inputs, ClipInputConfig config) : base(inputs, config)
    {
        this.config = config;
    }

    protected abstract CGameCtnMediaBlock? InitiateAnalog(TimeSingle time);

    public override IEnumerable<CGameCtnMediaBlock> BuildBlocks(TimeInt32? blockEndTime, TimeInt32? inputEndTime)
    {
        CGameCtnMediaBlock? block = null;
        var wasDigital = true;

        foreach (var state in GetPedalStates(blockEndTime, inputEndTime))
        {
            if (state.IsDigital == wasDigital)
            {
                continue;
            }

            if (state.IsDigital)
            {
                if (block is not null)
                {
                    CloseState(block, state.Time);
                    yield return block;
                    block = null;
                }
            }
            else
            {
                block = InitiateAnalog(state.Time + config.StartOffset);
            }

            wasDigital = state.IsDigital;
        }

        if (block is not null && blockEndTime.HasValue)
        {
            CloseState(block, blockEndTime.Value);
            yield return block;
        }
    }
}
