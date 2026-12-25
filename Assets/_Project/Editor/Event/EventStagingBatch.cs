using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>1つの場面を判定した結果。</summary>
    public sealed class ShotReport
    {
        /// <summary>結果を作る。</summary>
        public ShotReport(
            string eventId,
            string shotId,
            int part,
            List<string> issues,
            string imagePath
        )
        {
            EventId = eventId;
            ShotId = shotId;
            Part = part;
            Issues = issues;
            ImagePath = imagePath;
        }

        /// <summary>イベントの ID。</summary>
        public string EventId { get; }

        /// <summary>カメラの目印の ID。</summary>
        public string ShotId { get; }

        /// <summary>同じ camera.fix の中で何番目の場面か(1 から)。</summary>
        public int Part { get; }

        /// <summary>見つかった構図の問題(無ければ空)。</summary>
        public List<string> Issues { get; }

        /// <summary>書き出した画像のパス(書き出さなかったら null)。</summary>
        public string ImagePath { get; }
    }

    /// <summary>
    /// イベント演出プレビューの判定を、窓を開かずにまとめて回す。ルールでの置き直しと、場面ごとの画像の書き出しもできる。
    /// メニューと UnityMCP から呼ぶ。置き直した目印のシーンは保存しないので、確かめてから保存する。
    /// </summary>
    public static class EventStagingBatch
    {
        /// <summary>メニューから回したときの画像の置き場所(プロジェクトの直下から)。</summary>
        public const string ImageFolder = "Temp/EventStagingShots";

        /// <summary>
        /// ルールで置き直す場面の番号。置き直せる目印ごとに、映す人物(<paramref name="subjectsOf"/>)がいちばん多く出ている場面を選ぶ
        /// (同じ数なら先の場面)。途中で出てくる人が立ち絵の裏に入らないようにするため。
        /// 目印を最初に使う順に並べるので、前の目印を先に置き直し、180度ルールが置き直した後の位置を見る。
        /// </summary>
        public static IReadOnlyList<int> MomentsToSolve(
            IReadOnlyList<StagedMoment> moments,
            Func<string, bool> canSolve,
            Func<string, IReadOnlyList<string>> subjectsOf
        )
        {
            var picked = new List<int>();
            foreach (var shotId in moments.Select(m => m.ShotId).Distinct().Where(canSolve))
            {
                var subjects = subjectsOf(shotId);
                var best = -1;
                var bestCount = -1;
                for (var i = 0; i < moments.Count; i++)
                {
                    if (moments[i].ShotId != shotId)
                        continue;
                    var count = subjects.Count(moments[i].Actors.ContainsKey);
                    if (count > bestCount)
                        (best, bestCount) = (i, count);
                }
                picked.Add(best);
            }
            return picked;
        }

        /// <summary>場面の画像のファイル名。</summary>
        public static string ImageName(string eventId, string shotId, int part) =>
            $"{eventId}_{shotId}_{part}.png";

        /// <summary>
        /// イベントの場面をすべて判定する。<paramref name="resolve"/> なら、手置きでない目印をルールで置き直してから判定する。
        /// <paramref name="imageFolder"/> を渡すと、場面ごとの画像をそこへ書き出す。見つからないイベントの ID は警告して飛ばす。
        /// 小物シーンは、開いていなければ開いて、終わったら閉じる。
        /// </summary>
        public static IReadOnlyList<ShotReport> CheckEvents(
            IEnumerable<string> eventIds,
            bool resolve,
            string imageFolder
        )
        {
            var events = EventStagingSession.LoadEventAssets();
            var reports = new List<ShotReport>();
            var props = EventStagingSession.OpenPropScenes();
            using var session = new EventStagingSession(ConversationUiLayout.Load());
            try
            {
                foreach (var id in eventIds)
                {
                    var definition = events.FirstOrDefault(e => e.Id == id);
                    if (definition == null)
                    {
                        Debug.LogWarning($"[EventStaging] イベント '{id}' が見つかりません。");
                        continue;
                    }
                    session.Load(definition);
                    if (resolve)
                        foreach (var i in MomentsToSolve(session.Moments, CanSolve, SubjectsOf))
                        {
                            session.Show(i);
                            session.Solve(i);
                        }
                    for (var i = 0; i < session.Moments.Count; i++)
                    {
                        var moment = session.Moments[i];
                        session.Show(i);
                        var issues = session.Check(i);
                        string image = null;
                        if (imageFolder != null)
                        {
                            image = Path.Combine(
                                imageFolder,
                                ImageName(id, moment.ShotId, moment.Part)
                            );
                            if (!session.SaveImage(i, image))
                                image = null;
                        }
                        reports.Add(new ShotReport(id, moment.ShotId, moment.Part, issues, image));
                    }
                }
            }
            finally
            {
                EventStagingSession.ClosePropScenes(props);
            }
            return reports;
        }

        private static bool CanSolve(string shotId)
        {
            var point = EventStagingScene.FindShot(shotId);
            return point != null && point.Framing != ShotFraming.Manual;
        }

        private static IReadOnlyList<string> SubjectsOf(string shotId)
        {
            var point = EventStagingScene.FindShot(shotId);
            return point != null ? point.Subjects : Array.Empty<string>();
        }

        /// <summary>結果を、場面ごとに1行の文にする(問題があれば行の後ろに続ける)。</summary>
        public static string Summarize(IEnumerable<ShotReport> reports)
        {
            var text = new StringBuilder();
            foreach (var r in reports)
            {
                var mark = r.Issues.Count == 0 ? "✓" : $"⚠{r.Issues.Count}";
                text.Append($"{mark} {r.EventId} / {r.ShotId} ({r.Part})");
                if (r.Issues.Count > 0)
                    text.Append(": ").Append(string.Join(" / ", r.Issues));
                text.AppendLine();
            }
            return text.ToString();
        }

        [MenuItem("Tools/CreativeAI/イベント演出/全部判定")]
        private static void CheckAllMenu() => RunMenu(false);

        [MenuItem("Tools/CreativeAI/イベント演出/全部解き直す")]
        private static void SolveAllMenu() => RunMenu(true);

        private static void RunMenu(bool resolve)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[EventStaging] Play 中は使えません。止めてから回してください。");
                return;
            }
            var ids = EventStagingSession.LoadEventAssets().Select(e => e.Id).ToList();
            var reports = CheckEvents(ids, resolve, ImageFolder);
            var bad = reports.Count(r => r.Issues.Count > 0);
            Debug.Log(
                $"[EventStaging] {reports.Count} 場面を調べ、{bad} 場面に問題。画像: {ImageFolder}"
                    + (resolve ? "(置き直した目印のシーンは、確かめてから保存する)" : "")
                    + "\n"
                    + Summarize(reports)
            );
        }
    }
}
