using System.Collections;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 倒れて止まっていた人物が、起動して浮き上がるまでの動き。
    /// 顔表示が点滅しながら点いたあと、倒れた姿勢から浮かぶ位置へ、なめらかに起き上がる。
    /// 動きの計算(<see cref="FaceOffWeight"/> / <see cref="PoseAt"/>)は純粋な関数で、再生(<see cref="Play"/>)がそれを毎フレーム当てる。
    /// </summary>
    public static class CharacterRise
    {
        /// <summary>顔を消すブレンドシェイプの名前(HRBT のモデルに入っている)。</summary>
        public const string FaceOffShape = "電源OFF";

        /// <summary>顔が点滅して点くまでの、浮き始める前の秒数。</summary>
        public const float LiftDelay = 0.6f;

        /// <summary>浮き上がる秒数。</summary>
        public const float LiftSeconds = 1.8f;

        /// <summary>
        /// 開始から t 秒後の、顔を消すブレンドシェイプの重み(100 で顔が消える)。
        /// 消えたまま→一瞬点く→消える→点いたまま、と点滅して起動する。
        /// </summary>
        public static float FaceOffWeight(float t)
        {
            if (t < 0.2f)
                return 100f;
            if (t < 0.3f)
                return 0f;
            if (t < 0.4f)
                return 100f;
            return 0f;
        }

        /// <summary>開始から t 秒後の位置と向き。<see cref="LiftDelay"/> の間は動かず、そのあと開始の姿勢から終わりの姿勢へなめらかに動く。</summary>
        public static void PoseAt(
            float t,
            Vector3 startPosition,
            Quaternion startRotation,
            Vector3 endPosition,
            Quaternion endRotation,
            out Vector3 position,
            out Quaternion rotation
        )
        {
            var u = Mathf.Clamp01((t - LiftDelay) / LiftSeconds);
            var eased = u * u * (3f - 2f * u); // 始まりと終わりがゆっくりになる
            position = Vector3.Lerp(startPosition, endPosition, eased);
            rotation = Quaternion.Slerp(startRotation, endRotation, eased);
        }

        /// <summary>
        /// 動かす本体 <paramref name="mover"/> を、開始の姿勢から終わりの姿勢まで動かす。
        /// <paramref name="model"/> の顔は、最初は消して、点滅して点ける。途中で中断されても、顔は点いた状態に戻す。
        /// </summary>
        public static IEnumerator Play(
            Transform mover,
            GameObject model,
            Vector3 startPosition,
            Quaternion startRotation,
            Vector3 endPosition,
            Quaternion endRotation
        )
        {
            try
            {
                var elapsed = 0f;
                var total = LiftDelay + LiftSeconds;
                while (elapsed < total)
                {
                    if (mover == null)
                        yield break;
                    PoseAt(
                        elapsed,
                        startPosition,
                        startRotation,
                        endPosition,
                        endRotation,
                        out var position,
                        out var rotation
                    );
                    mover.SetPositionAndRotation(position, rotation);
                    BlendShapeSwitch.SetWeight(model, FaceOffShape, FaceOffWeight(elapsed));
                    elapsed += Time.deltaTime;
                    yield return null;
                }
                if (mover != null)
                    mover.SetPositionAndRotation(endPosition, endRotation);
            }
            finally
            {
                BlendShapeSwitch.SetWeight(model, FaceOffShape, 0f);
            }
        }
    }
}
