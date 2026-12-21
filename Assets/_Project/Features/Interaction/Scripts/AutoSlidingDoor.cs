using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 玄関の自動ドア。プレイヤーが近づくと左右の扉板が横へ滑って開き、離れると閉まる。
    /// 扉板はモデルの直下の部品(枠・ガラス)に分かれているので、名前の先頭で左右に振り分けてまとめて動かす。
    /// 当たりは部品に付いたものが一緒に動く。
    /// </summary>
    public sealed class AutoSlidingDoor : MonoBehaviour
    {
        [Tooltip("左(ローカル -X)へ開く扉板の部品名の先頭。")]
        [SerializeField]
        private string[] _leftPrefixes = { "Door_Front_B" };

        [Tooltip("右(ローカル +X)へ開く扉板の部品名の先頭。")]
        [SerializeField]
        private string[] _rightPrefixes = { "Door_Front_A" };

        [Tooltip("開き切るまでに動く距離(モデルのローカル単位)。")]
        [SerializeField]
        private float _slideDistance = 1.04f;

        [Tooltip("扉板が動く速さ(モデルのローカル単位/秒)。")]
        [SerializeField]
        private float _speed = 1.5f;

        [Tooltip("扉板の中心から水平にこの距離まで近づくと開く(ワールド単位)。")]
        [SerializeField]
        private float _openRadius = 6f;

        [Tooltip("扉板の中心との高さの差がこれを超えたら開かない(上下の階で開かないように)。")]
        [SerializeField]
        private float _heightRange = 6f;

        private readonly List<(Transform part, Vector3 closed, float direction)> _leaves = new();
        private Vector3 _center;
        private float _opened;
        private bool _collected;

        private void Awake() => Collect();

        private void Update()
        {
            var player = PlayerRegistry.Current;
            if (player != null)
                Tick(player.transform.position, Time.deltaTime);
        }

        /// <summary>プレイヤーの位置に応じて、扉板を <paramref name="deltaTime"/> 秒ぶん動かす。</summary>
        public void Tick(Vector3 playerPosition, float deltaTime)
        {
            Collect();
            if (_leaves.Count == 0)
                return;

            var offset = playerPosition - _center;
            var near =
                Mathf.Abs(offset.y) <= _heightRange
                && new Vector2(offset.x, offset.z).sqrMagnitude <= _openRadius * _openRadius;
            var opened = Mathf.MoveTowards(_opened, near ? _slideDistance : 0f, _speed * deltaTime);
            if (Mathf.Approximately(opened, _opened))
                return;

            _opened = opened;
            foreach (var (part, closed, direction) in _leaves)
                part.localPosition = closed + Vector3.right * (direction * _opened);
        }

        // 閉じた位置を覚える。開いた状態で呼ぶと位置がずれるので、部品を集めるのは一度だけ(見つからなくても探し直さない)。
        private void Collect()
        {
            if (_collected)
                return;
            _collected = true;

            foreach (Transform part in transform)
            {
                if (_leftPrefixes.Any(part.name.StartsWith))
                    _leaves.Add((part, part.localPosition, -1f));
                else if (_rightPrefixes.Any(part.name.StartsWith))
                    _leaves.Add((part, part.localPosition, 1f));
            }

            if (_leaves.Count == 0)
            {
                Debug.LogWarning($"[AutoSlidingDoor] '{name}': 扉板の部品がありません。", this);
                return;
            }

            // 部品の原点の平均。扉の中央になるので、どちら側から来ても同じ距離で開く。
            _center =
                _leaves.Aggregate(Vector3.zero, (sum, l) => sum + l.part.position) / _leaves.Count;
        }
    }
}
