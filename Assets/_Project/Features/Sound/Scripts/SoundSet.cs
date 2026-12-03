using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ゲーム全体で共通の音の一覧表（UI・システム・アイテム・仕掛け・場所ごとの BGM と環境音）。
    /// シーンに置いた物ごとに音を割り当てさせないため、1か所にまとめる。鳴らすときは <see cref="GameSounds"/> を使う。
    /// ファイルはどこかの Resources フォルダ直下に SoundSet という名前で置く（シーンをまたいで static から読むため）。
    /// ボスや武器などプレハブ固有の音は、そのプレハブのスクリプトが SoundCue を持つ。
    /// ここの音を鳴らす側: ボタンの選択・決定音は UISoundWatcher（UI/Common）、建物の環境音は
    /// BuildingAmbienceSwitcher（UI/Map）、シーンの BGM・環境音は <see cref="AreaSound"/>、それ以外は各機能から <see cref="GameSounds"/>。
    /// </summary>
    [CreateAssetMenu(
        menuName = "CreativeAI/Sound/SoundSet（Resources 直下に置く）",
        fileName = ResourcePath
    )]
    public sealed class SoundSet : ScriptableObject
    {
        /// <summary>シーンごとの BGM と環境音。</summary>
        [Serializable]
        public struct SceneEntry
        {
            /// <summary>シーン名（Build Settings に載っている名前）。</summary>
            public string SceneName;

            /// <summary>このシーンの BGM。空なら止める。</summary>
            public SoundCue Bgm;

            /// <summary>このシーンの場所全体の環境音。空なら止める。</summary>
            public SoundCue Ambience;
        }

        /// <summary>建物ごとの環境音。建物の中にいる間はシーンの環境音の代わりに流す。</summary>
        [Serializable]
        public struct BuildingEntry
        {
            /// <summary>建物の識別名（ミニマップの BuildingId。例: Lab）。</summary>
            public string BuildingId;

            /// <summary>この建物の中で流す環境音。</summary>
            public SoundCue Ambience;
        }

        private const string ResourcePath = "SoundSet";

        [Header("UI")]
        [Tooltip("カーソルを別のボタンへ動かしたとき")]
        [SerializeField]
        private SoundCue _select;

        [Tooltip("ボタンを押したとき")]
        [SerializeField]
        private SoundCue _decide;

        [Tooltip("メニューを閉じたとき")]
        [SerializeField]
        private SoundCue _menuClose;

        [Tooltip("メニューを開いたとき（タブの切り替えでは鳴らさない）")]
        [SerializeField]
        private SoundCue _menuOpen;

        [Header("システム")]
        [Tooltip("セーブしたとき")]
        [SerializeField]
        private SoundCue _save;

        [Tooltip("倒れてタイトルへ戻るとき")]
        [SerializeField]
        private SoundCue _gameOver;

        [Header("アイテム")]
        [Tooltip("フィールドでアイテムを拾ったとき・会話でアイテムをもらったとき")]
        [SerializeField]
        private SoundCue _itemGet;

        [Tooltip("会話で武器をもらったとき")]
        [SerializeField]
        private SoundCue _weaponGet;

        [Tooltip("食材を食べて回復したとき")]
        [SerializeField]
        private SoundCue _heal;

        [Tooltip("合成に成功したとき")]
        [SerializeField]
        private SoundCue _craft;

        [Tooltip("装備したとき")]
        [SerializeField]
        private SoundCue _equip;

        [Header("仕掛け")]
        [Tooltip("扉が開いたとき（扉の位置から鳴らす）")]
        [SerializeField]
        private SoundCue _doorOpen;

        [Tooltip("鍵扉の鍵が開いたとき（扉の位置から鳴らす）")]
        [SerializeField]
        private SoundCue _doorUnlock;

        [Tooltip("鍵がかかった扉を開けようとしたとき（扉の位置から鳴らす）")]
        [SerializeField]
        private SoundCue _doorLocked;

        [Tooltip("合成装置から鳴り続ける稼働音")]
        [SerializeField]
        private SoundCue _craftStationHum;

        [Header("場所")]
        [Tooltip("シーンごとの BGM と環境音。載っていないシーンでは BGM も環境音も止める")]
        [SerializeField]
        private SceneEntry[] _scenes = Array.Empty<SceneEntry>();

        [Tooltip("建物ごとの環境音。載っていない建物ではシーンの環境音を流す")]
        [SerializeField]
        private BuildingEntry[] _buildings = Array.Empty<BuildingEntry>();

        private static SoundSet _instance;
        private static bool _loadAttempted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _loadAttempted = false;
        }

        /// <summary>読み込めなかった場合は null（エラーは1度だけ出す）。</summary>
        public static SoundSet Instance
        {
            get
            {
                if (_loadAttempted)
                    return _instance;
                _loadAttempted = true;
                _instance = Resources.Load<SoundSet>(ResourcePath);
                if (_instance == null)
                    Debug.LogError(
                        $"[音] Resources/{ResourcePath}.asset が見つからないため、共通の音が鳴らない。"
                    );
                return _instance;
            }
        }

        /// <summary>カーソルを別のボタンへ動かしたときの音。</summary>
        public SoundCue Select => _select;

        /// <summary>ボタンを押したときの音。</summary>
        public SoundCue Decide => _decide;

        /// <summary>メニューを閉じたときの音。</summary>
        public SoundCue MenuClose => _menuClose;

        /// <summary>メニューを開いたときの音。</summary>
        public SoundCue MenuOpen => _menuOpen;

        /// <summary>セーブしたときの音。</summary>
        public SoundCue Save => _save;

        /// <summary>倒れてタイトルへ戻るときの音。</summary>
        public SoundCue GameOver => _gameOver;

        /// <summary>アイテムを手に入れたときの音。</summary>
        public SoundCue ItemGet => _itemGet;

        /// <summary>武器を手に入れたときの音。</summary>
        public SoundCue WeaponGet => _weaponGet;

        /// <summary>食材を食べて回復したときの音。</summary>
        public SoundCue Heal => _heal;

        /// <summary>合成に成功したときの音。</summary>
        public SoundCue Craft => _craft;

        /// <summary>装備したときの音。</summary>
        public SoundCue Equip => _equip;

        /// <summary>扉が開いたときの音。</summary>
        public SoundCue DoorOpen => _doorOpen;

        /// <summary>鍵扉の鍵が開いたときの音。</summary>
        public SoundCue DoorUnlock => _doorUnlock;

        /// <summary>鍵がかかった扉を開けようとしたときの音。</summary>
        public SoundCue DoorLocked => _doorLocked;

        /// <summary>合成装置の稼働音。</summary>
        public SoundCue CraftStationHum => _craftStationHum;

        /// <summary><paramref name="sceneName"/> の BGM と環境音。表に無ければ false（どちらも止める）。</summary>
        public bool TryGetScene(string sceneName, out SceneEntry entry)
        {
            foreach (var candidate in _scenes)
            {
                if (candidate.SceneName == sceneName)
                {
                    entry = candidate;
                    return true;
                }
            }
            entry = default;
            return false;
        }

        /// <summary><paramref name="buildingId"/> の環境音。表に無い・空なら null。</summary>
        public SoundCue BuildingAmbience(string buildingId)
        {
            if (string.IsNullOrEmpty(buildingId))
                return null;
            foreach (var entry in _buildings)
            {
                if (entry.BuildingId == buildingId)
                    return entry.Ambience;
            }
            return null;
        }
    }
}
