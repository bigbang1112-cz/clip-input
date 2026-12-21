using ClipInput.Builders;
using ClipInput.Skins;
using GBX.NET.Engines.Game;
using GBX.NET.Inputs;
using GbxToolAPI;
using System.Text.RegularExpressions;
using TmEssentials;

namespace ClipInput;

[ToolName("Clip Input 2")]
[ToolDescription("Transfers input data available inside a replay or ghost into a MediaTracker clip.")]
[ToolGitHub("bigbang1112-cz/clip-input")]
[ToolAssets("ClipInput2")]
[ToolAssetsIgnoreIngame("Skins")]
public partial class ClipInputTool : ITool, IHasOutput<NodeFile<CGameCtnMediaClip>>, IHasAssets, IConfigurable<ClipInputConfig>
{
    private readonly CGameCtnReplayRecord? replay;
    private readonly CGameCtnGhost? validationGhost;
    private readonly IReadOnlyCollection<IInput>? replayInputs;
    private readonly IReadOnlyCollection<Ghost> ghosts;
    private readonly TimeInt32 endTime;

    public ClipInputConfig Config { get; set; } = new();

    public ClipInputTool(CGameCtnReplayRecord replay)
    {
        this.replay = replay;
        validationGhost = replay.GetValidationGhost();
        replayInputs = validationGhost?.Inputs is { IsDefaultOrEmpty: false } inputs ? inputs : null;
        (ghosts, endTime) = GetGhostsAndEndTime(replay.GetGhosts(), replayInputs);
    }

    public ClipInputTool(CGameCtnGhost ghost) : this(Enumerable.Repeat(ghost, 1))
    {

    }

    public ClipInputTool(IEnumerable<CGameCtnGhost> ghosts)
    {
        (this.ghosts, endTime) = GetGhostsAndEndTime(ghosts);
    }

    public ClipInputTool(CGameCtnMediaClip clip) : this(clip.GetGhosts())
    {
        
    }

    public ClipInputTool(TextFile txtFile)
    {
        var inputs = DonadigoInputFile.Parse(txtFile.Text)
            .OrderBy(x => x.Time)
            .ToList();
        
        ghosts = [new(inputs)];
        endTime = inputs.LastOrDefault()?.Time ?? TimeInt32.Zero;
    }

    public async ValueTask LoadAssetsAsync()
    {
        var usedSkinId = string.IsNullOrWhiteSpace(Config.SkinId) ? "Default" : Config.SkinId;

        Config.Skin = Config.DesignId.ToLowerInvariant() switch
        {
            "basic" => await AssetsManager<ClipInputTool>.GetFromYmlAsync<BasicDesignSkin>(Path.Combine("Skins", "Basic", usedSkinId + ".yml")),
            "compact" => await AssetsManager<ClipInputTool>.GetFromYmlAsync<BasicDesignSkin>(Path.Combine("Skins", "Basic", usedSkinId + ".yml")),
            "image" => await AssetsManager<ClipInputTool>.GetFromYmlAsync<ImageDesignSkin>(Path.Combine("Skins", "Image", usedSkinId + ".yml")),
            "text" => await AssetsManager<ClipInputTool>.GetFromYmlAsync<TextDesignSkin>(Path.Combine("Skins", "Basic", usedSkinId + ".yml")),
            _ => throw new NotImplementedException($"{Config.DesignId} is not a valid design ID to be used with skins.")
        };
    }

    public static string RemapAssetRoute(string route, bool isManiaPlanet)
    {
        if (route.StartsWith("Images"))
        {
            return Path.Combine("Media" + (isManiaPlanet ? "" : "Tracker"), "Images", "ClipInput2", route[("Images".Length + 1)..]);
        }

        return "";
    }

    private static (IReadOnlyCollection<Ghost>, TimeInt32 endTime) GetGhostsAndEndTime(IEnumerable<CGameCtnGhost> ghosts, IReadOnlyCollection<IInput>? replayInputs = null)
    {
        var ghostWraps = new List<Ghost>();

        var longestTime = default(TimeInt32?);

        foreach (var ghost in ghosts)
        {
            var time = GetBlockEndTime(ghost);

            if (longestTime is null || time > longestTime)
            {
                longestTime = time;
            }

            if (ghost.PlayerInputs?.Length > 1)
            {
                // note
            }

            IReadOnlyCollection<IInput>? playerInputs = ghost.PlayerInputs?.FirstOrDefault()?.Inputs;
            var inputs = playerInputs ?? replayInputs ?? ghost.GetDisplayInputs().ToArray();

            if (inputs.Count == 0)
            {
                continue;
            }

            var displayInputs = replayInputs ?? inputs;
            longestTime ??= displayInputs.Last().Time - GetRaceStartTime(displayInputs) + TimeInt32.FromSeconds(1);

            ghostWraps.Add(new(inputs, ghost));
        }

        if (longestTime is null)
        {
            throw new Exception("No ghosts found.");
        }

        return (ghostWraps, longestTime.Value);
    }

