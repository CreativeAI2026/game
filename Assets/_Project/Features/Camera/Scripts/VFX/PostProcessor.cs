using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CreativeAI.VisualTeam
{
    /// <summary>
    /// sourceをもとにシーンにPostProcessをかける
    /// </summary>
    public class PostProcessor : MonoBehaviour
    {
        [SerializeField, Min(0f)]
        private float gain;

        [SerializeField]
        private Emotion source;

        [SerializeField]
        private Volume target;

        private Vignette vignette;
        private ColorAdjustments colorAdjustments;
        private DepthOfField depth;

        private Pulse pulse;

        void Awake()
        {
            this.target.profile.TryGet(out this.vignette);
            this.target.profile.TryGet(out this.colorAdjustments);
            this.target.profile.TryGet(out this.depth);
        }

        void Start()
        {
            // arousal値の二乗(符号を考慮)に比例して早くなる仮想心拍: float [0f, 1f]
            this.pulse = new(factor: () => 15f * Mathf.Min(this.source.arousal, 0.75f));

            this.depth.mode.overrideState = true;
            this.depth.mode.value = DepthOfFieldMode.Bokeh;
        }

        void Update()
        {
            // emotions
            (var arousal, var valence) = (this.source.arousal, this.source.valence);

            var anxiety = (arousal + -valence) / Mathf.Sqrt(2f);
            var depressed = (-arousal + -valence) / Mathf.Sqrt(2f);
            var enthusiastic = (arousal + valence) / Mathf.Sqrt(2f);
            var serene = (-arousal + valence) / Mathf.Sqrt(2f);

            // paramaters
            ref var vignette = ref this.vignette.intensity;
            ref var saturation = ref this.colorAdjustments.saturation;
            ref var contrast = ref this.colorAdjustments.contrast;
            ref var depth = ref this.depth.focalLength;

            // exaggerations

            anxiety.Affect(
                parameter: ref vignette,
                curve: (arg) => Mathf.Min(0.38f, 0.4f * arg) * this.pulse.Value * this.gain
            );

            anxiety.Affect(
                parameter: ref depth,
                curve: (arg) => 13f * arg * this.pulse.Value * this.gain
            );

            valence.Affect(
                parameter: ref saturation,
                curve: (arg) => 80f * Mathf.Clamp(arg, -0.55f, 0f) * this.gain
            );
            /*
            valence.Affect(
                parameter: ref contrast,
                curve: (arg) => 35f * Mathf.Clamp(arg, -0.55f, 0f)
            );
            */
        }
    }

    public class Pulse
    {
        private float progress = 0f;

        private readonly Func<float, float> curve;
        private readonly Func<float> factor;

        private readonly CancellationTokenSource tokenSource;

        public float Value => this.curve(this.progress);

        public Pulse(Func<float, float> curve = null, Func<float> factor = null)
        {
            this.curve = curve ?? ((arg) => Mathf.Clamp(Mathf.Sin(arg), 0f, 1f));
            this.factor = factor ?? (() => 1f);

            this.tokenSource = new();

            Update(this.tokenSource.Token);
        }

        private async void Update(CancellationToken token)
        {
            try
            {
                while (true)
                {
                    token.ThrowIfCancellationRequested();

                    progress = unchecked(progress + Time.deltaTime * factor());

                    await UniTask.Yield();
                }
            }
            catch { }
        }

        public void Cancel()
        {
            this.tokenSource.Cancel();
        }
    }

    public static class PostProcessorExtension
    {
        public static void Affect(
            this float factor,
            ref ClampedFloatParameter parameter,
            float? max = null,
            float? min = null,
            Func<float, float> curve = null
        )
        {
            min ??= parameter.min;
            max ??= parameter.max;

            curve ??= (
                (arg) => (AnimationCurve.Linear(-1f, min.Value, 1f, max.Value).Evaluate(arg))
            );

            parameter.value = curve(factor);
        }

        public static void Affect(
            this float factor,
            ref MinFloatParameter parameter,
            float max,
            float? min = null,
            Func<float, float> curve = null
        )
        {
            min ??= parameter.min;

            curve ??= ((arg) => (AnimationCurve.Linear(-1f, min.Value, 1f, max).Evaluate(arg)));

            parameter.value = curve(factor);
        }
    }
}
