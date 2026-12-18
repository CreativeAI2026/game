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
        /// <summary>いま出ているラベル。何も出ていなければ null。</summary>
        public static string Label { get; private set; }

        /// <summary>いまプロンプトを出している対象(重複表示の調停用)。</summary>
        public static object Owner { get; private set; }

        /// <summary>ラベルが変わった(消えた場合は null)。</summary>
        public static event System.Action<string> LabelChanged;

        /// <summary>いま出しているプロンプトを目立つ色で描くか(話を先へ進める操作)。</summary>
        public static bool Highlighted { get; private set; }

        /// <summary>プロンプトを出す。<paramref name="highlighted"/> が違うだけでも描き直させる。</summary>
        public static void Show(object owner, string label, bool highlighted = false)
        {
            if (owner == null || string.IsNullOrEmpty(label))
                return;
            if (ReferenceEquals(Owner, owner) && Label == label && Highlighted == highlighted)
                return;
            Owner = owner;
            Label = label;
            Highlighted = highlighted;
            LabelChanged?.Invoke(Label);
        }

        /// <summary>自分が出しているプロンプトを消す(他人のものには触らない)。</summary>
        public static void Hide(object owner)
        {
            if (owner == null || !ReferenceEquals(Owner, owner))
                return;
            Owner = null;
            Label = null;
            Highlighted = false;
            LabelChanged?.Invoke(null);
        }

        /// <summary>購読者には通知せずに初期状態へ戻す。</summary>
        // Domain Reload を切った Editor で Play を繰り返したとき、前回の Play の値や購読を持ち越さないよう、Play 開始時に戻す
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetState()
        {
            Owner = null;
            Label = null;
            Highlighted = false;
            LabelChanged = null;
        }
    }
}
