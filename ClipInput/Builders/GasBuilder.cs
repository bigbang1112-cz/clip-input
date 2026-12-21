using GBX.NET.Engines.Game;
using GBX.NET.Inputs;
using TmEssentials;

namespace ClipInput.Builders;

abstract class GasBuilder<TDigital, TAnalog> : GasBuilderBase<TDigital, TAnalog> where TDigital : IInputState where TAnalog : IInputReal
{
    private readonly ClipInputConfig config;

    public GasBuilder(IReadOnlyCollection<IInput> inputs, ClipInputConfig config) : base(inputs, config)
    {
        this.config = config;
    }

    protected abstract CGameCtnMediaBlock InitiateAnalog(TimeSingle time, float value);
    protected abstract CGameCtnMediaBlock InitiateDigital(TimeSingle time, bool pressed);
    protected abstract void ApplyAnalog(CGameCtnMediaBlock block, TimeSingle time, float value);

    public override IEnumerable<CGameCtnMediaBlock> BuildBlocks(TimeInt32? blockEndTime, TimeInt32? inputEndTime)
    {
        if (IsCharacter())
        {
            yield break;
        }

        CGameCtnMediaBlock? block = null;
        PedalState previous = default;

        foreach (var state in GetPedalStates(blockEndTime, inputEndTime))
        {
            var time = state.Time + config.StartOffset;

            if (block is not null)
            {
                if (!previous.IsDigital && !state.IsDigital)
                {
                    var interpolationStart = state.Time - config.InterpTolerance;

                    if (interpolationStart > previous.Time)
                    {
                        CloseState(block, interpolationStart);
                    }

                    ApplyAnalog(block, time, state.Value);
                    previous = state;
                    continue;
                }

                CloseState(block, state.Time);
                yield return block;
            }

            block = state.IsDigital ? InitiateDigital(time, state.IsPressed) : InitiateAnalog(time, state.Value);
            previous = state;
        }

        if (block is not null && blockEndTime.HasValue)
        {
            CloseState(block, blockEndTime.Value);
            yield return block;
        }
    }
}
