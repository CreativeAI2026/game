using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 的当ての攻撃の節目に出すエフェクト（的の破裂・的の溜め・溜め完了・全部壊された時）。
    /// 攻撃の流れは KurageBossTargetAttack が持ち、ここはその知らせを受けて出すだけにする。
    ///
    /// 技の筋道: ボスの周りに湧いた的が、カウントダウンの1秒ごとに力を溜めていく → 時間切れで満ちる →
    /// 的が頭上に集まって巨大な溜めになり、投げる（KurageBossStarDrop）。
    /// だから溜めは頭上ではなく各的に付け、満ちた光も各的で出す。全部壊されたら、ボスが送っていた力が散る。
    /// </summary>
    [RequireComponent(typeof(KurageBossTargetAttack))]
    public sealed class KurageBossTargetAttackEffects : MonoBehaviour
    {
        [Tooltip("矢で的を壊した時に、的の位置で1回出すエフェクト")]
        [SerializeField]
        private GameObject _breakEffect;

        [Tooltip(
            "制限時間の間、各的に付いて動く溜めのエフェクト（ループ）。カウントダウンの1秒ごとに、粒の放出量を一段ずつ増やす。"
                + "的が壊れるか時間切れで放出を止め、残った粒が消えたら片付く。ルートか子に ParticleSystem を持たせる"
        )]
        [SerializeField]
        private GameObject _chargingEffect;

        [Tooltip("溜め始め（カウントダウンの最初）の放出量。満ちた時の何割か")]
        [SerializeField, Range(0f, 1f)]
        private float _chargingStartEmission = 0.2f;

        [Tooltip(
            "時間切れで溜めが満ちた瞬間に、残った各的の位置で1回出すエフェクト。"
                + "直後に的が頭上へ集まるので、的が消えるまで的に付いていく（その場に置くと、上がっていく的の下に取り残される）"
        )]
        [SerializeField]
        private GameObject _chargedEffect;

        [Tooltip(
            "溜め完了のエフェクトの大きさ（プレハブの何倍か）。粒の大きさ・広がり・速さがまとめて変わる"
        )]
        [SerializeField, Min(0.1f)]
        private float _chargedScale = 2f;

        [Tooltip(
            "的を全部壊された瞬間に、ボスの傘のあたりで1回出すエフェクト（ボスが的へ送っていた力が散る）"
        )]
        [SerializeField]
        private GameObject _clearedEffect;

        [Tooltip(
            "全部壊された時のエフェクトを出す、ボスの位置（ピボット）からの高さ（m）。傘（顔のある所）の中心に合わせる"
        )]
        [SerializeField]
        private float _clearedHeight = 13f;

        [Tooltip(
            "全部壊された時のエフェクトの大きさ（プレハブの何倍か）。粒の大きさ・広がり・速さがまとめて変わる"
        )]
        [SerializeField, Min(0.1f)]
        private float _clearedScale = 2f;

        private KurageBossTargetAttack _attack;

        // 各的に付けた溜めのエフェクト。添字は的の番号。止めた後はプールへ戻るので null にして触らない
        private readonly List<ChargingInstance> _charging = new();

        // 溜め完了のエフェクトと、それが付いていく的。添字は揃えてある。
        // 的が消えるか、エフェクトが終わってプールへ戻ったら付いていくのをやめる
        private readonly List<Transform> _chargedFollowers = new();
        private readonly List<Transform> _chargedTargets = new();

        private sealed class ChargingInstance
        {
            public Transform Root;
            public ParticleSystem[] Particles;

            // 満ちた時の放出量（プレハブに設定した値）
            public float[] FullEmission;
        }

        private void Awake() => _attack = GetComponent<KurageBossTargetAttack>();

        private void OnEnable()
        {
            _attack.CountdownStarted += OnCountdownStarted;
            _attack.TargetBroken += OnTargetBroken;
            _attack.TimedOut += OnTimedOut;
            _attack.Finished += OnFinished;
            _attack.Ended += StopAllCharging;
        }

        private void OnDisable()
        {
            _attack.CountdownStarted -= OnCountdownStarted;
            _attack.TargetBroken -= OnTargetBroken;
            _attack.TimedOut -= OnTimedOut;
            _attack.Finished -= OnFinished;
            _attack.Ended -= StopAllCharging;
            StopAllCharging();
            _chargedFollowers.Clear();
            _chargedTargets.Clear();
        }

        private void LateUpdate()
        {
            FollowChargedTargets();
            UpdateCharging();
        }

        private void FollowChargedTargets()
        {
            for (int i = _chargedFollowers.Count - 1; i >= 0; i--)
            {
                Transform follower = _chargedFollowers[i];
                Transform target = _chargedTargets[i];
                if (!follower.gameObject.activeSelf || !target.gameObject.activeSelf)
                {
                    _chargedFollowers.RemoveAt(i);
                    _chargedTargets.RemoveAt(i);
                    continue;
                }
                follower.position = target.position;
            }
        }

        private void UpdateCharging()
        {
            if (_charging.Count == 0)
                return;

            float emission = Mathf.Lerp(_chargingStartEmission, 1f, _attack.ChargeLevel);
            for (int i = 0; i < _charging.Count; i++)
            {
                ChargingInstance charging = _charging[i];
                if (charging == null)
                    continue;
                KurageBossShootingTarget target = _attack.TargetAt(i);
                if (!target.gameObject.activeSelf)
                {
                    // 壊された的の溜めは、その場で放出を止めて散らす
                    Stop(charging);
                    _charging[i] = null;
                    continue;
                }
                charging.Root.position = target.transform.position;
                SetEmission(charging, emission);
            }
        }

        private void OnCountdownStarted()
        {
            StopAllCharging();
            if (_chargingEffect == null)
                return;

            for (int i = 0; i < _attack.TargetCount; i++)
            {
                KurageBossShootingTarget target = _attack.TargetAt(i);
                if (!target.gameObject.activeSelf)
                {
                    // 予兆の間に壊された的には付けない
                    _charging.Add(null);
                    continue;
                }
                _charging.Add(Spawn(target.transform.position));
            }
        }

        private void OnTargetBroken(Vector3 position) => Play(_breakEffect, position);

        private void OnTimedOut()
        {
            // 時間切れの時点で残っている的（集められる的）だけが満ちる
            _chargedFollowers.Clear();
            _chargedTargets.Clear();
            for (int i = 0; i < _attack.TargetCount; i++)
            {
                Transform target = _attack.TargetAt(i).transform;
                if (!target.gameObject.activeSelf)
                    continue;
                Transform spawned = Play(_chargedEffect, target.position, _chargedScale);
                if (spawned == null)
                    continue;
                _chargedFollowers.Add(spawned);
                _chargedTargets.Add(target);
            }
            StopAllCharging();
        }

        private void OnFinished(KurageBossTargetCountdownResult result)
        {
            // ボスはこの間止まっているので、出す瞬間の位置で決めてよい
            if (result == KurageBossTargetCountdownResult.Cleared)
                Play(
                    _clearedEffect,
                    transform.position + Vector3.up * _clearedHeight,
                    _clearedScale
                );
        }

        private ChargingInstance Spawn(Vector3 position)
        {
            GameObject spawned = EffectPool.Spawn(_chargingEffect, position, Quaternion.identity);
            ParticleSystem[] particles = spawned.GetComponentsInChildren<ParticleSystem>();
            var fullEmission = new float[particles.Length];
            for (int i = 0; i < particles.Length; i++)
                fullEmission[i] = particles[i].emission.rateOverTimeMultiplier;

            var charging = new ChargingInstance
            {
                Root = spawned.transform,
                Particles = particles,
                FullEmission = fullEmission,
            };
            SetEmission(charging, _chargingStartEmission);
            return charging;
        }

        private static void SetEmission(ChargingInstance charging, float ratio)
        {
            for (int i = 0; i < charging.Particles.Length; i++)
            {
                ParticleSystem.EmissionModule emission = charging.Particles[i].emission;
                emission.rateOverTimeMultiplier = charging.FullEmission[i] * ratio;
            }
        }

        private static void Stop(ChargingInstance charging)
        {
            // プールで使い回されるので、放出量はプレハブの値に戻してから止める
            SetEmission(charging, 1f);
            foreach (ParticleSystem particle in charging.Particles)
                particle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void StopAllCharging()
        {
            foreach (ChargingInstance charging in _charging)
            {
                if (charging != null)
                    Stop(charging);
            }
            _charging.Clear();
        }

        /// <summary>1回出す。出したエフェクトを返す（プレハブが未設定なら null）。</summary>
        private static Transform Play(GameObject prefab, Vector3 position, float scale = 1f)
        {
            // 未設定の欄は、エフェクトを作るまでの間は出さずに進める
            if (prefab == null)
                return null;
            Transform spawned = EffectPool.Spawn(prefab, position, Quaternion.identity).transform;
            // プールで使い回しても毎回ここで決め直すので、前の大きさは残らない。
            // 粒の Scaling Mode は Hierarchy なので、ルートの大きさで粒の大きさ・広がり・速さがまとめて変わる
            spawned.localScale = Vector3.one * scale;
            return spawned;
        }
    }
}
