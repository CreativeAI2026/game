using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 指標3: ジッター（照準の不安定さ）
    /// 交戦中に弓を構えている間、照準がどれだけ定まらずに行ったり来たりしているかを測る。
    ///
    /// 直近の一定時間の照準の動きを、左右と上下それぞれで、向きが切り返すところで区切る（小さな切り返しは除く）。
    /// 最初の動きと、その後の決まった回数までの切り返しは「狙いへ向けて行き過ぎを直す」普通の動きとして数えず、
    /// それを超えて切り返した動きの角度の合計を揺れとする。何度も行ったり来たりした時だけ上がり、大きく振れるほど早く満点になる。
    /// 以前は照準の向きを直線で近似したずれ、次に戻した角度の合計で測っていたが、
    /// どちらも向けて止める・1〜2回直すといった普通の合わせ方まで揺れになったため改めた。
    /// </summary>
    [Serializable]
    public class AimJitterSignal : PanicSignal
    {
        // スコアがこの値に達したら兆候として通知する
        private const float SignalScore = 0.5f;

        // 裏付けの確信度は中の段（不安で狙いのばらつきが増え、別の研究でも同じ向き：Causer et al., 2011、
        // ただし測ったのは試行ごとのばらつきで、マウスの研究では差が出なかった）。1つでは「焦り」に届かない高さにする
        private const float DefaultWeight = 0.45f;

        [Tooltip("揺れを測る直近の時間幅（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _window = 1f;

        [Tooltip(
            "構えてからこの秒数は測らない。構えた直後に狙いへ向け直す動きを揺れと数えないため"
        )]
        [SerializeField]
        [Min(0f)]
        private float _aimStartGrace = 0.3f;

        [Tooltip(
            "直近の時間幅で、この回数までの切り返しは普通の狙いの直しとして数えない（左右・上下それぞれ）"
        )]
        [SerializeField]
        [Min(0)]
        private int _allowedReversals = 2;

        [Tooltip(
            "この角度（度）以上戻した時だけ切り返しとする。手の細かな震えや入力の刻みを切り返しと数えないため"
        )]
        [SerializeField]
        [Min(0.01f)]
        private float _minReversalDegrees = 0.5f;

        [Tooltip("数えた揺れ（度）がこの値以下なら0点")]
        [SerializeField]
        [Min(0f)]
        private float _calmWobbleDegrees = 1f;

        [Tooltip("数えた揺れ（度）がこの値以上なら満点")]
        [SerializeField]
        [Min(0.01f)]
        private float _maxWobbleDegrees = 8f;

        private struct AimDelta
        {
            public float Time;
            public float Yaw;
            public float Pitch;
        }

        // 判定の時間幅内の、1コマごとの照準の回転（古い順）
        private readonly Queue<AimDelta> _deltas = new Queue<AimDelta>();

        // Time.time は EditMode で進まないため、経過時間は Tick の deltaTime で数える
        private float _clock;
        private float _aimingSeconds;
        private bool _hasPrevAngles;
        private float _prevYaw;
        private float _prevPitch;
        private float _wobbleDegrees;
        private bool _isSignalActive;

        public AimJitterSignal()
            : base(DefaultWeight) { }

        public override PanicCategory Category => PanicCategory.Indecision;

        public override string DisplayName => "ジッター";

        public override float Score =>
            Mathf.Clamp01(
                (_wobbleDegrees - _calmWobbleDegrees) / (_maxWobbleDegrees - _calmWobbleDegrees)
            );

        public override float RawValue => _wobbleDegrees;

        public override string RawValueUnit => "余分な往復の度";

        /// <summary>直近の時間幅で、許した回数を超えて切り返した動きの角度（左右と上下の合計、度）</summary>
        public float WobbleDegrees => _wobbleDegrees;

        public override void Tick(PanicContext context, float deltaTime)
        {
            _clock += deltaTime;

            if (!context.IsInCombat || !context.IsAiming)
            {
                // 構えを解いたら照準の迷いは終わったとみなし、記録ごと捨てる
                ClearAim();
                UpdateActiveState(ref _isSignalActive, false);
                return;
            }

            float yawDelta = 0f;
            float pitchDelta = 0f;
            if (_hasPrevAngles)
            {
                yawDelta = Mathf.DeltaAngle(_prevYaw, context.CameraYaw);
                pitchDelta = Mathf.DeltaAngle(_prevPitch, context.CameraPitch);
            }
            _hasPrevAngles = true;
            _prevYaw = context.CameraYaw;
            _prevPitch = context.CameraPitch;

            _aimingSeconds += deltaTime;
            if (_aimingSeconds < _aimStartGrace)
                return;

            _deltas.Enqueue(
                new AimDelta
                {
                    Time = _clock,
                    Yaw = yawDelta,
                    Pitch = pitchDelta,
                }
            );
            while (_deltas.Count > 0 && _clock - _deltas.Peek().Time > _window)
            {
                _deltas.Dequeue();
            }

            _wobbleDegrees = MeasureWobble();
            UpdateActiveState(ref _isSignalActive, Score >= SignalScore);
        }

        /// <summary>左右・上下それぞれの、許した回数を超えて切り返した動きの角度の合計（度）。</summary>
        private float MeasureWobble()
        {
            return ExcessReversalDegrees(delta => delta.Yaw)
                + ExcessReversalDegrees(delta => delta.Pitch);
        }

        /// <summary>
        /// 1つの軸の動きを切り返しで区切り、最初の動きと許した回数までの切り返しを除いた残りの動きの角度の合計（度）。
        /// 切り返しは、それまでの端から <see cref="_minReversalDegrees"/> 以上戻った時に決まる。
        /// </summary>
        private float ExcessReversalDegrees(Func<AimDelta, float> deltaOf)
        {
            float position = 0f;
            float legStart = 0f;
            float extreme = 0f;
            int direction = 0;
            int legIndex = 0;
            float excess = 0f;

            foreach (AimDelta delta in _deltas)
            {
                position += deltaOf(delta);
                if (direction == 0)
                {
                    if (Mathf.Abs(position - legStart) >= _minReversalDegrees)
                    {
                        direction = position > legStart ? 1 : -1;
                        extreme = position;
                    }
                }
                else if ((position - extreme) * direction > 0f)
                {
                    extreme = position;
                }
                else if ((extreme - position) * direction >= _minReversalDegrees)
                {
                    excess += LegExcess(legIndex, extreme - legStart);
                    legIndex++;
                    legStart = extreme;
                    extreme = position;
                    direction = -direction;
                }
            }

            if (direction != 0)
                excess += LegExcess(legIndex, extreme - legStart);
            return excess;
        }

        // 0番目は狙いへ向ける最初の動き、1〜許した回数番目は普通の直しなので数えない
        private float LegExcess(int legIndex, float legLength) =>
            legIndex > _allowedReversals ? Mathf.Abs(legLength) : 0f;

        private void ClearAim()
        {
            _deltas.Clear();
            _aimingSeconds = 0f;
            _hasPrevAngles = false;
            _wobbleDegrees = 0f;
        }
    }
}
