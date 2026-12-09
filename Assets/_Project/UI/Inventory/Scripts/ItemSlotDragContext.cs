using System;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>ドラッグを始めた場所。</summary>
    public enum ItemSlotDragOrigin
    {
        Inventory,
        Quick,
        Equipment,
    }

    /// <summary>ドラッグ中の所持品と、その出どころ。</summary>
    public readonly struct ItemSlotDragPayload
    {
        /// <summary>運ぶ所持品と出どころを持たせる。</summary>
        public ItemSlotDragPayload(ItemStack stack, ItemSlotDragOrigin origin, int slotIndex)
        {
            Stack = stack;
            Origin = origin;
            SlotIndex = slotIndex;
        }

        /// <summary>運んでいる所持品。</summary>
        public ItemStack Stack { get; }

        /// <summary>ドラッグを始めた場所。</summary>
        public ItemSlotDragOrigin Origin { get; }

        /// <summary>枠から始めたときの枠の番号。枠以外なら -1。</summary>
        public int SlotIndex { get; }
    }

    /// <summary>
    /// 所持品スロットのドラッグ状態(運んでいるもの・カーソルに付いてくるゴースト)を一か所で持つ。
    /// </summary>
    public static class ItemSlotDragContext
    {
        private static ItemSlotDragPayload _payload;
        private static RectTransform _ghostRect;
        private static Canvas _ghostCanvas;

        private static bool IsDragging { get; set; }

        /// <summary>ドラッグを始めたとき。</summary>
        public static event Action<ItemSlotDragPayload> Started;

        /// <summary>ドラッグが終わったとき(落とした・取り消した・スロットが消えた)。</summary>
        public static event Action Ended;

        // ドメインリロード無しで Play を繰り返したときに、前回のドラッグ状態や購読が残らないようにする
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _payload = default;
            _ghostRect = null;
            _ghostCanvas = null;
            IsDragging = false;
            Started = null;
            Ended = null;
        }

        /// <summary>ドラッグを始め、カーソルに付いてくるゴーストを出す。始められなければ false。</summary>
        public static bool Begin(
            ItemStack stack,
            ItemSlotDragOrigin origin,
            Component source,
            PointerEventData eventData,
            int slotIndex = -1
        )
        {
            if (stack?.Data == null || source == null || eventData == null)
                return false;

            Clear();
            _payload = new ItemSlotDragPayload(stack, origin, slotIndex);
            IsDragging = true;
            CreateGhost(source, stack.Data.icon);
            Move(eventData);
            Started?.Invoke(_payload);
            return true;
        }

        /// <summary>ドラッグ中なら運んでいるものを返す。</summary>
        public static bool TryGet(out ItemSlotDragPayload payload)
        {
            payload = _payload;
            return IsDragging && payload.Stack?.Data != null;
        }

        /// <summary>ゴーストをポインターの位置へ動かす。</summary>
        public static void Move(PointerEventData eventData)
        {
            if (eventData != null)
                MoveToScreenPosition(eventData.position);
        }

        /// <summary>ゴーストを画面上の位置へ動かす。</summary>
        public static void MoveToScreenPosition(Vector2 screenPosition)
        {
            if (!IsDragging || _ghostRect == null || _ghostCanvas == null)
                return;

            Camera camera =
                _ghostCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                    ? null
                    : _ghostCanvas.worldCamera;
            if (
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    (RectTransform)_ghostCanvas.transform,
                    screenPosition,
                    camera,
                    out Vector2 localPosition
                )
            )
                _ghostRect.anchoredPosition = localPosition;
        }

        /// <summary>ドラッグを終え、ゴーストを消す。ドラッグ中だったときだけ Ended を出す。</summary>
        public static void Clear()
        {
            bool wasDragging = IsDragging;
            _payload = default;
            IsDragging = false;

            if (_ghostRect != null)
                UnityEngine.Object.Destroy(_ghostRect.gameObject);
            _ghostRect = null;
            _ghostCanvas = null;

            if (wasDragging)
                Ended?.Invoke();
        }

        private static void CreateGhost(Component source, Sprite sprite)
        {
            var parentCanvas = source.GetComponentInParent<Canvas>();
            Canvas canvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
            if (canvas == null || sprite == null)
                return;

            var ghost = new GameObject(
                "ItemDragGhost",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(CanvasGroup)
            );
            ghost.transform.SetParent(canvas.transform, false);
            ghost.transform.SetAsLastSibling();

            _ghostCanvas = canvas;
            _ghostRect = ghost.GetComponent<RectTransform>();
            _ghostRect.anchorMin = _ghostRect.anchorMax = new Vector2(0.5f, 0.5f);
            _ghostRect.pivot = new Vector2(0.5f, 0.5f);

            float size = 72f;
            if (source.transform is RectTransform sourceRect)
                size = Mathf.Clamp(
                    Mathf.Min(sourceRect.rect.width, sourceRect.rect.height) * 0.95f,
                    76f,
                    112f
                );
            _ghostRect.sizeDelta = new Vector2(size, size);

            Image image = ghost.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;

            CanvasGroup group = ghost.GetComponent<CanvasGroup>();
            group.alpha = 0.7f;
            group.blocksRaycasts = false;
            group.interactable = false;
            ghost.AddComponent<ItemDragGhostFollower>();
        }
    }
}
