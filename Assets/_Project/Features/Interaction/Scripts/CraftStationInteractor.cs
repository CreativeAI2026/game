using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 合成装置に近づくと「合成する」を出し、キーで合成画面を開く。近接判定とプロンプトは <see cref="ProximityInteractor"/> が受け持つ。
    /// 合成画面の開閉は常駐の <see cref="UIManager"/> に任せる。
    /// チュートリアルで「合成しよう」と促したあと、まだ一度も合成していない間は、マップピンを出して「合成する」を金色にする。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CraftStationInteractor : ProximityInteractor
    {
        [Tooltip("プロンプトに出す文言。")]
        [SerializeField]
        private string _label = "合成する";

        [Tooltip(
            "このイベントを見終えたあと、まだ一度も合成していない間だけ、ピンと金色のプロンプトで合成を促す(任意)。"
        )]
        [SerializeField]
        private EventDefinition _guideAfterEvent;

        [Tooltip("ピンを出す位置(任意)。未設定ならこのオブジェクトの Collider の中心。")]
        [SerializeField]
        private Transform _pinPoint;

        private readonly EventPinHolder _pin = new();
        private LoopingSound _hum;

        /// <summary>ピンが出ているか。</summary>
        public bool PinVisible => _pin.Visible;

        protected override bool HasTarget => true;

        protected override string ActionLabel => _label;

        protected override bool HighlightsPrompt => IsGuiding();

        // 進行度やフラグが変わる通知が無い条件もあるので、毎フレーム見直す(生成は出るときの1回だけ)。
        private void LateUpdate() => RefreshPin();

        /// <summary>ピンを出す/消す。合成を促している間だけ出す。</summary>
        public void RefreshPin() => _pin.Refresh(IsGuiding(), this, _pinPoint, null);

        // 指定イベントを見終えていて、まだ合成していない。
        private bool IsGuiding()
        {
            var progress = SessionState.Current?.Progress;
            if (_guideAfterEvent == null || progress == null)
                return false;
            return progress.GetFlag(ProgressFlags.Seen(_guideAfterEvent.Id))
                    == ProgressFlags.SeenValue
                && progress.GetFlag(ProgressFlags.Crafted) != "1";
        }

        // 合成画面は常駐 UI にあるので、UIManager に開かせる(未生成なら何もしない)
        protected override void Perform()
        {
            if (UIManager.Instance != null)
                UIManager.Instance.Open(UIManager.UIId.Craft);
        }

        // 無効にしてから戻したときも鳴り直すよう、Start ではなく有効になるたびに鳴らす
        protected override void OnEnable()
        {
            base.OnEnable();
            if (!GameSounds.TryPick(s => s.CraftStationHum, out SoundCue cue))
                return;
            _hum ??= new LoopingSound(gameObject);
            _hum.Play(cue, this);
        }

        protected override void OnDisable()
        {
            _hum?.StopImmediately();
            _pin.Hide();
            base.OnDisable();
        }
    }
}
