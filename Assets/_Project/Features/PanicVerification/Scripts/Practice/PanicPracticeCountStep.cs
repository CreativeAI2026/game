using System;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 課題が始まってから、決まった回数だけ成功すると達成になる課題（攻撃・技・防御など）。
    /// </summary>
    public sealed class PanicPracticeCountStep : PanicPracticeStep
    {
        private readonly int _requiredCount;
        private readonly Func<int> _readTotal;
        private readonly Func<bool> _canMoveOn;
        private int _totalAtBegin;

        /// <param name="requiredCount">達成に必要な回数</param>
        /// <param name="readTotal">これまでに成功した回数の合計（増えるだけの値）</param>
        /// <param name="onBegin">課題を始める時に行う準備。無ければ null</param>
        /// <param name="canMoveOn">
        /// 回数に届かなくても先へ進めてよいか。難しい操作で止まったままにしないためのもの。無ければ null
        /// </param>
        public PanicPracticeCountStep(
            string instruction,
            int requiredCount,
            Func<int> readTotal,
            Action onBegin = null,
            Func<bool> canMoveOn = null
        )
            : base(instruction, onBegin)
        {
            _requiredCount = requiredCount;
            _readTotal = readTotal;
            _canMoveOn = canMoveOn;
        }

        protected override void OnBegin() => _totalAtBegin = _readTotal();

        public override bool Tick(float deltaTime) =>
            _readTotal() - _totalAtBegin >= _requiredCount || (_canMoveOn?.Invoke() ?? false);
    }
}
