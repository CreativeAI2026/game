using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ボスの正面方向に、五角形の頂点に球を生成し、一定時間止まってから辺に沿って次の頂点へ動く...を繰り返すパターン。
    /// 回転方向について、時計回りか反時計回りかは抽選後にランダムで決まる。
    /// 弾は5つ固定。
    /// </summary>
    [CreateAssetMenu(
        fileName = "KurageTargetPentagonRotationPattern",
        menuName = "creativeAI/Kurage/Target Pattern (Pentagon)"
    )]
    public sealed class KurageBossTargetPentagonRotationPattern : KurageBossTargetPattern
    {
        private const int VertexCount = 5;
        private const float StepAngleDegrees = 360f / VertexCount;

        [Tooltip("五角形配置をする際の、円の半径（m）")]
        [SerializeField, Min(0f)]
        private float _radius = 10.0f;

        [Tooltip("ボス本体の既定の中心位置から、五角形の中心をどれだけ上げるか（m）")]
        [SerializeField]
        private float _centerHeightOffset;

        [Tooltip(
            "回る速さ（度/秒）。1辺（72度分）を移動する速さ。向き（時計回りか反時計回りか）は毎回ランダム。0 で止まったまま"
        )]
        [SerializeField, Min(0f)]
        private float _yawSpeed = 30f;

        [Tooltip("最初に止まる時間、および各頂点に着いた後に止まる時間（秒）")]
        [SerializeField, Min(0f)]
        private float _stopDuration = 2.0f;

        public override IReadOnlyList<KurageBossTargetOrbit> Build(float toPlayerYaw)
        {
            float yawRad = toPlayerYaw * Mathf.Deg2Rad;
            var playerRight = new Vector3(-Mathf.Cos(yawRad), 0f, Mathf.Sin(yawRad));
            Vector3[] vertexOffsets = CreateVertexOffsets(
                playerRight,
                _radius,
                _centerHeightOffset
            );

            int direction = Random.value < 0.5f ? 1 : -1;
            float moveDuration = _yawSpeed > 0f ? StepAngleDegrees / _yawSpeed : 0f;
            float stopDuration = _stopDuration;

            var orbits = new List<KurageBossTargetOrbit>(VertexCount);
            for (int i = 0; i < VertexCount; i++)
            {
                int startIndex = i;
                orbits.Add(
                    KurageBossTargetOrbit.Custom(
                        (center, elapsed) =>
                            EvaluatePosition(
                                center,
                                vertexOffsets,
                                startIndex,
                                direction,
                                stopDuration,
                                moveDuration,
                                elapsed
                            )
                    )
                );
            }
            return orbits;
        }

        public override void DrawGizmos(Vector3 center)
        {
            Vector3[] offsets = CreateVertexOffsets(Vector3.right, _radius, _centerHeightOffset);
            Gizmos.color = new Color(0.2f, 0.85f, 1f);
            for (int i = 0; i < VertexCount; i++)
            {
                Vector3 from = center + offsets[i];
                Vector3 to = center + offsets[(i + 1) % VertexCount];
                Gizmos.DrawLine(from, to);
            }
        }

        private static Vector3[] CreateVertexOffsets(
            Vector3 planeRight,
            float radius,
            float centerHeightOffset
        )
        {
            var offsets = new Vector3[VertexCount];
            Vector3 heightOffset = Vector3.up * centerHeightOffset;
            for (int i = 0; i < VertexCount; i++)
            {
                float angle = StepAngleDegrees * i * Mathf.Deg2Rad;
                offsets[i] =
                    heightOffset
                    + (planeRight * Mathf.Sin(angle) + Vector3.up * Mathf.Cos(angle)) * radius;
            }
            return offsets;
        }

        private static Vector3 EvaluatePosition(
            Vector3 center,
            Vector3[] vertexOffsets,
            int startIndex,
            int direction,
            float stopDuration,
            float moveDuration,
            float elapsed
        )
        {
            if (elapsed <= 0f || moveDuration <= 0f)
                return center + vertexOffsets[startIndex];

            float cycleDuration = stopDuration + moveDuration;
            int completedSteps = Mathf.FloorToInt(elapsed / cycleDuration);
            float timeInCycle = elapsed - completedSteps * cycleDuration;

            int fromIndex = PositiveMod(startIndex + completedSteps * direction, VertexCount);
            if (timeInCycle <= stopDuration)
                return center + vertexOffsets[fromIndex];

            int toIndex = PositiveMod(fromIndex + direction, VertexCount);
            float moveProgress = Mathf.Clamp01((timeInCycle - stopDuration) / moveDuration);
            return center
                + Vector3.Lerp(vertexOffsets[fromIndex], vertexOffsets[toIndex], moveProgress);
        }

        private static int PositiveMod(int value, int modulus)
        {
            int remainder = value % modulus;
            return remainder < 0 ? remainder + modulus : remainder;
        }
    }
}
