using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// バリアを張ってから球が出るまでの間に、球と重なっているプレイヤーを外へなめらかに押し出す。
    /// 球の当たり判定が出た瞬間にプレイヤーが中にいると、物理の押し戻しで一瞬に数 m 弾き出されるため、
    /// 球が出る時刻にちょうど外へ届くよう、残り時間で割って少しずつ動かす。
    /// </summary>
    public sealed class KurageBossBarrierPlayerPush
    {
        private readonly CharacterController _body;

        /// <summary>押し出すプレイヤーの体を渡して作る。</summary>
        public KurageBossBarrierPlayerPush(CharacterController body)
        {
            _body = body;
        }

        /// <summary>
        /// 1フレーム分、プレイヤーを球の中心の真下の軸から水平に外へ押す。球と重なっていなければ動かさない。
        /// </summary>
        /// <param name="center">球の中心</param>
        /// <param name="sphereRadius">球の半径（m）</param>
        /// <param name="remainingTime">球が出るまでの残り時間（秒）</param>
        /// <param name="deltaTime">このフレームの経過時間（秒）</param>
        public void Step(Vector3 center, float sphereRadius, float remainingTime, float deltaTime)
        {
            // 倒れた時などで体の当たり判定が切られている間は動かさない
            if (!_body.enabled)
                return;

            Bounds bounds = _body.bounds;
            float required = RequiredHorizontalDistance(
                center.y,
                sphereRadius,
                bounds.min.y,
                bounds.max.y,
                bounds.extents.x
            );

            Vector3 offset = _body.transform.position - center;
            offset.y = 0f;
            float distance = offset.magnitude;
            float step = PushStep(distance, required, remainingTime, deltaTime);
            if (step <= 0f)
                return;

            // 真下に立っていて向きが決まらない時は、どちらかへ出せばよい
            Vector3 direction = distance > 1e-4f ? offset / distance : Vector3.forward;
            _body.Move(direction * step);
        }

        /// <summary>
        /// 球と重ならないために、体が球の中心の真下の軸から水平に離れていなければならない距離（m）。
        /// 体を縦の円柱とみなすので、丸い上下の端の分だけ実際より少し大きめになる。
        /// </summary>
        /// <param name="centerY">球の中心の高さ</param>
        /// <param name="sphereRadius">球の半径</param>
        /// <param name="bodyBottomY">体の下端の高さ</param>
        /// <param name="bodyTopY">体の上端の高さ</param>
        /// <param name="bodyRadius">体の太さ（半径）</param>
        /// <returns>体の高さの範囲が球にかからなければ 0</returns>
        public static float RequiredHorizontalDistance(
            float centerY,
            float sphereRadius,
            float bodyBottomY,
            float bodyTopY,
            float bodyRadius
        )
        {
            // 体の高さの範囲のうち、球の中心の高さに最も近い所で球は最も太い
            float nearestY = Mathf.Clamp(centerY, bodyBottomY, bodyTopY);
            float dy = nearestY - centerY;
            if (Mathf.Abs(dy) >= sphereRadius)
                return 0f;
            return Mathf.Sqrt(sphereRadius * sphereRadius - dy * dy) + bodyRadius;
        }

        /// <summary>
        /// このフレームで外へ押す距離（m）。残り時間のうちに必要な距離へちょうど届くよう、足りない分を残り時間で割る。
        /// </summary>
        /// <param name="currentDistance">今の軸からの水平距離</param>
        /// <param name="requiredDistance">重ならないために必要な水平距離</param>
        /// <param name="remainingTime">球が出るまでの残り時間（秒）</param>
        /// <param name="deltaTime">このフレームの経過時間（秒）</param>
        /// <returns>足りていれば 0。最後のフレームでは足りない分をすべて返す</returns>
        public static float PushStep(
            float currentDistance,
            float requiredDistance,
            float remainingTime,
            float deltaTime
        )
        {
            float shortfall = requiredDistance - currentDistance;
            if (shortfall <= 0f)
                return 0f;
            if (remainingTime <= deltaTime)
                return shortfall;
            return shortfall * (deltaTime / remainingTime);
        }
    }
}
