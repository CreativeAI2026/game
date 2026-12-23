using System.Collections.Generic;
using CreativeAI.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// 会話の UI(立ち絵・ウィンドウ)が画面のどこを覆うかを、UIRoot のプレハブとゲームの立ち絵の置き方から求める(エディタのプレビュー用)。
    /// 範囲は画像の描かれる部分(スプライトのメッシュの範囲)を囲む四角で、画面の 0〜1(下が 0)で表す。
    /// 立ち絵は、話している側(大きい)と聞いている側(端へ寄る)の両方を測り、合わせた範囲にする。
    /// </summary>
    public sealed class ConversationUiLayout
    {
        private const string UiRootPath = "Assets/_Project/UI/Root/Prefabs/UIRoot.prefab";

        // 登録の無い顔の名前の代わり(空だと地の文の扱いで立ち絵が出ない)。
        private const string UnknownKey = "?";

        private readonly Dictionary<string, (bool left, ScreenRect rect)> _portraits = new();
        private (bool left, ScreenRect rect) _fallback;

        private ConversationUiLayout() { }

        /// <summary>会話のウィンドウの範囲。</summary>
        public ScreenRect Window { get; private set; }

        /// <summary>UIRoot のプレハブから測る。プレハブや会話の UI が無ければ警告して null。</summary>
        public static ConversationUiLayout Load()
        {
            var root = PrefabUtility.LoadPrefabContents(UiRootPath);
            try
            {
                var view = root.GetComponentInChildren<DialoguePortraitView>(true);
                var panel = root.GetComponentInChildren<ConversationPanel>(true);
                var canvas = view != null ? view.GetComponentInParent<Canvas>(true) : null;
                var window =
                    panel != null
                        ? new SerializedObject(panel)
                            .FindProperty("_windowImage")
                            .objectReferenceValue as Image
                        : null;
                if (canvas == null || window == null)
                {
                    Debug.LogWarning(
                        $"[EventStaging] {UiRootPath} に会話の UI が見つからないので、立ち絵・ウィンドウの重なりは調べません。"
                    );
                    return null;
                }

                // 画面の大きさは、キャンバスが合わせる基準の解像度(16:9 ならそのまま画面になる)。
                // プレハブの中のキャンバスは大きさと拡大率が 0 のままなので、ここで決める。
                var scaler = canvas.GetComponent<CanvasScaler>();
                var canvasRect = (RectTransform)canvas.transform;
                canvasRect.localScale = Vector3.one;
                canvasRect.anchorMin = canvasRect.anchorMax = new Vector2(0.5f, 0.5f);
                canvasRect.sizeDelta =
                    scaler != null ? scaler.referenceResolution : new Vector2(1920f, 1080f);

                var layout = new ConversationUiLayout { Window = Measure(window, canvasRect) };
                var characters = new SerializedObject(view).FindProperty("_characters");
                for (var i = 0; i < characters.arraySize; i++)
                {
                    if (
                        characters.GetArrayElementAtIndex(i).objectReferenceValue
                        is not DialogueCharacterDefinition character
                    )
                        continue;
                    foreach (var expression in character.Expressions)
                        layout.Add(view, canvasRect, expression.PortraitKey);
                }
                // 登録の無い顔の名前は、既定の立ち絵・既定の側に出る。
                layout._fallback = (
                    view.SideOf(UnknownKey) == DialoguePortraitSide.Left,
                    MeasureBothPoses(view, canvasRect, UnknownKey) ?? default
                );
                return layout;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private void Add(DialoguePortraitView view, RectTransform canvas, string key)
        {
            if (string.IsNullOrEmpty(key) || _portraits.ContainsKey(key))
                return;
            if (MeasureBothPoses(view, canvas, key) is { } rect)
                _portraits[key] = (view.SideOf(key) == DialoguePortraitSide.Left, rect);
        }

        // 話している側と聞いている側の範囲を合わせた四角。立ち絵が無ければ null。
        private static ScreenRect? MeasureBothPoses(
            DialoguePortraitView view,
            RectTransform canvas,
            string key
        )
        {
            var speaking = view.PlaceForPreview(key, true);
            if (speaking == null)
                return null;
            var a = Measure(speaking, canvas);
            var b = Measure(view.PlaceForPreview(key, false), canvas);
            return new ScreenRect(
                Mathf.Min(a.XMin, b.XMin),
                Mathf.Max(a.XMax, b.XMax),
                Mathf.Min(a.YMin, b.YMin),
                Mathf.Max(a.YMax, b.YMax),
                0f
            );
        }

        /// <summary>顔の名前の立ち絵が左に出るか。</summary>
        public bool IsLeft(string portraitKey) => Find(portraitKey).left;

        /// <summary>顔の名前の立ち絵が覆う範囲。</summary>
        public ScreenRect Portrait(string portraitKey) => Find(portraitKey).rect;

        private (bool left, ScreenRect rect) Find(string key) =>
            key != null && _portraits.TryGetValue(key, out var found) ? found : _fallback;

        // Image の描かれる部分を、キャンバスの上の割合で返す。
        // 縦横比を保つ画像は枠の中に縮めて置き(Image と同じく pivot の側に寄せる)、スプライトの透明な余白は除く。
        private static ScreenRect Measure(Image image, RectTransform canvas)
        {
            var rectTransform = image.rectTransform;
            var area = rectTransform.rect;
            var sprite = image.sprite;
            if (sprite != null)
            {
                if (image.preserveAspect)
                    area = FitAspect(
                        area,
                        sprite.rect.width / sprite.rect.height,
                        rectTransform.pivot
                    );
                area = OpaquePart(area, sprite);
            }

            var canvasArea = canvas.rect;
            float xMin = float.MaxValue,
                xMax = float.MinValue,
                yMin = float.MaxValue,
                yMax = float.MinValue;
            var corners = new[]
            {
                area.min,
                area.max,
                new Vector2(area.xMin, area.yMax),
                new Vector2(area.xMax, area.yMin),
            };
            foreach (var corner in corners)
            {
                var local = canvas.InverseTransformPoint(rectTransform.TransformPoint(corner));
                var x = (local.x - canvasArea.xMin) / canvasArea.width;
                var y = (local.y - canvasArea.yMin) / canvasArea.height;
                xMin = Mathf.Min(xMin, x);
                xMax = Mathf.Max(xMax, x);
                yMin = Mathf.Min(yMin, y);
                yMax = Mathf.Max(yMax, y);
            }
            return new ScreenRect(xMin, xMax, yMin, yMax, 0f);
        }

        // Image の preserveAspect と同じく、縦横比を保って枠に収め、余った分を pivot の割合で寄せる。
        private static Rect FitAspect(Rect area, float spriteAspect, Vector2 pivot)
        {
            if (spriteAspect > area.width / area.height)
            {
                var height = area.width / spriteAspect;
                return new Rect(
                    area.x,
                    area.y + (area.height - height) * pivot.y,
                    area.width,
                    height
                );
            }
            var width = area.height * spriteAspect;
            return new Rect(area.x + (area.width - width) * pivot.x, area.y, width, area.height);
        }

        // スプライトのメッシュ(透明な部分を除いた形)を囲む範囲に絞る。メッシュが四角全体なら変わらない。
        private static Rect OpaquePart(Rect area, Sprite sprite)
        {
            var vertices = sprite.vertices;
            if (vertices.Length == 0)
                return area;
            var size = sprite.rect.size;
            Vector2 min = Vector2.one,
                max = Vector2.zero;
            foreach (var v in vertices)
            {
                var f = (v * sprite.pixelsPerUnit + sprite.pivot) / size;
                min = Vector2.Min(min, f);
                max = Vector2.Max(max, f);
            }
            min = Vector2.Max(min, Vector2.zero);
            max = Vector2.Min(max, Vector2.one);
            return Rect.MinMaxRect(
                area.x + area.width * min.x,
                area.y + area.height * min.y,
                area.x + area.width * max.x,
                area.y + area.height * max.y
            );
        }
    }
}
