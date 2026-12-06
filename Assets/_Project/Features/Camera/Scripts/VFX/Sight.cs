using Unity.InferenceEngine;
using UnityEngine;

namespace CreativeAI.VisualTeam
{
    [CreateAssetMenu(fileName = "Sight", menuName = "Scriptable Objects/Sight")]
    public class Sight : ScriptableObject
    {
        public float enemy_in_view,
            enemy_visible,
            enemy_count,
            enemy_distance,
            enemy_angle,
            enemy_screen_x,
            enemy_screen_y,
            enemy_area;

        public static explicit operator float[](Sight sight)
        {
            var fields = typeof(Sight).GetFields();

            var result = new float[fields.Length];
            for (int index = 0; index < fields.Length; ++index)
            {
                result[index] = (float)fields[index].GetValue(sight);
            }

            return result;
        }

        public static explicit operator Tensor<float>(Sight sight)
        {
            var features = typeof(Sight).GetFields();
            TensorShape shape = new(1, 1, features.Length);

            var values = new float[features.Length];
            for (int index = 0; index < features.Length; ++index)
            {
                values[index] = (float)features[index].GetValue(sight);
            }

            return new(shape, values);
        }
    }
}
