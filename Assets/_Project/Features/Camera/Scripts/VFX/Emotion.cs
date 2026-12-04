using UnityEngine;
using Vector = System.Numerics.Vector2;

namespace CreativeAI.VisualTeam
{
    [CreateAssetMenu(fileName = "Emotion", menuName = "Scriptable Objects/Emotion")]
    public class Emotion : ScriptableObject
    {
        [Range(-1f, 1f)]
        public float valence;

        [Range(-1f, 1f)]
        public float arousal;

        public static explicit operator float[](Emotion emotion)
        {
            var fields = typeof(Emotion).GetFields();

            var result = new float[fields.Length];
            for (int index = 0; index < fields.Length; ++index)
            {
                result[index] = (float)fields[index].GetValue(emotion);
            }

            return result;
        }

        /// <summary>
        /// 感情を円環（半径1の円）の内側に収める。円の外に出たときだけ円周に戻し、
        /// 内側にあるものは、そのままの大きさで残す。NaN などは原点（中立）にする
        /// </summary>
        public static (float valence, float arousal) Fit(float valence, float arousal)
        {
            Vector vector = new(valence, arousal);

            float length = vector.Length();

            if (!float.IsFinite(length))
                return (0f, 0f);

            if (length > 1f)
                vector /= length;

            return (vector.X, vector.Y);
        }

        public void Assign(float valence, float arousal)
        {
            (this.valence, this.arousal) = Fit(valence, arousal);
        }
    }
}
