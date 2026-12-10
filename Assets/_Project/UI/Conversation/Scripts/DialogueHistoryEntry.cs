using UnityEngine;

namespace CreativeAI.UI
{
    internal enum DialogueHistoryEntryKind
    {
        Dialogue,
        Choice,
        Narration,
        RewardItem,
        RewardWeapon,
    }

    internal readonly struct DialogueHistoryEntry
    {
        public DialogueHistoryEntry(
            string speaker,
            string body,
            Sprite portrait,
            DialoguePortraitSide side,
            bool portraitObscured,
            int sequence
        )
        {
            Speaker = speaker;
            Body = body;
            Portrait = portrait;
            Side = side;
            PortraitObscured = portraitObscured;
            Kind = string.IsNullOrWhiteSpace(speaker)
                ? DialogueHistoryEntryKind.Narration
                : DialogueHistoryEntryKind.Dialogue;
            ChoiceList = string.Empty;
            Sequence = sequence;
        }

        public DialogueHistoryEntry(string selectedChoice, string choiceList, int sequence)
        {
            Speaker = string.Empty;
            Body = selectedChoice;
            Portrait = null;
            Side = DialoguePortraitSide.Left;
            PortraitObscured = false;
            Kind = DialogueHistoryEntryKind.Choice;
            ChoiceList = choiceList;
            Sequence = sequence;
        }

        public DialogueHistoryEntry(string rewardText, bool weapon, int sequence)
        {
            Speaker = string.Empty;
            Body = rewardText;
            Portrait = null;
            Side = DialoguePortraitSide.Left;
            PortraitObscured = false;
            Kind = weapon
                ? DialogueHistoryEntryKind.RewardWeapon
                : DialogueHistoryEntryKind.RewardItem;
            ChoiceList = string.Empty;
            Sequence = sequence;
        }

        public string Speaker { get; }
        public string Body { get; }
        public Sprite Portrait { get; }
        public DialoguePortraitSide Side { get; }
        public bool PortraitObscured { get; }
        public DialogueHistoryEntryKind Kind { get; }
        public int Sequence { get; }

        /// <summary>選択肢の行だけ使う。出ていた候補をすべて並べた文(選んだものに ✓ を付ける)。</summary>
        public string ChoiceList { get; }
    }
}
