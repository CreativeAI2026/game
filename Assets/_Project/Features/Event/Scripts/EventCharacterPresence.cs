using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベントの前後だけ人物をその場に立たせる。進行度が <c>_fromProgress</c> に達したら(フラグの指定があれば、その値のときだけ)出し、
    /// <c>_hideOnEvents</c> のどれかが始まったら消す(そのイベントを終えた後も出さない)。
    /// 会話の途中で動かしたいとき(戦闘の前後など)は、イベントの command で、このオブジェクトの名前を指して
    /// 消す・出す(character.hide / character.show)・目印へ移す(character.moveTo)。
    /// 消したままイベントが終わったら、元の表示に戻る。
    /// イベントが終わったあとに邪魔にならない場所へ移したいときは、移る先(<c>_movedPoint</c>)と進行度を設定する。
    /// 自分ごと無効にすると出し直せないので、このコンポーネントは常に有効なオブジェクトに付け、子のモデルを出し入れする。
    /// 状態は進行度から決めるので、セーブから再開しても同じ見た目になる。
    /// </summary>
    public sealed class EventCharacterPresence : MonoBehaviour
    {
        /// <summary>人物を消す、イベントの command 名。arg はこのオブジェクトの名前。</summary>
        public const string HideCommand = "character.hide";

        /// <summary>人物を出す、イベントの command 名。arg はこのオブジェクトの名前。</summary>
        public const string ShowCommand = "character.show";

        /// <summary>
        /// 人物を <see cref="SpawnPoint"/> の位置・向きへ移す、イベントの command 名。
        /// arg は「このオブジェクトの名前」「<see cref="MoveToSeparator"/>」「SpawnPoint の ID」を続けたもの。
        /// </summary>
        public const string MoveToCommand = "character.moveTo";

        /// <summary><see cref="MoveToCommand"/> の arg で、人物の名前と SpawnPoint の ID を分ける文字。</summary>
        public const char MoveToSeparator = ':';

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

        // character.hide で消している間、消したイベントの ID。消していなければ null。
        private string _hiddenByEventId;

        private Vector3 _basePosition; // 移る前の位置
        private Quaternion _baseRotation; // 移る前の向き
        private bool _isMoved; // いま移った先に居る

        // モデルの頭の高さ(このオブジェクトの位置から)。初めて測ったときに覚える。まだ測っていなければ負。
        private float _headHeight = -1f;

        /// <summary>人物の名前。同じ人物が同時に 2 人出ていないかを調べるのに使う。</summary>
        public string CharacterId => _characterId;

        /// <summary>
        /// 人物の頭の上の位置(マップピンを出す所)。モデルが出ていない間は false。
        /// 高さはモデルの見た目の大きさから測り、人物が動けばそれに付いてくる。
        /// </summary>
        public bool TryGetHeadPosition(out Vector3 head)
        {
            head = transform.position;
            if (_model == null || !_model.activeSelf)
                return false;
            if (_headHeight < 0f)
                _headHeight = MeasureHeadHeight();
            head += Vector3.up * _headHeight;
            return true;
        }

        private float MeasureHeadHeight()
        {
            var renderers = _model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return 0f;
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return Mathf.Max(0f, bounds.max.y - transform.position.y);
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
                _model.SetActive(false);
        }

        private void OnDestroy() => Registered.Remove(this);

        /// <summary>名前で指した人物を消す。見つからなければ警告するだけ。</summary>
        public static void HideByName(string characterName)
        {
            var found = Find(characterName);
            if (found != null)
                found.Hide();
        }

        /// <summary>名前で指した人物を出す(進行度の条件を満たしているときだけ)。見つからなければ警告するだけ。</summary>
        public static void ShowByName(string characterName)
        {
            var found = Find(characterName);
            if (found != null)
                found.Show();
        }

        /// <summary>
        /// <see cref="MoveToCommand"/> の arg(「名前:SpawnPoint の ID」)で指した人物を、その目印へ移す。
        /// 人物か目印が見つからなければ警告するだけで、動かさない。
        /// </summary>
        public static void MoveToByArg(string arg)
        {
            var parts = arg.Split(MoveToSeparator);
            if (parts.Length != 2)
            {
                Debug.LogWarning(
                    $"[EventCharacterPresence] {MoveToCommand} の arg は '名前{MoveToSeparator}SpawnPoint の ID' で書いてください(arg='{arg}')。"
                );
                return;
            }

            var found = Find(parts[0]);
            if (found == null)
                return;
            var point = SpawnPoint.Find(parts[1]);
            if (point == null)
            {
                Debug.LogWarning(
                    $"[EventCharacterPresence] SpawnPoint '{parts[1]}' が見つからないため、'{parts[0]}' を動かしません。"
                );
                return;
            }
            found.transform.SetPositionAndRotation(
                point.transform.position,
                point.transform.rotation
            );
        }

        private static EventCharacterPresence Find(string characterName)
        {
            Registered.RemoveAll(c => c == null);
            var found = Registered.Find(c => c.name == characterName);
            if (found == null)
                Debug.LogWarning(
                    $"[EventCharacterPresence] 人物 '{characterName}' が見つかりません。オブジェクトの名前を確認してください。"
                );
            return found;
        }

        private void Hide()
        {
            _hiddenByEventId = EventPlayer.PlayingEventId;
            Refresh();
        }

        private void Show()
        {
            _hiddenByEventId = null;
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

            var visible =
                _hiddenByEventId == null && IsVisibleAt(progress, EventPlayer.PlayingEventId);
            if (_model.activeSelf == visible)
                return;
            _model.SetActive(visible);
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
            if (shouldBeMoved)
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
            if (progress == null || progress.Progress < _fromProgress)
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
