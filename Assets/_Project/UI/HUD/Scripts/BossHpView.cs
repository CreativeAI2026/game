using CreativeAI.Gameplay;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 戦闘中のボス(<see cref="BossBattleRegistry"/>)の名前と HP を画面上部に出す。
    /// - 出現: 中央で左右の飾りをフェードイン → 少し待って飾りを左右へ広げつつ内側の文字をマスクで表示＆バー枠を展開 → 赤ゲージを左から充填。
    /// - 戦闘中: HP の増減にバーを滑らかに追従させる。
    /// - 撃破: バーが 0 まで減りきるのを待ってから少し停止し、全体を下へ移動させながらフェードアウトする。
    /// 常駐 UI の規約に従い、GameObject はオンのまま CanvasGroup で出し分ける。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class BossHpView : MonoBehaviour
    {
        private enum DisplayState
        {
            Hidden,
            OpeningFrame,
            ChargingFill,
            Active,
            Exiting,
        }

        [Header("名前・飾り参照")]
        [Tooltip("NameRow に付けた CanvasGroup(飾りのフェードイン用)")]
        [SerializeField]
        private CanvasGroup _nameRowCanvasGroup;

        [Tooltip(
            "NameMask に付けた LayoutElement(幅を 0→文字幅 へ広げてマスクと左右飾りを同時に動かす)"
        )]
        [SerializeField]
        private LayoutElement _nameMaskLayout;

        [Tooltip("NameMask の子に置いたボス名テキスト")]
        [SerializeField]
        private TMP_Text _nameText;

        [Header("HPバー参照")]
        [Tooltip("HpBar に付けた CanvasGroup(バー下地のフェード・横展開用)")]
        [SerializeField]
        private CanvasGroup _hpBarCanvasGroup;

        [Tooltip("残りHPを表す Image。Image Type を Filled(Horizontal)にする")]
        [SerializeField]
        private Image _fillImage;

        [Header("出現アニメーション設定")]
        [Tooltip("画面上部中央に左右の飾りがフェードインする秒数")]
        [SerializeField, Min(0f)]
        private float _decoFadeInDuration = 0.25f;

        [Tooltip("飾りがフェードインしてから左右へ広がり始めるまでの待機秒数")]
        [SerializeField, Min(0f)]
        private float _decoSpreadDelay = 0.2f;

        [Tooltip("飾りと文字マスク・HPバー下地が中央から左右へ広がる秒数")]
        [SerializeField, Min(0.01f)]
        private float _spreadDuration = 0.45f;

        [Tooltip("HPバーの赤ゲージが 0 から現在HPまで左→右へ溜まる秒数")]
        [SerializeField, Min(0.01f)]
        private float _barChargeDuration = 0.45f;

        [Header("HP追従・退場アニメーション設定")]
        [Tooltip("戦闘中にバーが目標値へ追従する速さ(バー全体を1として、1秒あたりに動く割合)")]
        [SerializeField, Min(0.01f)]
        private float _fillFollowSpeed = 0.5f;

        [Tooltip("撃破後にバーが 0 になってからフェードアウトを始めるまでの待機秒数")]
        [SerializeField, Min(0f)]
        private float _hideDelayAfterZero = 0.6f;

        [Tooltip("退場時に下方向へ移動する距離(px)")]
        [SerializeField, Min(0f)]
        private float _exitMoveDownDistance = 30f;

        [Tooltip("退場時に下へ移動しながらフェードアウトする秒数")]
        [SerializeField, Min(0.01f)]
        private float _exitDuration = 0.7f;

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;
        private RectTransform _nameRowRect;
        private RectTransform _hpBarRect;
        private Vector2 _baseAnchoredPosition;

        private EnemyStatus _boss;
        private Tween _activeTween;
        private DisplayState _state = DisplayState.Hidden;
        private bool _pendingDefeatExit;

        // 表示中のバーの割合と、HP から求めた目標の割合(0〜1)
        private float _displayedRatio;
        private float _targetRatio;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            _canvasGroup = GetComponent<CanvasGroup>();
            _baseAnchoredPosition = _rectTransform.anchoredPosition;

            Assert.IsNotNull(
                _nameRowCanvasGroup,
                $"{name}: _nameRowCanvasGroup (NameRow の CanvasGroup) が未割当です"
            );
            Assert.IsNotNull(
                _nameMaskLayout,
                $"{name}: _nameMaskLayout (NameMask の LayoutElement) が未割当です"
            );
            Assert.IsNotNull(
                _nameMaskLayout.GetComponent<RectMask2D>(),
                $"{name}: NameMask に RectMask2D が付いていません"
            );
            Assert.IsNotNull(_nameText, $"{name}: _nameText が未割当です");
            Assert.IsTrue(
                _nameText.transform.IsChildOf(_nameMaskLayout.transform),
                $"{name}: NameText を NameMask の子オブジェクトにしてください"
            );
            Assert.IsNotNull(
                _hpBarCanvasGroup,
                $"{name}: _hpBarCanvasGroup (HpBar の CanvasGroup) が未割当です"
            );
            Assert.IsNotNull(_fillImage, $"{name}: _fillImage が未割当です");
            Assert.AreEqual(
                Image.Type.Filled,
                _fillImage.type,
                $"{name}: _fillImage の Image Type が Filled ではないため、HP の増減がバーに出ません"
            );

            _nameRowRect = (RectTransform)_nameRowCanvasGroup.transform;
            _hpBarRect = (RectTransform)_hpBarCanvasGroup.transform;

            // 操作するUIではないので、表示中もクリックを遮らない
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
        }

        private void OnEnable()
        {
            BossBattleRegistry.Changed += OnBossRegistryChanged;
            OnBossRegistryChanged(BossBattleRegistry.Current);
        }

        private void OnDisable()
        {
            BossBattleRegistry.Changed -= OnBossRegistryChanged;
            UnsubscribeBoss();
            HideImmediate();
        }

        private void Update()
        {
            if (_state != DisplayState.Active)
                return;

            if (!Mathf.Approximately(_displayedRatio, _targetRatio))
            {
                _displayedRatio = Mathf.MoveTowards(
                    _displayedRatio,
                    _targetRatio,
                    _fillFollowSpeed * Time.deltaTime
                );
                _fillImage.fillAmount = _displayedRatio;
            }

            if (_pendingDefeatExit && Mathf.Approximately(_displayedRatio, 0f))
            {
                PlayDefeatExitAnimation();
            }
        }

        private void OnBossRegistryChanged(EnemyStatus boss)
        {
            if (boss == null)
            {
                // 撃破による解除なら、バーが 0 まで減りきるのを待ってから退場演出へ入る。
                // シーン切替や中断など、ボス生存中の解除は即座に隠す。
                bool defeated = _boss != null && (_boss.IsDead || _targetRatio <= 0f);
                UnsubscribeBoss();

                if (defeated && _state != DisplayState.Hidden)
                {
                    _targetRatio = 0f;
                    _pendingDefeatExit = true;
                    if (_state == DisplayState.ChargingFill)
                    {
                        KillActiveTween();
                        _state = DisplayState.Active;
                    }
                }
                else if (_state != DisplayState.Exiting && !_pendingDefeatExit)
                {
                    HideImmediate();
                }
                return;
            }

            UnsubscribeBoss();
            KillActiveTween();

            _boss = boss;
            _boss.HpChanged += OnHpChanged;
            _pendingDefeatExit = false;

            _targetRatio = ToRatio(_boss.CurrentHp, _boss.MaxHp);
            PlayEntranceAnimation(_boss.DisplayName);
        }

        private void UnsubscribeBoss()
        {
            if (_boss == null)
                return;
            _boss.HpChanged -= OnHpChanged;
            _boss = null;
        }

        private void OnHpChanged(float currentHp, float maxHp)
        {
            _targetRatio = ToRatio(currentHp, maxHp);

            // チャージ演出中に被弾した場合はチャージ Tween を打ち切り、その時点の長さから滑らかに追従させる
            if (_state == DisplayState.ChargingFill)
            {
                KillActiveTween();
                _state = DisplayState.Active;
            }
        }

        private void PlayEntranceAnimation(string bossName)
        {
            _rectTransform.anchoredPosition = _baseAnchoredPosition;

            // 文字自体は横縮小せず、最終幅で中央固定にして親の NameMask(RectMask2D)の幅だけ 0→最終幅 に広げる
            _nameText.text = bossName;
            float fullTextWidth = Mathf.Max(0f, Mathf.Ceil(_nameText.preferredWidth));
            PrepareCenteredNameText(fullTextWidth);

            _nameMaskLayout.preferredWidth = 0f;
            _nameRowCanvasGroup.alpha = 0f;

            _hpBarCanvasGroup.alpha = 0f;
            _hpBarRect.localScale = new Vector3(0f, 1f, 1f);

            _displayedRatio = 0f;
            _fillImage.fillAmount = 0f;

            _canvasGroup.alpha = 1f;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_nameRowRect);

            _state = DisplayState.OpeningFrame;
            Sequence sequence = DOTween.Sequence().SetTarget(this);

            // 1. 画面上部中央で閉じた状態の Deco_L / R をフェードイン
            sequence.Append(
                _nameRowCanvasGroup.DOFade(1f, _decoFadeInDuration).SetEase(Ease.OutQuad)
            );

            // 2. 少し待機
            if (_decoSpreadDelay > 0f)
                sequence.AppendInterval(_decoSpreadDelay);

            // 3. Deco_L / R を左右へ広げながら文字の切り抜き範囲を広げ、同時に HP バー下地を中央から左右へ展開
            sequence.Append(
                DOTween
                    .To(
                        () => _nameMaskLayout.preferredWidth,
                        w => _nameMaskLayout.preferredWidth = w,
                        fullTextWidth,
                        _spreadDuration
                    )
                    .SetEase(Ease.OutCubic)
            );
            sequence.Join(_hpBarRect.DOScaleX(1f, _spreadDuration).SetEase(Ease.OutCubic));
            sequence.Join(
                _hpBarCanvasGroup.DOFade(1f, Mathf.Min(0.2f, _spreadDuration)).SetEase(Ease.OutQuad)
            );

            sequence.OnComplete(() =>
            {
                _activeTween = null;
                StartFillCharge();
            });
            _activeTween = sequence;
        }

        private void StartFillCharge()
        {
            // 枠が開ききる前に倒されていた場合はチャージせず即座に退場判定へ渡す
            if (_targetRatio <= 0f)
            {
                _state = DisplayState.Active;
                return;
            }

            _state = DisplayState.ChargingFill;
            _activeTween = DOTween
                .To(
                    () => _displayedRatio,
                    r =>
                    {
                        _displayedRatio = r;
                        _fillImage.fillAmount = r;
                    },
                    _targetRatio,
                    _barChargeDuration
                )
                .SetEase(Ease.OutCubic)
                .SetTarget(this)
                .OnComplete(() =>
                {
                    _activeTween = null;
                    _state = DisplayState.Active;
                });
        }

        private void PrepareCenteredNameText(float fullTextWidth)
        {
            RectTransform textRect = _nameText.rectTransform;
            float currentY = textRect.anchoredPosition.y;
            textRect.anchorMin = new Vector2(0.5f, 0.5f);
            textRect.anchorMax = new Vector2(0.5f, 0.5f);
            textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.anchoredPosition = new Vector2(0f, currentY);
            textRect.sizeDelta = new Vector2(fullTextWidth, textRect.sizeDelta.y);
        }

        private void PlayDefeatExitAnimation()
        {
            KillActiveTween();
            _pendingDefeatExit = false;
            _state = DisplayState.Exiting;

            _displayedRatio = 0f;
            _fillImage.fillAmount = 0f;

            Vector2 exitPosition = _baseAnchoredPosition + new Vector2(0f, -_exitMoveDownDistance);

            Sequence sequence = DOTween.Sequence().SetTarget(this);
            if (_hideDelayAfterZero > 0f)
                sequence.AppendInterval(_hideDelayAfterZero);

            sequence.Append(
                _rectTransform.DOAnchorPos(exitPosition, _exitDuration).SetEase(Ease.InOutQuad)
            );
            sequence.Join(_canvasGroup.DOFade(0f, _exitDuration).SetEase(Ease.InQuad));
            sequence.OnComplete(() =>
            {
                _activeTween = null;
                HideImmediate();
            });
            _activeTween = sequence;
        }

        private void HideImmediate()
        {
            KillActiveTween();
            _pendingDefeatExit = false;
            _state = DisplayState.Hidden;
            _canvasGroup.alpha = 0f;
            _rectTransform.anchoredPosition = _baseAnchoredPosition;
        }

        private void KillActiveTween()
        {
            if (_activeTween == null)
                return;
            _activeTween.Kill();
            _activeTween = null;
        }

        // 致命傷では HP が負になりうるので 0〜1 に収める
        private static float ToRatio(float currentHp, float maxHp) =>
            maxHp > 0f ? Mathf.Clamp01(currentHp / maxHp) : 0f;
    }
}
