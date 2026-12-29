namespace CreativeAI.Gameplay
{
    /// <summary>1つ送った結果。</summary>
    public readonly struct PanicSubmissionResult
    {
        private PanicSubmissionResult(bool isAccepted, bool canRetry, string error)
        {
            IsAccepted = isAccepted;
            CanRetry = canRetry;
            Error = error;
        }

        /// <summary>届いて保存された。</summary>
        public bool IsAccepted { get; }

        /// <summary>送り直せば通るかもしれない失敗か（回線の途切れなど）。合言葉違いなどは false。</summary>
        public bool CanRetry { get; }

        /// <summary>失敗した理由。</summary>
        public string Error { get; }

        public static PanicSubmissionResult Accepted =>
            new PanicSubmissionResult(true, false, string.Empty);

        public static PanicSubmissionResult Retryable(string error) =>
            new PanicSubmissionResult(false, true, error);

        public static PanicSubmissionResult Refused(string error) =>
            new PanicSubmissionResult(false, false, error);
    }
}