    public NodeFile<CGameCtnMediaClip> Produce()
    {
        var tracks = new List<CGameCtnMediaTrack>();

        Config.UpdateDesign();
        
        var forManiaPlanet = IsManiaPlanet();

        if (forManiaPlanet)
        {
            Config.Design.SetupForManiaPlanet();
        }

        foreach (var ghost in ghosts)
        {
            GenerateGhostInputs(tracks, ghost);
        }

        var clip = CGameCtnMediaClip.Create()
            .WithName("Unnamed clip")
            .WithTracks(tracks.AsEnumerable())
            .ForTMF()
            .Build();

        var firstGhost = ghosts.FirstOrDefault()?.Object;

        var raceTime = firstGhost?.RaceTime;

        if (raceTime is null && replay?.Xml is not null)
        {
            var match = GetTimeFromXml().Match(replay.Xml);

            if (match.Success && int.TryParse(match.Groups[1].Value, out var timeInt))
            {
                raceTime = new TimeInt32(timeInt);
            }
        }
        
        var mapName = replay?.Challenge?.MapName ?? replay?.MapInfo?.Id ?? firstGhost?.Validate_ChallengeUid ?? "unknownmap";
        var time = raceTime?.ToTmString(useApostrophe: true) ?? "unfinished";
        var author = firstGhost?.GhostNickname ?? firstGhost?.GhostLogin ?? "unnamed";

        var pureFileName = $"ClipInput2_{TextFormatter.Deformat(mapName)}_{time}_{TextFormatter.Deformat(author)}.Clip.Gbx";
        var validFileName = string.Join("_", RegexUtils.GetExtendedAsciiValid(pureFileName).Split(Path.GetInvalidFileNameChars()));

        var dir = forManiaPlanet ? "Replays/Clips/ClipInput2" : "Tracks/ClipInput2";

        return new(clip, $"{dir}/{validFileName}", forManiaPlanet)
        {
            WriteSettings = new() { PackDescVersion = 2 }
        };
    }

