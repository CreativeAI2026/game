using UnityEngine;
using UnityEngine.Audio;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ゲーム全体で共通の音の一覧表（BGM・UI・システム・アイテム・仕掛け）と、音の種類ごとの流し先（ミキサーグループ）。
    /// シーンに置いた物ごとに音を割り当てさせないため、1か所にまとめる。鳴らすときは <see cref="GameSounds"/> を使う。
    /// ファイルはどこかの Resources フォルダ直下に SoundSet という名前で置く（シーンをまたいで static から読むため）。
    /// ボスや武器などプレハブ固有の音は、そのプレハブのスクリプトが SoundCue を持つ。
    /// ここの音を鳴らす側: BGM は <see cref="GameBgm"/>、ボタンの選択・決定音は UISoundWatcher（UI/Common）、
    /// それ以外は各機能から <see cref="GameSounds"/>。
    /// </summary>
    [CreateAssetMenu(
        menuName = "CreativeAI/Sound/SoundSet（Resources 直下に置く）",
        fileName = ResourcePath
    )]
    public sealed class SoundSet : ScriptableObject
    {
        private const string ResourcePath = "SoundSet";

        [Header(
            "流し先（ミキサーを展開すると出てくる子要素を入れる。種類ごとの音量はミキサーで調整する）"
        )]
        [SerializeField]
        private AudioMixerGroup _bgmGroup;

        [SerializeField]
        private AudioMixerGroup _seGroup;

        [Header("BGM")]
        [Tooltip("フィールドにいる間の曲")]
        [SerializeField]
        private SoundCue _fieldBgm;

        [Tooltip("戦闘中（遭遇戦）の曲。空ならフィールドの曲のまま")]
        [SerializeField]
        private SoundCue _battleBgm;

        [Tooltip("敵に見つかって追われている間の曲")]
        [SerializeField]
        private SoundCue _chaseBgm;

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

        private static SoundSet _instance;
        private static bool _loadAttempted;
        private static bool _missingGroupReported;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _loadAttempted = false;
            _missingGroupReported = false;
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

        /// <summary>
        /// 指定した種類の流し先。SoundSet か流し先が未設定なら null（AudioSource は null だとミキサーを通らずそのまま鳴る）。
        /// </summary>
        public static AudioMixerGroup GroupFor(SoundCategory category)
        {
            var soundSet = Instance;
            if (soundSet == null)
                return null;
            var group = category == SoundCategory.Bgm ? soundSet._bgmGroup : soundSet._seGroup;
            if (group == null && !_missingGroupReported)
            {
                _missingGroupReported = true;
                Debug.LogError(
                    $"[音] SoundSet の {category} の流し先が未設定。その種類の音はミキサーの音量調整が効かない。",
                    soundSet
                );
            }
            return group;
        }

        /// <summary>フィールドにいる間の曲。</summary>
        public SoundCue FieldBgm => _fieldBgm;

        /// <summary>戦闘中の曲。空ならフィールドの曲のまま。</summary>
        public SoundCue BattleBgm => _battleBgm;

        /// <summary>敵に追われている間の曲。</summary>
        public SoundCue ChaseBgm => _chaseBgm;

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
    }
}
