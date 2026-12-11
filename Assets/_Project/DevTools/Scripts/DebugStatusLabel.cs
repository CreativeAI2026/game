using UnityEngine;

namespace CreativeAI.DevTools
{
    /// <summary>
    /// オンになっているデバッグ機能を、画面の左上に横一列で出す。
    /// 機能ごとに位置（左から何番目か）を固定して、同時にオンにしても重ならないようにする。
    /// </summary>
    internal static class DebugStatusLabel
    {
        public const int DialogueSkipSlot = 0;
        public const int FastDashSlot = 1;
        public const int OneHitKillSlot = 2;

        private const float Margin = 8f;
        private const float SlotWidth = 280f;
        private const float Height = 24f;

        /// <summary>指定した位置にラベルを描く。OnGUI の中から呼ぶ。</summary>
        public static void Draw(int slot, string text) =>
            GUI.Label(new Rect(Margin + slot * SlotWidth, Margin, SlotWidth, Height), text);
    }
}
