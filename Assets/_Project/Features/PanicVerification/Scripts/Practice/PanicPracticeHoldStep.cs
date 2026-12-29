using System;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 決まった時間（合計）だけ続けると達成になる課題（歩く・走る）。
    /// </summary>
    public sealed class PanicPracticeHoldStep : PanicPracticeStep
    {
        private readonly float _requiredSeconds;
        private readonly Func<bool> _isHeld;
        private float _heldSeconds;

        /// <param name="requiredSeconds">達成に必要な合計の時間（秒）</param>
        /// <param name="isHeld">今その操作をしているか</param>
        public PanicPracticeHoldStep(string instruction, float requiredSeconds, Func<bool> isHeld)
            : base(instruction, null)
        {
            _requiredSeconds = requiredSeconds;
            _isHeld = isHeld;
        }

        public override bool Tick(float deltaTime)
        {
            if (_isHeld())
                _heldSeconds += deltaTime;
            return _heldSeconds >= _requiredSeconds;
        }
    }
}
