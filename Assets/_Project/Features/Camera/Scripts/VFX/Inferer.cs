using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Unity.InferenceEngine;
using UnityEngine;

namespace CreativeAI.VisualTeam
{
    /// <summary>
    /// シーンの状況をもとに感情を推論、targetに割り当てる
    /// </summary>
    public class Inferer : MonoBehaviour
    {
        [SerializeField]
        private InferMode mode = InferMode.Face;

        [SerializeField]
        private Sight source;

        [SerializeField]
        private Emotion target;

        [Header("Model")]
        [SerializeField]
        private ModelAsset faceModel;

        [SerializeField]
        private ModelAsset sceneModel;

        [Header("Preference")]
        [Tooltip(
            "1秒に何回、推論する（記録する）か。フレームレートによらず一定。学習データの記録と、推論で、同じ値にする"
        )]
        [SerializeField, Min(0.1f)]
        private float inferHz = 10f;

        [SerializeField]
        private BackendType backendType = BackendType.GPUCompute;

        [SerializeField]
        private SmoothMode smoothMode = SmoothMode.Average;

        [SerializeField]
        private float smoothness = 5.0f;

        [SerializeField, Min(1)]
        private int queueCount = 10;

        [SerializeField]
        private WebCamRecorder webCamRecorder;

        private Worker worker; // InferMode.Model 用
        private Estimator estimator; // InferMode.Face 用。1つ作って使い回す

        private float nextInferTime = 0f;
        private bool busy = false; // 顔の推論が終わるまで、次の推論を始めない

        private readonly Queue<float> queueV = new(),
            queueA = new();
        private (float valence, float arousal) goal,
            current;

        void Start()
        {
            this.target.Assign(default, default);

            // Workerの作成・推論・テクスチャの読み出しは、メインスレッドでしかできない。
            // スレッドに逃がさず、すべてメインスレッドで行う

            switch (this.mode)
            {
                case InferMode.Face:
                    this.estimator = new(this.faceModel, this.backendType);
                    break;

                case InferMode.Model:
                    this.worker = new(ModelLoader.Load(this.sceneModel), this.backendType);
                    break;
            }

            this.current = this.goal = (this.target.valence, this.target.arousal);
        }

        private bool IsReady =>
            this.mode switch
            {
                InferMode.Face => this.estimator != null
                    && this.webCamRecorder != null
                    && this.webCamRecorder.Texture != null,
                InferMode.Model => this.worker != null && this.source != null,
                _ => true,
            };

        void Update()
        {
            if (Time.time >= this.nextInferTime)
            {
                // 周期のずれを積み上げない。大きく遅れたときは、今に合わせ直す
                float period = 1f / this.inferHz;

                this.nextInferTime += period;
                if (this.nextInferTime <= Time.time)
                    this.nextInferTime = Time.time + period;

                this.Infer();
            }

            if (this.smoothMode == SmoothMode.Lerp)
                this.Approach();
        }

        void OnDestroy()
        {
            this.worker?.Dispose();
            this.estimator?.Dispose();
        }

        private void Infer()
        {
            if (this.busy || !this.IsReady)
                return;

            switch (this.mode)
            {
                case InferMode.Face:
                    this.PushByFace().Forget();
                    break;

                case InferMode.Model:
                    this.Push(this.ByModel(this.source));
                    break;

                case InferMode.Noise:
                    this.Push(this.ByNoise(this.source));
                    break;

                case InferMode.Manual:

                    break;
            }
        }

        /// <summary>推論の結果を受け取る。Average ならここで平均をとって target に割り当て、Lerp なら目標値にする</summary>
        private void Push((float valence, float arousal) raw)
        {
            // 学習用のラベル: 平滑化の前の値を、円環の内側に収めて記録する。顔の推論の結果が出たときだけ
            if (this.mode == InferMode.Face)
            {
                (float valence, float arousal) label = Emotion.Fit(raw.valence, raw.arousal);
                Exporter.Request(label.valence, label.arousal);
            }

            if (this.smoothMode == SmoothMode.Lerp)
            {
                this.goal = raw;
                return;
            }

            this.Enqueue(this.queueV, raw.valence);
            this.Enqueue(this.queueA, raw.arousal);

            this.target.Assign(SmoothByAverage(this.queueV), SmoothByAverage(this.queueA));
        }

        /// <summary>顔の推論を待たずに始め、結果が返ったら Push する（メインスレッドを止めない）</summary>
        private async UniTaskVoid PushByFace()
        {
            this.busy = true;

            try
            {
                var raw = await this.ByFaceAsync(this.source);

                if (this == null)
                    return; // 待っている間に破棄された

                this.Push(raw);
            }
            finally
            {
                this.busy = false;
            }
        }

        private void Enqueue(Queue<float> queue, float value)
        {
            queue.Enqueue(value);

            while (queue.Count > this.queueCount)
                queue.Dequeue();
        }

        private static float SmoothByAverage(Queue<float> queue)
        {
            float sum = 0f;

            foreach (float value in queue)
                sum += value;

            return queue.Count > 0 ? sum / queue.Count : 0f;
        }

        /// <summary>毎フレーム、現在値を目標値へ近づけて target に割り当てる（フレームレートに依存しない）</summary>
        private void Approach()
        {
            this.current = (
                Smooth(this.current.valence, this.goal.valence),
                Smooth(this.current.arousal, this.goal.arousal)
            );

            this.target.Assign(this.current.valence, this.current.arousal);
        }

        private float Smooth(float current, float goal)
        {
            return Mathf.Lerp(current, goal, 1f - Mathf.Exp(-this.smoothness * Time.deltaTime));
        }

        public async UniTask<(float valence, float arousal)> ByFaceAsync(Sight sight)
        {
            return await this.estimator.EstimateAsync(this.webCamRecorder.Texture);
        }

        public (float valence, float arousal) ByFace(Sight sight)
        {
            return this.estimator.Estimate(this.webCamRecorder.Texture);
        }

        public (float valence, float arousal) ByModel(Sight sight)
        {
            using var input = (Tensor<float>)sight;
            this.worker.Schedule(input);

            string output_name = this.mode switch
            {
                InferMode.Face => "prediction",
                InferMode.Model => "output",
                _ => null,
            };

            using var prediction = (
                this.worker.PeekOutput(output_name) as Tensor<float>
            ).ReadbackAndClone();

            Debug.Log("predicted");

            return (prediction[1], prediction[0]);
        }

        public (float valence, float arousal) ByNoise(Sight sight)
        {
            var valence = 2 * Mathf.PerlinNoise(Time.time / 5f, 0f) - 1;
            var arousal = 2 * Mathf.PerlinNoise(0f, Time.time / 5f + 10f) - 1;

            return (valence, arousal);
        }
    }

    public enum InferMode
    {
        Face, // 顔画像 → enet_b0_8_va_mtl
        Model, // Sight の値 → 学習したGRU
        Noise, // Perlinノイズ（動作確認用）
        Manual,
    }

    public enum SmoothMode
    {
        Average, // 直近 queueCount 回の推論値の平均
        Lerp, // 最新の推論値へ、毎フレーム少しずつ近づける
    }
}
