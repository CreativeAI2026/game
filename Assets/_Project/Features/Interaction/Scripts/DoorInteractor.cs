using System.Collections;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 扉に近づくと「扉を開ける」を出し、キーで開閉する。近接判定とプロンプトは <see cref="ProximityInteractor"/> が受け持つ。
    /// 解錠イベント(<see cref="_unlockEvent"/>)を設定した扉だけは鍵扉になり、そのイベントを見終えて進行度が進むまで開かない。
    /// 発火できる間は、キーで開閉の代わりにそのイベントを再生する。途中でやめたり間違えたりして打ち切られたら、進行度が進まないので何度でも調べられる。
    /// 解錠イベントがまだ起こせない間は、調べるだけのイベント(<see cref="_lockedEvent"/>)があればそれを再生する。
    /// ブロックイベント(<see cref="_blockEvent"/>)は鍵とは別に、閉まっている扉を開けようとしたとき、条件を満たす間だけ扉を開けずに再生する(例: 合成してからでないと出られない)。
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

        [Tooltip(
            "解錠イベントがまだ起こせない間に調べたときのイベント(events.json で activation が interact・repeat が always)。空なら何も起きない。"
        )]
        [SerializeField]
        private EventDefinition _lockedEvent;

        [Tooltip(
            "閉まっている扉を開けようとしたとき、条件を満たす間は扉を開けずに再生するイベント(events.json で activation が interact・repeat が always)。空なら何も起きない。"
        )]
        [SerializeField]
        private EventDefinition _blockEvent;

        private readonly EventPlayer _player = new();

        /// <summary>鍵がかかっているか。解錠イベントがあり、進行度がそのイベントの終わり(nextProgress)に届くまでは true。</summary>
        public bool IsLocked
        {
            get
            {
                if (_unlockEvent == null)
                    return false;
                var progress = SessionState.Current?.Progress;
                return progress == null || progress.Progress < _unlockEvent.NextProgress;
            }
        }

        /// <summary>
        /// 鍵がかかっている間に、いま調べて再生するイベント。解錠イベントが起こせればそれ、
        /// まだなら調べるだけのイベント、どちらも起こせなければ null。
        /// 鍵がかかっていなければ、閉まっていて条件を満たすときだけブロックイベント、それ以外は null。
        /// </summary>
        public EventDefinition ActiveEvent
        {
            get
            {
                if (!IsLocked)
                    return IsBlocked ? _blockEvent : null;
                if (EventAvailability.IsMet(_unlockEvent))
                    return _unlockEvent;
                return EventAvailability.IsMet(_lockedEvent) ? _lockedEvent : null;
            }
        }

        // 開いている扉は閉められるようにし、閉まっていて条件を満たす間だけ開けさせない。
        private bool IsBlocked =>
            (_door == null || !_door.IsOpen) && EventAvailability.IsMet(_blockEvent);

        // 敵に追われている間の、逃げ込み先以外の扉は、プロンプトも出さず操作も受け付けない
        protected override bool HasTarget => _door != null && !_door.IsPursuitLocked;

        // 鍵がかかっていても、プロンプトは普通の扉と同じ(開けようとして調べるイベントが始まる)。
        protected override string ActionLabel => _door.IsOpen ? _closeLabel : _openLabel;

        private void Awake()
        {
            if (_door == null)
                TryGetComponent(out _door);
        }

        private void OnValidate()
        {
            WarnIfNotRepeatableInteract(_lockedEvent);
            WarnIfNotRepeatableInteract(_blockEvent);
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

        private void WarnIfNotRepeatableInteract(EventDefinition ev)
        {
            if (
                ev != null
                && (ev.Activation != EventActivation.Interact || ev.Repeat != EventRepeat.Always)
            )
                Debug.LogWarning(
                    $"[DoorInteractor] '{name}': イベント '{ev.Id}' は activation が interact・repeat が always ではありません。何度も調べられません。",
                    this
                );
        }

        protected override void Perform()
        {
            var active = ActiveEvent;
            if (active == null && !IsLocked)
            {
                _door.Toggle();
                if (_door.IsOpen)
                    GameSounds.PlayAt(s => s.DoorOpen, transform.position, this);
                return;
            }
            if (active != null && active == _unlockEvent)
            {
                StartCoroutine(PlayThenOpen(active));
                return;
            }
            // 開けられない間(鍵がかかっている・ブロック中)は、開かないことを音で知らせる。
            // 調べるだけのイベントやブロックイベントがあれば続けて再生する。
            GameSounds.PlayAt(s => s.DoorLocked, transform.position, this);
            if (active != null)
                StartCoroutine(PlayThenOpen(active));
        }

        // イベントを最後まで見て鍵が開いたら、続けて扉を開ける(会話では「扉が開きます」と言っているので)。
        // 途中でやめた・間違えて終わったときは進行度が進まず鍵がかかったままなので、開けない。
        // ブロックイベントは、見終えても開けない(条件を外れてから、改めて開ける)。
        private IEnumerator PlayThenOpen(EventDefinition ev)
        {
            yield return _player.Play(ev);
            if (ev == _blockEvent || IsLocked || _door.IsOpen)
                yield break;
            GameSounds.PlayAt(s => s.DoorUnlock, transform.position, this);
            _door.Open();
            GameSounds.PlayAt(s => s.DoorOpen, transform.position, this);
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
