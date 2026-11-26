using System;
using BS_Utils.Gameplay;
using SiraUtil.Logging;
using SiraUtil.Submissions;
using SongPlayHistory.SongPlayData;
using Zenject;

namespace SongPlayHistory.SongPlayTracking;

internal class SongPlayTracker : IInitializable, IDisposable
{
    [Inject]
    private readonly SiraLog _logger = null!;

    [Inject]
    private readonly ScoreTracker _scoreTracker = null!;
    
    [Inject]
    private readonly IRecordManager _recordManager = null!;

    [Inject]
    private readonly ExtraCompletionDataManager _extraCompletionDataManager = null!;

    [Inject]
    private readonly Submission _siraSubmission = null!;

    [Inject]
    private readonly GameplayCoreSceneSetupData _sceneSetupData = null!;
    
    [Inject]
    private readonly IPlayerDataModel _playerDataModel = null!;

    // This type is actually binded in PCInit so it will never be null
    [InjectOptional]
    private readonly StandardLevelScenesTransitionSetupData? _standardTransitionData = null;

#if !LEGATO_BEFORE_MULTIPLAYER
    // Use this instead of MultiplayerLevelScenesTransitionSetupDataSO to trigger result gathering
    // as soon as the player fail and/or becomes inactive, instead of waiting for return to lobby.
    [InjectOptional]
    private readonly IMultiplayerLevelEndActionsPublisher? _multiplayerLevelEndActions = null;
#endif
    
    private PlayerLevelStatsData? _previousLevelStatsData = null;

    void IInitializable.Initialize()
    {
        _logger.Trace("Initializing SongPlayTracker");
        
        if (Utils.Utils.IsInReplay())
        {
            _logger.Info("This is a replay, not tracking.");
            return;
        }
        
        if (_standardTransitionData != null) // this will always be true
        {
            _standardTransitionData.didFinishEvent += OnStandardLevelDidFinish;
        }

#if !LEGATO_BEFORE_MULTIPLAYER
        if (_multiplayerLevelEndActions != null)
        {
            _logger.Trace($"Type of multi end actions publisher from di is: {_multiplayerLevelEndActions.GetType()}");
            _multiplayerLevelEndActions.playerDidFinishEvent += OnMultiplayerLevelDidFinish;
        }
#endif

        _previousLevelStatsData = CopyLevelStatsData(Legato.Gameplay.LevelStatisticsAccess.TryGet(_playerDataModel.playerData, Legato.Gameplay.GameplaySceneAccess.Key(_sceneSetupData)));
    }

    void IDisposable.Dispose()
    {
        _logger.Trace("Disposing SongPlayTracker");
        if (_standardTransitionData != null)
        {
            _standardTransitionData.didFinishEvent -= OnStandardLevelDidFinish;
        }

#if !LEGATO_BEFORE_MULTIPLAYER
        if (_multiplayerLevelEndActions != null)
        {
            _multiplayerLevelEndActions.playerDidFinishEvent -= OnMultiplayerLevelDidFinish;
        }
#endif
    }

    private void OnStandardLevelDidFinish(StandardLevelScenesTransitionSetupData? data, LevelCompletionResults? results)
    {
        _logger.Trace("Standard level finished");
        if (data == null)
        {
            _logger.Warn("StandardLevelScenesTransitionSetupData is null.");
            return;
        }

        HandleLevelFinished(results, false, Legato.GameModes.IsParty(data));
    }

#if !LEGATO_BEFORE_MULTIPLAYER
    private void OnMultiplayerLevelDidFinish(MultiplayerLevelCompletionResults? results)
    {
        _logger.Trace("Multi level finished");
        if (results == null)
        {
            _logger.Warn("MultiplayerLevelCompletionResults is null.");
            return;
        }

        HandleLevelFinished(results.levelCompletionResults, true, false);
    }
#endif

    private void HandleLevelFinished(LevelCompletionResults? results, bool isMulti, bool isParty)
    {
        if (results == null)
        {
            _logger.Warn("LevelCompletionResults is null.");
            return;
        }

        if (Utils.Utils.IsInReplay())
        {
            _logger.Debug("It was a replay, ignored.");
            return;
        }

        _logger.Info("Standard/Multi level finished, preparing extra results data");

        var ssd = _siraSubmission.Tickets().Length > 0 || ScoreSubmission.Disabled || ScoreSubmission.ProlongedDisabled;

        var score = _scoreTracker.GetImmediateScoreData();
#if LEGATO_BEFORE_MULTIPLAYER
        if (results.levelEndStateType == LevelCompletionResults.LevelEndStateType.Cleared)
        {
            var key = Legato.Gameplay.GameplaySceneAccess.Key(_sceneSetupData);
            var maxScore = ScoreModel.MaxRawScoreForNumberOfNotes(Utils.NoodleScoring.GetNoteCount(key, key.beatmapData));
            score = new ScoreRecord(results.rawScore, results.modifiedScore, maxScore, score.NotesPassed);
        }
#endif
        var extraData = new LevelCompletionResultsExtraData(_sceneSetupData, score, _scoreTracker.FailScoreRecord,
            ssd, isMulti, isParty, _previousLevelStatsData);

        _extraCompletionDataManager.AddExtraData(results, extraData);

        _recordManager.SaveRecord(results, extraData);
    }
    
    private static PlayerLevelStatsData? CopyLevelStatsData(PlayerLevelStatsData? data)
    {
        if (data == null) return null;
        return new PlayerLevelStatsData(
            data.levelID,
            data.difficulty,
            data.beatmapCharacteristic,
            data.highScore,
            data.maxCombo,
            data.fullCombo,
            data.maxRank,
            data.validScore,
            data.playCount
        );
    }
}
