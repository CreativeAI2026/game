using System;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 受付口（Apps Script の SubmissionReceiver）との1回のやり取りの形。
    /// Apps Script はファイルをそのまま受け取れないので、zip を文字（Base64）に直して JSON に入れる。
    /// </summary>
    public static class PanicSubmissionRequest
    {
        // 上りの遅い回線（約1Mbps）でも1つ分を送り切れる長さ（秒）
        private const int TimeoutSeconds = 300;

        /// <summary>送る本文を作る。大きいので別スレッドから呼んでよい。</summary>
        /// <param name="isTest">true なら受付口は保存せず、届いた大きさだけを返す。</param>
        public static byte[] BuildBody(
            string passphrase,
            string participantId,
            string fileName,
            byte[] zip,
            bool isTest
        )
        {
            var content = new Content
            {
                passphrase = passphrase,
                participantId = participantId,
                fileName = fileName,
                data = Convert.ToBase64String(zip),
                isTest = isTest,
            };
            return Encoding.UTF8.GetBytes(JsonUtility.ToJson(content));
        }

        /// <summary>送る要求を作る。使い終わったら呼ぶ側が Dispose する。</summary>
        public static UnityWebRequest Create(string url, byte[] body) =>
            new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(body) { contentType = "application/json" },
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };

        /// <summary>終わった要求の結果を読む。</summary>
        public static PanicSubmissionResult ReadResult(UnityWebRequest request, int sentBytes) =>
            request.result == UnityWebRequest.Result.Success
                ? ReadReply(request.downloadHandler.text, sentBytes)
                : PanicSubmissionResult.Retryable(request.error);

        /// <summary>
        /// 受付口の返事を読む。通信が成功しても、受付口が動いていない時は Google の案内ページ（HTML）が返るので、
        /// 決めた形の返事で、送った大きさと一致した時だけ届いたとみなす。
        /// </summary>
        public static PanicSubmissionResult ReadReply(string text, int sentBytes)
        {
            Reply reply;
            try
            {
                reply = JsonUtility.FromJson<Reply>(text);
            }
            catch (ArgumentException)
            {
                reply = null;
            }

            if (reply == null)
                return PanicSubmissionResult.Retryable("受付口から決めた形の返事がありません");
            if (!reply.ok)
            {
                return reply.fatal
                    ? PanicSubmissionResult.Refused(reply.error)
                    : PanicSubmissionResult.Retryable(reply.error);
            }
            return reply.bytes == sentBytes
                ? PanicSubmissionResult.Accepted
                : PanicSubmissionResult.Retryable(
                    $"届いた大きさが違います（送った {sentBytes} / 届いた {reply.bytes}）"
                );
        }

        // 名前は受付口のスクリプトが読む JSON の項目名と揃える
        [Serializable]
        private sealed class Content
        {
            public string passphrase;
            public string participantId;
            public string fileName;
            public string data;
            public bool isTest;
        }

        [Serializable]
        private sealed class Reply
        {
            public bool ok;
            public bool fatal;
            public int bytes;
            public string error;
        }
    }
}
