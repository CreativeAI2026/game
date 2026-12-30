using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.SceneManagement;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスが回るステージ外周の周回路。ステージのコライダーの上面を、辺から一定距離だけ外へ広げた角丸の四角形にする。
    /// 角では同じ距離を保ったまま円弧で回り込むので、角に来ても止まらず膨らんで移動し続けられる。
    ///
    /// 周回路の上に柱や壁(_obstacleLayers)があると、クラゲの体(自分の CapsuleCollider)が当たらなくなるまで
    /// その所だけ外へ膨らませる(迂回)。マップごとに周回路を手で直さなくても、障害物を避けて回れるようにするため。
    /// 膨らんだ所(<see cref="IsDetour"/>)からは攻撃を始めない(遠すぎて攻撃が成り立たないため)。
    ///
    /// 位置は「膨らむ前の周回路に沿った距離 s(0〜Length)」で表す。s が増える向きは上から見て反時計回り。
    /// 正式なステージができたら、そのコライダーを割り当てれば同じ仕組みで回れる。
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    public sealed class KurageBossOrbitPath : MonoBehaviour
    {
        private const int CornerCount = 4;

        // 迂回の量を調べる間隔(周回路に沿った距離 m)と、外へ広げていく刻み(m)
        private const float DetourSampleSpacing = 1f;
        private const float DetourSearchStep = 0.5f;

        // これより膨らんでいる所を「膨らんだ所」とみなす(m)。浮動小数の誤差で迂回扱いにしないため
        private const float DetourTolerance = 0.01f;

        // 移動の速さを周回路の伸びで直す時に、前後を見る距離(m)
        private const float StretchProbe = 0.25f;

        [Tooltip("周りを回る高台。上面の高さと広さをこのコライダーの範囲から取る")]
        [SerializeField]
        private Collider _stage;

        [Tooltip("ステージの辺から周回路までの水平距離（m）。角の円弧の半径にもなる")]
        [SerializeField]
        private float _distanceFromEdge = 10f;

        [Tooltip("ステージ上面からの高さ（m）。クラゲの原点（モデルの足元）の高さ")]
        [SerializeField]
        private float _heightAboveStageTop = 0.8f;

        [Tooltip("周回路の上にあると外へ避ける物のレイヤー(柱・壁など)")]
        [SerializeField]
        private LayerMask _obstacleLayers;

        [Tooltip(
            "体の当たり判定(CapsuleCollider)の外に取る余白（m）。見た目は当たり判定より少し大きいので、その分だけ離す"
        )]
        [SerializeField, Min(0f)]
        private float _obstacleClearance = 2f;

        [Tooltip(
            "避けるために外へ広げる距離の上限（m）。これでも当たる所は上限まで広げ、警告を出す"
        )]
        [SerializeField, Min(0f)]
        private float _maxDetour = 20f;

        [Tooltip(
            "迂回の膨らみ方。周回路に沿って1m進むごとに外へ出る距離（m）。小さいほど手前からなだらかに膨らむ"
        )]
        [SerializeField, Min(0.05f)]
        private float _detourSlope = 0.5f;

        // 角の中心(ステージ上面の四隅)。反時計回りに (+x,+z) (-x,+z) (-x,-z) (+x,-z) の順
        private readonly Vector3[] _cornerCenters = new Vector3[CornerCount];
        private float _edgeLengthX;
        private float _edgeLengthZ;
        private float _arcLength;

        private CapsuleCollider _body;

        // 低い柵など数えない物が多く重なっても、柱を取りこぼさない大きさにしておく
        private readonly Collider[] _overlapBuffer = new Collider[64];

        // DetourSampleSpacing ごとの、外へ広げる距離(m)。空なら迂回なし
        private float[] _detours = System.Array.Empty<float>();

        // 周回路のすべてが膨らんでいる時は、攻撃できる所が無くなるので迂回扱いをやめる
        private bool _hasAttackableSection = true;

        /// <summary>周回路の1周の長さ（膨らむ前の長さ。m）。s の範囲になる。</summary>
        public float Length { get; private set; }

        /// <summary>ステージ上面の高さ（ワールドY）。</summary>
        public float StageTopY { get; private set; }

        /// <summary>ステージ上面の範囲（ワールド座標の AABB）。地面に出す攻撃の位置を収めるのに使う。</summary>
        public Bounds StageBounds => _stage.bounds;

        /// <summary>
        /// ステージが設定されているか。プレハブの編集中はシーンのステージを指せないので未設定になる（ギズモを描く時に確かめる）。
        /// </summary>
        public bool HasStage => _stage != null;

        private void Awake()
        {
            Assert.IsNotNull(_stage, $"{name}: 周回するステージ(Collider)が設定されていません");
            _body = GetComponent<CapsuleCollider>();
            Rebuild();
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        // 本番では柱などのシーンが後から重ねて読み込まれるので、読み込まれるたびに避け方を調べ直す
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => BuildDetours();

        /// <summary>ステージの範囲から周回路を作り直し、障害物の避け方も調べ直す。ステージを動かした・広さを変えた時に呼ぶ。</summary>
        public void Rebuild()
        {
            BuildShape();
            BuildDetours();
        }

        /// <summary>膨らむ前の角丸の四角形を、ステージの範囲から作る。</summary>
        private void BuildShape()
        {
            Bounds b = _stage.bounds;
            StageTopY = b.max.y;
            float y = StageTopY + _heightAboveStageTop;
            float hx = b.extents.x;
            float hz = b.extents.z;
            Vector3 c = b.center;

            _cornerCenters[0] = new Vector3(c.x + hx, y, c.z + hz);
            _cornerCenters[1] = new Vector3(c.x - hx, y, c.z + hz);
            _cornerCenters[2] = new Vector3(c.x - hx, y, c.z - hz);
            _cornerCenters[3] = new Vector3(c.x + hx, y, c.z - hz);

            _edgeLengthX = hx * 2f;
            _edgeLengthZ = hz * 2f;
            _arcLength = _distanceFromEdge * Mathf.PI * 0.5f;
            Length = (_edgeLengthX + _edgeLengthZ) * 2f + _arcLength * CornerCount;
        }

        /// <summary>
        /// 周回路に沿って体が障害物に当たるかを調べ、当たる所を外へ広げる。
        /// 広げる距離は、当たる所から前後へ _detourSlope の傾きでなだらかに下げ、急に横へ跳ばないようにする。
        /// </summary>
        private void BuildDetours()
        {
            if (_body == null)
                _body = GetComponent<CapsuleCollider>();

            Physics.SyncTransforms();
            int count = Mathf.Max(1, Mathf.CeilToInt(Length / DetourSampleSpacing));
            var needed = new float[count];
            bool anyNeeded = false;
            bool anyUnresolved = false;
            for (int i = 0; i < count; i++)
            {
                needed[i] = FindRequiredDetour(i * DetourSampleSpacing, out bool resolved);
                anyNeeded |= needed[i] > DetourTolerance;
                anyUnresolved |= !resolved;
            }

            // 編集中は選ぶたびに調べ直すので、警告は再生中だけ出す
            if (anyUnresolved && Application.isPlaying)
            {
                Debug.LogWarning(
                    $"{name}: 周回路の一部が、外へ {_maxDetour}m 広げても障害物に当たります。ステージの大きさか _maxDetour を見直してください",
                    this
                );
            }

            if (!anyNeeded)
            {
                _detours = System.Array.Empty<float>();
                _hasAttackableSection = true;
                return;
            }

            _detours = SmoothDetours(needed);
            _hasAttackableSection = false;
            foreach (float detour in _detours)
            {
                if (detour <= DetourTolerance)
                {
                    _hasAttackableSection = true;
                    break;
                }
            }
            if (!_hasAttackableSection && Application.isPlaying)
            {
                Debug.LogWarning(
                    $"{name}: 周回路のすべてが障害物を避けて膨らんでいます。膨らんだ所から攻撃しない制限を外します",
                    this
                );
            }
        }

        /// <summary>s の所で体が障害物に当たらなくなるまで外へ広げた距離を返す。上限でも当たれば resolved を false にする。</summary>
        private float FindRequiredDetour(float s, out bool resolved)
        {
            Vector3 basePosition = EvaluateBase(s, out Vector3 outward);
            Quaternion rotation = Quaternion.LookRotation(-outward);
            for (float detour = 0f; detour <= _maxDetour; detour += DetourSearchStep)
            {
                if (!IsBodyBlocked(basePosition + outward * detour, rotation))
                {
                    resolved = true;
                    return detour;
                }
            }
            resolved = false;
            return _maxDetour;
        }

        /// <summary>体(CapsuleCollider)を position・rotation に置いた時に、障害物と重なるか。</summary>
        private bool IsBodyBlocked(Vector3 position, Quaternion rotation)
        {
            Vector3 axis = _body.direction switch
            {
                0 => Vector3.right,
                1 => Vector3.up,
                _ => Vector3.forward,
            };
            // ボスは均一な拡大縮小で置く前提で、一番大きい軸の倍率を使う(小さく見積もって当たりを見逃さないため)
            Vector3 lossyScale = transform.lossyScale;
            float scale = Mathf.Max(
                Mathf.Abs(lossyScale.x),
                Mathf.Max(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z))
            );
            Vector3 center = position + rotation * (_body.center * scale);
            Vector3 worldAxis = rotation * axis;
            float bodyRadius = _body.radius * scale;
            float radius = bodyRadius + _obstacleClearance;
            float halfLength = Mathf.Max(0f, _body.height * scale * 0.5f - bodyRadius);

            int hitCount = Physics.OverlapCapsuleNonAlloc(
                center + worldAxis * halfLength,
                center - worldAxis * halfLength,
                radius,
                _overlapBuffer,
                _obstacleLayers,
                QueryTriggerInteraction.Ignore
            );
            // 余白は横へ取るためのもの。体の下端(余白なし)より低い柵などは、上を浮いて越えるので障害物に数えない
            float bodyBottom =
                Mathf.Min((center + worldAxis * halfLength).y, (center - worldAxis * halfLength).y)
                - bodyRadius;
            for (int i = 0; i < hitCount; i++)
            {
                // 自分の体や、回っているステージそのものも障害物に数えない
                Collider hit = _overlapBuffer[i];
                if (hit.transform.IsChildOf(transform) || hit == _stage)
                    continue;
                if (hit.bounds.max.y <= bodyBottom)
                    continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 当たる所の広げる距離を、周回路に沿って前後へ傾き _detourSlope で下げながら広げる(各点は周りからの最大を取る)。
        /// 周回路は輪なので、始点と終点をまたいでつなぐ。
        /// </summary>
        private float[] SmoothDetours(float[] needed)
        {
            int count = needed.Length;
            var smoothed = new float[count];
            for (int i = 0; i < count; i++)
            {
                float best = 0f;
                for (int j = 0; j < count; j++)
                {
                    if (needed[j] <= DetourTolerance)
                        continue;
                    int gap = Mathf.Abs(i - j);
                    gap = Mathf.Min(gap, count - gap);
                    best = Mathf.Max(best, needed[j] - gap * DetourSampleSpacing * _detourSlope);
                }
                smoothed[i] = best;
            }
            return smoothed;
        }

        /// <summary>s の所で外へ広げている距離（m）。</summary>
        private float DetourAt(float s)
        {
            int count = _detours.Length;
            if (count == 0)
                return 0f;

            float index = Mathf.Repeat(s, Length) / DetourSampleSpacing;
            int i0 = Mathf.FloorToInt(index) % count;
            int i1 = (i0 + 1) % count;
            return Mathf.Lerp(_detours[i0], _detours[i1], index - Mathf.Floor(index));
        }

        /// <summary>s の所が、障害物を避けて外へ膨らんでいるか。膨らんだ所からは攻撃を始めない。</summary>
        public bool IsDetour(float s) => _hasAttackableSection && DetourAt(s) > DetourTolerance;

        /// <summary>s の位置を返す（障害物を避けて膨らませた後）。outward は周回路の外向き（ステージから離れる向き）の水平単位ベクトル。</summary>
        public Vector3 Evaluate(float s, out Vector3 outward)
        {
            Vector3 position = EvaluateBase(s, out outward);
            return position + outward * DetourAt(s);
        }

        public Vector3 Evaluate(float s) => Evaluate(s, out _);

        /// <summary>膨らむ前の角丸の四角形の上の、s の位置を返す。</summary>
        private Vector3 EvaluateBase(float s, out Vector3 outward)
        {
            s = Mathf.Repeat(s, Length);

            // 辺 k → 角 k の順に並ぶ。辺 k は角 k-1 から角 k までで、外向きは角 k の円弧の開始角(90°×k)の向き
            for (int k = 0; k < CornerCount; k++)
            {
                float startAngle = 90f * k;
                Vector3 edgeNormal = Direction(startAngle);
                float edgeLength = (k % 2 == 0) ? _edgeLengthZ : _edgeLengthX;

                if (s <= edgeLength)
                {
                    Vector3 from = _cornerCenters[(k + CornerCount - 1) % CornerCount];
                    Vector3 to = _cornerCenters[k];
                    outward = edgeNormal;
                    return Vector3.Lerp(from, to, s / edgeLength) + edgeNormal * _distanceFromEdge;
                }
                s -= edgeLength;

                if (s <= _arcLength)
                {
                    float angle = startAngle + 90f * (s / _arcLength);
                    outward = Direction(angle);
                    return _cornerCenters[k] + outward * _distanceFromEdge;
                }
                s -= _arcLength;
            }

            // 浮動小数の誤差で1周ぶん引き切れなかった場合は始点(辺0の始め)に丸める
            outward = Direction(0f);
            return _cornerCenters[CornerCount - 1] + outward * _distanceFromEdge;
        }

        /// <summary>
        /// s が1m 変わった時に実際に動く距離（m）。膨らみの出入りや、膨らんで半径が大きくなった角で 1 より大きくなる。
        /// 移動の速さを周回路のどこでも同じにするのに使う。
        /// </summary>
        public float StretchAt(float s)
        {
            Vector3 ahead = Evaluate(s + StretchProbe);
            Vector3 behind = Evaluate(s - StretchProbe);
            return Mathf.Max(1e-3f, Vector3.Distance(ahead, behind) / (StretchProbe * 2f));
        }

        /// <summary>
        /// worldPoint に水平距離で最も近い周回路上の s を返す。プレイヤーに近づく・回り込む向きを決めるのに使う。
        /// 周回路は単純な形なので、細かく刻んで探す。
        /// </summary>
        public float FindClosestS(Vector3 worldPoint, float step = 0.5f) =>
            FindClosestS(worldPoint, false, step);

        /// <summary>
        /// worldPoint に水平距離で最も近い、膨らんでいない(攻撃を始められる)周回路上の s を返す。
        /// </summary>
        public float FindClosestAttackableS(Vector3 worldPoint, float step = 0.5f) =>
            FindClosestS(worldPoint, true, step);

        private float FindClosestS(Vector3 worldPoint, bool attackableOnly, float step)
        {
            float bestS = 0f;
            float bestDistance = float.MaxValue;
            for (float s = 0f; s < Length; s += step)
            {
                if (attackableOnly && IsDetour(s))
                    continue;

                Vector3 p = Evaluate(s);
                float dx = p.x - worldPoint.x;
                float dz = p.z - worldPoint.z;
                float d = dx * dx + dz * dz;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    bestS = s;
                }
            }
            return bestS;
        }

        /// <summary>from から to へ周回路を最短で進む時の符号付きの距離（正なら s が増える向き）。</summary>
        public float SignedDistance(float from, float to)
        {
            float d = Mathf.Repeat(to - from, Length);
            return d > Length * 0.5f ? d - Length : d;
        }

        private static Vector3 Direction(float angleDegrees)
        {
            // 上から見て +X から +Z へ回る角度
            float rad = angleDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
        }

        private void OnDrawGizmos()
        {
            if (_stage == null)
                return;

            // 編集中のシーンでも周回路が見えるよう、描くたびに形を作り直す。
            // 障害物の避け方は重いので、選んでいる時だけ調べ直す(OnDrawGizmosSelected)
            if (!Application.isPlaying)
                BuildShape();
            DrawPath();
        }

        private void OnDrawGizmosSelected()
        {
            if (_stage == null || Application.isPlaying)
                return;

            // 調べた結果は次に描く時(OnDrawGizmos)に反映される
            BuildDetours();
        }

        // 膨らんでいない所は水色、膨らんだ(攻撃しない)所は橙で描く
        private void DrawPath()
        {
            const int Segments = 160;
            Vector3 prev = Evaluate(0f);
            for (int i = 1; i <= Segments; i++)
            {
                float s = Length * i / Segments;
                Vector3 next = Evaluate(s);
                Gizmos.color = IsDetour(s)
                    ? new Color(1f, 0.6f, 0.2f, 0.9f)
                    : new Color(0.4f, 0.9f, 1f, 0.9f);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
    }
}
