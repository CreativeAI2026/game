using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 弾（<see cref="KurageBossEnergyBall"/>）の撃ち手。弾き返された弾が向かう相手でもある。
    /// クラゲのバリアのほか、検証の操作の練習に置く的も同じ弾を撃てるようにするためのもの。
    /// </summary>
    public interface IKurageBossEnergyBallShooter
    {
        /// <summary>バリアを張っている間か。</summary>
        bool IsActive { get; }

        /// <summary>今のバリアに、弾き返した弾を当てた回数。</summary>
        int ParryCount { get; }

        /// <summary>バリアが割れるまでに当てる回数。</summary>
        int ParriesToBreak { get; }

        /// <summary>弾き返した弾が向かう所（バリアの中心）。</summary>
        Vector3 Center { get; }

        /// <summary>バリアの半径（m）。</summary>
        float ShieldRadius { get; }

        /// <summary>弾が当たった時のダメージ。</summary>
        float BallDamage { get; }

        /// <summary>連打とみなす押し直しの間隔（秒）。</summary>
        float MashInterval { get; }

        /// <summary>弾の音を鳴らす部品。</summary>
        KurageBossSounds Sounds { get; }

        /// <summary>弾き返した弾がバリアに当たった時に、弾から呼ばれる。</summary>
        void OnReturnedBallHit();

        /// <summary>弾が消え終わった時に、弾から呼ばれる。</summary>
        void Release(KurageBossEnergyBall ball);
    }
}
