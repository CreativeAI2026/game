using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲのわっかが光の粒になって消える・粒から形づくられる見た目を出す。KurageBossHaloRing と同じ GameObject に置く。
    /// いつ・どれだけ消えているかは <see cref="KurageBossHaloRing"/> が決め、ここは見た目だけを受け持つ。
    ///
    /// わっか本体は、消える・現れる間だけ溶けるマテリアル(KurageHaloDissolve)に差し替える。
    /// 粒とオーラは、わっかの輪の上の位置から自前で出す(輪の半径・向きが毎回変わるため、パーティクルの形状では合わせられない)。
    /// 消える時の粒は世界に置いて上へ散らし、現れる時の粒は輪の中心(Center)に付けて、輪が動いても輪の上へ集まるようにする。
    /// </summary>
    // わっかの位置と割合(KurageBossHaloRing)、本体の透過の差し替え(KurageBossBodyPhasingLook)が決まった後に描く
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(KurageBossHaloRing))]
    public sealed class KurageBossHaloDissolveLook : MonoBehaviour
    {
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        [Tooltip(
            "頭上のわっか(天使のわっか)に付けた RingRadiusDeformer。粒を出す輪の位置と大きさに使う"
        )]
        [SerializeField]
        private RingRadiusDeformer _halo;

        [Tooltip(
            "消える・現れる間だけ、わっかに使う溶けるマテリアル。普段のわっかと同じ色・合成にしておく"
        )]
        [SerializeField]
        private Material _dissolveMaterial;

        [Header("消える・はじける")]
        [Tooltip("上へゆらゆら散っていく光の粒。発生は止めておき、ここから出す")]
        [SerializeField]
        private ParticleSystem _scatterMotesPrefab;

        [Tooltip("上へゆらゆら散っていくオーラ(光の雲)。発生は止めておき、ここから出す")]
        [SerializeField]
        private ParticleSystem _scatterCloudsPrefab;

        [Tooltip(
            "溶けて消える間に出す粒の数(元の大きさの輪の時)。締めて小さくなった輪では、輪の長さに合わせて減らす"
        )]
        [SerializeField]
        private int _vanishMoteCount = 360;

        [Tooltip("溶けて消える間に出すオーラの数(元の大きさの輪の時)")]
        [SerializeField]
        private int _vanishCloudCount = 40;

        [Tooltip("小さい輪で粒の数を減らす時の、元の数に対する下限の割合")]
        [SerializeField]
        private float _minCountFraction = 0.25f;

        [Tooltip("溶けて消える時の粒が昇る速さ（m/秒、最小と最大）")]
        [SerializeField]
        private Vector2 _vanishRiseSpeed = new(0.5f, 1.4f);

        [Tooltip("溶けて消える時の粒が輪の外へ広がる速さ（m/秒、最大）")]
        [SerializeField]
        private float _vanishSpreadSpeed = 0.35f;

        [Tooltip("はじける時に一度に出す粒の数")]
        [SerializeField]
        private int _burstMoteCount = 160;

        [Tooltip("はじける時に一度に出すオーラの数")]
        [SerializeField]
        private int _burstCloudCount = 18;

        [Tooltip(
            "はじける時の粒が外へ飛ぶ速さ（m/秒、最小と最大）。粒の減速で止まってから上へ流れる"
        )]
        [SerializeField]
        private Vector2 _burstSpeed = new(4f, 9f);

        [Header("現れる")]
        [Tooltip(
            "輪の上へ集まってくる光の粒。発生は止めておく。シミュレーションの空間はここで輪の中心に付ける"
        )]
        [SerializeField]
        private ParticleSystem _gatherMotesPrefab;

        [Tooltip("輪の上へ集まってくるオーラ(光の雲)。発生は止めておく")]
        [SerializeField]
        private ParticleSystem _gatherCloudsPrefab;

        [Tooltip("現れる時に集める粒の数")]
        [SerializeField]
        private int _formMoteCount = 360;

        [Tooltip("現れる時に集めるオーラの数")]
        [SerializeField]
        private int _formCloudCount = 30;

        [Tooltip("集まる粒が出てくる、輪からの距離（m、最小と最大）")]
        [SerializeField]
        private Vector2 _gatherDistance = new(1.2f, 3.0f);

        [Tooltip(
            "現れる時間のうち、粒が輪へ着くまでにかける割合（最小と最大）。着く時をばらして、輪が少しずつ埋まって見えるようにする"
        )]
        [SerializeField]
        private Vector2 _gatherArrival = new(0.35f, 1.0f);

        private KurageBossHaloRing _ring;
        private MeshRenderer _haloRenderer;
        private MaterialPropertyBlock _block;
        private Material _restoreMaterial;
        private bool _dissolving;
        private float _lastAmount;
        private float _vanishMoteCarry;
        private float _vanishCloudCarry;

        private ParticleSystem _scatterMotes;
        private ParticleSystem _scatterClouds;
        private ParticleSystem _gatherMotes;
        private ParticleSystem _gatherClouds;

        private void Awake()
        {
            Assert.IsNotNull(_halo, $"{name}: わっか(RingRadiusDeformer)が設定されていません");
            Assert.IsNotNull(
                _dissolveMaterial,
                $"{name}: わっかの溶けるマテリアルが設定されていません"
            );
            Assert.IsNotNull(_scatterMotesPrefab, $"{name}: 散っていく粒が設定されていません");
            Assert.IsNotNull(_scatterCloudsPrefab, $"{name}: 散っていくオーラが設定されていません");
            Assert.IsNotNull(_gatherMotesPrefab, $"{name}: 集まってくる粒が設定されていません");
            Assert.IsNotNull(
                _gatherCloudsPrefab,
                $"{name}: 集まってくるオーラが設定されていません"
            );

            _ring = GetComponent<KurageBossHaloRing>();
            _haloRenderer = _halo.GetComponent<MeshRenderer>();
            Assert.IsNotNull(_haloRenderer, $"{name}: わっかに MeshRenderer がありません");
            _block = new MaterialPropertyBlock();

            // 粒は本体に付けず世界に置く(本体の拡大率や動きの影響を受けないように)
            _scatterMotes = Instantiate(_scatterMotesPrefab);
            _scatterClouds = Instantiate(_scatterCloudsPrefab);
            _gatherMotes = Instantiate(_gatherMotesPrefab);
            _gatherClouds = Instantiate(_gatherCloudsPrefab);
        }

        private void Start()
        {
            // 輪の中心(Center)は KurageBossHaloRing の Awake で作られる
            SetGatherSpace(_gatherMotes);
            SetGatherSpace(_gatherClouds);
        }

        private void OnEnable()
        {
            _ring.DissolveStarted += OnDissolveStarted;
        }

        private void OnDisable()
        {
            _ring.DissolveStarted -= OnDissolveStarted;
        }

        private void OnDestroy()
        {
            DestroyInstance(_scatterMotes);
            DestroyInstance(_scatterClouds);
            DestroyInstance(_gatherMotes);
            DestroyInstance(_gatherClouds);
        }

        private void LateUpdate()
        {
            float amount = _ring.DissolveAmount;
            ApplyMaterial(amount);

            if (_ring.Motion == KurageBossHaloRing.DissolveMotion.Vanish && amount > _lastAmount)
                EmitVanish(amount - _lastAmount);
            _lastAmount = amount;
        }

        private void OnDissolveStarted(KurageBossHaloRing.DissolveMotion motion)
        {
            _lastAmount = _ring.DissolveAmount;
            _vanishMoteCarry = 0f;
            _vanishCloudCarry = 0f;
            switch (motion)
            {
                case KurageBossHaloRing.DissolveMotion.Burst:
                    EmitBurst();
                    break;
                case KurageBossHaloRing.DissolveMotion.Form:
                    EmitGather(_gatherMotes, _formMoteCount, 1f);
                    EmitGather(_gatherClouds, _formCloudCount, 0.5f);
                    break;
            }
        }

        /// <summary>消えている間だけ溶けるマテリアルにし、消えた割合を渡す。</summary>
        private void ApplyMaterial(float amount)
        {
            bool dissolving = amount > 0f;
            if (dissolving)
            {
                // 本体の透過(的当て)が途中で差し替えても、消えている間は溶けるマテリアルを保ち、終わったらその時の物へ戻す
                Material current = _haloRenderer.sharedMaterial;
                if (current != _dissolveMaterial)
                {
                    _restoreMaterial = current;
                    _haloRenderer.sharedMaterial = _dissolveMaterial;
                }
                _haloRenderer.GetPropertyBlock(_block, 0);
                _block.SetFloat(DissolveId, amount);
                _haloRenderer.SetPropertyBlock(_block, 0);
            }
            else if (_dissolving)
            {
                _haloRenderer.sharedMaterial = _restoreMaterial;
                _haloRenderer.GetPropertyBlock(_block, 0);
                _block.SetFloat(DissolveId, 0f);
                _haloRenderer.SetPropertyBlock(_block, 0);
            }
            _dissolving = dissolving;
        }

        /// <summary>溶けた割合が進んだぶんだけ、輪の上から粒とオーラを昇らせる。</summary>
        private void EmitVanish(float progress)
        {
            float fraction = SizeFraction;
            _vanishMoteCarry += _vanishMoteCount * fraction * progress;
            _vanishCloudCarry += _vanishCloudCount * fraction * progress;
            int motes = (int)_vanishMoteCarry;
            int clouds = (int)_vanishCloudCarry;
            _vanishMoteCarry -= motes;
            _vanishCloudCarry -= clouds;

            for (int i = 0; i < motes; i++)
                EmitRising(_scatterMotes, 1f);
            for (int i = 0; i < clouds; i++)
                EmitRising(_scatterClouds, 0.6f);
        }

        private void EmitRising(ParticleSystem system, float speedScale)
        {
            Vector3 point = RandomRingPoint(out Vector3 outward);
            Vector3 velocity =
                Vector3.up * Random.Range(_vanishRiseSpeed.x, _vanishRiseSpeed.y)
                + outward * Random.Range(0f, _vanishSpreadSpeed);
            system.Emit(
                new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = velocity * speedScale,
                },
                1
            );
        }

        /// <summary>輪の上から外向きへ一度にはじけさせる。減速と浮力は粒の側で付けてある。</summary>
        private void EmitBurst()
        {
            for (int i = 0; i < _burstMoteCount; i++)
                EmitOutward(_scatterMotes, 1f);
            for (int i = 0; i < _burstCloudCount; i++)
                EmitOutward(_scatterClouds, 0.3f);
        }

        private void EmitOutward(ParticleSystem system, float speedScale)
        {
            Vector3 point = RandomRingPoint(out Vector3 outward);
            Vector3 direction = (
                outward + Random.insideUnitSphere * 0.45f + Vector3.up * 0.2f
            ).normalized;
            float speed = Random.Range(_burstSpeed.x, _burstSpeed.y) * speedScale;
            system.Emit(
                new ParticleSystem.EmitParams { position = point, velocity = direction * speed },
                1
            );
        }

        /// <summary>
        /// 周りから輪の上の点へまっすぐ集まる粒を出す。粒は輪の中心に付いた空間で動くので、位置と速さは中心から見た値で渡す。
        /// 寿命を「着くまでの時間」にして、着いた所で消える(そこへ輪が溶け出てくる)。
        /// </summary>
        private void EmitGather(ParticleSystem system, int count, float distanceScale)
        {
            Transform center = _ring.Center;
            for (int i = 0; i < count; i++)
            {
                Vector3 target = center.InverseTransformPoint(RandomRingPoint(out Vector3 outward));
                // 消える時の逆に見えるよう、上と外側から寄せる
                Vector3 from = (
                    outward + Vector3.up * 0.8f + Random.insideUnitSphere * 0.7f
                ).normalized;
                Vector3 start =
                    target
                    + Random.Range(_gatherDistance.x, _gatherDistance.y)
                        * distanceScale
                        * center.InverseTransformDirection(from);
                float lifetime =
                    _ring.FormDuration * Random.Range(_gatherArrival.x, _gatherArrival.y);
                system.Emit(
                    new ParticleSystem.EmitParams
                    {
                        position = start,
                        velocity = (target - start) / lifetime,
                        startLifetime = lifetime,
                    },
                    1
                );
            }
        }

        // 輪の長さに比例させ、同じ密度に見えるようにする
        private float SizeFraction =>
            Mathf.Clamp(_halo.CurrentRadius / _halo.OriginalRadius, _minCountFraction, 1f);

        /// <summary>輪の管の上のどこか1点(ワールド座標)。outward はその点の、輪の中心から外向きの向き。</summary>
        private Vector3 RandomRingPoint(out Vector3 outward)
        {
            Vector3 axis = _halo.WorldAxis;
            Vector3 side = Vector3
                .Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right)
                .normalized;
            Vector3 forward = Vector3.Cross(axis, side);
            float angle = Random.Range(0f, 2f * Mathf.PI);
            outward = side * Mathf.Cos(angle) + forward * Mathf.Sin(angle);
            return _halo.WorldCenter
                + outward * _halo.CurrentRadius
                + Random.insideUnitSphere * _halo.TubeRadius;
        }

        private void SetGatherSpace(ParticleSystem system)
        {
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Custom;
            main.customSimulationSpace = _ring.Center;
        }

        private static void DestroyInstance(ParticleSystem system)
        {
            if (system != null)
                Destroy(system.gameObject);
        }
    }
}
