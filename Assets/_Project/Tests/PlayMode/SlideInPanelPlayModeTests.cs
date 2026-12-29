using System.Collections;
using CreativeAI.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CreativeAI.Tests.PlayMode
{
    /// <summary>
    /// 滑り込むパネルが、画面サイズの変更や途中で閉じたあとも正しい位置に収まることの検証。
    /// 元の位置はレイアウトが決まる描画の直前に読むので、実際にフレームを進めて確かめる。
    /// </summary>
    public class SlideInPanelPlayModeTests
    {
        private const float SlideSeconds = 0.6f; // 滑り込み(0.35秒)が終わるまでの余裕込みの時間

        private GameObject _canvas;
        private RectTransform _row;
        private RectTransform _panel;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Canvas", typeof(Canvas));
            _row = new GameObject(
                "Row",
                typeof(HorizontalLayoutGroup)
            ).GetComponent<RectTransform>();
            _row.SetParent(_canvas.transform, false);
            _row.sizeDelta = new Vector2(400f, 100f);
            // 左右に半分ずつ並べ、右側だけを滑り込ませる
            var left = new GameObject("Left", typeof(RectTransform));
            left.transform.SetParent(_row, false);
            _panel = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(SlideInPanel)
            ).GetComponent<RectTransform>();
            _panel.SetParent(_row, false);
        }

        [TearDown]
        public void TearDown() => Object.Destroy(_canvas);

        [UnityTest]
        public IEnumerator Reopen_AfterResize_SettlesAtNewLayoutPosition()
        {
            yield return new WaitForSecondsRealtime(SlideSeconds);
            Assert.AreEqual(300f, _panel.anchoredPosition.x, 0.5f);

            _panel.gameObject.SetActive(false);
            _row.sizeDelta = new Vector2(800f, 100f);
            _panel.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(SlideSeconds);

            Assert.AreEqual(600f, _panel.anchoredPosition.x, 0.5f);
        }

        [UnityTest]
        public IEnumerator Reopen_WhileSliding_SettlesAtOriginalPosition()
        {
            // レイアウトに直されない置き方で、途中の位置が残らないことを見る
            _panel.gameObject.SetActive(false);
            _panel.SetParent(_canvas.transform, false);
            _panel.anchoredPosition = new Vector2(50f, 0f);
            _panel.gameObject.SetActive(true);
            yield return null;
            yield return null;
            Assert.AreNotEqual(50f, _panel.anchoredPosition.x, "まだ滑り込みの途中");

            _panel.gameObject.SetActive(false);
            _panel.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(SlideSeconds);

            Assert.AreEqual(50f, _panel.anchoredPosition.x, 0.5f);
        }
    }
}
