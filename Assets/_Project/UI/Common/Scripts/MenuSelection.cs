using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace CreativeAI.UI
{
    /// <summary>
    /// タイトル・ゲームオーバーのメニューの選び方(押せない項目を飛ばして動かす)と、決定入力の判定。
    /// </summary>
    public static class MenuSelection
    {
        /// <summary>
        /// <paramref name="current"/> から <paramref name="step"/>(+1 で下、-1 で上)の向きに、押せる項目へ動かした番号を返す。
        /// 端を越えたら反対側へ回る。他に押せる項目が無ければ <paramref name="current"/> のまま。
        /// 押せる項目が1つも無ければ -1。
        /// </summary>
        public static int Move(IReadOnlyList<bool> interactable, int current, int step)
        {
            int count = interactable.Count;
            for (int i = 1; i <= count; i++)
            {
                int candidate = ((current + step * i) % count + count) % count;
                if (interactable[candidate])
                    return candidate;
            }
            return -1;
        }

        /// <summary>この瞬間に決定キー・決定ボタンが押されたか。</summary>
        public static bool WasSubmitPressed()
        {
            var keyboard = Keyboard.current;
            if (
                keyboard != null
                && (
                    keyboard.enterKey.wasPressedThisFrame
                    || keyboard.numpadEnterKey.wasPressedThisFrame
                    || keyboard.spaceKey.wasPressedThisFrame
                )
            )
                return true;

            // パッドは Switch Pro の配置なので、決定は右のボタン(A)
            var gamepad = Gamepad.current;
            return gamepad != null && gamepad.buttonEast.wasPressedThisFrame;
        }
    }
}