    private void GenerateGhostInputs(IList<CGameCtnMediaTrack> tracks, Ghost ghost)
    {
        var inputs = replayInputs ?? ghost.Inputs;
        var inputEndTime = validationGhost?.EventsDuration ?? ghost.Object?.EventsDuration;

        var raceStartTime = GetRaceStartTime(inputs);

        if (raceStartTime != TimeInt32.Zero)
        {
            inputs = inputs.Select(input => input.WithTime(input.Time - raceStartTime)).ToList();

            if (inputEndTime is not null)
            {
                var finishTime = inputEndTime.Value;
                var finishEvents = inputs.OfType<FakeFinishLine>();

                if (!finishEvents.Any(finish => finish.Time == finishTime)
                    && finishEvents.Any(finish => finish.Time == finishTime - raceStartTime))
                {
                    inputEndTime = finishTime - raceStartTime;
                }
            }
        }

        if (validationGhost?.Validate_ExeVersion == "TmNations" && inputEndTime.HasValue)
        {
            inputs = inputs.Append(new FakeFinishLine(inputEndTime.Value, Data: 1))
                .OrderBy(input => input.Time)
                .ToList();
        }

        var inputTrackBuilder = new InputTrackBuilder(Config, tracks, inputs, endTime, inputEndTime > TimeInt32.Zero ? inputEndTime.Value : null);

        for (var i = 0; i < 2; i++)
        {
            var left = Convert.ToBoolean(i); // according to mediatracker 2d coord system

            Config.Design.SetSteer(left);

            if (Config.EnableAnalogSteerValue)
            {
                var steerValueTrackName = string.Format(Config.Dictionary.MediaTrackerTrackSteerValue, left ? Config.Dictionary.Left : Config.Dictionary.Right);

                inputTrackBuilder.Add<SteerValueBuilder>(steerValueTrackName);
            }

            var steerTrackName = string.Format(Config.Dictionary.MediaTrackerTrackSteer, left ? Config.Dictionary.Left : Config.Dictionary.Right);

            inputTrackBuilder.Add<SteerBuilder>(steerTrackName);

            var steerBackTrackName = string.Format(Config.Dictionary.MediaTrackerTrackSteerBack, left ? Config.Dictionary.Left : Config.Dictionary.Right);

            inputTrackBuilder.Add<SteerBackBuilder>(steerBackTrackName);

            var strafeTrackName = string.Format(Config.Dictionary.MediaTrackerTrackStrafe, left ? Config.Dictionary.Left : Config.Dictionary.Right);

            inputTrackBuilder.Add<StrafeBuilder>(strafeTrackName);
        }

        Config.Design.SetSteer(null);

        if (Config.EnableAnalogAccelValue)
        {
            inputTrackBuilder.Add<AccelValueBuilder>(Config.Dictionary.MediaTrackerTrackAccelValue);
        }

        inputTrackBuilder.Add<AccelBuilder>(Config.Dictionary.MediaTrackerTrackAccel);
        inputTrackBuilder.Add<AccelBackBuilder>(Config.Dictionary.MediaTrackerTrackAccelBack);

        if (Config.EnableAnalogBrakeValue)
        {
            inputTrackBuilder.Add<BrakeValueBuilder>(Config.Dictionary.MediaTrackerTrackBrakeValue);
        }

        inputTrackBuilder.Add<BrakeBuilder>(Config.Dictionary.MediaTrackerTrackBrake);
        inputTrackBuilder.Add<BrakeBackBuilder>(Config.Dictionary.MediaTrackerTrackBrakeBack);

        inputTrackBuilder.Add<WalkForwardBuilder>(Config.Dictionary.MediaTrackerTrackWalkForward);
        inputTrackBuilder.Add<WalkBackwardBuilder>(Config.Dictionary.MediaTrackerTrackWalkBackward);

        inputTrackBuilder.Add<MouseBuilder>(Config.Dictionary.MediaTrackerTrackMouse);

        inputTrackBuilder.Add<JumpBuilder>(Config.Dictionary.MediaTrackerTrackJump);
        inputTrackBuilder.Add<HornBuilder>(Config.Dictionary.MediaTrackerTrackHorn);
        inputTrackBuilder.Add<RespawnBuilder>(Config.Dictionary.MediaTrackerTrackRespawn);
        inputTrackBuilder.Add<SecondaryRespawnBuilder>(Config.Dictionary.MediaTrackerTrackSecondaryRespawn);

        inputTrackBuilder.AddActionKeys(ghost.Object?.PlayerInputs?.FirstOrDefault()?.Version);
    }

    private static TimeInt32 GetRaceStartTime(IReadOnlyCollection<IInput> inputs)
    {
        return inputs.OfType<FakeIsRaceRunning>().FirstOrDefault().Time;
    }

    private bool IsManiaPlanet()
    {
        var forManiaPlanet = ghosts.Select(x => x.Object)
            .OfType<CGameCtnGhost>()
            .All(GameVersion.IsManiaPlanet);

        if (!forManiaPlanet)
        {
            var someAreManiaPlanet = ghosts.Select(x => x.Object)
                .OfType<CGameCtnGhost>()
                .Any(GameVersion.IsManiaPlanet);

            if (someAreManiaPlanet)
            {
                throw new NotSupportedException("Some ghosts are from ManiaPlanet, but not all. This is not supported.");
            }

            if (!ghosts.Select(x => x.Object).OfType<CGameCtnGhost>().Any())
            {
                forManiaPlanet = Config.PreferManiaPlanet;
            }
        }

        return forManiaPlanet;
    }

    private static TimeInt32? GetBlockEndTime(CGameCtnGhost ghost)
    {
        var smEndTime = ghost.RecordData?.End;

        if (smEndTime.HasValue)
        {
            return smEndTime;
        }

        var samples = ghost.RawData is not null || ghost.CompressedData is not null ? ghost.SampleData : null;
        var tmEndTime = samples?.Samples.LastOrDefault()?.Time;

        if (tmEndTime.HasValue)
        {
            return tmEndTime.Value + samples?.SamplePeriod;
        }
        
        return ghost.RaceTime; // TMO samples should be fixed instead
    }

    [GeneratedRegex(@"<times best=""([0-9]+)""")]
    private static partial Regex GetTimeFromXml();
}
