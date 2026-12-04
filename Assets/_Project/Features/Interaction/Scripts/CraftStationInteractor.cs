using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 合成装置に近づくと「合成する」を出し、キーで合成画面を開く。近接判定とプロンプトは <see cref="ProximityInteractor"/> が受け持つ。
    /// 合成画面の開閉は常駐の <see cref="UIManager"/> に任せる。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CraftStationInteractor : ProximityInteractor
    {
        [Tooltip("プロンプトに出す文言。")]
        [SerializeField]
        private string _label = "合成する";

        private LoopingSound _hum;

        protected override bool HasTarget => true;

        protected override string ActionLabel => _label;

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
            base.OnDisable();
        }
    }
}
