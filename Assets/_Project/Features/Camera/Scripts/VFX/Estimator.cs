// EmotionEstimator.cs
using System;
using Unity.InferenceEngine;
using UnityEngine;

namespace CreativeAI.VisualTeam
{
    /// <summary>
    /// 顔画像から valence / arousal を推定する（enet_b0_8_va_mtl.onnx）。
    /// 入力は、顔だけを切り出した画像。ImageNetの正規化はモデルの中で行うので、0〜1のRGBのままでよい。
    /// </summary>
    public class Estimator : IDisposable
    {
        private const int SIZE = 224;

        private readonly Worker worker;
        private readonly Tensor<float> input = new(new TensorShape(1, 3, SIZE, SIZE)); // NCHW。使い回す

        private Texture2D buffer; // Color32[,] を渡されたときの変換用
        private Color32[] flat;
        private bool disposed;

        /// <param name="modelAsset">Assetsに入れた enet_b0_8_va_mtl.onnx（インスペクターで指定する）</param>
        /// <param name="backend">GPUCompute（既定）か CPU</param>
        public Estimator(ModelAsset modelAsset, BackendType backend = BackendType.GPUCompute)
        {
            Model model = ModelLoader.Load(modelAsset);
            this.worker = new Worker(model, backend);
        }

        /// <summary>
        /// 顔画像1枚から (valence, arousal) を求める。推論の結果が読み出せるまで待つ。
        /// 画像が224×224でなければ、線形補間で拡大・縮小される（縦横比は保たれないので、顔を正方形に切り出してから渡すこと）。
        /// </summary>
        public (float valence, float arousal) Estimate(Texture face)
        {
            this.Run(face);

            var output = this.worker.PeekOutput() as Tensor<float>;
            float[] values = output.DownloadToArray(); // GPUからの読み出し。完了まで待つ

            return Pick(values);
        }

        /// <summary>
        /// Estimate の待たない版。await で結果を受け取る。
        /// 結果が返る前に、もう一度呼ばないこと（workerの出力が上書きされる）。
        /// </summary>
        public async Awaitable<(float valence, float arousal)> EstimateAsync(Texture face)
        {
            this.Run(face);

            var output = this.worker.PeekOutput() as Tensor<float>;
            using Tensor<float> cpu = await output.ReadbackAndCloneAsync();

            return Pick(cpu.DownloadToArray());
        }

        /// <summary>Captor が返す Color32[,]（y=0が下端）の顔画像から求める</summary>
        public (float valence, float arousal) Estimate(Color32[,] face)
        {
            return this.Estimate(this.ToTexture(face));
        }

        private void Run(Texture face)
        {
            // 画像 → (1,3,224,224) のテンソル。確保なしで、用意済みのテンソルに書き込む
            TextureConverter.ToTensor(face, this.input, new TextureTransform());

            this.worker.Schedule(this.input);
        }

        // 末尾の2つが valence, arousal（出力が (1,2) でも (1,10) でも同じ）
        private static (float valence, float arousal) Pick(float[] values) =>
            (values[^2], values[^1]);

        private Texture2D ToTexture(Color32[,] face)
        {
            int height = face.GetLength(0);
            int width = face.GetLength(1);

            if (this.buffer == null || this.buffer.width != width || this.buffer.height != height)
            {
                if (this.buffer != null)
                    UnityEngine.Object.Destroy(this.buffer);

                this.buffer = new Texture2D(width, height, TextureFormat.RGBA32, false);
                this.flat = new Color32[width * height];
            }

            for (int y = 0; y < height; ++y)
            {
                int row = y * width;

                for (int x = 0; x < width; ++x)
                {
                    this.flat[row + x] = face[y, x];
                }
            }

            this.buffer.SetPixels32(this.flat);
            this.buffer.Apply(false);

            return this.buffer;
        }

        public void Dispose()
        {
            if (this.disposed)
                return;
            this.disposed = true;

            this.worker.Dispose();
            this.input.Dispose();

            if (this.buffer != null)
            {
                UnityEngine.Object.Destroy(this.buffer);
                this.buffer = null;
            }
        }
    }
}
