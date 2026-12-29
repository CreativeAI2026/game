using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// エレベータ。止まる階ごとに乗り場(<see cref="ElevatorStop"/>)を作り、乗り場で選んだ階へ暗転を挟んでプレイヤーを移す。
    /// エレベータのモデルの根元に付ける。扉はモデルの +Z 側にある前提で、位置はすべてモデルのローカル座標で持つ。
    /// 階の選択と暗転は会話UI(<see cref="IDialogueView"/>)に任せ、その間は会話と同じく操作を止める。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Elevator : MonoBehaviour
    {
        /// <summary>エレベータが止まる階。</summary>
        [Serializable]
        public struct Floor
        {
            [Tooltip("選択肢に出す階の名前。")]
            [SerializeField]
            private string _label;

            [Tooltip("モデルの原点から見た床の高さ(m)。")]
            [SerializeField]
            private float _height;

            public Floor(string label, float height)
            {
                _label = label;
                _height = height;
            }

            /// <summary>選択肢に出す階の名前。</summary>
            public string Label => _label;

            /// <summary>モデルの原点から見た床の高さ(m)。</summary>
            public float Height => _height;
        }

        // 選ばずに閉じる選択肢の値
        private const string CancelValue = "cancel";

        private const string Question = "何階へ行きますか？";
        private const string FadeSeconds = "0.4";

        [Tooltip("止まる階。下の階から順に並べる。")]
        [SerializeField]
        private Floor[] _floors = Array.Empty<Floor>();

        [Tooltip("プロンプトを出す範囲の中心(床の高さからの位置)。")]
        [SerializeField]
        private Vector3 _zoneCenter = new(0f, 1.5f, 6.4f);

        [Tooltip("プロンプトを出す範囲の大きさ。")]
        [SerializeField]
        private Vector3 _zoneSize = new(5f, 3f, 4.2f);

        [Tooltip("着いたときに立つ位置(床の高さからの位置)。扉を背にして立つ。")]
        [SerializeField]
        private Vector3 _arrivalOffset = new(0f, 0.05f, 6.4f);

        // 移したあと、カメラが追いつくまで暗転したまま待つ
        private readonly WaitForSecondsRealtime _cameraSettle = new(0.3f);

        private IDialogueView _view;
        private GameModeManager _gameMode;
        private bool _riding; // 階を選んでいるか、移動している最中か

        private void Awake()
        {
            for (int i = 0; i < _floors.Length; i++)
                ElevatorStop.Create(
                    this,
                    i,
                    _zoneCenter + Vector3.up * _floors[i].Height,
                    _zoneSize
                );
        }

        private void OnDisable()
        {
            // 移動の途中で消えても(シーンの読み直し等)、暗転と操作不能を残さない
            StopAllCoroutines();
            if (!_riding)
                return;
            _view.HideImmediate();
            Finish();
        }

        /// <summary>その階の乗り場から乗り、行き先を選ばせる。</summary>
        public void Board(int floor) => StartCoroutine(Ride(floor));

        /// <summary>その階から選べる行き先。上の階を上に並べ、いまの階は出さず、最後に「やめる」を付ける。</summary>
        public IReadOnlyList<ChoiceOption> DestinationsFrom(int floor)
        {
            var options = new List<ChoiceOption>();
            for (int i = _floors.Length - 1; i >= 0; i--)
            {
                if (i != floor)
                    options.Add(
                        new ChoiceOption(_floors[i].Label, i.ToString(CultureInfo.InvariantCulture))
                    );
            }
            options.Add(new ChoiceOption("やめる", CancelValue));
            return options;
        }

        private IEnumerator Ride(int from)
        {
            _view = UIRoot.Instance != null ? UIRoot.Instance.DialogueView : null;
            _gameMode = SessionState.Current?.GameMode;
            if (_view == null || _gameMode == null)
            {
                Debug.LogWarning(
                    "[Elevator] 会話UIかプレイの状態が無いため、階を選べません。",
                    this
                );
                yield break;
            }
            // 移動の最中や会話中・戦闘中は、ここで断られる
            if (!_gameMode.TryStartDialogue())
                yield break;

            _riding = true;
            string picked = null;
            yield return _view.ShowPrompt(
                Question,
                DestinationsFrom(from),
                value => picked = value
            );
            if (int.TryParse(picked, out int to))
            {
                yield return _view.RunCommand("window.hide", null);
                yield return _view.RunCommand("background.black.fill", FadeSeconds);
                MovePlayer(to);
                yield return _cameraSettle;
                yield return _view.RunCommand("background.black.clear", FadeSeconds);
            }
            yield return _view.Close();
            Finish();
        }

        private void MovePlayer(int to)
        {
            var player = PlayerRegistry.Current;
            if (player == null)
                return;
            player.Teleport(
                transform.TransformPoint(_arrivalOffset + Vector3.up * _floors[to].Height),
                transform.rotation
            );
        }

        private void Finish()
        {
            _riding = false;
            _gameMode.EndDialogue();
        }

        // 範囲と到着位置を Scene ビューで確かめられるようにする
        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.cyan;
            foreach (var floor in _floors)
            {
                Vector3 up = Vector3.up * floor.Height;
                Gizmos.DrawWireCube(_zoneCenter + up, _zoneSize);
                Gizmos.DrawSphere(_arrivalOffset + up, 0.2f);
            }
        }
    }
}
