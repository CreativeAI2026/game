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

        /// <summary>
        /// 進行度に関係なく、いま再生中のイベントの間だけ人物を <see cref="SpawnPoint"/> に出す、イベントの command 名。
        /// arg は <see cref="MoveToCommand"/> と同じ形。イベントが終われば自動で消える。
        /// </summary>
        public const string AppearAtCommand = "character.appearAt";

        /// <summary>
        /// 進行度に関係なく、いま再生中のイベントの間だけ人物をプレイヤーの斜め横に、プレイヤーのほうを向けて出す、イベントの command 名。
        /// arg はこのオブジェクトの名前。イベントが終われば自動で消える。
        /// </summary>
        public const string AppearBesideCommand = "character.appearBeside";

        /// <summary>
        /// 止まっていた人物(置き物)から、起動して浮き上がりながら目印へ移る、イベントの command 名。
        /// arg は「出す人物の名前」「<see cref="MoveToSeparator"/>」「元の置き物の名前」「<see cref="MoveToSeparator"/>」「SpawnPoint の ID」を続けたもの。
        /// 元の置き物は消え、動きの終わりを待たずに次のステップへ進む。
        /// </summary>
        public const string RiseFromCommand = "character.riseFrom";

        /// <summary>プレイヤーの斜め横に出すときの、プレイヤーから見て右へのずれ(m)。</summary>
        public const float BesideRight = 1.8f;

        /// <summary>プレイヤーの斜め横に出すときの、プレイヤーの足元からの高さ(m)。4b で置いた浮かせ方に合わせる。</summary>
        public const float BesideHeight = 2.8f;

        /// <summary>プレイヤーの斜め横に出すときの、プレイヤーから見て前へのずれ(m)。</summary>
        public const float BesideForward = 1.5f;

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

        [Tooltip(
            "モデルが出ている間だけ有効にする当たり判定(倒れている置き物など、体に当たりたいとき)。空なら使わない"
        )]
        [SerializeField]
        private Collider _solid;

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

        // character.appear* で出している間、出したイベントの ID。出していなければ null。
        private string _appearedByEventId;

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
        public static void MoveToByArg(string arg) => MoveToByArg(arg, out _);

        private static bool MoveToByArg(string arg, out EventCharacterPresence moved)
        {
            moved = null;
            var parts = arg.Split(MoveToSeparator);
            if (parts.Length != 2)
            {
                Debug.LogWarning(
                    $"[EventCharacterPresence] {MoveToCommand} の arg は '名前{MoveToSeparator}SpawnPoint の ID' で書いてください(arg='{arg}')。"
                );
                return false;
            }

            var found = Find(parts[0]);
            if (found == null)
                return false;
            var point = SpawnPoint.Find(parts[1]);
            if (point == null)
            {
                Debug.LogWarning(
                    $"[EventCharacterPresence] SpawnPoint '{parts[1]}' が見つからないため、'{parts[0]}' を動かしません。"
                );
                return false;
            }
            found.transform.SetPositionAndRotation(
                point.transform.position,
                point.transform.rotation
            );
            moved = found;
            return true;
        }

        /// <summary>
        /// <see cref="AppearAtCommand"/> の arg(「名前:SpawnPoint の ID」)で指した人物を、その目印へ移して出す。
        /// 人物か目印が見つからなければ警告するだけで、出さない。
        /// </summary>
        public static void AppearAtByArg(string arg)
        {
            if (MoveToByArg(arg, out var found))
                found.Appear();
        }

        /// <summary>
        /// <see cref="RiseFromCommand"/> の arg で指した置き物を消し、同じ姿勢から人物を出して、目印へ起き上がらせる。
        /// 人物・置き物・目印のどれかが見つからなければ警告するだけで、何もしない。
        /// </summary>
        public static void RiseFromByArg(string arg)
        {
            var parts = arg.Split(MoveToSeparator);
            if (parts.Length != 3)
            {
                Debug.LogWarning(
                    $"[EventCharacterPresence] {RiseFromCommand} の arg は '人物{MoveToSeparator}置き物{MoveToSeparator}SpawnPoint の ID' で書いてください(arg='{arg}')。"
                );
                return;
            }

            var found = Find(parts[0]);
            var source = Find(parts[1]);
            if (found == null || source == null)
                return;
            var point = SpawnPoint.Find(parts[2]);
            if (point == null)
            {
                Debug.LogWarning(
                    $"[EventCharacterPresence] SpawnPoint '{parts[2]}' が見つからないため、'{parts[0]}' を起き上がらせません。"
                );
                return;
            }
            if (source._model == null)
                return;

            // 置き物のモデルと同じ組み立てなので、モデルの根の位置と向きに、人物の根を重ねればぴったり重なる。
            source._model.transform.GetPositionAndRotation(
                out var startPosition,
                out var startRotation
            );
            source.Hide();
            found.transform.SetPositionAndRotation(startPosition, startRotation);
            found.Appear();
            found.StartCoroutine(
                CharacterRise.Play(
                    found.transform,
                    found._model,
                    startPosition,
                    startRotation,
                    point.transform.position,
                    point.transform.rotation
                )
            );
        }

        /// <summary>名前で指した人物を、プレイヤーの斜め横へ、プレイヤーのほうを向けて出す。人物かプレイヤーが居なければ警告するだけ。</summary>
        public static void AppearBesideByName(string characterName)
        {
            var found = Find(characterName);
            if (found == null)
                return;
            var player = PlayerRegistry.Current;
            if (player == null)
            {
                Debug.LogWarning(
                    $"[EventCharacterPresence] プレイヤーが居ないため、{characterName} を斜め横に出しません。"
                );
                return;
            }
            BesidePose(
                player.transform.position,
                player.transform.rotation,
                out var position,
                out var rotation
            );
            found.transform.SetPositionAndRotation(position, rotation);
            found.Appear();
        }

        /// <summary>
        /// プレイヤーの斜め前(右へ <see cref="BesideRight"/>、前へ <see cref="BesideForward"/>、上へ <see cref="BesideHeight"/>)の位置と、
        /// そこからプレイヤーのほうを向く向き(水平のみ)を返す。
        /// </summary>
        public static void BesidePose(
            Vector3 playerPosition,
            Quaternion playerRotation,
            out Vector3 position,
            out Quaternion rotation
        )
        {
            position =
                playerPosition
                + playerRotation * (Vector3.right * BesideRight + Vector3.forward * BesideForward)
                + Vector3.up * BesideHeight;
            var toPlayer = playerPosition - position;
            toPlayer.y = 0f;
            rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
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

        private void Appear()
        {
            _hiddenByEventId = null;
            _appearedByEventId = EventPlayer.PlayingEventId;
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

            // 出したイベントが終わったら、自動で消す。
            if (_appearedByEventId != null && EventPlayer.PlayingEventId != _appearedByEventId)
                _appearedByEventId = null;

            var visible =
                _hiddenByEventId == null
                && !(_hideDuringBattle && GameModeManager.Current == GameMode.Battle)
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
