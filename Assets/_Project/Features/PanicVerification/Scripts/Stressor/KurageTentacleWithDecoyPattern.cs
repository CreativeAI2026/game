using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 本物の地面触手の出し方に、影の触手（当たり判定のないダミー）を何回・いつ出すかを足した、焦り度の検証用の出し方。
    /// 本物の出し方は本番のアセットをそのまま使うので、本番の調整は自動で反映され、本番のアセットには影の設定が入らない。
    /// 影の触手は本物とは別に、ステージ上のランダムな位置へ出す。出すのは <see cref="KurageDecoyTentacleSpawner"/>。
    /// </summary>
    [CreateAssetMenu(
        fileName = "KurageTentacleWithDecoyPattern",
        menuName = "CreativeAI/PanicVerification/Kurage Tentacle Pattern (With Decoy)"
    )]
    public sealed class KurageTentacleWithDecoyPattern : KurageBossTentaclePattern
    {
        // 他の触手から離れた位置がそろわない時に選び直す回数の上限（狭いステージで止まらないように）
        private const int MaxPlacementAttempts = 10;

        [Header("本物の触手")]
        [Tooltip("本番で使っている出し方。本物の触手はこの通りに出る")]
        [SerializeField]
        private KurageBossTentaclePattern _realPattern;

        [Header("影の触手")]
        [Tooltip(
            "影の触手1回分の出し方（本数・薙ぎ払う確率・間隔のあけ方）。何回出すかは下で決めるので、回数は1にしておく"
        )]
        [SerializeField]
        private KurageBossTentacleRandomPattern _decoyWave;

        [Tooltip(
            "SameAsReal: 本物が出るたびに同時に出す（下の回数・間隔は使わない）\nInterval: 下の回数と間隔で出す"
        )]
        [SerializeField]
        private KurageDecoyTiming _decoyTiming = KurageDecoyTiming.Interval;

        [Tooltip("影の触手を何回出すか（Interval の時）。0 なら出さない")]
        [SerializeField]
        [Min(0)]
        private int _decoyWaveCount = 1;

        [Tooltip("影の触手を出す間隔（秒、Interval の時）")]
        [SerializeField]
        [Min(0f)]
        private float _decoyInterval = 1.5f;

        [Tooltip("影の触手を、同時に出る他の触手（本物・影）から離す距離（m）")]
        [SerializeField]
        [Min(0f)]
        private float _minSpacing = 4f;

        /// <summary>本物の触手を出し始めた時に、一緒に出す影の触手を渡す。</summary>
        public event Action<IReadOnlyList<KurageBossTentacleSpawn>> DecoysRequested;

        public override IReadOnlyList<KurageBossTentacleSpawn> Build(
            Vector3 playerPosition,
            Bounds stageTop
        )
        {
            IReadOnlyList<KurageBossTentacleSpawn> real = _realPattern.Build(
                playerPosition,
                stageTop
            );
            DecoysRequested?.Invoke(BuildDecoys(real, playerPosition, stageTop));
            return real;
        }

        public override Vector3 ResolvePosition(
            KurageBossTentacleSpawn spawn,
            Vector3 playerPosition,
            Bounds stageTop
        ) => _realPattern.ResolvePosition(spawn, playerPosition, stageTop);

        private List<KurageBossTentacleSpawn> BuildDecoys(
            IReadOnlyList<KurageBossTentacleSpawn> real,
            Vector3 playerPosition,
            Bounds stageTop
        )
        {
            var decoys = new List<KurageBossTentacleSpawn>();
            foreach (float delay in DecoyDelays(real))
                AddWave(decoys, delay, real, playerPosition, stageTop);
            return decoys;
        }

        private List<float> DecoyDelays(IReadOnlyList<KurageBossTentacleSpawn> real)
        {
            var delays = new List<float>();
            if (_decoyTiming == KurageDecoyTiming.SameAsReal)
            {
                foreach (KurageBossTentacleSpawn spawn in real)
                {
                    if (!delays.Contains(spawn.Delay))
                        delays.Add(spawn.Delay);
                }
                return delays;
            }

            for (int i = 0; i < _decoyWaveCount; i++)
                delays.Add(i * _decoyInterval);
            return delays;
        }

        // 本物と重なると見分けようがないので、同時に出る他の触手から離れた位置だけを使う
        private void AddWave(
            List<KurageBossTentacleSpawn> decoys,
            float delay,
            IReadOnlyList<KurageBossTentacleSpawn> real,
            Vector3 playerPosition,
            Bounds stageTop
        )
        {
            var occupied = new List<KurageBossTentacleSpawn>();
            foreach (KurageBossTentacleSpawn spawn in real)
            {
                if (!Mathf.Approximately(spawn.Delay, delay))
                    continue;
                // 出す瞬間に位置が決まる出し方（追いかける）は、今のプレイヤーの位置で代わりに確かめる
                Vector3 position = _realPattern.ResolvePosition(spawn, playerPosition, stageTop);
                occupied.Add(new KurageBossTentacleSpawn(position, delay, spawn.Sweep));
            }

            int remaining = int.MaxValue;
            for (int attempt = 0; attempt < MaxPlacementAttempts && remaining > 0; attempt++)
            {
                IReadOnlyList<KurageBossTentacleSpawn> candidates = _decoyWave.Build(
                    playerPosition,
                    stageTop
                );
                if (attempt == 0)
                    remaining = candidates.Count;

                for (int i = 0; i < candidates.Count && remaining > 0; i++)
                {
                    KurageBossTentacleSpawn candidate = candidates[i];
                    if (!IsSpacedFrom(candidate.Position, occupied, 0, _minSpacing))
                        continue;

                    var decoy = new KurageBossTentacleSpawn(
                        candidate.Position,
                        delay,
                        candidate.Sweep
                    );
                    occupied.Add(decoy);
                    decoys.Add(decoy);
                    remaining--;
                }
            }
        }
    }
}
