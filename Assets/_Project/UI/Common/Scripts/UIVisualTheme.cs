using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>コードから色を付ける UI で共通に使う色。</summary>
    public static class UIVisualTheme
    {
        /// <summary>ふつうの文字。</summary>
        public static readonly Color Ink = new Color32(219, 225, 244, 255);

        /// <summary>控えめな文字(押せないボタンの文字など)。</summary>
        public static readonly Color Muted = new Color32(178, 187, 225, 255);

        /// <summary>金色のボタンの上の文字。</summary>
        public static readonly Color ActionInk = new Color32(48, 34, 13, 255);

        /// <summary>選んでいないタブ。</summary>
        public static readonly Color Tab = new Color32(20, 36, 47, 255);

        /// <summary>選んでいるタブ(選んでいないタブより少し明るい)。</summary>
        public static readonly Color SelectedTab = new Color32(42, 64, 82, 255);
    }
}
