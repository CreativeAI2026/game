// PerlinMover.cs
using UnityEngine;

/// <summary>
/// Perlinノイズで、オブジェクトを3次元的にランダムに動かす。
/// 開始位置を中心に、各軸の range の範囲内を、なめらかに動き回る。
/// </summary>
public class PerlinMover : MonoBehaviour
{
    [Tooltip("中心からの最大移動量（各軸の±）")]
    [SerializeField]
    private Vector3 range = new(5f, 2f, 5f);

    [Tooltip("動く速さ。大きいほど速く、細かく動く")]
    [SerializeField]
    private float speed = 0.3f;

    [Tooltip(
        "Perlinノイズの値は0.5付近に偏るので、中心からの振れ幅を広げる倍率。1.5前後で、範囲の端まで届きやすくなる"
    )]
    [SerializeField]
    private float gain = 1.5f;

    [Tooltip("ONなら、実行のたびに違う動きにする。OFFなら、seedで同じ動きを再現する")]
    [SerializeField]
    private bool randomSeed = true;

    [SerializeField]
    private int seed = 0;

    [Tooltip("ONなら、親からの相対位置（localPosition）で動かす")]
    [SerializeField]
    private bool useLocalSpace = false;

    private Vector3 center;
    private Vector3 offset; // 軸ごとにノイズの読む場所をずらして、x・y・zが別々に動くようにする

    void Start()
    {
        this.center = this.useLocalSpace ? this.transform.localPosition : this.transform.position;

        int s = this.randomSeed ? Random.Range(int.MinValue, int.MaxValue) : this.seed;
        var rng = new System.Random(s);

        this.offset = new Vector3(
            (float)rng.NextDouble() * 1000f,
            (float)rng.NextDouble() * 1000f,
            (float)rng.NextDouble() * 1000f
        );
    }

    void Update()
    {
        float t = Time.time * this.speed;

        // 時間 t を横軸、軸ごとのoffsetを縦軸にして、Perlinノイズ（0〜1）を読む
        var n = new Vector3(
            Mathf.PerlinNoise(t, this.offset.x),
            Mathf.PerlinNoise(t, this.offset.y),
            Mathf.PerlinNoise(t, this.offset.z)
        );

        // 0〜1 を -1〜1 にして、振れ幅を広げ、範囲を超えないように収める
        Vector3 p = (n * 2f - Vector3.one) * this.gain;
        p = new Vector3(
            Mathf.Clamp(p.x, -1f, 1f),
            Mathf.Clamp(p.y, -1f, 1f),
            Mathf.Clamp(p.z, -1f, 1f)
        );
        p = Vector3.Scale(p, this.range);

        if (this.useLocalSpace)
            this.transform.localPosition = this.center + p;
        else
            this.transform.position = this.center + p;
    }

    void OnDrawGizmosSelected()
    {
        // 動く範囲を、シーンビューに表示する
        Vector3 c = Application.isPlaying
            ? this.center
            : (this.useLocalSpace ? this.transform.localPosition : this.transform.position);

        // ローカル座標のときは、親を通してワールド座標に直す
        if (this.useLocalSpace && this.transform.parent != null)
            c = this.transform.parent.TransformPoint(c);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(c, this.range * 2f);
    }
}
