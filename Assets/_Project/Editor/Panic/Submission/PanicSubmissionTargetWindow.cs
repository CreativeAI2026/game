using System;
using System.IO;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// 焦り度検証用ビルドが記録を送る先（Apps Script の受付口）を設定するウィンドウ。
    /// 受付口のコードのコピー、URL の保存、接続の確認ができる。設定は自分の PC の UserSettings に置き、git には入れない。
    /// </summary>
    public sealed class PanicSubmissionTargetWindow : EditorWindow
    {
        /// <summary>保存した送信先のファイル（プロジェクトからの相対パス）。</summary>
        public const string SettingsPath = "UserSettings/PanicSubmissionTarget.json";
        private const string ReceiverPath =
            "Assets/_Project/Editor/Panic/Submission/SubmissionReceiver.txt";
        private const string PassphrasePlaceholder = "__PASSPHRASE__";

        // 接続の確認で名乗る参加者 ID。確認では保存されないので、実際の参加者とは混ざらない
        private const string TestParticipantId = "000000";
        private const string TestFileName = "connection_test.zip";

        private string _url = string.Empty;
        private string _passphrase = string.Empty;
        private string _message = string.Empty;
        private MessageType _messageType = MessageType.Info;
        private UnityWebRequest _testRequest;

        /// <summary>保存してある送信先。設定していなければ null。</summary>
        public static PanicSubmissionTarget LoadSaved() => PanicSubmissionTarget.Load(SettingsPath);

        [MenuItem("Tools/CreativeAI/Build/焦り度検証用ビルドの送信先…")]
        private static void Open() => GetWindow<PanicSubmissionTargetWindow>("記録の送信先").Show();

        private void OnEnable()
        {
            minSize = new Vector2(460f, 300f);
            PanicSubmissionTarget saved = LoadSaved();
            // 合言葉は人が覚える必要がないので、推測できない文字列を自動で決める
            _passphrase = saved != null ? saved.Passphrase : LoadOrCreatePassphrase();
            _url = saved != null ? saved.Url : string.Empty;
        }

        private void OnDisable()
        {
            _testRequest?.Dispose();
            _testRequest = null;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("1. 受付口を作る", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "コードをコピーして Apps Script に貼り付け、公開します（手順は SubmissionSetup.md）。",
                EditorStyles.wordWrappedLabel
            );
            if (GUILayout.Button("受付口のコードをコピー（合言葉入り）"))
                CopyReceiver();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("2. 公開した URL を入れる", EditorStyles.boldLabel);
            _url = EditorGUILayout.TextField("ウェブアプリの URL", _url);

            var target = new PanicSubmissionTarget(_url, _passphrase);
            if (!target.IsValid)
            {
                EditorGUILayout.HelpBox(
                    "https://script.google.com/ で始まり /exec で終わる URL を入れてください。",
                    MessageType.None
                );
            }

            using (new EditorGUI.DisabledScope(!target.IsValid || _testRequest != null))
            {
                if (GUILayout.Button("保存して接続を確かめる"))
                {
                    target.Save(SettingsPath);
                    StartTest(target);
                }
            }

            if (!string.IsNullOrEmpty(_message))
                EditorGUILayout.HelpBox(_message, _messageType);
        }

        private void CopyReceiver()
        {
            string code = File.ReadAllText(ReceiverPath);
            EditorGUIUtility.systemCopyBuffer = code.Replace(PassphrasePlaceholder, _passphrase);
            ShowMessage(
                "コピーしました。コードには合言葉が入っているので、人に見せないでください。",
                MessageType.Info
            );
        }

        // 本番の1つ分と同じ大きさを送り、受付口が受け取れるかまで確かめる（受付口は保存しない）
        private void StartTest(PanicSubmissionTarget target)
        {
            var dummy = new byte[PanicLogUploader.MaxPartBytes];
            byte[] body = PanicSubmissionRequest.BuildBody(
                target.Passphrase,
                TestParticipantId,
                TestFileName,
                dummy,
                isTest: true
            );
            double startedAt = EditorApplication.timeSinceStartup;
            _testRequest = PanicSubmissionRequest.Create(target.Url, body);
            ShowMessage("確かめています…", MessageType.Info);
            _testRequest.SendWebRequest().completed += _ => FinishTest(dummy.Length, startedAt);
        }

        private void FinishTest(int sentBytes, double startedAt)
        {
            // 確かめている間にウィンドウを閉じた
            if (_testRequest == null)
                return;

            PanicSubmissionResult result = PanicSubmissionRequest.ReadResult(
                _testRequest,
                sentBytes
            );
            _testRequest.Dispose();
            _testRequest = null;

            double seconds = EditorApplication.timeSinceStartup - startedAt;
            if (result.IsAccepted)
            {
                ShowMessage(
                    $"つながりました。{sentBytes / (1024 * 1024)}MB を送るのに {seconds:0} 秒かかりました。\n"
                        + "この後に書き出すビルドから、記録が自動で届きます。",
                    MessageType.Info
                );
            }
            else
            {
                ShowMessage($"つながりませんでした: {result.Error}", MessageType.Error);
            }
            Repaint();
        }

        private void ShowMessage(string message, MessageType type)
        {
            _message = message;
            _messageType = type;
        }

        // URL を入れる前にウィンドウを閉じても、貼り付けたコードと合言葉がずれないよう、決めた時に保存しておく
        private static string LoadOrCreatePassphrase()
        {
            const string key = "CreativeAI.PanicSubmission.Passphrase";
            string saved = EditorUserSettings.GetConfigValue(key);
            if (!string.IsNullOrEmpty(saved))
                return saved;

            string created = Guid.NewGuid().ToString("N");
            EditorUserSettings.SetConfigValue(key, created);
            return created;
        }
    }
}
