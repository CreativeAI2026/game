using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベントの前後だけ人物をその場に出す・消す・移す。状態は進行度などから決めるので、セーブから再開しても同じ見た目になる。
    /// 会話の途中の出し入れは <see cref="EventCharacterCommands"/> がこのオブジェクトの名前を指して行い、そのイベントが終わったら元に戻る。
    /// 自分ごと無効にすると出し直せないので、常に有効なオブジェクトに付けて子のモデルを出し入れする。
    /// </summary>
    public sealed class EventCharacterPresence : MonoBehaviour
    {
        // シーン上の人物。イベントが名前で指すために、Awake から OnDestroy の間だけ載せる。
        private static readonly List<EventCharacterPresence> Registered = new();

        [Tooltip(
            "人物の名前(例: Sumire)。同じ人物が同時に 2 人出ていないかを調べるのに使う。モデルのプレハブ名に合わせる"
        )]
        [SerializeField]
        private string _characterId = "";

        [Tooltip("出し入れするモデル(このオブジェクトの子。位置は親の原点に置き、動かすのは親)")]
        [SerializeField]
        private GameObject _model;

        [Tooltip(
            "モデルが出ている間だけ有効にする当たり判定(倒れている置き物など、体に当たりたいとき)。空なら使わない"
        )]
        [SerializeField]
        private Collider _solid;

        [Tooltip(
            "オンにすると、進行度では出さず、character.appearAt などで出したイベントの間だけ出す(決まった場所で待たず、一緒に動いている人物用)。下の進行度・フラグ・消すイベントは見ない"
        )]
        [SerializeField]
        private bool _onlyByCommand;

        [Tooltip("この進行度になったら出す(直前のイベントの nextProgress)")]
        [SerializeField, Min(0)]
        private int _fromProgress;

        [Tooltip("ルートで分かれるとき、このフラグの名前(例: hero_choice)。空なら見ない")]
        [SerializeField]
        private string _requiredFlagKey = "";

        [Tooltip("上のフラグがこの値のときだけ出す(例: same)")]
        [SerializeField]
        private string _requiredFlagValue = "";

        [Tooltip(
            "イベントのあとに移る先(SpawnPoint など)。下の進行度になったら、この位置・向きへ移る。邪魔にならない場所へ寄せるとき"
        )]
        [SerializeField]
        private Transform _movedPoint;

        [Tooltip(
            "この進行度になったら、上の場所へ移る(0 なら移らない)。セーブから再開しても同じ場所になる"
        )]
        [SerializeField, Min(0)]
        private int _movedFromProgress;

        [Tooltip("始まったら消すイベント。ルートで分かれるときは両方入れる")]
        [SerializeField]
        private EventDefinition[] _hideOnEvents = System.Array.Empty<EventDefinition>();

        [Tooltip(
            "オンにすると、上のイベントの再生中は消さず、終わって進行度が進んでから消す(イベントの中で自分で出し入れするとき)"
        )]
        [SerializeField]
        private bool _hideOnlyAfterEnd;

        [Tooltip("オンにすると、戦闘中は隠す(同行する人物が戦いの邪魔にならないように)")]
        [SerializeField]
        private bool _hideDuringBattle;

        // character.hide で消している間、消したイベントの ID。消していなければ null。
        private string _hiddenByEventId;

        // character.appearBeside / appearAt / riseFrom で出している間、出したイベントの ID。出していなければ null。
        private string _appearedByEventId;

        // 出したイベントの間は、戦闘中も隠さない(戦いを物陰から見ている人物を置くとき)。
        private bool _stayInBattle;

        private Vector3 _basePosition; // 移る前の位置
        private Quaternion _baseRotation; // 移る前の向き
        private bool _isMoved; // いま移った先に居る

        // モデルの描画物。ピンの位置を毎回測るので、初めて測ったときに覚える。
        private Renderer[] _renderers;

        /// <summary>出し入れするモデルの根(モデルが無ければ null)。</summary>
        public GameObject ModelRoot => _model;

        /// <summary>人物の名前。同じ人物が同時に 2 人出ていないかを調べるのに使う。</summary>
        public string CharacterId => _characterId;

        /// <summary>
        /// 人物の頭の上の位置(マップピンを出す所)。モデルが出ていない間は false。
        /// 見た目の大きさ(描画の範囲)の上端の真上なので、傾けて置いたモデルでも見た目の頭上に出て、人物が動けば付いてくる。
        /// </summary>
        public bool TryGetHeadPosition(out Vector3 head)
        {
            head = transform.position;
            if (_model == null || !_model.activeSelf)
                return false;
            _renderers ??= _model.GetComponentsInChildren<Renderer>();
            if (_renderers.Length == 0)
                return true;

            var bounds = _renderers[0].bounds;
            for (var i = 1; i < _renderers.Length; i++)
                bounds.Encapsulate(_renderers[i].bounds);
            head = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            return true;
        }

        // 話しかける判定や character.moveTo はこのオブジェクトの位置を使うので、モデルを親からずらすと見た目と判定が離れる。
        private void OnValidate()
        {
            if (_model != null && _model.transform.localPosition.sqrMagnitude > 0.0001f)
                Debug.LogWarning(
                    $"[EventCharacterPresence] '{name}': モデルが親の原点からずれています。"
                        + "位置を変えるときは、モデルではなくこのオブジェクトを動かしてください"
                        + "(話しかける判定と character.moveTo が、見た目と離れます)。",
                    this
                );
        }

        private void Awake()
        {
            Registered.Add(this);
            transform.GetPositionAndRotation(out _basePosition, out _baseRotation);
            // 最初の Update まで一瞬見えないように、読み込んだ時点で隠しておく。
            if (_model != null)
                SetModelActive(false);
        }

        private void OnDestroy() => Registered.Remove(this);

        // モデルの出し入れと、体の当たり判定の有効・無効を揃える。
        private void SetModelActive(bool active)
        {
            _model.SetActive(active);
            if (_solid != null)
                _solid.enabled = active;
        }

        /// <summary>
        /// <paramref name="characterIds"/> のどれかの人物が、<paramref name="position"/> から <paramref name="radius"/> 以内に出ているか。
        /// 話し相手がその場にいるか(独り言でないか)を見るのに使う。
        /// </summary>
        public static bool AnyShownNear(
            IReadOnlyList<string> characterIds,
            Vector3 position,
            float radius
        )
        {
            foreach (var c in Registered)
            {
                if (
                    c == null
                    || c._model == null
                    || !c._model.activeInHierarchy
                    || !characterIds.Contains(c._characterId)
                )
                    continue;
                if ((c.transform.position - position).sqrMagnitude <= radius * radius)
                    return true;
            }
            return false;
        }

        /// <summary>名前で指した人物を探す。見つからなければ警告して null。</summary>
        internal static EventCharacterPresence Find(string characterName)
        {
            Registered.RemoveAll(c => c == null);
            var found = Registered.Find(c => c.name == characterName);
            if (found == null)
                Debug.LogWarning(
                    $"[EventCharacterPresence] 人物 '{characterName}' が見つかりません。オブジェクトの名前を確認してください。"
                );
            return found;
        }

        /// <summary>いま再生中のイベントの間だけ消す。</summary>
        internal void Hide()
        {
            _hiddenByEventId = EventPlayer.PlayingEventId;
            Refresh();
        }

        /// <summary>command で消していたのを取り消す(進行度の条件を満たしていれば出る)。</summary>
        internal void Show()
        {
            _hiddenByEventId = null;
            Refresh();
        }

        /// <summary>
        /// 進行度に関係なく、いま再生中のイベントの間だけ出す。<paramref name="stayInBattle"/> が true なら、戦闘中も隠さない。
        /// </summary>
        internal void Appear(bool stayInBattle = false)
        {
            _hiddenByEventId = null;
            _appearedByEventId = EventPlayer.PlayingEventId;
            _stayInBattle = stayInBattle;
            Refresh();
        }

        // イベントの開始は通知されないので、毎フレーム見比べる。
        private void Update() => Refresh();

        private void Refresh()
        {
            if (_model == null)
                return;
            var progress = SessionState.Current?.Progress;
            ApplyRelocation(progress);
            // 消したイベントが終わったら、出し忘れても元の表示に戻す。
            if (_hiddenByEventId != null && EventPlayer.PlayingEventId != _hiddenByEventId)
                _hiddenByEventId = null;

            // 出したイベントが終わったら、自動で消し、イベントで動かした位置も元の場所へ戻す。
            if (_appearedByEventId != null && EventPlayer.PlayingEventId != _appearedByEventId)
            {
                _appearedByEventId = null;
                _stayInBattle = false;
                ReturnHome();
            }

            var visible =
                _hiddenByEventId == null
                && !(
                    _hideDuringBattle
                    && !_stayInBattle
                    && GameModeManager.Current == GameMode.Battle
                )
                && (
                    _appearedByEventId != null || IsVisibleAt(progress, EventPlayer.PlayingEventId)
                );
            if (_model.activeSelf == visible)
                return;
            SetModelActive(visible);
            if (visible)
                WarnIfDuplicated();
        }

        // 同じ人物がすでに出ているのに、もう 1 人出そうとしていたら警告する(進行度とフラグの条件の見直しが要る)。
        private void WarnIfDuplicated()
        {
            if (string.IsNullOrEmpty(_characterId))
                return;
            foreach (var other in Registered)
            {
                if (
                    other == this
                    || other == null
                    || other._model == null
                    || !other._model.activeSelf
                    || other._characterId != _characterId
                )
                    continue;
                Debug.LogWarning(
                    $"[EventCharacterPresence] 同じ人物 \"{_characterId}\" が 2 人同時に表示されています: {other.name} と {name}。"
                        + "進行度・フラグ・消すイベントの条件を見直してください。",
                    this
                );
            }
        }

        // 進行度が設定に達したら移る先へ、戻ったら元の場所へ(コマンドで先に移していても、再開しても同じ場所になる)。
        private void ApplyRelocation(ProgressManager progress)
        {
            var shouldBeMoved =
                _movedPoint != null
                && _movedFromProgress > 0
                && progress != null
                && progress.Progress >= _movedFromProgress;
            if (shouldBeMoved == _isMoved)
                return;

            _isMoved = shouldBeMoved;
            ReturnHome();
        }

        // いまの進行度での居場所(移った先か、元の場所)へ置く。
        private void ReturnHome()
        {
            if (_isMoved)
                transform.SetPositionAndRotation(_movedPoint.position, _movedPoint.rotation);
            else
                transform.SetPositionAndRotation(_basePosition, _baseRotation);
        }

        /// <summary>
        /// 指した進行度・フラグで、イベント <paramref name="playingEventId"/> を再生中(無ければ null)のとき、
        /// 進行度の条件でこの人物が出るか(command で消している間は考えない)。同時に 2 人出ないかのテストでも使う。
        /// </summary>
        public bool IsVisibleAt(ProgressManager progress, string playingEventId)
        {
            if (_onlyByCommand || progress == null || progress.Progress < _fromProgress)
                return false;
            if (
                !string.IsNullOrEmpty(_requiredFlagKey)
                && progress.GetFlag(_requiredFlagKey) != _requiredFlagValue
            )
                return false;

            foreach (var ev in _hideOnEvents)
            {
                if (ev == null)
                    continue;
                var playing = playingEventId == ev.Id;
                if ((playing && !_hideOnlyAfterEnd) || progress.Progress >= ev.NextProgress)
                    return false;
            }
            return true;
        }
    }
}
