using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ボスの周りの決まった角度の範囲（弧）に的を並べ、全部を同じ向き・同じ速さで回すパターン。
    /// 弧の真ん中はプレイヤーのいる向きを基準にする。弧の幅を 360 にすれば全周に出る。
    ///
    /// 弧を的の数で等分した枠に1つずつ置き、枠の中で位置をずらすので、毎回位置が変わっても的どうしは近づきすぎない。
    /// 半径と高さも的ごとにばらつかせる。昇る高さを決めれば、回りながら頭上へ昇っていく。
    /// </summary>
    [CreateAssetMenu(
        fileName = "KurageTargetArcPattern",
        menuName = "creativeAI/Kurage/Target Pattern (Arc)"
    )]
    public sealed class KurageBossTargetArcPattern : KurageBossTargetPattern
    {
        [Tooltip("的の数")]
        [SerializeField, Min(1)]
        private int _count = 5;

        [Tooltip(
            "的を並べる弧の幅（度）。基本は 360（全周）。的当ての間は矢がボスの体をすり抜けるので、裏側の的にも当たる"
        )]
        [SerializeField, Range(1f, 360f)]
        private float _arcWidth = 360f;

        [Tooltip(
            "弧の真ん中を、ボスから見たプレイヤーの向きからずらす角度（度）。0 でプレイヤー側の真ん中"
        )]
        [SerializeField, Range(-180f, 180f)]
        private float _arcCenterOffset;

        [Tooltip(
            "1つの枠の中で位置をずらす割合（0〜0.5）。0 で等間隔、0.5 で隣の的と重なりうる。隣との間は少なくとも 枠の幅 ×（1 − 2 × この値）空く"
        )]
        [SerializeField, Range(0f, 0.5f)]
        private float _slotJitter = 0.3f;

        [Tooltip("ボスの中心からの水平の距離の範囲（m）。x:最小、y:最大。ボスの体より外にする")]
        [SerializeField]
        private Vector2 _radiusRange = new Vector2(9f, 13f);

        [Tooltip("ボスの中心からの、出た時の高さの範囲（m）。x:最小、y:最大")]
        [SerializeField]
        private Vector2 _heightRange = new Vector2(-1f, 6f);

        [Tooltip(
            "回る速さ（度/秒）。向き（時計回りか反時計回りか）は毎回ランダム。0 で止まったまま"
        )]
        [SerializeField, Min(0f)]
        private float _yawSpeed = 8f;

        [Tooltip("出てから昇る高さ（m）。0 で高さを変えない")]
        [SerializeField, Min(0f)]
        private float _riseHeight;

        [Tooltip(
            "昇り切るまでの時間（秒）。的当ての予兆＋制限時間に合わせると、時間切れの時に頭上へ着く"
        )]
        [SerializeField, Min(0.1f)]
        private float _riseSeconds = 16f;

        public override IReadOnlyList<KurageBossTargetOrbit> Build(float toPlayerYaw)
        {
            var orbits = new List<KurageBossTargetOrbit>(_count);
            float slotWidth = _arcWidth / _count;
            float arcStart = toPlayerYaw + _arcCenterOffset - _arcWidth * 0.5f;
            float yawSpeed = Random.value < 0.5f ? _yawSpeed : -_yawSpeed;

            for (int i = 0; i < _count; i++)
            {
                float slotCenter = arcStart + slotWidth * (i + 0.5f);
                float yaw = slotCenter + Random.Range(-_slotJitter, _slotJitter) * slotWidth;
                orbits.Add(
                    new KurageBossTargetOrbit(
                        Random.Range(_radiusRange.x, _radiusRange.y),
                        Random.Range(_heightRange.x, _heightRange.y),
                        yaw,
                        yawSpeed,
                        _riseHeight,
                        _riseSeconds
                    )
                );
            }
            return orbits;
        }

        public override void DrawGizmos(Vector3 center)
        {
            // 弧の向きはプレイヤーの位置で毎回変わるので、半径の内外と高さの上下を全周の円で描く
            Gizmos.color = new Color(1f, 0.6f, 0.1f);
            DrawCircle(center + Vector3.up * _heightRange.x, _radiusRange.x);
            DrawCircle(center + Vector3.up * _heightRange.x, _radiusRange.y);
            float top = _heightRange.y + _riseHeight;
            DrawCircle(center + Vector3.up * top, _radiusRange.x);
            DrawCircle(center + Vector3.up * top, _radiusRange.y);
        }
    }
}
