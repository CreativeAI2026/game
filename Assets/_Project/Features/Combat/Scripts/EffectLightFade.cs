using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// エフェクトに付けた Light を、有効になった瞬間に最大の明るさで点け、曲線に沿って消していく。
    /// EffectPool で使い回すエフェクトは表示のたびに有効になるので、毎回最初から光る。
    /// 消え終わったら Light を切り、描画の負担を残さない。
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class EffectLightFade : MonoBehaviour
    {
        [Tooltip("光っている時間（秒）")]
        [SerializeField, Min(0.01f)]
        private float _duration = 0.6f;

        [Tooltip("明るさの変化（横軸 0〜1 が経過の割合、縦軸が Light の Intensity に掛ける割合）")]
        [SerializeField]
        private AnimationCurve _intensityOverTime = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

        private Light _light;
        private float _maxIntensity;
        private float _elapsed;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _maxIntensity = _light.intensity;
            Assert.IsTrue(_maxIntensity > 0f, $"{name}: Light の Intensity が 0 です");
        }

        private void OnEnable()
        {
            _elapsed = 0f;
            _light.enabled = true;
            _light.intensity = _maxIntensity * _intensityOverTime.Evaluate(0f);
        }

        private void Update()
        {
            // 消え終わってもこのコンポーネントは切らない（切ると使い回しで再表示された時に OnEnable が呼ばれない）
            if (!_light.enabled)
                return;

            _elapsed += Time.deltaTime;
            float progress = _elapsed / _duration;
            if (progress >= 1f)
            {
                _light.enabled = false;
                return;
            }
            _light.intensity = _maxIntensity * _intensityOverTime.Evaluate(progress);
        }
    }
}
