using System;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 操作の練習の課題1つ。実際にその操作をして初めて達成になる。
    /// </summary>
    public abstract class PanicPracticeStep
    {
        private readonly Action _onBegin;

        /// <param name="instruction">画面に出す、やってほしい操作</param>
        /// <param name="onBegin">課題を始める時に行う準備（バリアを張るなど）。無ければ null</param>
        protected PanicPracticeStep(string instruction, Action onBegin)
        {
            Instruction = instruction;
            _onBegin = onBegin;
        }

        /// <summary>画面に出す、やってほしい操作。</summary>
        public string Instruction { get; }

        /// <summary>課題を始める。</summary>
        public void Begin()
        {
            _onBegin?.Invoke();
            OnBegin();
        }

        /// <summary>1フレーム進め、終わったら true を返す。</summary>
        public abstract bool Tick(float deltaTime);

        protected virtual void OnBegin() { }
    }
}
