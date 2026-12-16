using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 的当てに失敗した時の大技の見せ方。残った的をボスの頭上へ集め、きらっと光らせ、光の弾をマップ中央の上空へ移し、
    /// 点滅させながらゆっくり落として、着地で爆発させる。
    ///
    /// ダメージ（回避不能）は <see cref="KurageBossTargetAttack"/> が <see cref="PhaseStarted"/> の爆発で与える。
    /// ここは時間の進め方・光の弾の位置・エフェクトの再生・画面の Bloom だけを持つ。
    ///
    /// エフェクトのプレハブは空でも流れは動く（見た目を後から差し込めるようにするため）。
    /// Bloom は攻撃の間だけ効かせる専用の Volume を実行時に作って重ねる（ほかの Volume には触らない）。
    /// Volume はカメラの位置で効くので画面全体にかかるが、Bloom が光らせるのは明るさがしきい値を超えた所だけ。
    /// </summary>
    [RequireComponent(typeof(KurageBossOrbitMover))]
    [RequireComponent(typeof(KurageBossSounds))]
    public sealed class KurageBossStarDrop : MonoBehaviour
    {
        // ほかの Volume（焦らせる演出の赤みは 100）より後に効かせる
        private const float VolumePriority = 110f;

        [Header("流れ")]
        [SerializeField]
        private KurageBossStarDropTimeline _timeline = new();

        [Header("位置")]
        [Tooltip("的が集まる所の、ボスの位置（ピボット）からの高さ（m）。頭上の中央に合わせる")]
        [SerializeField]
        private float _gatherHeight = 10f;

        [Tooltip("光の弾が移る上空の、足場の上面からの高さ（m）。ここからマップ中央へ落ちる")]
        [SerializeField, Min(0f)]
        private float _dropHeight = 30f;

        [Header("見た目（仮）")]
        [Tooltip("光の弾。きらっと光ってから爆発するまで出す")]
        [SerializeField]
        private GameObject _orbPrefab;

        [Tooltip("的が集まった所できらっと光るエフェクト")]
        [SerializeField]
        private GameObject _flashEffect;

        [Tooltip("光の弾が消える所（ボスの頭上）のテレポートのエフェクト")]
        [SerializeField]
        private GameObject _teleportOutEffect;

        [Tooltip("光の弾が現れる所（マップ中央の上空）のテレポートのエフェクト")]
        [SerializeField]
        private GameObject _teleportInEffect;

        [Tooltip("着地した所の大爆発のエフェクト")]
        [SerializeField]
        private GameObject _explosionEffect;

        [Header("点滅（Bloom）")]
        [Tooltip("点滅が一番強い時の Bloom の強さ")]
        [SerializeField, Min(0f)]
        private float _bloomIntensity = 4f;

        [Tooltip("Bloom で光らせる明るさのしきい値。これより明るい所だけがにじむ")]
        [SerializeField, Min(0f)]
        private float _bloomThreshold = 0.9f;

        [Tooltip("Bloom のにじみの広がり（0〜1）")]
        [SerializeField, Range(0f, 1f)]
        private float _bloomScatter = 0.7f;

        [Tooltip("1秒あたりのまたたきの目安の回数")]
        [SerializeField, Min(0.1f)]
        private float _twinkleFrequency = 6f;

        [Tooltip("点滅が一番弱い時の強さ（0〜1）。0 だと消えて見える瞬間ができる")]
        [SerializeField, Range(0f, 1f)]
        private float _twinkleMinWeight = 0.25f;

        private readonly List<Transform> _gathering = new();
        private readonly List<Vector3> _gatherStarts = new();

        private KurageBossOrbitMover _mover;
        private KurageBossSounds _sounds;
        private GameObject _orb;
        private Volume _volume;
        private VolumeProfile _profile;
        private KurageBossStarDropPhase _phase;
        private float _elapsed;
        private Vector3 _gatherPoint;
        private Vector3 _dropTop;
        private Vector3 _dropGround;

        /// <summary>段階が変わった。<see cref="KurageBossStarDropPhase.Exploded"/> で着地して爆発した（ここでダメージを与える）。</summary>
        public event Action<KurageBossStarDropPhase> PhaseStarted;

        /// <summary>集め始めてから爆発するまでの間か。</summary>
        public bool IsActive { get; private set; }

        /// <summary>今の段階。始める前と終わった後は最後の段階のまま。</summary>
        public KurageBossStarDropPhase Phase => _phase;

        private void Awake()
        {
            Assert.IsNotNull(_orbPrefab, $"{name}: 光の弾のプレハブが設定されていません");
            _mover = GetComponent<KurageBossOrbitMover>();
            _sounds = GetComponent<KurageBossSounds>();

            _orb = Instantiate(_orbPrefab);
            _orb.SetActive(false);
            CreateBloomVolume();
        }

        private void CreateBloomVolume()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = _profile.Add<Bloom>(true);
            bloom.intensity.Override(_bloomIntensity);
            bloom.threshold.Override(_bloomThreshold);
            bloom.scatter.Override(_bloomScatter);

            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = VolumePriority;
            _volume.sharedProfile = _profile;
            _volume.weight = 0f;
        }

        /// <summary>残った的を集めて大技を始める。</summary>
        /// <param name="remainingTargets">まだ壊されていない的。集め終わった時に非表示にする</param>
        public void Begin(IReadOnlyList<Transform> remainingTargets)
        {
            if (IsActive)
                return;

            _gathering.Clear();
            _gatherStarts.Clear();
            foreach (Transform target in remainingTargets)
            {
                _gathering.Add(target);
                _gatherStarts.Add(target.position);
            }

            _gatherPoint = GatherPoint;
            _dropGround = DropGround;
            _dropTop = _dropGround + Vector3.up * _dropHeight;
            _elapsed = 0f;
            _phase = KurageBossStarDropPhase.Gather;
            IsActive = true;
            PhaseStarted?.Invoke(_phase);
        }

        /// <summary>途中でやめる（ボスが倒れた時など）。爆発もダメージも起こさない。</summary>
        public void Cancel()
        {
            if (!IsActive)
                return;
            IsActive = false;
            HideOrbAndBloom();
        }

        private void Update()
        {
            if (!IsActive)
                return;

            _elapsed += Time.deltaTime;
            KurageBossStarDropPhase phase = _timeline.PhaseAt(_elapsed, out float progress);
            // 重いフレームで段階を飛び越えても、途中の段階の切り替え（的を消す・弾を移す等）を抜かさない
            while (_phase < phase)
            {
                _phase++;
                EnterPhase(_phase);
                PhaseStarted?.Invoke(_phase);
            }
            if (!IsActive)
                return;

            switch (phase)
            {
                case KurageBossStarDropPhase.Gather:
                    MoveGatheringTargets(progress);
                    break;
                case KurageBossStarDropPhase.Flicker:
                    UpdateTwinkle();
                    break;
                case KurageBossStarDropPhase.Fall:
                    UpdateTwinkle();
                    // ゆっくり落ち始め、地面へ近づくほど速くする
                    _orb.transform.position = Vector3.Lerp(
                        _dropTop,
                        _dropGround,
                        progress * progress
                    );
                    break;
            }
        }

        private void EnterPhase(KurageBossStarDropPhase phase)
        {
            switch (phase)
            {
                case KurageBossStarDropPhase.Flash:
                    foreach (Transform target in _gathering)
                        target.gameObject.SetActive(false);
                    _orb.transform.position = _gatherPoint;
                    _orb.SetActive(true);
                    PlayEffect(_flashEffect, _gatherPoint);
                    _sounds.PlayStarDropFlash(_gatherPoint);
                    break;
                case KurageBossStarDropPhase.Hover:
                    PlayEffect(_teleportOutEffect, _gatherPoint);
                    _orb.transform.position = _dropTop;
                    PlayEffect(_teleportInEffect, _dropTop);
                    _sounds.PlayStarDropTeleport(_dropTop);
                    break;
                case KurageBossStarDropPhase.Exploded:
                    IsActive = false;
                    HideOrbAndBloom();
                    PlayEffect(_explosionEffect, _dropGround);
                    _sounds.PlayStarDropExplosion(_dropGround);
                    break;
            }
        }

        private void MoveGatheringTargets(float progress)
        {
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            for (int i = 0; i < _gathering.Count; i++)
                _gathering[i].position = Vector3.Lerp(_gatherStarts[i], _gatherPoint, eased);
        }

        private void UpdateTwinkle()
        {
            float twinkle = KurageBossStarDropTimeline.Twinkle(_elapsed, _twinkleFrequency);
            _volume.weight = Mathf.Lerp(_twinkleMinWeight, 1f, twinkle);
        }

        private void HideOrbAndBloom()
        {
            _orb.SetActive(false);
            _volume.weight = 0f;
        }

        private static void PlayEffect(GameObject effect, Vector3 position)
        {
            if (effect != null)
                EffectPool.Play(effect, position, Quaternion.identity);
        }

        /// <summary>的が集まる所（ボスの頭上の中央）。</summary>
        private Vector3 GatherPoint => transform.position + Vector3.up * _gatherHeight;

        /// <summary>光の弾が着地する所（マップ中央。ボスが周りを回る足場の上面の中心）。</summary>
        private Vector3 DropGround
        {
            get
            {
                Bounds stage = _mover.Path.StageBounds;
                return new Vector3(stage.center.x, stage.max.y, stage.center.z);
            }
        }

        private void OnDisable() => Cancel();

        private void OnDestroy()
        {
            if (_orb != null)
                Destroy(_orb);
            if (_profile != null)
                Destroy(_profile);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.9f, 0.3f);
            Gizmos.DrawWireSphere(GatherPoint, 1f);

            KurageBossOrbitMover mover = GetComponent<KurageBossOrbitMover>();
            if (mover == null || mover.Path == null || !mover.Path.HasStage)
                return;
            Bounds stage = mover.Path.StageBounds;
            Vector3 ground = new Vector3(stage.center.x, stage.max.y, stage.center.z);
            Gizmos.DrawLine(ground, ground + Vector3.up * _dropHeight);
            Gizmos.DrawWireSphere(ground + Vector3.up * _dropHeight, 1f);
        }
    }
}
