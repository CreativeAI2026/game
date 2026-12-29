using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 近づいた対象の操作プロンプトを1つだけ出す静的サービス。ワールド側(Gameplay)は UI を参照できないので、
    /// ワールド側は出す/消すだけ、UI 側は購読して描くだけにする。
    /// 最後に Show した対象が勝ち、<see cref="Hide"/> は自分が出しているときだけ消す。
    /// </summary>
    public static class InteractPromptService
    {
        /// <summary>いま出ている文(「扉を開ける」など)。何も出ていなければ null。</summary>
        public static string Label { get; private set; }

        /// <summary>いま出ている操作のキーの名前(「E」など)。無ければ null。</summary>
        public static string Key { get; private set; }

        // いまプロンプトを出している対象(重複表示の調停用)。
        private static object s_owner;

        /// <summary>出ているプロンプト(文・キー・色)が変わった。</summary>
        public static event System.Action Changed;

        /// <summary>いま出しているプロンプトを目立つ色で描くか(話を先へ進める操作)。</summary>
        public static bool Highlighted { get; private set; }

        /// <summary>プロンプトを出す。<paramref name="highlighted"/> が違うだけでも描き直させる。</summary>
        public static void Show(
            object owner,
            string label,
            string key = null,
            bool highlighted = false
        )
        {
            if (owner == null || string.IsNullOrEmpty(label))
                return;
            if (
                ReferenceEquals(s_owner, owner)
                && Label == label
                && Key == key
                && Highlighted == highlighted
            )
                return;
            s_owner = owner;
            Label = label;
            Key = key;
            Highlighted = highlighted;
            Changed?.Invoke();
        }

        /// <summary>自分が出しているプロンプトを消す(他人のものには触らない)。</summary>
        public static void Hide(object owner)
        {
            if (owner == null || !ReferenceEquals(s_owner, owner))
                return;
            s_owner = null;
            Label = null;
            Key = null;
            Highlighted = false;
            Changed?.Invoke();
        }

        /// <summary>購読者には通知せずに初期状態へ戻す。</summary>
        // Domain Reload を切った Editor で Play を繰り返したとき、前回の Play の値や購読を持ち越さないよう、Play 開始時に戻す
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetState()
        {
            s_owner = null;
            Label = null;
            Key = null;
            Highlighted = false;
            Changed = null;
        }
    }
}
