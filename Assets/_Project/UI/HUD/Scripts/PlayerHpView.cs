using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// HP を HP バーと心電図(EKG)に出す。バフで増えた分は除く(<see cref="MaxHpBonusGaugeView"/> が出す)。
    /// </summary>
    public sealed class PlayerHpView : MonoBehaviour
    {
        [Header("HPバー")]
        [Tooltip("HPバー")]
        [SerializeField]
        private Slider _hpSlider;

        [Header("HPバーグラデーション")]
        [Tooltip("HPバーにアタッチされたUIGradientコンポーネント")]
        [SerializeField]
        private UIGradient _hpBarGradient;

        [Header("EKG Imageの設定")]
        [Tooltip("EKGテクスチャ・スクロール速度を適用するImageコンポーネント")]
        [SerializeField]
        private Image _ekgImage;

        [Tooltip("UI_HpEkg マテリアル本体（元のアセット）")]
        [SerializeField]
        private Material _ekgMaterial;

        private Material _ekgMaterialInstance;

        [System.Serializable]
        private sealed class EkgPhase
        {
            [Tooltip("HP割合の上限（0〜1）。\n次に設定した値以上、この値以下の間で適用される")]
            public float hpRatioThreshold = 1f;

            [Tooltip("このHP割合帯で表示するテクスチャ")]
            public Texture2D texture = null;

            [Tooltip("このHP割合帯での心電図スクロール速度")]
            public float scrollSpeed = 0.25f;

            [Tooltip("HPバーの左端の色")]
            public Color hpBarLeftColor = Color.white;

            [Tooltip("HPバーの右端の色")]
            public Color hpBarRightColor = Color.white;
        }

        [Header("EKGフェーズ設定")]
        [Tooltip(
            "HP割合に応じたEKGのフェーズ設定。hpRatioThresholdの大きい順（1.0 → 0.5 → 0.2）に並べる。"
        )]
        [SerializeField]
        private EkgPhase[] _ekgPhases;

        private enum EkgDisplayArea
        {
            [InspectorName("バー全体(背景の上)")]
            WholeBar,

            [InspectorName("残りHP(Fill)の中だけ")]
            FillOnly,
        }

        [Header("見た目の切り替え(プレイ中に変えてもすぐ反映)")]
        [Tooltip(
            "心電図を描く範囲。「残りHP(Fill)の中だけ」は、EKG の Image を Filled にして Fill の右端より右を描かない"
        )]
        [SerializeField]
        private EkgDisplayArea _ekgArea = EkgDisplayArea.WholeBar;

        [Tooltip("オンで HP バーのグラデーションの左右(始端と末端)の色を入れ替える")]
        [SerializeField]
        private bool _reverseHpBarGradient;

        // 未生成の間は null
        private PlayerStatus _playerStatus;
        private CanvasGroup _group;
        private GameModeManager _gameMode;

        // プレビュー解除時・設定変更時に描き直すため保持する
        private float _actualHp;
        private float _actualMaxHp;
        private bool _hasActualHp;

        // 確認用に表示だけ差し替える HP 割合(null で実際の HP を表示)
        private float? _previewHpRatio;

        private Image.Type _ekgOriginalImageType;
        private readonly Vector3[] _fillCorners = new Vector3[4];

        /// <summary>確認用に HP 割合を差し替えて表示中か。</summary>
        public bool IsPreviewing => _previewHpRatio.HasValue;

        /// <summary>確認用に、表示だけ指定の HP 割合(0〜1)にする。null で実際の HP の表示に戻す。</summary>
        public void SetPreviewHpRatio(float? ratio)
        {
            _previewHpRatio = ratio.HasValue ? Mathf.Clamp01(ratio.Value) : null;
            Redraw();
        }

        /// <summary>HP 帯の境目(hpRatioThreshold)の一覧。確認用 Inspector のボタンに使う。</summary>
        public float[] GetPhaseThresholds()
        {
            var thresholds = new float[_ekgPhases.Length];
            for (int i = 0; i < _ekgPhases.Length; i++)
                thresholds[i] = _ekgPhases[i].hpRatioThreshold;
            return thresholds;
        }

        private void Awake()
        {
            _group = ResidentUIVisibility.GetOrAddGroup(gameObject);
            _ekgOriginalImageType = _ekgImage.type;

            // 共有マテリアルを直接書き換えるとアセットが汚れ、Play 開始時にテクスチャが黒くなる
            _ekgMaterialInstance = new Material(_ekgMaterial);
            _ekgImage.material = _ekgMaterialInstance;
        }

        private void OnDestroy() => Destroy(_ekgMaterialInstance);

        private void OnEnable()
        {
            PlayerRegistry.Changed += Bind;
            Bind(PlayerRegistry.Current);

            // 会話中は隠す(隠している間も購読は生き続けるよう CanvasGroup で隠す)。会話の battle ステップ中は出す
            _gameMode = SessionState.Current?.GameMode;
            if (_gameMode != null)
                _gameMode.Changed += ApplyVisibility;
            ApplyVisibility();
        }

        private void OnDisable()
        {
            PlayerRegistry.Changed -= Bind;
            Bind(null);
            if (_gameMode != null)
                _gameMode.Changed -= ApplyVisibility;
            _gameMode = null;
        }

        private void ApplyVisibility() =>
            _group.SetShown(GameModeManager.Current != GameMode.Dialogue);

        private void Bind(PlayerController player)
        {
            if (_playerStatus != null)
                _playerStatus.HpChanged -= UpdateUI;

            _playerStatus = player != null ? player.GetComponent<PlayerStatus>() : null;

            if (_playerStatus != null)
            {
                _playerStatus.HpChanged += UpdateUI;
                // 購読した時点の値で表示を合わせる
                UpdateUI(_playerStatus.CurrentHp, _playerStatus.CurrentMaxHp);
            }
        }

        // プレイ中に Inspector で切り替えたら、その場で描き直す
        private void OnValidate()
        {
            if (Application.isPlaying && isActiveAndEnabled)
                Redraw();
        }

        private void UpdateUI(float currentHp, float maxHp)
        {
            _actualHp = currentHp;
            _actualMaxHp = maxHp;
            _hasActualHp = true;
            Redraw();
        }

        private void Redraw()
        {
            if (!_previewHpRatio.HasValue && !_hasActualHp)
                return;

            // プレイヤー未生成でもプレビューできるよう、その間はスライダーの値で代用する
            HpGaugeSplit split = _hasActualHp
                ? HpGaugeSplit.Calculate(_actualHp, _actualMaxHp, BonusMaxHp())
                : HpGaugeSplit.Calculate(_hpSlider.value, _hpSlider.maxValue, 0f);

            float barHp = _previewHpRatio.HasValue
                ? split.MainMaxHp * _previewHpRatio.Value
                : split.MainHp;
            Draw(barHp, split.MainMaxHp);
        }

        private float BonusMaxHp() =>
            _playerStatus != null ? _playerStatus.EquipmentMaxHpBonus : 0f;

        private void Draw(float barHp, float barMaxHp)
        {
            _hpSlider.maxValue = barMaxHp;
            _hpSlider.value = barHp;

            // 色・心電図はバーの見た目と揃える(バフ分が残っている間はバーが満タンなので満タンの帯)
            float ratio = barMaxHp > 0f ? barHp / barMaxHp : 0f;
            EkgPhase phase = SelectPhase(ratio);
            ApplyEkgPhase(phase);
            ApplyHpBarColor(phase);
            ApplyEkgArea();
        }

        // EKG のシェーダーは RectMask2D / Mask で切り抜けないので、Filled にして Fill の右端までだけ描く
        private void ApplyEkgArea()
        {
            if (_ekgArea == EkgDisplayArea.WholeBar)
            {
                _ekgImage.type = _ekgOriginalImageType;
                return;
            }

            _ekgImage.type = Image.Type.Filled;
            _ekgImage.fillMethod = Image.FillMethod.Horizontal;
            _ekgImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            _ekgImage.fillAmount = FillRightEdgeOnEkg();
        }

        // Fill の右端が EKG の横幅のどこ(0〜1)にあるか
        private float FillRightEdgeOnEkg()
        {
            RectTransform ekgRect = _ekgImage.rectTransform;
            _hpSlider.fillRect.GetWorldCorners(_fillCorners);
            float fillRight = ekgRect.InverseTransformPoint(_fillCorners[2]).x; // [2] = 右上
            Rect rect = ekgRect.rect;
            return Mathf.Clamp01((fillRight - rect.xMin) / rect.width);
        }

        // 降順の前提で、threshold >= hpRatio を満たす最後の要素を選ぶ
        private EkgPhase SelectPhase(float hpRatio)
        {
            EkgPhase selected = _ekgPhases[0];
            for (int i = 0; i < _ekgPhases.Length; i++)
            {
                if (_ekgPhases[i].hpRatioThreshold >= hpRatio)
                {
                    selected = _ekgPhases[i];
                }
            }
            return selected;
        }

        private void ApplyEkgPhase(EkgPhase phase)
        {
            if (phase.texture != null)
            {
                _ekgMaterialInstance.SetTexture("_MainTexture", phase.texture);
            }
            _ekgMaterialInstance.SetFloat("_ScrollSpeed", phase.scrollSpeed);

            _ekgImage.SetMaterialDirty();
        }

        private void ApplyHpBarColor(EkgPhase phase)
        {
            _hpBarGradient.leftColor = _reverseHpBarGradient
                ? phase.hpBarRightColor
                : phase.hpBarLeftColor;
            _hpBarGradient.rightColor = _reverseHpBarGradient
                ? phase.hpBarLeftColor
                : phase.hpBarRightColor;
            _hpBarGradient.SetVerticesDirty();
        }
    }
}
