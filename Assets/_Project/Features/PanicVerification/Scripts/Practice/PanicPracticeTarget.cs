using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 操作の練習で攻撃する的。倒れず、当たった攻撃を種類ごとに数える。
    /// 種類で分けるので、武器の技（矢・投げた鎌・叩きつけ）を実際に当てたかが分かる。
    /// バリア（<see cref="PanicPracticeBarrier"/>）を張っている間は、本番のクラゲと同じく攻撃をはじく。
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(PanicPracticeBarrier))]
    public sealed class PanicPracticeTarget : MonoBehaviour, IDamageable, IPlayerAttackGuard
    {
        private readonly int[] _hitCounts = new int[
            Enum.GetValues(typeof(PlayerAttackKind)).Length
        ];
        private PanicPracticeBarrier _barrier;

        private void Awake()
        {
            _barrier = GetComponent<PanicPracticeBarrier>();
        }

        /// <summary>その種類の攻撃が当たった回数。</summary>
        public int HitCountOf(PlayerAttackKind kind) => _hitCounts[(int)kind];

        /// <summary>プレイヤーの攻撃が当たるたびに、攻撃側から呼ばれる。</summary>
        public bool ReceivePlayerAttack(PlayerAttackKind kind, Vector3 hitPoint)
        {
            if (_barrier.IsActive)
            {
                _barrier.PlayRepel(hitPoint);
                return true;
            }

            _hitCounts[(int)kind]++;
            return false;
        }

        /// <summary>練習の的は倒れないので、ダメージは受け取るだけで何もしない（ヒットの演出は攻撃側が出す）。</summary>
        public void TakeDamage(float damage, bool isCritical, bool suppressFlinch = false) { }
    }
}
