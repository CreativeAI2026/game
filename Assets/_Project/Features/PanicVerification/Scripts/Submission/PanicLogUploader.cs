using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 記録のフォルダのうち、まだ送っていないファイルを受付口へ順に送る。画面は持たず、進み具合と結果だけを返す。
    /// </summary>
    public sealed class PanicLogUploader
    {
        /// <summary>
        /// 1つの zip に入れる大きさの上限。Apps Script が一度に受け取れる大きさは公式の資料に無いので控えめにし、
        /// 送信先のウィンドウの「接続を確かめる」で同じ大きさを実際に送って確かめる。
        /// </summary>
        public const int MaxPartBytes = 6 * 1024 * 1024;

        private const int MaxTries = 3;

        // 送り直すまでの待ち時間（秒）。回を重ねるごとに、この倍数だけ長く待つ
        private const float RetryWaitSeconds = 4f;

        private const double BytesPerMegabyte = 1024 * 1024;
        private const string FailedToReadMessage = "記録のファイルを読めませんでした";

        private readonly PanicSubmissionTarget _target;
        private readonly string _directory;
        private double _sentBytes;
        private long _totalBytes;

        public PanicLogUploader(PanicSubmissionTarget target, string directory)
        {
            _target = target;
            _directory = directory;
        }

        /// <summary>送っている最中か。</summary>
        public bool IsBusy { get; private set; }

        /// <summary>最後に送った時、残らず届いたか。</summary>
        public bool WasAccepted { get; private set; }

        /// <summary>届かなかった理由。</summary>
        public string Error { get; private set; }

        /// <summary>画面に出す進み具合（例: 40%（24 / 60 MB））。</summary>
        public string Progress
        {
            get
            {
                double percent = _totalBytes > 0 ? _sentBytes / _totalBytes * 100 : 0;
                return $"{percent:0}%（{_sentBytes / BytesPerMegabyte:0} / {_totalBytes / BytesPerMegabyte:0} MB）";
            }
        }

        /// <summary>
        /// まだ送っていない分を全部送る。始めた時点であるファイルだけを送るので、後から増えた分はもう一度呼んで送る。
        /// </summary>
        public IEnumerator SendUnsent()
        {
            IsBusy = true;
            WasAccepted = false;
            yield return SendParts();
            IsBusy = false;
        }

        private IEnumerator SendParts()
        {
            string participantId = PanicParticipantId.GetOrCreate(_directory);
            PanicSubmissionHistory history;
            List<PanicSubmissionPart> parts;
            try
            {
                history = new PanicSubmissionHistory(_directory);
                parts = PanicSubmissionPackager.Plan(
                    _directory,
                    history.ExcludedFiles,
                    MaxPartBytes
                );
            }
            catch (Exception e) when (IsFileError(e))
            {
                Error = $"{FailedToReadMessage}: {e.Message}";
                yield break;
            }

            _sentBytes = 0;
            _totalBytes = 0;
            foreach (PanicSubmissionPart part in parts)
                _totalBytes += part.Bytes;

            // 何個中の何個目かを名前に入れ、届いた側で抜けに気付けるようにする
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            long finishedBytes = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                string fileName = $"{stamp}_{i + 1:000}of{parts.Count:000}.zip";
                yield return SendPart(participantId, fileName, parts[i], finishedBytes);
                if (!WasAccepted)
                    yield break;

                finishedBytes += parts[i].Bytes;
                _sentBytes = finishedBytes;
                try
                {
                    history.MarkSent(parts[i]);
                }
                catch (Exception e) when (IsFileError(e))
                {
                    // 控えが残せなくても送れてはいる。次に送る時に同じ分をもう一度送るだけ
                    Debug.LogWarning($"[記録の送信] 送信済みの控えを書けません: {e.Message}");
                }
            }
            WasAccepted = true;
        }

        private IEnumerator SendPart(
            string participantId,
            string fileName,
            PanicSubmissionPart part,
            long finishedBytes
        )
        {
            WasAccepted = false;
            int zipBytes = 0;
            Task<byte[]> packing = Task.Run(() =>
            {
                byte[] zip = PanicSubmissionPackager.Zip(_directory, part);
                zipBytes = zip.Length;
                return PanicSubmissionRequest.BuildBody(
                    _target.Passphrase,
                    participantId,
                    fileName,
                    zip,
                    isTest: false
                );
            });
            while (!packing.IsCompleted)
                yield return null;
            if (packing.IsFaulted)
            {
                Error = $"{FailedToReadMessage}: {packing.Exception.GetBaseException().Message}";
                yield break;
            }

            for (int attempt = 1; attempt <= MaxTries; attempt++)
            {
                using UnityWebRequest request = PanicSubmissionRequest.Create(
                    _target.Url,
                    packing.Result
                );
                UnityWebRequestAsyncOperation sending = request.SendWebRequest();
                while (!sending.isDone)
                {
                    // 送り始める前は負の値が返る
                    _sentBytes = finishedBytes + part.Bytes * Mathf.Max(0f, request.uploadProgress);
                    yield return null;
                }

                PanicSubmissionResult result = PanicSubmissionRequest.ReadResult(request, zipBytes);
                WasAccepted = result.IsAccepted;
                Error = result.Error;
                if (result.IsAccepted || !result.CanRetry)
                    yield break;

                if (attempt < MaxTries)
                    yield return new WaitForSecondsRealtime(RetryWaitSeconds * attempt);
            }
        }

        private static bool IsFileError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException;
    }
}
