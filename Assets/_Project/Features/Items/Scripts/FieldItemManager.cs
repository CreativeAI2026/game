using System.Collections.Generic;
using System.Linq;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// フィールドで拾い済みのアイテム(<see cref="FieldItemPickup.PickupId"/>)の記録(<see cref="SessionState"/> が持つ)。
    /// シーンを移ってもフィールドに戻さず、セーブでは SaveService が保存し LoadService が復元する
    /// (「続きから」はセーブ時点に戻すので、セーブ後に拾ったものはまた置かれる)。
    /// </summary>
    public sealed class FieldItemManager
    {
        private readonly HashSet<string> _pickedIds = new();

        /// <summary>拾い済みか。識別子が空(未採番)なら常に false。</summary>
        public bool IsPicked(string pickupId) =>
            !string.IsNullOrEmpty(pickupId) && _pickedIds.Contains(pickupId);

        /// <summary>拾ったことを記録する。識別子が空(未採番)なら何もしない。</summary>
        public void MarkPicked(string pickupId)
        {
            if (!string.IsNullOrEmpty(pickupId))
                _pickedIds.Add(pickupId);
        }

        /// <summary>セーブ用の写し。並びを固定して差分を安定させる。</summary>
        public List<string> Snapshot() =>
            _pickedIds.OrderBy(id => id, System.StringComparer.Ordinal).ToList();

        /// <summary>記録をまるごと差し替える(null は空と同じ)。</summary>
        public void Restore(IEnumerable<string> pickupIds)
        {
            _pickedIds.Clear();
            if (pickupIds == null)
                return;
            foreach (var id in pickupIds)
                MarkPicked(id);
        }
    }
}
