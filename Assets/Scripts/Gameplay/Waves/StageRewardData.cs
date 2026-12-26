using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Waves/Stage Reward Data", fileName = "StageRewardData")]
    public sealed class StageRewardData : ScriptableObject
    {
        [SerializeField] private string _completionLabel = "Stage Complete";
        [SerializeField] private string _transitionLabel = "Run Complete";
        [SerializeField] private int _completionResourceBonus;
        [SerializeField] private bool _endRunOnCompletion = true;

        // PLAYTEST_2026-12-17 D2 (owner 2026-12-21): every Scrap gain in this stage times this. Endless ignores it.
        [SerializeField] private float _scrapMultiplier = 1f;

        public string CompletionLabel => _completionLabel;

        public string TransitionLabel => _transitionLabel;

        public int CompletionResourceBonus => Mathf.Max(0, _completionResourceBonus);

        public bool EndRunOnCompletion => _endRunOnCompletion;

        public float ScrapMultiplier => Mathf.Max(0f, _scrapMultiplier);
    }
}