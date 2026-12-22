using UnityEngine;

// モニターの Screen オブジェクトに付けるスクリプト。
// slides_news_forum_media_fm.jpg(News・フォーラム・Media・FMいるか の4枚を縦に並べた画像)の範囲を、一定時間ごとに切り替えて表示する。
[RequireComponent(typeof(Renderer))]
public class SlideScreen : MonoBehaviour
{
    public float interval = 5f; // 1枚を表示する秒数
    public int columns = 1;
    public int rows = 4;
    public int slideCount = 4;

    Renderer rend;
    int index = -1;
    float timer;

    void Start()
    {
        rend = GetComponent<Renderer>();
        Show(0);
    }

    void Update()
    {
        timer += Time.deltaTime;
        if (timer >= interval)
        {
            timer -= interval;
            Show((index + 1) % slideCount);
        }
    }

    void Show(int i)
    {
        index = i;
        int c = i % columns;
        int r = i / columns; // 0 = 上の段
        var scale = new Vector2(1f / columns, 1f / rows);
        var offset = new Vector2(c * scale.x, (rows - 1 - r) * scale.y);
        foreach (var m in rend.materials)
        {
            foreach (var prop in new[] { "_BaseMap", "_MainTex", "_EmissionMap" })
            {
                if (!m.HasProperty(prop))
                    continue;
                m.SetTextureScale(prop, scale);
                m.SetTextureOffset(prop, offset);
            }
        }
    }
}
