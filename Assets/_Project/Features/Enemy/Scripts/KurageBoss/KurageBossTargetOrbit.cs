using System;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 的当て攻撃の的1つの動き。ボスの中心の周りを、決まった半径・一定の速さで回る。
    /// 高さは決まったままか、決めた高さまで一定の速さで昇る。
    ///
    /// 往復や向きの切り返しをさせないのは、焦り度のジッター（照準の切り返しを数える）が、
    /// 動く的を追うための切り返しと焦りによる振れを区別できなくなるため。
    /// </summary>
    public readonly struct KurageBossTargetOrbit
    {
        /// <summary>中心からの水平の距離（m）。</summary>
        public readonly float Radius;

        /// <summary>出た時の、中心からの高さ（m）。</summary>
        public readonly float Height;

        /// <summary>出た時の向き（度）。真上から見て +Z を 0、+X を 90 とする。</summary>
        public readonly float StartYaw;

        /// <summary>回る速さ（度/秒）。正で真上から見て時計回り（+Z から +X へ）。</summary>
        public readonly float YawSpeed;

        /// <summary>昇る高さ（m）。0 なら高さは変わらない。</summary>
        public readonly float RiseHeight;

        /// <summary>昇り切るまでの時間（秒）。昇り切った後はその高さのまま回る。</summary>
        public readonly float RiseSeconds;

        // 水平円運動では表せない特殊な軌道（五角形の辺移動など）を使う場合の計算処理
        private readonly Func<Vector3, float, Vector3> _customPositionAt;

        public KurageBossTargetOrbit(
            float radius,
            float height,
            float startYaw,
            float yawSpeed,
            float riseHeight = 0f,
            float riseSeconds = 1f
        )
        {
            Radius = radius;
            Height = height;
            StartYaw = startYaw;
            YawSpeed = yawSpeed;
            RiseHeight = riseHeight;
            RiseSeconds = riseSeconds;
            _customPositionAt = null;
        }

        private KurageBossTargetOrbit(Func<Vector3, float, Vector3> customPositionAt)
        {
            Assert.IsNotNull(customPositionAt, "軌道計算の関数が null です");
            Radius = 0f;
            Height = 0f;
            StartYaw = 0f;
            YawSpeed = 0f;
            RiseHeight = 0f;
            RiseSeconds = 1f;
            _customPositionAt = customPositionAt;
        }

        /// <summary>水平円運動以外の任意の位置計算で軌道を作る。</summary>
        public static KurageBossTargetOrbit Custom(Func<Vector3, float, Vector3> positionAt) =>
            new KurageBossTargetOrbit(positionAt);

        /// <summary>回り始めてから elapsed 秒後の位置。</summary>
        public Vector3 PositionAt(Vector3 center, float elapsed)
        {
            if (_customPositionAt != null)
                return _customPositionAt(center, elapsed);

            float yaw = (StartYaw + YawSpeed * elapsed) * Mathf.Deg2Rad;
            float height = Height + RiseHeight * Mathf.Clamp01(elapsed / RiseSeconds);
            return center + new Vector3(Mathf.Sin(yaw) * Radius, height, Mathf.Cos(yaw) * Radius);
        }
    }
}
