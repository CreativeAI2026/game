using System.Collections.Generic;
using System.Linq;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 読んだ会話の行(行の ID)の記録(<see cref="SessionState"/> が持つ)。会話UIが既読の行を早送りするのに使い、
    /// セーブでは SaveService が保存し LoadService が復元する。
    /// </summary>
    public sealed class DialogueReadLines
    {
        private readonly HashSet<string> _ids = new();

        /// <summary>読んだ行か。</summary>
        public bool Contains(string lineId) => lineId != null && _ids.Contains(lineId);

        /// <summary>読んだことを記録する。ID が空なら何もしない。</summary>
        public void Add(string lineId)
        {
            if (!string.IsNullOrEmpty(lineId))
                _ids.Add(lineId);
        }

        /// <summary>セーブ用の写し。並びを固定して差分を安定させる。</summary>
        public List<string> Snapshot() =>
            _ids.OrderBy(id => id, System.StringComparer.Ordinal).ToList();

        /// <summary>記録をまるごと差し替える(null は空と同じ)。</summary>
        public void Restore(IEnumerable<string> lineIds)
        {
            _ids.Clear();
            if (lineIds == null)
                return;
            foreach (var id in lineIds)
                Add(id);
        }
    }
}
