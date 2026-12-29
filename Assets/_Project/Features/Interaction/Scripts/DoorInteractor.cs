using System.Collections;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 扉に近づくと「扉を開ける」を出し、キーで開閉する。近接判定とプロンプトは <see cref="ProximityInteractor"/> が受け持つ。
    /// イベントはイベントシーンの <see cref="DoorEvents"/> に置き、この扉の階層のパスで結び付ける(扉は図から作り直されるので扉には持たない)。
    /// 解錠イベント(<see cref="DoorEvents.UnlockEvent"/>)を設定した扉だけは鍵扉になり、そのイベントを見終えて進行度が進むまで開かない。
    /// 発火できる間は、キーで開閉の代わりにそのイベントを再生する。途中でやめたり間違えたりして打ち切られたら、進行度が進まないので何度でも調べられる。
    /// 解錠イベントがまだ起こせない間は、調べるだけのイベント(<see cref="DoorEvents.LockedEvent"/>)があればそれを再生する。
    /// ブロックイベント(<see cref="DoorEvents.BlockEvent"/>)は鍵とは別に、閉まっている扉を開けようとしたとき、条件を満たす間だけ扉を開けずに再生する(例: 合成してからでないと出られない)。
    /// イベントの無い扉は、そのまま開け閉めする。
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

        private readonly EventPlayer _player = new();
        private string _path;

        /// <summary>この扉の、シーンの中の階層のパス(例: Map/Lab/2F/Doors/Door_R_48_66)。<see cref="DoorEvents"/> はこれで扉を指す。</summary>
        public string Path => _path ??= PathOf(transform);

        private DoorEvents Events => DoorEvents.Find(Path);
        private EventDefinition UnlockEvent => Events is { } e ? e.UnlockEvent : null;
        private EventDefinition LockedEvent => Events is { } e ? e.LockedEvent : null;
        private EventDefinition BlockEvent => Events is { } e ? e.BlockEvent : null;

        /// <summary>シーンのルートからその Transform までの名前を「/」でつないだパス。</summary>
        public static string PathOf(Transform t)
        {
            var path = t.name;
            for (var p = t.parent; p != null; p = p.parent)
                path = p.name + "/" + path;
            return path;
        }

        /// <summary>鍵がかかっているか。解錠イベントがあり、進行度がそのイベントの終わり(nextProgress)に届くまでは true。</summary>
        public bool IsLocked
        {
            get
            {
                var unlock = UnlockEvent;
                if (unlock == null)
                    return false;
                var progress = SessionState.Current?.Progress;
                return progress == null || progress.Progress < unlock.NextProgress;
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
                    return IsBlocked ? BlockEvent : null;
                if (EventAvailability.IsMet(UnlockEvent))
                    return UnlockEvent;
                return EventAvailability.IsMet(LockedEvent) ? LockedEvent : null;
            }
        }

        // 開いている扉は閉められるようにし、閉まっていて条件を満たす間だけ開けさせない。
        private bool IsBlocked =>
            (_door == null || !_door.IsOpen) && EventAvailability.IsMet(BlockEvent);

        // 敵に追われている間の、逃げ込み先以外の扉は、プロンプトも出さず操作も受け付けない
        protected override bool HasTarget => _door != null && !_door.IsPursuitLocked;

        // 鍵がかかっていても、プロンプトは普通の扉と同じ(開けようとして調べるイベントが始まる)。
        protected override string ActionLabel => _door.IsOpen ? _closeLabel : _openLabel;

        private void Awake()
        {
            if (_door == null)
                TryGetComponent(out _door);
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
            if (active != null && active == UnlockEvent)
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
            if (ev == BlockEvent || IsLocked || _door.IsOpen)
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
