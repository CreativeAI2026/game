using System;
using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 持ち物一覧をカテゴリで絞り込むタブ列。Prefab に置いたボタンとカテゴリを一対一で対応させる
    /// (ボタンは実行時に作らないので、見た目は Prefab のまま確認・調整できる)。
    /// </summary>
    public sealed class ItemCategoryTabs : MonoBehaviour
    {
        /// <summary>置いたタブのボタン1つと、それが絞り込むカテゴリ。</summary>
        [Serializable]
        public struct Tab
        {
            public TabButton button;
            public ItemCategory category;
        }

        private static int _nextSelectionGroupId;

        [SerializeField]
        private List<Tab> _tabs = new();

        [SerializeField]
        private float _animDuration = 0.2f;

        [SerializeField]
        private bool _resetToFirstTabOnEnable = true;

        [SerializeField]
        private bool _dimInactiveTabs = true;

        [SerializeField]
        private bool _allowSelectedBounce = true;

        private int _currentIndex = -1;

        /// <summary>タブを選んだとき、そのカテゴリを知らせる(選び直しで同じタブを押したときは知らせない)。</summary>
        public event Action<ItemCategory> Selected;

        /// <summary>タブの数。</summary>
        public int Count => _tabs.Count;

        /// <summary>選んでいるタブの番号。未選択なら -1。</summary>
        public int CurrentIndex => _currentIndex;

        /// <summary>選んでいるタブのカテゴリ。未選択なら null。</summary>
        public ItemCategory? CurrentCategory =>
            IsValidIndex(_currentIndex) ? _tabs[_currentIndex].category : null;

        /// <summary>番号のタブのボタン。範囲外なら null。</summary>
        public TabButton GetButton(int index) => IsValidIndex(index) ? _tabs[index].button : null;

        /// <summary>番号のタブのカテゴリ。範囲外なら null。</summary>
        public ItemCategory? GetCategory(int index) =>
            IsValidIndex(index) ? _tabs[index].category : null;

        private void Awake()
        {
            EnsureOwnCanvas();
            string selectionGroup = $"item-category-tabs-{_nextSelectionGroupId++}";
            for (int i = 0; i < _tabs.Count; i++)
            {
                var button = _tabs[i].button;
                if (button == null)
                    continue;
                button.SetSelectionGroup(selectionGroup);
                int index = i;
                button.Button.onClick.AddListener(() => Select(index));
            }
        }

        private void OnEnable()
        {
            if (_resetToFirstTabOnEnable || !IsValidIndex(_currentIndex))
                ResetToFirstTab();
            else
                ApplySelection();
        }

        /// <summary>
        /// 選択中タブの揺れで、親のパネル全体の Canvas が毎フレーム組み直されないよう、タブ列を別の Canvas に分ける。
        /// </summary>
        private void EnsureOwnCanvas()
        {
            if (TryGetComponent(out Canvas _))
                return;
            var parentCanvas = GetComponentInParent<Canvas>(true);
            if (parentCanvas == null)
                return;
            gameObject.AddComponent<Canvas>();
            // 親がクリックを受けるときだけ、タブ列もクリックを受けられるようにする
            if (parentCanvas.TryGetComponent(out GraphicRaycaster _))
                gameObject.AddComponent<GraphicRaycaster>();
        }

        /// <summary>番号のタブを選ぶ。選択中のタブなら見た目を整え直すだけ。</summary>
        public void Select(int index)
        {
            if (!IsValidIndex(index))
                return;
            if (index == _currentIndex)
            {
                ApplySelection();
                return;
            }
            SelectAndNotify(index);
        }

        /// <summary>先頭のタブを選び直す(選択中でも知らせ直す)。</summary>
        public void ResetToFirstTab()
        {
            if (_tabs.Count > 0)
                SelectAndNotify(0);
        }

        private void SelectAndNotify(int index)
        {
            _currentIndex = index;
            ApplySelection();
            Selected?.Invoke(_tabs[index].category);
        }

        private void ApplySelection()
        {
            for (int i = 0; i < _tabs.Count; i++)
            {
                if (_tabs[i].button != null)
                    _tabs[i]
                        .button.SetActive(
                            i == _currentIndex,
                            _animDuration,
                            _dimInactiveTabs,
                            _allowSelectedBounce
                        );
            }
        }

        private bool IsValidIndex(int index) => index >= 0 && index < _tabs.Count;
    }
}
