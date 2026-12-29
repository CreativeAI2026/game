using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>会話の立ち絵。左右のスロットへの配置、話者のフォーカス、立ち絵の演出を担う。</summary>
    public sealed class DialoguePortraitView : MonoBehaviour
    {
        internal readonly struct ResolvedPortrait
        {
            public ResolvedPortrait(
                Sprite sprite,
                Sprite icon,
                DialoguePortraitSide side,
                string displayName,
                Color themeColor,
                AudioClip typingSound,
                Vector2 offset,
                float floatAmplitude = 0f,
                float floatPeriod = 3f
            )
            {
                Sprite = sprite;
                Icon = icon;
                Side = side;
                DisplayName = displayName ?? string.Empty;
                ThemeColor = themeColor;
                TypingSound = typingSound;
                Offset = offset;
                FloatAmplitude = floatAmplitude;
                FloatPeriod = floatPeriod;
            }

            public Sprite Sprite { get; }
            public Sprite Icon { get; }
            public DialoguePortraitSide Side { get; }
            public string DisplayName { get; }
            public Color ThemeColor { get; }
            public AudioClip TypingSound { get; }
            public Vector2 Offset { get; }
            public float FloatAmplitude { get; }
            public float FloatPeriod { get; }
        }

        // 地の文(立ち絵キーなし)の名前の色
        private static readonly Color NarrationColor = new(0.78f, 0.82f, 0.9f, 1f);

        [SerializeField]
        private Image _left; // 左側の立ち絵

        [SerializeField]
        private Image _right; // 右側の立ち絵

        [SerializeField]
        private float _leftAnchorX = 0.12f; // 主人公など画面左側に立つキャラクター

        [SerializeField]
        private float _rightAnchorX = 0.88f; // 会話相手など画面右側に立つキャラクター

        [SerializeField]
        [Tooltip("左右の立ち絵すべての高さ補正(px)。プラスで上、マイナスで下")]
        private float _portraitOffsetY;

        [SerializeField]
        private float _activeScale = 1.03f;

        [SerializeField]
        private float _inactiveScale = 0.92f;

        [SerializeField]
        [Tooltip("話していない側の立ち絵を、画面の端へずらす量(画面の幅の割合)")]
        private float _inactiveShiftX = 0.09f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _inactiveBrightness = 0.45f;

        [SerializeField]
        private float _fadeDuration = 0.3f;

        [SerializeField]
        private float _focusDuration = 0.2f;

        [SerializeField]
        private Sprite _defaultPortrait; // portrait キー未登録時の立ち絵

        [SerializeField]
        private DialoguePortraitSide _defaultSide = DialoguePortraitSide.Left;

        [SerializeField]
        private DialogueCharacterDefinition[] _characters =
            Array.Empty<DialogueCharacterDefinition>();

        private bool _slotsReady;
        private float _leftBaseTopY;
        private float _rightBaseTopY;
        private Vector2 _leftOffset;
        private Vector2 _rightOffset;
        private Vector2 _leftFloat; // x: 振れ幅(px) / y: 周期(秒)
        private Vector2 _rightFloat;
        private float _leftShift; // 0: 話す位置 / 1: 端へ寄せた位置
        private float _rightShift;
        private bool _leftShown;
        private bool _rightShown;
        private bool _leftObscured;
        private bool _rightObscured;
        private DialoguePortraitSide _activeSide;

        private void Awake()
        {
            EnsureSlots();
            HideImmediate();
        }

        // ふよふよするキャラクターが出ている間だけ、毎フレーム高さを更新する
        private void LateUpdate()
        {
            if (!_slotsReady)
                return;
            if (_leftFloat.x > 0f && _left.enabled)
                ApplySide(_left, DialoguePortraitSide.Left);
            if (_rightFloat.x > 0f && _right.enabled)
                ApplySide(_right, DialoguePortraitSide.Right);
        }

        /// <summary>立ち絵キーから表示内容を引く。キーが空なら地の文として扱う。</summary>
        internal ResolvedPortrait Resolve(string portraitKey) =>
            string.IsNullOrEmpty(portraitKey)
                ? new ResolvedPortrait(
                    null,
                    null,
                    DialoguePortraitSide.Left,
                    string.Empty,
                    NarrationColor,
                    null,
                    Vector2.zero
                )
                : ResolveCharacter(portraitKey, _characters, _defaultPortrait, _defaultSide);

        // キャラクター定義から立ち絵キーに合う表示内容を引く。見つからなければ既定の立ち絵にする
        internal static ResolvedPortrait ResolveCharacter(
            string key,
            DialogueCharacterDefinition[] characters,
            Sprite defaultPortrait,
            DialoguePortraitSide defaultSide
        )
        {
            if (!string.IsNullOrEmpty(key) && characters != null)
            {
                foreach (var character in characters)
                    if (
                        character != null
                        && character.TryResolveVisual(key, out var portrait, out var icon)
                    )
                        return new ResolvedPortrait(
                            portrait,
                            icon,
                            character.Side,
                            character.DisplayName,
                            character.ThemeColor,
                            character.TypingSound,
                            character.PortraitOffset,
                            character.FloatAmplitude,
                            character.FloatPeriod
                        );
            }
            return new ResolvedPortrait(
                defaultPortrait,
                defaultPortrait,
                defaultSide,
                string.Empty,
                new Color(0.75f, 0.9f, 1f, 1f),
                null,
                Vector2.zero
            );
        }

        /// <summary>解決した立ち絵を出し、話している側を明るく・大きくする。</summary>
        internal IEnumerator Set(ResolvedPortrait resolved)
        {
            if (_left == null)
                yield break;
            EnsureSlots();
            if (resolved.Sprite == null)
            {
                yield return FadeOutAll(Mathf.Max(0.12f, _fadeDuration * 0.75f), true);
                yield break;
            }

            var active = resolved.Side == DialoguePortraitSide.Left ? _left : _right;
            var inactive = resolved.Side == DialoguePortraitSide.Left ? _right : _left;
            _activeSide = resolved.Side;
            bool wasShown = resolved.Side == DialoguePortraitSide.Left ? _leftShown : _rightShown;
            // 表情の差し替えは登場扱いにしない(登場扱いだと演出が2回に分かれて見える)
            bool isNew = !wasShown;
            active.sprite = resolved.Sprite;
            active.enabled = true;
            SetOffset(resolved.Side, resolved.Offset);
            SetFloat(resolved.Side, resolved.FloatAmplitude, resolved.FloatPeriod);
            ApplySide(active, resolved.Side);
            if (resolved.Side == DialoguePortraitSide.Left)
                _leftShown = true;
            else
                _rightShown = true;

            Color activeTarget = TargetColor(resolved.Side, true);
            Color activeStart = isNew
                ? new Color(activeTarget.r, activeTarget.g, activeTarget.b, 0f)
                : active.color;
            float activeScaleStart = isNew
                ? _inactiveScale
                : Mathf.Abs(active.rectTransform.localScale.x);
            Color inactiveStart = inactive != null ? inactive.color : Color.white;
            float inactiveScaleStart =
                inactive != null ? Mathf.Abs(inactive.rectTransform.localScale.x) : _inactiveScale;
            var inactiveSide = Opposite(resolved.Side);
            float activeShiftStart = isNew ? 0f : ShiftOf(resolved.Side);
            float inactiveShiftStart = ShiftOf(inactiveSide);
            float duration = isNew ? _fadeDuration : _focusDuration;
            for (float elapsed = 0f; elapsed < duration; elapsed += FrameDelta())
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(0.01f, duration));
                active.color = Color.Lerp(activeStart, activeTarget, t);
                SetScale(active, resolved.Side, Mathf.Lerp(activeScaleStart, _activeScale, t));
                SetShift(active, resolved.Side, Mathf.Lerp(activeShiftStart, 0f, t));
                if (inactive != null && inactive.enabled)
                {
                    var target = TargetColor(inactiveSide, false);
                    inactive.color = Color.Lerp(inactiveStart, target, t);
                    SetScale(
                        inactive,
                        inactiveSide,
                        Mathf.Lerp(inactiveScaleStart, _inactiveScale, t)
                    );
                    SetShift(inactive, inactiveSide, Mathf.Lerp(inactiveShiftStart, 1f, t));
                }
                yield return null;
            }
            active.color = activeTarget;
            SetScale(active, resolved.Side, _activeScale);
            SetShift(active, resolved.Side, 0f);
            if (inactive != null && inactive.enabled)
            {
                inactive.color = TargetColor(inactiveSide, false);
                SetScale(inactive, inactiveSide, _inactiveScale);
                SetShift(inactive, inactiveSide, 1f);
            }
        }

        /// <summary>
        /// 立ち絵を、話している側(<paramref name="speaking"/>)か聞いている側(端へ寄せて小さく)としてすぐに置き(演出・ふよふよなし)、
        /// その立ち絵の Image を返す。立ち絵が画面のどこを覆うかを調べる、エディタのプレビュー用。画像が無ければ null。
        /// </summary>
        internal Image PlaceForPreview(string portraitKey, bool speaking)
        {
            var resolved = Resolve(portraitKey);
            if (_left == null || resolved.Sprite == null)
                return null;
            EnsureSlots();
            var image = resolved.Side == DialoguePortraitSide.Left ? _left : _right;
            image.sprite = resolved.Sprite;
            SetOffset(resolved.Side, resolved.Offset);
            SetFloat(resolved.Side, 0f, 1f);
            SetShift(image, resolved.Side, speaking ? 0f : 1f);
            SetScale(image, resolved.Side, speaking ? _activeScale : _inactiveScale);
            return image;
        }

        /// <summary>立ち絵キーが左右どちらに出るか(未登録のキーは既定の側)。</summary>
        internal DialoguePortraitSide SideOf(string portraitKey) => Resolve(portraitKey).Side;

        /// <summary>立ち絵の表示・非表示を切り替える。画像が無い側は出さない。</summary>
        public void SetVisible(DialoguePortraitSide side, bool visible)
        {
            var portrait = side == DialoguePortraitSide.Left ? _left : _right;
            if (portrait != null)
                portrait.enabled = visible && portrait.sprite != null;
        }

        /// <summary>立ち絵をその場で消し、まだ誰も出ていない状態に戻す。</summary>
        public void HideImmediate()
        {
            if (_left != null)
            {
                _left.enabled = false;
                _leftShown = false;
            }
            if (_right != null)
            {
                _right.enabled = false;
                _rightShown = false;
            }
            _leftShift = 0f;
            _rightShift = 0f;
        }

        /// <summary>その側の立ち絵が影(正体を隠した状態)になっているか。</summary>
        public bool IsObscured(DialoguePortraitSide side) =>
            side == DialoguePortraitSide.Left ? _leftObscured : _rightObscured;

        /// <summary>その側の立ち絵を影にする・戻す。表示中なら色をなめらかに変える。</summary>
        public IEnumerator SetObscured(
            DialoguePortraitSide side,
            bool obscured,
            float duration = 0.5f
        )
        {
            if (side == DialoguePortraitSide.Left)
                _leftObscured = obscured;
            else
                _rightObscured = obscured;

            EnsureSlots();
            var portrait = side == DialoguePortraitSide.Left ? _left : _right;
            if (portrait == null || !portrait.enabled)
                yield break;

            Color start = portrait.color;
            Color target = TargetColor(side, side == _activeSide);
            duration = Mathf.Max(0.01f, duration);
            for (float elapsed = 0f; elapsed < duration; elapsed += FrameDelta())
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                portrait.color = Color.Lerp(start, target, t);
                yield return null;
            }
            portrait.color = target;
        }

        // EditMode テストは Awake を通らないので、使う直前にも呼ぶ
        private void EnsureSlots()
        {
            if (_slotsReady || _left == null || _right == null)
                return;
            _leftBaseTopY = ResolveTopY(_left);
            _rightBaseTopY = ResolveTopY(_right);
            ApplySide(_right, DialoguePortraitSide.Right);
            _slotsReady = true;
        }

        /// <summary>出ている立ち絵をすべて消していく。<paramref name="shrink"/> なら少し縮めながら消す。</summary>
        internal IEnumerator FadeOutAll(float duration, bool shrink)
        {
            bool leftVisible = _left != null && _left.enabled;
            bool rightVisible = _right != null && _right.enabled;
            if (leftVisible || rightVisible)
            {
                Color leftStart = leftVisible ? _left.color : Color.clear;
                Color rightStart = rightVisible ? _right.color : Color.clear;
                float leftScale = leftVisible ? Mathf.Abs(_left.rectTransform.localScale.x) : 1f;
                float rightScale = rightVisible ? Mathf.Abs(_right.rectTransform.localScale.x) : 1f;
                duration = Mathf.Max(0.01f, duration);
                for (float elapsed = 0f; elapsed < duration; elapsed += FrameDelta())
                {
                    float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                    if (leftVisible)
                        FadeStep(_left, DialoguePortraitSide.Left, leftStart, leftScale, t, shrink);
                    if (rightVisible)
                        FadeStep(
                            _right,
                            DialoguePortraitSide.Right,
                            rightStart,
                            rightScale,
                            t,
                            shrink
                        );
                    yield return null;
                }
            }
            // 透明のまま有効にしておくと、次の会話で表示中とみなされて一瞬映るので、無効にする
            HideImmediate();
        }

        private void FadeStep(
            Image portrait,
            DialoguePortraitSide side,
            Color start,
            float startScale,
            float t,
            bool shrink
        )
        {
            portrait.color = new Color(start.r, start.g, start.b, start.a * (1f - t));
            if (shrink)
                SetScale(portrait, side, Mathf.Lerp(startScale, startScale * 0.96f, t));
        }

        private void ApplySide(Image portrait, DialoguePortraitSide side)
        {
            var rect = portrait.rectTransform;
            // 話していない側は、画面の外側へずらす(左は左へ、右は右へ)。
            float anchorX =
                side == DialoguePortraitSide.Left
                    ? _leftAnchorX - _leftShift * _inactiveShiftX
                    : _rightAnchorX + _rightShift * _inactiveShiftX;
            float baseTopY = side == DialoguePortraitSide.Left ? _leftBaseTopY : _rightBaseTopY;
            Vector2 offset = side == DialoguePortraitSide.Left ? _leftOffset : _rightOffset;
            rect.anchorMin = new Vector2(anchorX, rect.anchorMin.y);
            rect.anchorMax = new Vector2(anchorX, rect.anchorMax.y);
            rect.pivot = new Vector2(rect.pivot.x, 1f);
            Vector2 sway = side == DialoguePortraitSide.Left ? _leftFloat : _rightFloat;
            float floatY =
                sway.x > 0f
                    ? Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / Mathf.Max(0.1f, sway.y))
                        * sway.x
                    : 0f;
            rect.anchoredPosition = new Vector2(
                offset.x,
                baseTopY + offset.y + _portraitOffsetY + floatY
            );
        }

        private void SetScale(Image portrait, DialoguePortraitSide side, float magnitude)
        {
            var rect = portrait.rectTransform;
            rect.localScale = new Vector3(
                (side == DialoguePortraitSide.Left ? 1f : -1f) * magnitude,
                magnitude,
                rect.localScale.z
            );
        }

        private float ShiftOf(DialoguePortraitSide side) =>
            side == DialoguePortraitSide.Left ? _leftShift : _rightShift;

        // 端へ寄せる具合(0〜1)を決めて、位置に反映する。
        private void SetShift(Image portrait, DialoguePortraitSide side, float shift)
        {
            if (side == DialoguePortraitSide.Left)
                _leftShift = shift;
            else
                _rightShift = shift;
            ApplySide(portrait, side);
        }

        private void SetOffset(DialoguePortraitSide side, Vector2 offset)
        {
            if (side == DialoguePortraitSide.Left)
                _leftOffset = offset;
            else
                _rightOffset = offset;
        }

        private void SetFloat(DialoguePortraitSide side, float amplitude, float period)
        {
            var value = new Vector2(amplitude, period);
            if (side == DialoguePortraitSide.Left)
                _leftFloat = value;
            else
                _rightFloat = value;
        }

        private static float ResolveTopY(Image portrait)
        {
            var rect = portrait.rectTransform;
            return rect.anchoredPosition.y + (1f - rect.pivot.y) * rect.rect.height;
        }

        private static DialoguePortraitSide Opposite(DialoguePortraitSide side) =>
            side == DialoguePortraitSide.Left
                ? DialoguePortraitSide.Right
                : DialoguePortraitSide.Left;

        private Color TargetColor(DialoguePortraitSide side, bool active)
        {
            bool obscured = side == DialoguePortraitSide.Left ? _leftObscured : _rightObscured;
            if (obscured)
                return new Color(0.035f, 0.045f, 0.065f, 1f);
            if (active)
                return Color.white;
            return new Color(_inactiveBrightness, _inactiveBrightness, _inactiveBrightness, 1f);
        }

        private static float FrameDelta() => Mathf.Max(Time.unscaledDeltaTime, 1f / 60f);
    }
}
