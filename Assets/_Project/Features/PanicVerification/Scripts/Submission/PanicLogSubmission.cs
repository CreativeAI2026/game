using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用ビルドの最後のシーンに置き、記録と録画を自動で送りながら、アンケートに答えてもらう。
    /// 戦闘のシーンを離れて記録のファイルが閉じてから送るため、専用のシーンにしている。
    /// 送れなかった時・送信先が入っていない時は、これまでどおり手で提出してもらう案内に切り替える。
    /// </summary>
    public sealed class PanicLogSubmission : MonoBehaviour
    {
        private PanicMessageScreen _screen;

        private void Start()
        {
            // 送っている間に別のウィンドウへ移っても止まらないようにする
            Application.runInBackground = true;
            _screen = new PanicMessageScreen(transform);
            StartCoroutine(Application.isEditor ? PreviewSurvey() : Run());
        }

        // エディターでは検証をしないので、アンケートの見た目を確かめられるだけにし、何も保存・送信しない
        private IEnumerator PreviewSurvey()
        {
            _screen.Show(
                "アンケートの見本はここまで",
                "エディターでは答えを保存せず、送りません。"
            );
            yield return AskSurvey(_ => { }, () => "（エディターでは送りません）");
        }

        private IEnumerator Run()
        {
            string directory = PanicLogLocation.PrepareDirectory();
            if (directory == null)
            {
                _screen.Show("記録がありません", "Enter を押すと終了します。");
                yield return WaitForKey(Key.Enter);
                Application.Quit();
                yield break;
            }

            PanicSubmissionTarget target = PanicSubmissionTarget.LoadFromBuild();
            PanicLogUploader uploader =
                target != null ? new PanicLogUploader(target, directory) : null;
            if (uploader != null)
                StartCoroutine(uploader.SendUnsent());

            if (!PanicSurveyFile.Exists(directory))
            {
                var file = new PanicSurveyFile(directory);
                yield return AskSurvey(file.Save, () => DescribeStatus(uploader));
            }

            if (uploader != null)
                yield return FinishSending(uploader);

            if (uploader != null && uploader.WasAccepted)
            {
                _screen.Show(
                    "記録を送りました",
                    "ご協力ありがとうございました。\n提出の作業は必要ありません。\n\nEnter を押すと終了します。"
                );
                yield return WaitForKey(Key.Enter);
            }
            else
            {
                yield return GuideManualSubmission(directory);
            }
            Application.Quit();
        }

        /// <summary>記録を送り終えるのを待ち、後から書かれたアンケートの答えも送る。失敗したら送り直すかを聞く。</summary>
        private IEnumerator FinishSending(PanicLogUploader uploader)
        {
            yield return ShowUntilSent(uploader);
            if (uploader.WasAccepted)
                yield return SendRest(uploader);

            while (!uploader.WasAccepted)
            {
                Debug.LogWarning($"[記録の送信] 送れませんでした: {uploader.Error}");
                _screen.Show(
                    "記録を送れませんでした",
                    $"<size=80%>{uploader.Error}</size>\n\n"
                        + "R … もう一度送る（続きから送ります）\n"
                        + "Enter … 自分で提出する"
                );
                Key pressed = Key.None;
                yield return WaitForKeys(key => pressed = key, Key.R, Key.Enter);
                if (pressed == Key.Enter)
                    yield break;
                yield return SendRest(uploader);
            }
        }

        private IEnumerator SendRest(PanicLogUploader uploader)
        {
            StartCoroutine(uploader.SendUnsent());
            yield return ShowUntilSent(uploader);
        }

        private IEnumerator ShowUntilSent(PanicLogUploader uploader)
        {
            while (uploader.IsBusy)
            {
                _screen.Show(
                    "記録を送っています",
                    $"{uploader.Progress}\n\n終わるまで、ゲームを閉じずにお待ちください。"
                );
                yield return null;
            }
        }

        private static string DescribeStatus(PanicLogUploader uploader)
        {
            if (uploader == null)
                return string.Empty;
            if (uploader.IsBusy)
                return $"記録を送っています　{uploader.Progress}　ゲームを閉じないでください";
            return uploader.WasAccepted
                ? "記録を送りました。アンケートの答えは最後に送ります"
                : "記録の送信が止まっています。アンケートの後に、もう一度送れます";
        }

        private IEnumerator GuideManualSubmission(string directory)
        {
            _screen.Show(
                "記録の提出をお願いします",
                "Enter を押すと、記録のフォルダを開いて終了します。\n"
                    + "フォルダを丸ごと、案内された共有ドライブへアップロードしてください。\n\n"
                    + $"<size=70%>{directory}</size>"
            );
            yield return WaitForKey(Key.Enter);
            Application.OpenURL(new Uri(directory).AbsoluteUri);
        }

        private static IEnumerator WaitForKey(Key key) => WaitForKeys(_ => { }, key);

        private static IEnumerator WaitForKeys(Action<Key> onPressed, params Key[] keys)
        {
            while (true)
            {
                // 前の画面で押したキーがそのまま効かないよう、次のフレームから見る
                yield return null;
                if (Keyboard.current == null)
                    continue;
                foreach (Key key in keys)
                {
                    if (!Keyboard.current[key].wasPressedThisFrame)
                        continue;
                    onPressed(key);
                    yield break;
                }
            }
        }

        private IEnumerator AskSurvey(
            Action<IReadOnlyList<PanicSurveyAnswer>> onAnswered,
            Func<string> getStatus
        )
        {
            var panel = gameObject.AddComponent<PanicSurveyPanel>();
            panel.Open(PanicSurveyQuestions.All, onAnswered);
            while (!panel.IsFinished)
            {
                panel.SetStatus(getStatus());
                yield return null;
            }
            Destroy(panel);
        }
    }
}
