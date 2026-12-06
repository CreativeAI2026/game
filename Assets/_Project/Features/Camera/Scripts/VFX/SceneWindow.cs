// SceneWindow.cs
using System;
using System.Reflection;
using Unity.InferenceEngine;
using UnityEngine;

namespace CreativeAI.VisualTeam
{
    /// <summary>
    /// 直近 span 回分の Sight（モデルが使う列だけ）を、古い順に溜めて、モデルの入力 (1, span, 列数) にする。
    /// 学習データの記録と同じ頻度（hz）で溜めること。頻度が違うと、窓が表す時間の長さが変わってしまう。
    /// </summary>
    public class SceneWindow
    {
        private readonly FieldInfo[] fields; // モデルが使う列。モデルの入力と同じ並び
        private readonly float[] data; // span × 列数。古い行が先頭
        private readonly int span;
        private readonly float period;

        private float next;
        private int count;

        /// <summary>span 回分が溜まったか</summary>
        public bool IsFull => this.count >= this.span;

        /// <param name="cols">モデルが使う列の名前（Sight のフィールド名）。学習時の並びのまま</param>
        public SceneWindow(string[] cols, int span, float hz)
        {
            FieldInfo[] all = typeof(Sight).GetFields();

            this.fields = new FieldInfo[cols.Length];

            for (int i = 0; i < cols.Length; ++i)
            {
                string name = cols[i];

                this.fields[i] =
                    Array.Find(all, f => f.Name == name)
                    ?? throw new ArgumentException(
                        $"Sight に、モデルが使う列 '{name}' がありません"
                    );
            }

            this.span = span;
            this.period = 1f / hz;
            this.data = new float[span * cols.Length];
        }

        /// <summary>毎フレーム呼ぶ。hz の間隔で、1行だけ溜める</summary>
        public void Sample(Sight sight)
        {
            if (sight == null || Time.time < this.next)
                return;

            // 周期のずれを積み上げない。大きく遅れたときは、今に合わせ直す
            this.next += this.period;
            if (this.next <= Time.time)
                this.next = Time.time + this.period;

            int width = this.fields.Length;

            // 1行ぶん古い方へずらして、空いた末尾に新しい行を書く
            Array.Copy(this.data, width, this.data, 0, (this.span - 1) * width);

            int last = (this.span - 1) * width;

            for (int i = 0; i < width; ++i)
            {
                this.data[last + i] = (float)this.fields[i].GetValue(sight);
            }

            if (this.count < this.span)
                this.count++;
        }

        /// <summary>モデルの入力 (1, span, 列数)。使い終わったら Dispose する</summary>
        public Tensor<float> ToTensor()
        {
            return new Tensor<float>(new TensorShape(1, this.span, this.fields.Length), this.data);
        }
    }
}
