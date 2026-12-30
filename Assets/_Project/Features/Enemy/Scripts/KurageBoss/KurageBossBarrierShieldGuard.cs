using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// バリアの球の当たり判定に付け、球に当たったプレイヤーの攻撃をバリアの持ち主（親の <see cref="IPlayerAttackGuard"/>）へ渡してはじかせる。
    /// 近接の判定は、当たったコライダーと同じ GameObject に <see cref="IDamageable"/> と <see cref="IPlayerAttackGuard"/> を探すため、
    /// 球の側にも受け口を置く。
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class KurageBossBarrierShieldGuard
        : MonoBehaviour,
            IDamageable,
            IPlayerAttackGuard
    {
        private IPlayerAttackGuard _owner;

        private void Awake()
        {
            // 自分も IPlayerAttackGuard なので、親から探す
            _owner = transform.parent.GetComponentInParent<IPlayerAttackGuard>();
            Assert.IsNotNull(_owner, $"{name}: 親に攻撃を受け止める部品がありません");
        }

        /// <summary>球に当たった攻撃をバリアではじく。</summary>
        public bool ReceivePlayerAttack(PlayerAttackKind kind, Vector3 hitPoint)
        {
            return _owner.ReceivePlayerAttack(kind, hitPoint);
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
