using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.UI
{
    public enum DialoguePortraitSide
    {
        Left,
        Right,
    }

    /// <summary>会話キャラクターの表示名・立ち位置・表情スプライトの定義。シナリオ側は portrait キーだけを持つ。</summary>
    [CreateAssetMenu(
        fileName = "DialogueCharacter",
        menuName = "CreativeAI/Conversation/Character Definition"
    )]
    public sealed class DialogueCharacterDefinition : ScriptableObject
    {
        [Serializable]
        public struct Expression
        {
            public string PortraitKey;
            public Sprite Sprite;
            public Sprite Icon;
        }

        [SerializeField]
        private string _displayName;

        [SerializeField]
        private DialoguePortraitSide _side;

        [SerializeField]
        private Color _themeColor = new(0.75f, 0.9f, 1f, 1f);

        [SerializeField]
        [Tooltip("立ち絵スロット内でのキャラクター固有の表示位置補正")]
        private Vector2 _portraitOffset;

        [SerializeField]
        [Tooltip("立ち絵を上下にふよふよさせる振れ幅(px)。0 なら動かさない")]
        private float _floatAmplitude;

        [SerializeField]
        [Tooltip("ふよふよが1往復する秒数")]
        private float _floatPeriod = 3f;

        [SerializeField]
        private AudioClip _typingSound;

        [SerializeField]
        private Expression[] _expressions = Array.Empty<Expression>();

        public string DisplayName => _displayName;
        public DialoguePortraitSide Side => _side;
        public Color ThemeColor => _themeColor;
        public Vector2 PortraitOffset => _portraitOffset;
        public float FloatAmplitude => _floatAmplitude;
        public float FloatPeriod => _floatPeriod;
        public AudioClip TypingSound => _typingSound;
        public IReadOnlyList<Expression> Expressions => _expressions;

        public bool TryResolveVisual(string portraitKey, out Sprite sprite, out Sprite icon)
        {
            sprite = null;
            icon = null;
            if (string.IsNullOrEmpty(portraitKey) || _expressions == null)
                return false;

            foreach (var expression in _expressions)
            {
                if (expression.PortraitKey != portraitKey || expression.Sprite == null)
                    continue;

                sprite = expression.Sprite;
                icon = expression.Icon;
                return true;
            }

            return false;
        }
    }
}
