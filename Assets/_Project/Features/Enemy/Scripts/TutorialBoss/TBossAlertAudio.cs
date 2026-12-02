using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// チュートリアルボスの発見状態(IsAlerted)の変化に合わせて、発見音と BGM を切り替える。
    /// TutorialBossController と同じ GameObject に置く。
    ///
    /// - 開始時: 通常時の BGM(怪しげな曲)を鳴らす
    /// - 見つかった瞬間(IsAlerted が false → true): 発見音(画面全体に鳴る演出音)を鳴らし、戦闘曲へフェードする
    /// - 見失って警戒が解けた瞬間(true → false): 通常時の BGM へフェードで戻す
    /// - 焦らせる演出(焦り度検証用)の間: 戦闘曲の代わりに緊迫曲を鳴らす(<see cref="BeginTenseBgm"/>)
    ///
    /// IsAlerted は複数のステートから直接書き換えられるため、ステート側に通知を足さずにここで毎フレーム変化を見る。
    /// フェード時間はどちらも試しながら調整できるようインスペクタに出している。
    /// </summary>
    [RequireComponent(typeof(TutorialBossController))]
    public class TBossAlertAudio : MonoBehaviour
    {
        [Header("発見音")]
        [Tooltip("見つかった瞬間の演出音。立体音はオフにしておく")]
        [SerializeField]
        private SoundCue _discoverySound;

        [Header("BGM")]
        [Tooltip("通常時(未発見時)の BGM")]
        [SerializeField]
        private SoundCue _ambientBgm;

        [Tooltip("見つかった後の戦闘曲")]
        [SerializeField]
        private SoundCue _battleBgm;

        [Tooltip("戦闘曲へ切り替えるフェードの時間(秒)")]
        [SerializeField]
        [Min(0f)]
        private float _toBattleFadeDuration = 1f;

        [Tooltip("通常時の BGM へ戻すフェードの時間(秒)")]
        [SerializeField]
        [Min(0f)]
        private float _toAmbientFadeDuration = 3f;

        private TutorialBossController _boss;
        private bool _wasAlerted;

        // 焦らせる演出の間だけ、戦闘曲の代わりに鳴らす曲。null なら普段どおり
        private SoundCue _tenseBgm;

        private void Awake()
        {
            _boss = GetComponent<TutorialBossController>();
        }

        private void Start()
        {
            _wasAlerted = _boss.IsAlerted;
            BgmPlayer.Play(_wasAlerted ? CurrentBattleBgm : _ambientBgm);
        }

        private void Update()
        {
            bool isAlerted = _boss.IsAlerted;
            if (isAlerted == _wasAlerted)
                return;

            _wasAlerted = isAlerted;
            if (isAlerted)
            {
                SoundEffectPlayer.Play(_discoverySound, this);
                BgmPlayer.Play(CurrentBattleBgm, BgmLayer.Main, _toBattleFadeDuration);
            }
            else
            {
                BgmPlayer.Play(_ambientBgm, BgmLayer.Main, _toAmbientFadeDuration);
            }
        }

        /// <summary>
        /// 焦らせる演出(焦り度検証用)を始めた時に呼ぶ。戦闘中なら、戦闘曲から緊迫曲へクロスフェードで切り替える。
        /// 曲を重ねて鳴らさず、同じ BGM の段を切り替える(重ねると曲同士がぶつかるため)。
        /// </summary>
        public void BeginTenseBgm(SoundCue tenseBgm, float fadeDuration)
        {
            _tenseBgm = tenseBgm;
            if (_wasAlerted)
                BgmPlayer.Play(CurrentBattleBgm, BgmLayer.Main, fadeDuration);
        }

        /// <summary>焦らせる演出が終わった時に呼ぶ。戦闘中なら、緊迫曲から戦闘曲へクロスフェードで戻す。</summary>
        public void EndTenseBgm(float fadeDuration)
        {
            _tenseBgm = null;
            if (_wasAlerted)
                BgmPlayer.Play(CurrentBattleBgm, BgmLayer.Main, fadeDuration);
        }

        // 緊迫曲が未設定なら、演出中も戦闘曲のまま
        private SoundCue CurrentBattleBgm => _tenseBgm != null ? _tenseBgm : _battleBgm;
    }
}
