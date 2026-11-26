using System;
using SiraUtil.Logging;
using Zenject;
#if LEGATO_BEFORE_MULTIPLAYER
using IGameEnergyCounter = GameEnergyCounter;
using IScoreController = ScoreController;
using GameplayNoteController = INoteController;
#else
using GameplayNoteController = NoteController;
#endif

namespace SongPlayHistory.SongPlayTracking
{
    public class ScoreTracker : IInitializable, IDisposable
    {
        [Inject]
        private readonly IScoreController _scoreController = null!;

        [Inject]
        private readonly IGameEnergyCounter _energyCounter = null!;

        [Inject]
        private readonly BeatmapObjectManager _beatmapObjectManager = null!;

        [Inject]
        private readonly SiraLog _logger = null!;
        
        public bool EnergyDidReach0 => FailScoreRecord != null;

        /**
         * Score record of when the energy first reached 0
         */
        internal ScoreRecord? FailScoreRecord { get; private set; } = null;
        
        private int _notesPassed;

        public void Initialize()
        {
            FailScoreRecord = null;
            _notesPassed = 0;
            
            _energyCounter.gameEnergyDidReach0Event -= OnEnergyDidReach0;
            _energyCounter.gameEnergyDidReach0Event += OnEnergyDidReach0;
            _beatmapObjectManager.noteWasCutEvent -= OnNoteCut;
            _beatmapObjectManager.noteWasCutEvent += OnNoteCut;
            _beatmapObjectManager.noteWasMissedEvent -= OnNoteMiss;
            _beatmapObjectManager.noteWasMissedEvent += OnNoteMiss;
        }

#if LEGATO_BEFORE_MULTIPLAYER
        private void OnNoteCut(GameplayNoteController noteController, NoteCutInfo noteCutInfo)
#else
        private void OnNoteCut(GameplayNoteController noteController, in NoteCutInfo noteCutInfo)
#endif
        {
            CountNote(noteController);
        }

        private void OnNoteMiss(GameplayNoteController noteController) => CountNote(noteController);

        private void CountNote(GameplayNoteController noteController)
        {
#if LEGATO_BEFORE_MULTIPLAYER
            if (noteController.noteData.noteType is NoteType.NoteA or NoteType.NoteB) _notesPassed++;
#else
            if (noteController.noteData.gameplayType != NoteData.GameplayType.Bomb) _notesPassed++;
#endif
        }

        private void OnEnergyDidReach0()
        {
            if (EnergyDidReach0) return;
            
            FailScoreRecord = GetImmediateScoreData();
            _logger.Info($"Energy reached 0! {FailScoreRecord}");
        }

        internal ScoreRecord GetImmediateScoreData()
        {
            return new ScoreRecord(
#if LEGATO_BEFORE_MULTIPLAYER
                rawScore:_scoreController.prevFrameRawScore,
                modifiedScore:_scoreController.prevFrameModifiedScore,
                maxRawScore:(int)_scoreController.immediateMaxPossibleRawScore,
#else
                rawScore:_scoreController.multipliedScore, 
                modifiedScore:_scoreController.modifiedScore, 
                maxRawScore:_scoreController.immediateMaxPossibleMultipliedScore, 
#endif
                notesPassed:_notesPassed);
        }

        public void Dispose()
        {
            _energyCounter.gameEnergyDidReach0Event -= OnEnergyDidReach0;
            _beatmapObjectManager.noteWasCutEvent -= OnNoteCut;
            _beatmapObjectManager.noteWasMissedEvent -= OnNoteMiss;
        }
    }
}
