using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 蝶番で回って開く押し戸。扉板(Leaf)だけを縦の軸まわりに回し、廊下側から室内側へ押し開ける。
    /// 扉ルートのローカル +Z が廊下側(サイン面)、-Z が室内側という配置を前提にする。
    /// glb は固定側と Leaf を別オブジェクトで書き出す前提で、Leaf が見つからなければ警告して何もしない。
    /// 蝶番の位置は扉板の実寸から決める(開く側の面の、蝶番側の縦の辺)。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SwingDoor : MonoBehaviour
    {
        /// <summary>扉板を子から探すときの名前(glb のノード名)。</summary>
        public const string DefaultLeafName = "Leaf";

        [Tooltip("動く扉板。未設定なら子から \"Leaf\" を名前で探す。")]
        [SerializeField]
        private Transform _leaf;

        [Tooltip("開き切ったときの角度(度)。")]
        [SerializeField, Range(1f, 180f)]
        private float _openAngle = 90f;

        [Tooltip("ON で蝶番を +X 側(制御パネルと反対側)に付ける。")]
        [SerializeField]
        private bool _hingeAtPositiveX = true;

        [Tooltip("ON で +Z 側(廊下側)へ開く。OFF なら -Z 側(室内側)へ押し開ける。")]
        [SerializeField]
        private bool _openTowardPositiveZ;

        [Tooltip("開閉にかける秒数。")]
        [SerializeField, Min(0.01f)]
        private float _duration = 0.45f;

        private Vector3 _closedPos; // 扉ルートから見た扉板の位置
        private Quaternion _closedRot; // 扉ルートから見た扉板の向き
        private Vector3 _hinge; // 扉ルートから見た蝶番の位置
        private float _signedAngle;
        private float _progress; // 0 = 閉、1 = 開
        private bool _ready;
        private Vector3 _doorwayCenter; // 扉ルートから見た、閉じた扉板の外形の中心
        private Vector3 _doorwaySize; // 同じく外形の大きさ
        private NavMeshObstacle _enemyBlock; // 敵の経路を戸口でふさぐ障害物(必要になるまで作らない)

        /// <summary>開いている(開き切っていなくても、開ける指示が出ていれば true)。</summary>
        public bool IsOpen { get; private set; }

        /// <summary>動く扉板。生成ツール・テストからの確認用。</summary>
        public Transform Leaf => _leaf;

        /// <summary>
        /// 扉の GameObject 名(arg)で指した扉を閉じる、イベントの command 名。
        /// 閉まる動きは待たずに次のステップへ進む。すでに閉まっていれば何もしない。
        /// </summary>
        public const string CloseCommand = "door.close";

        /// <summary>
        /// 扉(arg)を開ける、イベントの command 名。鍵が開いた瞬間に開けて見せるとき用で、解錠と開く音も鳴らす。
        /// arg は扉の GameObject 名か、同じ名前の扉が他の階にもあるときは階層のパス(例: Map/Lab/2F/Doors/Door_R_48_66)。
        /// 開く動きは待たずに次のステップへ進む。すでに開いていれば何もしない。
        /// </summary>
        public const string OpenCommand = "door.open";

        // シーン上の扉。イベントが名前で指すために、Awake から OnDestroy の間だけ載せる。
        private static readonly List<SwingDoor> Doors = new();

        // 敵に追われている間の制限。逃げ込み先の扉(名前)だけは制限の対象にしない。
        private static readonly HashSet<string> RefugeDoorNames = new();
        private static bool _isPursuitLockActive;

        // 戸口の障害物の厚み(m)の下限。扉板が薄くても、経路をふさげる厚みにする
        private const float MinBlockThickness = 0.4f;

        /// <summary>
        /// 敵に追われている間の制限中で、この扉が制限の対象か。対象の扉は開けられず、敵も通れない。
        /// 逃げ込み先の扉は、人は開けられるが、敵は通れない。
        /// </summary>
        public bool IsPursuitLocked => _isPursuitLockActive && !RefugeDoorNames.Contains(name);

        /// <summary>
        /// 敵に追われている間の制限を始める。逃げ込み先以外の扉を閉じ、すべての扉の戸口を敵の経路からふさぐ。
        /// 閉じる扉は <see cref="IsPursuitLocked"/> で開けられなくなる。
        /// </summary>
        public static void BeginPursuitLock(IEnumerable<string> refugeDoorNames)
        {
            RefugeDoorNames.Clear();
            RefugeDoorNames.UnionWith(refugeDoorNames);
            _isPursuitLockActive = true;
            Doors.RemoveAll(d => d == null);
            foreach (var door in Doors)
            {
                if (!RefugeDoorNames.Contains(door.name))
                    door.Close();
                door.SetBlocksEnemies(true);
            }
        }

        /// <summary>敵に追われている間の制限をやめる。扉の戸口を敵に開放する。</summary>
        public static void EndPursuitLock()
        {
            _isPursuitLockActive = false;
            RefugeDoorNames.Clear();
            Doors.RemoveAll(d => d == null);
            foreach (var door in Doors)
                door.SetBlocksEnemies(false);
        }

        // ドメインの再読み込みを切っていても、次の再生へ制限を持ち越さない
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RefugeDoorNames.Clear();
            _isPursuitLockActive = false;
        }

        /// <summary>名前で指した扉を閉じる。見つからなければ警告するだけで何もしない。</summary>
        public static void CloseByName(string doorName)
        {
            var found = Find(doorName, CloseCommand);
            if (found != null)
                found.Close();
        }

        /// <summary>名前(またはパス)で指した扉を、解錠と開く音つきで開ける。見つからなければ警告するだけ。</summary>
        public static void OpenByName(string door)
        {
            var found = Find(door, OpenCommand);
            if (found == null || found.IsOpen)
                return;
            found.Open();
            var at = found.transform.position;
            GameSounds.PlayAt(s => s.DoorUnlock, at, found);
            GameSounds.PlayAt(s => s.DoorOpen, at, found);
        }

        // 名前で扉を探す。「/」を含めば階層のパス(DoorInteractor.PathOf)で探す。
        private static SwingDoor Find(string door, string command)
        {
            Doors.RemoveAll(d => d == null); // 破棄済みの扉(OnDestroy が呼ばれなかった場合)を除く
            var byPath = door != null && door.Contains('/');
            var found = Doors.Find(d =>
                byPath ? DoorInteractor.PathOf(d.transform) == door : d.name == door
            );
            if (found == null)
                Debug.LogWarning(
                    $"[SwingDoor] {command} の扉 '{door}' が見つかりません。扉の GameObject 名(またはパス)を確認してください。"
                );
            return found;
        }

        private void Awake()
        {
            Doors.Add(this);
            if (_leaf == null)
                _leaf = FindLeaf(transform);
            if (_leaf == null)
            {
                Debug.LogWarning(
                    $"[SwingDoor] {name}: 扉板 \"{DefaultLeafName}\" が見つかりません。"
                        + "扉板が結合された glb になっていないか確認してください。",
                    this
                );
                enabled = false;
                return;
            }

            _closedPos = transform.InverseTransformPoint(_leaf.position);
            _closedRot = Quaternion.Inverse(transform.rotation) * _leaf.rotation;
            _hinge = FindHinge(transform, _leaf, _hingeAtPositiveX, _openTowardPositiveZ);
            if (TryGetLeafBounds(transform, _leaf, out var min, out var max))
            {
                _doorwayCenter = (min + max) * 0.5f;
                _doorwaySize = max - min;
            }

            // Y 軸まわりの正の回転は +X を -Z へ向ける。蝶番から見た扉板の向き(±X)を、開く側(±Z)へ回す。
            float sign = (_hingeAtPositiveX ? -1f : 1f) * (_openTowardPositiveZ ? -1f : 1f);
            _signedAngle = sign * _openAngle;
            _ready = true;
            // 閉じて止まっている間は Update を回さない(開け閉めの指示で動かし始める)
            enabled = false;
        }

        private void OnDestroy() => Doors.Remove(this);

        /// <summary>子孫から扉板を名前で探す(glb のノード名がそのまま子になる)。</summary>
        public static Transform FindLeaf(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root && t.name == DefaultLeafName)
                    return t;
            return null;
        }

        /// <summary>
        /// 扉ルートから見た蝶番の位置。扉板の外形の、蝶番側(±X)・開く側(±Z)の角にする
        /// (開いた扉板が枠や袖壁へめり込まない)。レンダラーが無ければ扉板の原点。
        /// </summary>
        private static Vector3 FindHinge(
            Transform root,
            Transform leaf,
            bool positiveX,
            bool positiveZ
        )
        {
            if (!TryGetLeafBounds(root, leaf, out var min, out var max))
                return root.InverseTransformPoint(leaf.position);
            return new Vector3(positiveX ? max.x : min.x, 0f, positiveZ ? max.z : min.z);
        }

        /// <summary>扉ルートから見た、扉板の外形(最小・最大の角)。レンダラーが無ければ false。</summary>
        private static bool TryGetLeafBounds(
            Transform root,
            Transform leaf,
            out Vector3 min,
            out Vector3 max
        )
        {
            min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            var renderers = leaf.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return false;

            foreach (var r in renderers)
            {
                var b = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z
                    );
                    var p = root.InverseTransformPoint(r.transform.TransformPoint(corner));
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
            }
            return true;
        }

        // 戸口の経路を敵からふさぐ(人は通れる)。障害物は初めて必要になったときに作る。
        private void SetBlocksEnemies(bool block)
        {
            if (!_ready)
                return;
            if (_enemyBlock == null)
            {
                if (!block)
                    return;
                var blockObject = new GameObject("EnemyBlock");
                blockObject.transform.SetParent(transform, false);
                _enemyBlock = blockObject.AddComponent<NavMeshObstacle>();
                _enemyBlock.shape = NavMeshObstacleShape.Box;
                _enemyBlock.carving = true;
                _enemyBlock.center = _doorwayCenter;
                _enemyBlock.size = new Vector3(
                    _doorwaySize.x,
                    _doorwaySize.y,
                    Mathf.Max(_doorwaySize.z, MinBlockThickness)
                );
            }
            _enemyBlock.enabled = block;
        }

        /// <summary>開いていれば閉じ、閉じていれば開ける。</summary>
        public void Toggle() => SetOpen(!IsOpen);

        /// <summary>開ける。</summary>
        public void Open() => SetOpen(true);

        /// <summary>閉じる。</summary>
        public void Close() => SetOpen(false);

        /// <summary>開ける/閉じる指示を出す。扉板は <see cref="Step"/> で少しずつ動く。扉板が見つからない扉では何もしない。</summary>
        public void SetOpen(bool open)
        {
            if (!_ready)
                return;
            IsOpen = open;
            enabled = true;
        }

        /// <summary>開閉の途中経過を進める。テストから任意の dt で回せるよう分けてある。</summary>
        public void Step(float deltaTime)
        {
            if (!_ready)
                return;
            float target = IsOpen ? 1f : 0f;
            if (Mathf.Approximately(_progress, target))
            {
                // 止まったら Update を止める
                enabled = false;
                return;
            }

            _progress = Mathf.MoveTowards(_progress, target, deltaTime / _duration);
            // 端で滑らかに止まるよう smoothstep(Animator を足さずに済ませる)。
            float eased = _progress * _progress * (3f - 2f * _progress);
            var turn = Quaternion.AngleAxis(_signedAngle * eased, Vector3.up);
            _leaf.SetPositionAndRotation(
                transform.TransformPoint(_hinge + turn * (_closedPos - _hinge)),
                transform.rotation * turn * _closedRot
            );
        }

        private void Update() => Step(Time.deltaTime);
    }
}
