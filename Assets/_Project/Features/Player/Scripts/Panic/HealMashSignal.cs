using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 指標8: 回復の連打
    /// 交戦中、短い時間に回復の食べ物のキー（1/2/3）を何度も押した回数を数える。
    /// HP が減って慌て、回復を連打する様子を測る。食べられたか（満タン・在庫切れ）ではなく、押したこと自体を数える
    /// （慌てて押すこと自体が兆候で、食べられたかは在庫や HP の状態で変わるため）。
    /// 押下そのものは PanicDetector が <see cref="RecordPress"/> で記録する。
    /// </summary>
    [Serializable]
    public class HealMashSignal : PanicSignal
    {
        // スコアが上がり始める回数（1回食べるのは普通の操作なので数えない）
        private const int FirstCountedPress = 2;

        // 裏付けとなる研究が見つかっていない指標なので、検証で確かめるまでは低めの信頼度にする
        private const float DefaultWeight = 0.3f;

        [Tooltip("押下を数える直近の時間幅（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _window = 3f;

        [Tooltip("直近の時間幅でこの回数以上押したら満点")]
        [SerializeField]
        [Min(FirstCountedPress)]
        private int _maxCount = 4;

        // 判定ウィンドウ内の押下時刻（古い順）
        private readonly Queue<float> _pressTimes = new Queue<float>();

        public HealMashSignal()
            : base(DefaultWeight) { }

        public override PanicCategory Category => PanicCategory.DefenseBreakdown;

        public override string DisplayName => "回復連打";

        public override float Score =>
            _pressTimes.Count < FirstCountedPress
                ? 0f
                : Mathf.Clamp01(
                    (float)(_pressTimes.Count - FirstCountedPress + 1)
                        / (_maxCount - FirstCountedPress + 1)
                );

        public override float RawValue => _pressTimes.Count;

        public override string RawValueUnit => "直近押下数";

        /// <summary>交戦中に回復の食べ物のキーが押された時に呼ぶ。</summary>
        public void RecordPress()
        {
            _pressTimes.Enqueue(Time.time);
            if (_pressTimes.Count >= FirstCountedPress)
            {
                RaiseDetected();
            }
        }

        public override void Tick(PanicContext context, float deltaTime)
        {
            while (_pressTimes.Count > 0 && Time.time - _pressTimes.Peek() > _window)
            {
                _pressTimes.Dequeue();
            }
        }

        public override void ResetState()
        {
            _pressTimes.Clear();
        }
    }
}
