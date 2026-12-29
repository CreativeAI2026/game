using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Pool;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲが地面触手の攻撃を始めた時に、影の触手（当たり判定のないダミー）を本物とは別に出す。検証用シーンにだけ置く。
    /// いつ・どこへ出すかは <see cref="KurageTentacleWithDecoyPattern"/> が決め、ここは時間どおりに出すだけを受け持つ。
    /// 本物の攻撃が途中で終わっても、始めた分は最後まで出す。
    /// </summary>
    public sealed class KurageDecoyTentacleSpawner : MonoBehaviour
    {
        [SerializeField]
        private KurageBossController _boss;

        [Tooltip(
            "影の触手のプレハブ。本物の触手の Variant で、当たり判定を切り、見た目を影にしたもの"
        )]
        [SerializeField]
        private KurageBossGroundTentacle _decoyPrefab;

        // 出すのを待っている影の触手と、出す時刻
        private readonly List<(KurageBossTentacleSpawn Spawn, float Time)> _pending = new();
        private readonly List<KurageTentacleWithDecoyPattern> _patterns = new();
        private ObjectPool<KurageBossGroundTentacle> _pool;

        private void Awake()
        {
            Assert.IsNotNull(_boss, $"{name}: クラゲが設定されていません");
            Assert.IsNotNull(_decoyPrefab, $"{name}: 影の触手のプレハブが設定されていません");

            foreach (KurageBossTentaclePattern pattern in _boss.TentaclePatterns)
            {
                if (pattern is KurageTentacleWithDecoyPattern withDecoy)
                    _patterns.Add(withDecoy);
            }
            Assert.IsTrue(
                _patterns.Count > 0,
                $"{name}: クラゲの触手の出し方に、影の触手つきのものがありません"
            );

            _pool = new ObjectPool<KurageBossGroundTentacle>(
                createFunc: () => Instantiate(_decoyPrefab),
                actionOnGet: tentacle => tentacle.gameObject.SetActive(true),
                actionOnRelease: tentacle => tentacle.gameObject.SetActive(false),
                actionOnDestroy: tentacle =>
                {
                    if (tentacle != null)
                        Destroy(tentacle.gameObject);
                }
            );
        }

        private void OnEnable()
        {
            foreach (KurageTentacleWithDecoyPattern pattern in _patterns)
                pattern.DecoysRequested += OnDecoysRequested;
        }

        private void OnDisable()
        {
            foreach (KurageTentacleWithDecoyPattern pattern in _patterns)
                pattern.DecoysRequested -= OnDecoysRequested;
            _pending.Clear();
        }

        private void OnDestroy() => _pool.Dispose();

        private void OnDecoysRequested(IReadOnlyList<KurageBossTentacleSpawn> spawns)
        {
            foreach (KurageBossTentacleSpawn spawn in spawns)
                _pending.Add((spawn, Time.time + spawn.Delay));
        }

        private void Update()
        {
            if (_pending.Count == 0)
                return;

            // 倒したボスは消えることがあるので、残りは出さずに捨てる
            if (_boss == null || _boss.Status.IsDead)
            {
                _pending.Clear();
                return;
            }

            int spawned = 0;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (Time.time < _pending[i].Time)
                    continue;
                Spawn(_pending[i].Spawn);
                _pending.RemoveAt(i);
                spawned++;
            }

            if (spawned > 0)
                PanicStressorLog.Mark($"影の触手:出現（{spawned}本）");
        }

        private void Spawn(KurageBossTentacleSpawn spawn)
        {
            KurageBossGroundTentacle tentacle = _pool.Get();
            tentacle.transform.SetPositionAndRotation(spawn.Position, Quaternion.identity);
            tentacle.Begin(
                _boss.Status,
                _boss.Sounds,
                _boss.Restraint,
                _boss.Player.transform,
                spawn.Sweep,
                Release
            );
        }

        private void Release(KurageBossGroundTentacle tentacle)
        {
            // シーンを閉じている途中で戻ってきた分は、返す先が無いので破棄する
            if (this == null)
                Destroy(tentacle.gameObject);
            else
                _pool.Release(tentacle);
        }
    }
}
