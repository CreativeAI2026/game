using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// バリアの球の当たり判定に付け、球に当たったプレイヤーの攻撃をバリア（<see cref="KurageBossBarrier"/>）へ渡してはじかせる。
    /// 近接の判定は、当たったコライダーと同じ GameObject に <see cref="IDamageable"/> と <see cref="IPlayerAttackGuard"/> を探すため、
    /// 球の側にも受け口を置く。
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class KurageBossBarrierShieldGuard
        : MonoBehaviour,
            IDamageable,
            IPlayerAttackGuard
    {
        private KurageBossBarrier _barrier;

        private void Awake()
        {
            _barrier = GetComponentInParent<KurageBossBarrier>();
            Assert.IsNotNull(_barrier, $"{name}: 親に KurageBossBarrier がありません");
        }

        /// <summary>球に当たった攻撃をバリアではじく。</summary>
        public bool ReceivePlayerAttack(PlayerAttackKind kind, Vector3 hitPoint)
        {
            return _barrier.ReceivePlayerAttack(kind, hitPoint);
        }

        /// <summary>
        /// 球はバリアを張っている間だけ出ていて、その間の攻撃は <see cref="ReceivePlayerAttack"/> で必ずはじかれるため、ここへは来ない。
        /// </summary>
        public void TakeDamage(float damage, bool isCritical, bool suppressFlinch = false)
        {
            Debug.LogError(
                $"{name}: バリアの球にダメージが来ました。球が出ている間の攻撃はバリアがはじくはずです",
                this
            );
        }
    }
}
