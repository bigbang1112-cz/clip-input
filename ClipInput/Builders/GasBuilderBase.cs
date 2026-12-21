using GBX.NET.Inputs;
using TmEssentials;

namespace ClipInput.Builders;

abstract class GasBuilderBase<TDigital, TAnalog> : BlockBuilder where TDigital : IInputState where TAnalog : IInputReal
{
    private readonly IReadOnlyCollection<IInput> inputs;
    private readonly ClipInputConfig config;

    protected GasBuilderBase(IReadOnlyCollection<IInput> inputs, ClipInputConfig config) : base(inputs, config)
    {
        this.inputs = inputs;
        this.config = config;
    }

    protected readonly record struct PedalState(TimeSingle Time, bool IsDigital, float Value)
    {
        public bool IsPressed => IsDigital && Value > 0;
    }

    protected IEnumerable<PedalState> GetPedalStates(TimeInt32? blockEndTime, TimeInt32? inputEndTime)
    {
        var analogAsDigital = !inputs.Any(input => input is TDigital)
            && inputs.All(input => input is not (TAnalog or Gas) || ((IInputReal)input).GetValue() is -1 or 0 or 1);

        using var states = AdjustTiming(ReadPedalStates(analogAsDigital, inputEndTime), blockEndTime?.ToTimeSingle()).GetEnumerator();
        var firstTime = GetFirstInputTime();

        if (!states.MoveNext())
        {
            yield return new(firstTime, IsDigital: true, Value: 0);
            yield break;
        }

        if (firstTime < states.Current.Time)
        {
            yield return new(firstTime, states.Current.IsDigital, Value: 0);
        }

        do
        {
            yield return states.Current;
        } while (states.MoveNext());
    }

    private IEnumerable<PedalState> ReadPedalStates(bool analogAsDigital, TimeInt32? inputEndTime)
    {
        var isBrake = typeof(TDigital) == typeof(Brake);
        var previousGasValue = 0f;
        PedalState? tick = null;

        foreach (var input in inputs)
        {
            PedalState state;

            switch (input)
            {
                case TDigital digital:
                    state = new(input.Time.ToTimeSingle(), IsDigital: true, digital.Pressed ? 1 : 0);
                    break;
                case TAnalog analog:
                    state = new(input.Time.ToTimeSingle(), analogAsDigital, Math.Max(0, analog.GetValue()));
                    break;
                case Gas gas:
                    var value = Math.Max(0, isBrake ? -gas.GetValue() : gas.GetValue());

                    if (value == 0 && previousGasValue == 0 && tick.HasValue)
                    {
                        continue;
                    }

                    previousGasValue = value;
                    state = new(input.Time.ToTimeSingle(), analogAsDigital, value);
                    break;
                case FakeFinishLine when input.Time == inputEndTime && tick.HasValue:
                    state = new(input.Time.ToTimeSingle(), tick.Value.IsDigital, Value: 0);
                    break;
                default:
                    continue;
            }

            if (tick is not null)
            {
                var previous = tick.Value;

                if (previous.Time != state.Time)
                {
                    yield return previous;
                }
                else if (input is not FakeFinishLine)
                {
                    // A digital press takes precedence for this tick. A release can hand off to analog.
                    if (previous.IsPressed && !state.IsDigital
                        || !previous.IsDigital && state is { IsDigital: true, IsPressed: false })
                    {
                        continue;
                    }

                    if (config.AdjustToFPS && previous.IsPressed && state is { IsDigital: true, IsPressed: false })
                    {
                        yield return previous;
                    }
                }
            }

            tick = state;
        }

        if (tick is not null)
        {
            yield return tick.Value;
        }
    }

    private IEnumerable<PedalState> AdjustTiming(IEnumerable<PedalState> states, TimeSingle? blockEndTime)
    {
        PedalState? displayed = null;
        PedalState? pending = null;
        var frameLength = config.AdjustToFPS ? config.GetMinimalFrameLength() : TimeSingle.Zero;

        foreach (var state in states)
        {
            if (state.Time > blockEndTime)
            {
                break;
            }

            if (pending is not null && pending.Value.Time < state.Time)
            {
                yield return pending.Value;
                displayed = pending;
            }

            pending = null;

            if (displayed is { IsPressed: true } press && state.Time < press.Time + frameLength)
            {
                // Keep the press visible for one frame and use the latest input when that frame ends.
                if (!state.IsPressed)
                {
                    pending = state with { Time = press.Time + frameLength };
                }

                continue;
            }

            if (state.IsDigital && displayed is { IsDigital: true } digital && digital.Value == state.Value)
            {
                continue;
            }

            yield return state;
            displayed = state;
        }

        if (pending is not null && !(pending.Value.Time > blockEndTime))
        {
            yield return pending.Value;
        }
    }

    protected bool IsCharacter()
    {
        foreach (var input in inputs)
        {
            if (input is Walk)
            {
                return true;
            }

            if (input is Accelerate or AccelerateReal or Brake or BrakeReal)
            {
                return false;
            }
        }

        return false;
    }
}
