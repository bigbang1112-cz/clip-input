using GBX.NET;
using GBX.NET.Engines.Control;
using GBX.NET.Engines.Game;
using GBX.NET.Inputs;
using TmEssentials;

namespace ClipInput.Builders;

abstract class GasValueBuilder<TDigital, TAnalog> : GasBuilderBase<TDigital, TAnalog> where TDigital : IInputState where TAnalog : IInputReal
{
    private readonly ClipInputConfig config;

    public GasValueBuilder(IReadOnlyCollection<IInput> inputs, ClipInputConfig config) : base(inputs, config)
    {
        this.config = config;
    }

    protected abstract Vec2 AnalogPos { get; }
    protected abstract Vec2 AnalogValueOffset { get; }
    protected abstract Vec2 AnalogValueScale { get; }
    protected abstract Vec3 AnalogValueColor { get; }

    public override IEnumerable<CGameCtnMediaBlock> BuildBlocks(TimeInt32? blockEndTime, TimeInt32? inputEndTime)
    {
        CGameCtnMediaBlockText? block = null;

        foreach (var state in GetPedalStates(blockEndTime, inputEndTime))
        {
            if (block is not null)
            {
                CloseState(block, state.Time);
                yield return block;
            }

            block = state.IsDigital ? null : InitiateAnalog(state.Time, state.Value);
        }

        if (block is not null && blockEndTime.HasValue)
        {
            CloseState(block, blockEndTime.Value);
            yield return block;
        }
    }

    private CGameCtnMediaBlockText InitiateAnalog(TimeSingle time, float value)
    {
        var effect = MediaTracker.CreateCenteredEffect();

        var block = CGameCtnMediaBlockText.Create()
            .WithEffect(effect)
            .WithText(string.Format(config.AnalogValueTextFormat, value.ToString(config.AnalogValueNumberFormat, config.Formatting)))
            .WithColor(AnalogValueColor)
            .ForTMF()
            .Build();

        effect.Keys!.Add(GetAnalogKeyframe(time));

        return block;
    }

    private CControlEffectSimi.Key GetAnalogKeyframe(TimeSingle time)
    {
        var aspectRatio = config.GetAspectRatio();

        var x = (AnalogPos.X + AnalogValueOffset.X) * aspectRatio * config.PrimaryScale.X + config.PrimaryPos.X;
        var y = (AnalogPos.Y + AnalogValueOffset.Y) * config.PrimaryScale.Y + config.PrimaryPos.Y;

        return new CControlEffectSimi.Key
        {
            Time = time + config.StartOffset,
            Position = (x, y),
            Scale = AnalogValueScale * config.PrimaryScale,
            Depth = 0
        };
    }
}
