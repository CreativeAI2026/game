using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 近づくと「調べる」を出し、キーでイベントを発火する(events.json の activation が interact のイベント用)。
    /// 近接判定とプロンプトは <see cref="ProximityInteractor"/> が受け持ち、発火条件は <see cref="EventTrigger"/> と同じ
    /// <see cref="EventAvailability"/> で見る。1回きりのイベントは、見終えるとプロンプトごと出なくなる。
    /// 再生は持っている <see cref="EventPlayer"/> を自身のコルーチンとして回し、無効になったら打ち切る。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EventInteractor : ProximityInteractor
    {
        [SerializeField]
        private EventDefinition _event;

        [Tooltip("プロンプトに出す文言。")]
        [SerializeField]
        private string _label = "調べる";

        [Tooltip(
            "オンにすると、発火できる間だけマップピンを出す。何度でも調べられるイベントでは出さない。"
        )]
        [SerializeField]
        private bool _showPin = true;

        [Tooltip("ピンを出す位置(任意)。未設定ならこのオブジェクトの Collider の中心。")]
        [SerializeField]
        private Transform _pinPoint;

        [Tooltip("人に話しかけるとき、その人物(任意)。指定すると頭上にピンを出して追従する。")]
        [SerializeField]
        private EventCharacterPresence _pinCharacter;

        [Tooltip(
            "発火できる間だけ出す見た目(任意)。拾えるもののキラキラなど。拾い終えたり、まだ拾えなかったりする間は隠す。"
        )]
        [SerializeField]
        private GameObject _shownWhileAvailable;

        private readonly EventPlayer _player = new();
        private readonly EventPinHolder _pin = new();

        /// <summary>ピンが出ているか。</summary>
        public bool PinVisible => _pin.Visible;

        protected override bool HasTarget => EventAvailability.IsMet(_event);

        // 話を先へ進めるイベント(進行度を進めるもの、または1回だけのもの)。ピンとプロンプトの色の両方がこれで決まる。
        private bool AdvancesStory =>
            _event != null && (_event.AdvancesProgress || _event.Repeat == EventRepeat.Once);

        protected override bool HighlightsPrompt => AdvancesStory;

        // 進行度やフラグが変わる通知が無い条件もあるので、毎フレーム見直す(生成は出るときの1回だけ)。
        private void LateUpdate()
        {
            RefreshPin();
            RefreshVisual();
        }

        // 発火できる間だけ見た目を出す(変わったときだけ切り替える)。
        // 再生中にアイテムや武器を渡したら、会話の途中でも拾った扱いで消す。
        private void RefreshVisual()
        {
            if (_shownWhileAvailable == null)
                return;
            var shown = HasTarget && !(_player.IsPlaying && _player.HasHandedOver);
            if (_shownWhileAvailable.activeSelf != shown)
                _shownWhileAvailable.SetActive(shown);
        }

        /// <summary>
        /// ピンを出す/消す。「ピンあり」で、イベントの発火条件を満たしている間だけ、話を先へ進めるイベント
        /// (進行度を進めるもの、または進行度を進めなくても1回だけのもの)に限って出す。何度でも調べられるものには出さない。
        /// </summary>
        public void RefreshPin() =>
            _pin.Refresh(_showPin && HasTarget && AdvancesStory, this, _pinPoint, _pinCharacter);

        protected override string ActionLabel => _label;

        private void OnValidate()
        {
            if (_event != null && _event.Activation != EventActivation.Interact)
                Debug.LogWarning(
                    $"[EventInteractor] '{name}': イベント '{_event.Id}' は activation が interact ではありません。"
                        + " 入っただけで発火する EventTrigger に付け替えるか、events.json に activation を書いてください。",
                    this
                );
        }

        protected override void Perform() => StartCoroutine(_player.Play(_event));

        protected override void OnDisable()
        {
            // 再生中のまま消える(セーブ再開でシーンを読み直す等)と、続きを流さず進行度も進めずに打ち切る。
            StopAllCoroutines();
            _player.Abort();
            _pin.Hide();
            base.OnDisable();
        }
    }
}
