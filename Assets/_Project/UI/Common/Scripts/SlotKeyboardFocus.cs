namespace CreativeAI.UI
{
    /// <summary>
    /// キーボード・パッドの上下左右で動かせる枠の持ち主を、画面全体で1つに決める。
    /// </summary>
    public static class SlotKeyboardFocus
    {
        private static object _focusedOwner;

        /// <summary>owner をフォーカスの持ち主にする。</summary>
        public static void Claim(object owner)
        {
            _focusedOwner = owner;
        }

        /// <summary>owner がフォーカスを持っているか。</summary>
        public static bool IsFocused(object owner)
        {
            return owner != null && ReferenceEquals(_focusedOwner, owner);
        }

        /// <summary>owner がフォーカスを持っていれば手放す。</summary>
        public static void Release(object owner)
        {
            if (IsFocused(owner))
                _focusedOwner = null;
        }
    }
}
