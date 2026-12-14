using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 扉(<see cref="DoorInteractor"/>)に付けるイベント。扉はマップの生成ツールが図から作り直すので、
    /// イベントは扉ではなくイベントシーンのこの部品に置き、扉はシーンの中の階層のパスで指す。
    /// 解錠イベントを設定した扉だけが鍵扉になる。各イベントの働きは <see cref="DoorInteractor"/> を参照。
    /// </summary>
    [ExecuteAlways] // Edit Mode のテストでも OnEnable で登録されるように
    public sealed class DoorEvents : MonoBehaviour
    {
        private static readonly Dictionary<string, DoorEvents> Registered = new();

        [Tooltip(
            "イベントを付ける扉の、シーンの中の階層のパス(例: Map/Lab/2F/Doors/Door_R_48_66)。図で扉を動かしたら、ここも直す。"
        )]
        [SerializeField]
        private string _door;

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

        /// <summary>イベントを付ける扉の、シーンの中の階層のパス。</summary>
        public string Door => _door;

        /// <summary>この扉の鍵を開けるイベント。null なら鍵のない扉。</summary>
        public EventDefinition UnlockEvent => _unlockEvent;

        /// <summary>鍵がかかっている間に調べたときのイベント。</summary>
        public EventDefinition LockedEvent => _lockedEvent;

        /// <summary>閉まっている扉を開けようとしたとき、条件を満たす間だけ扉を開けずに再生するイベント。</summary>
        public EventDefinition BlockEvent => _blockEvent;

        /// <summary>そのパスの扉に付いたイベント。無ければ null。</summary>
        public static DoorEvents Find(string door) =>
            door != null && Registered.TryGetValue(door, out var events) ? events : null;

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(_door))
                return;
            if (Registered.TryGetValue(_door, out var other) && other != this)
                Debug.LogWarning(
                    $"[DoorEvents] '{name}': 扉 '{_door}' には '{other.name}' もイベントを付けています。後から有効になった方を使います。",
                    this
                );
            Registered[_door] = this;
        }

        private void OnDisable()
        {
            if (
                !string.IsNullOrEmpty(_door)
                && Registered.TryGetValue(_door, out var registered)
                && registered == this
            )
                Registered.Remove(_door);
        }

        private void OnValidate()
        {
            WarnIfNotRepeatableInteract(_lockedEvent);
            WarnIfNotRepeatableInteract(_blockEvent);
            if (_unlockEvent == null)
                return;
            if (_unlockEvent.Activation != EventActivation.Interact)
                Debug.LogWarning(
                    $"[DoorEvents] '{name}': イベント '{_unlockEvent.Id}' は activation が interact ではありません。events.json に書いてください。",
                    this
                );
            if (!_unlockEvent.AdvancesProgress || _unlockEvent.Repeat != EventRepeat.Progress)
                Debug.LogWarning(
                    $"[DoorEvents] '{name}': イベント '{_unlockEvent.Id}' は進行度を進める通常のイベント(repeat なし・nextProgress あり)ではありません。扉が開かないままになります。",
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
                    $"[DoorEvents] '{name}': イベント '{ev.Id}' は activation が interact・repeat が always ではありません。何度も調べられません。",
                    this
                );
        }
    }
}
