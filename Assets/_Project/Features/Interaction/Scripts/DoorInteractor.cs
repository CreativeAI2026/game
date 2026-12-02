using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 扉に近づくと「扉を開ける」を出し、キーで開閉する。近接判定とプロンプトは <see cref="ProximityInteractor"/> が受け持つ。
    /// 解錠イベント(<see cref="_unlockEvent"/>)を設定した扉だけは鍵扉になり、そのイベントを見終えて進行度が進むまで開かない。
    /// 発火できる間は、キーで開閉の代わりにそのイベントを再生する。途中でやめたり間違えたりして打ち切られたら、進行度が進まないので何度でも調べられる。
    /// 設定しない扉は従来どおり。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DoorInteractor : ProximityInteractor
    {
        [Tooltip("開閉する扉。未設定なら同じ GameObject から探す。")]
        [SerializeField]
        private SwingDoor _door;

        [Tooltip("閉じているときに出す文言。")]
        [SerializeField]
        private string _openLabel = "扉を開ける";

        [Tooltip("開いているときに出す文言。")]
        [SerializeField]
        private string _closeLabel = "扉を閉じる";

        [Tooltip(
            "この扉の鍵を開けるイベント(events.json で activation が interact の、進行度を進める通常のイベント)。空なら鍵のない普通の扉。"
        )]
        [SerializeField]
        private EventDefinition _unlockEvent;

        [Tooltip("鍵がかかっていて、まだイベントを起こせないときに出す文言。")]
        [SerializeField]
        private string _lockedLabel = "鍵がかかっている";

        [Tooltip("鍵がかかっていて、イベントを起こせるときに出す文言。")]
        [SerializeField]
        private string _unlockLabel = "調べる";

        private readonly EventPlayer _player = new();

        /// <summary>鍵がかかっているか。解錠イベントがあり、進行度がそのイベントの終わり(nextProgress)に届くまでは true。</summary>
        public bool IsLocked
        {
            get
            {
                if (_unlockEvent == null)
                    return false;
                var progress = ProgressManager.Instance;
                return progress == null || progress.Progress < _unlockEvent.NextProgress;
            }
        }

        protected override bool HasTarget => _door != null;

        protected override string ActionLabel =>
            !IsLocked ? (_door.IsOpen ? _closeLabel : _openLabel)
            : EventAvailability.IsMet(_unlockEvent) ? _unlockLabel
            : _lockedLabel;

        private void Awake()
        {
            if (_door == null)
                TryGetComponent(out _door);
        }

        private void OnValidate()
        {
            if (_unlockEvent == null)
                return;
            if (_unlockEvent.Activation != EventActivation.Interact)
                Debug.LogWarning(
                    $"[DoorInteractor] '{name}': イベント '{_unlockEvent.Id}' は activation が interact ではありません。events.json に書いてください。",
                    this
                );
            if (!_unlockEvent.AdvancesProgress || _unlockEvent.Repeat != EventRepeat.Progress)
                Debug.LogWarning(
                    $"[DoorInteractor] '{name}': イベント '{_unlockEvent.Id}' は進行度を進める通常のイベント(repeat なし・nextProgress あり)ではありません。扉が開かないままになります。",
                    this
                );
        }

        protected override void Perform()
        {
            if (!IsLocked)
                _door.Toggle();
            else if (EventAvailability.IsMet(_unlockEvent))
                StartCoroutine(_player.Play(_unlockEvent));
        }

        protected override void OnDisable()
        {
            // 再生中のまま消える(セーブ再開でシーンを読み直す等)と、続きを流さず進行度も進めずに打ち切る。
            StopAllCoroutines();
            _player.Abort();
            base.OnDisable();
        }
    }
}
