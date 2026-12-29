using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.InputSystem;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用ビルドの最初のシーンに置き、遊ぶ順番を決めて始める（<see cref="PanicVerificationFlow"/>）。
    /// どちらのボスから遊ぶかは無作為に決め、ボスごとに決めた回数ずつ続けて戦う（例：1回ずつなら クラゲ → TBoss）。
    /// 全員が同じボスから始めると、後に遊ぶボスほど慣れた状態になり、ボスの違いと慣れの影響を見分けられないため。
    /// 画面の録画と記録を自動で送るので、始める前にそのことを伝え、Enter を押してもらってから始める。
    /// どちらから始めたかは、各記録の情報ファイル（シーン名と記録開始の日時）で分かる。
    /// </summary>
    public sealed class PanicVerificationBoot : MonoBehaviour
    {
        [Tooltip("最初の戦闘の前に1回だけ入る、操作の練習のシーン名")]
        [SerializeField]
        private string _practiceSceneName = "PanicVerify_Practice";

        [Tooltip("戦うボスのシーン名。順番はこの中から無作為に決める")]
        [SerializeField]
        private string[] _bossSceneNames = { "PanicVerify_TBoss", "PanicVerify_Kurage" };

        [Tooltip(
            "ボスごとに続けて戦う回数。1戦3〜4分かかり、増やすと飽きられ、慣れて焦らなくなり、送る量も増える"
        )]
        [SerializeField]
        [Min(1)]
        private int _fightsPerBoss = 1;

        // 何を測っているかは伝えず（遊び方が変わるため）、何を残してどこへ送るかだけを伝える
        private const string NoticeTitle = "はじめに";
        private const string NoticeBody =
            "このテストでは、戦闘中のゲーム画面の録画、ゲーム内の記録、質問への答えを保存し、\n"
            + "最後の戦闘の後に、テスト担当者の Google ドライブへ自動で送ります。\n"
            + "名前や、このゲーム以外のファイル・画面は送りません。\n\n"
            + "Enter を押すと、操作の練習から始まります。やめる時は Esc を押してください。";

        private void Start()
        {
            Assert.IsTrue(
                _bossSceneNames.Length > 0,
                $"{name}: 戦うボスのシーンが設定されていません"
            );
            new PanicMessageScreen(transform).Show(NoticeTitle, NoticeBody);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                Application.Quit();
            }
            else if (keyboard.enterKey.wasPressedThisFrame)
            {
                PanicVerificationFlow.Start(
                    _practiceSceneName,
                    BuildSequence(_bossSceneNames, _fightsPerBoss, new System.Random())
                );
            }
        }

        /// <summary>ボスの並びを無作為に入れ替え、ボスごとに決めた回数ずつ続けて並べた順番を返す。</summary>
        public static string[] BuildSequence(
            IReadOnlyList<string> bossSceneNames,
            int fightsPerBoss,
            System.Random random
        )
        {
            var bosses = new List<string>(bossSceneNames);
            for (int i = bosses.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (bosses[i], bosses[j]) = (bosses[j], bosses[i]);
            }

            var sequence = new List<string>();
            foreach (string boss in bosses)
            {
                for (int k = 0; k < fightsPerBoss; k++)
                    sequence.Add(boss);
            }
            return sequence.ToArray();
        }
    }
}
