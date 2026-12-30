using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスの弾が狙うプレイヤーの、当たりの判定と防御・ダメージに使う部品の組。
    /// バリアを張るたびに1回だけ集め、弾ごとに GetComponent しないようにする。
    /// </summary>
    public sealed class KurageBossEnergyBallTarget
    {
        /// <summary>プレイヤーの足元（位置の基準）。</summary>
        public Transform Root { get; }

        /// <summary>弾が触れたかを見る、プレイヤーの体の当たり判定。</summary>
        public Collider Body { get; }

        /// <summary>防げなかった時にダメージを与える相手。</summary>
        public PlayerStatus Status { get; }

        // 剣は装備を切り替えると非表示になるので、当たった瞬間に使えるかを見る
        private readonly SwordController _sword;

        public KurageBossEnergyBallTarget(GameObject player)
        {
            Root = player.transform;
            Body = player.GetComponent<Collider>();
            Status = player.GetComponent<PlayerStatus>();
            _sword = player.GetComponentInChildren<SwordController>(true);
            Assert.IsNotNull(Body, $"{player.name}: 体の当たり判定（Collider）がありません");
            Assert.IsNotNull(Status, $"{player.name}: PlayerStatus がありません");
            Assert.IsNotNull(_sword, $"{player.name}: SwordController がありません");
        }

        /// <summary>
        /// 弾が当たった時の防御の結果。剣を持っていなければ防げない。
        /// </summary>
        public SwordBlockResult Block(float damage, Vector3 hitPoint, float mashInterval) =>
            _sword.gameObject.activeInHierarchy
                ? _sword.ReceiveProjectile(damage, hitPoint, mashInterval)
                : SwordBlockResult.None;
    }
}
