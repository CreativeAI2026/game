using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 的当て攻撃の的1つの動き。ボスの中心の周りを、決まった半径・高さで一定の速さで回る。
    ///
    /// 往復や向きの切り返しをさせないのは、焦り度のジッター（照準の切り返しを数える）が、
    /// 動く的を追うための切り返しと焦りによる振れを区別できなくなるため。
    /// </summary>
    public readonly struct KurageBossTargetOrbit
    {
        /// <summary>中心からの水平の距離（m）。</summary>
        public readonly float Radius;

        /// <summary>中心からの高さ（m）。</summary>
        public readonly float Height;

        /// <summary>出た時の向き（度）。真上から見て +Z を 0、+X を 90 とする。</summary>
        public readonly float StartYaw;

        /// <summary>回る速さ（度/秒）。正で真上から見て時計回り（+Z から +X へ）。</summary>
        public readonly float YawSpeed;

        public KurageBossTargetOrbit(float radius, float height, float startYaw, float yawSpeed)
        {
            Radius = radius;
            Height = height;
            StartYaw = startYaw;
            YawSpeed = yawSpeed;
        }

        /// <summary>回り始めてから elapsed 秒後の位置。</summary>
        public Vector3 PositionAt(Vector3 center, float elapsed)
        {
            float yaw = (StartYaw + YawSpeed * elapsed) * Mathf.Deg2Rad;
            return center + new Vector3(Mathf.Sin(yaw) * Radius, Height, Mathf.Cos(yaw) * Radius);
        }
    }
}
