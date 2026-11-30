using UnityEngine;

namespace Heartforge.Gameplay.Tutorial
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Tutorial/Tutorial Sequence Data", fileName = "TutorialSequenceData")]
    public sealed class TutorialSequenceData : ScriptableObject
    {
        [SerializeField] private TutorialStepData[] _steps;

        // The button glyphs the beat panel shows (Asset 28). Referenced here so the sheet is in a
        // build: SpriteSheetData.Find only sees loaded assets.
        [SerializeField] private Heartforge.Gameplay.Shared.SpriteSheetData _glyphSheet;

        public TutorialStepData[] Steps => _steps;

        public Heartforge.Gameplay.Shared.SpriteSheetData GlyphSheet => _glyphSheet;
    }
}
