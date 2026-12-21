using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>メニュータブと、そのタブで出すパネルの組。</summary>
    [Serializable]
    public sealed class MenuTabPanelBinding
    {
        [SerializeField]
        private TabButton _button;

        [SerializeField]
        private GameObject _panel;

        /// <summary>タブのボタン。</summary>
        public TabButton Button => _button;

        /// <summary>タブを選んだときに出すパネル。</summary>
        public GameObject Panel => _panel;
    }

    /// <summary>
    /// 配置済みのメニュータブと表示パネルを一対一で管理する。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuTabPanelGroup : MonoBehaviour
    {
        [SerializeField]
        private List<MenuTabPanelBinding> _tabs = new();

        [SerializeField, Min(0)]
        private int _initialIndex;

        [SerializeField]
        private bool _resetOnEnable = true;

        /// <summary>選んでいるタブの番号。未選択なら -1。</summary>
        public int CurrentIndex { get; private set; } = -1;

        private void Awake()
        {
            foreach (MenuTabPanelBinding tab in _tabs)
            {
                if (tab?.Button != null)
                    tab.Button.Clicked += OnButtonClicked;
            }
        }

        private void OnEnable()
        {
            if (_tabs.Count == 0)
                return;

            if (_resetOnEnable || !IsValidIndex(CurrentIndex))
                Select(Mathf.Clamp(_initialIndex, 0, _tabs.Count - 1));
            else
                ApplySelection();
        }

        private void OnDestroy()
        {
            foreach (MenuTabPanelBinding tab in _tabs)
            {
                if (tab?.Button != null)
                    tab.Button.Clicked -= OnButtonClicked;
            }
        }

        private void Update()
        {
            if (_tabs.Count <= 1)
                return;

            if (UIInputActionMap.WasPressedThisFrame(UIInputActionMap.TabPrev))
                Select((CurrentIndex - 1 + _tabs.Count) % _tabs.Count);
            else if (UIInputActionMap.WasPressedThisFrame(UIInputActionMap.TabNext))
                Select((CurrentIndex + 1) % _tabs.Count);
        }

        /// <summary>index 番のタブを選び、そのパネルだけを出す。範囲外なら何もしない。</summary>
        public void Select(int index)
        {
            if (!IsValidIndex(index))
                return;

            CurrentIndex = index;
            ApplySelection();
        }

        private void OnButtonClicked(TabButton button)
        {
            int index = _tabs.FindIndex(tab => tab?.Button == button);
            Select(index);
        }

        private void ApplySelection()
        {
            MenuTabPanelBinding selectedTab = GetBinding(CurrentIndex);
            foreach (MenuTabPanelBinding tab in _tabs)
            {
                if (tab == null)
                    continue;

                bool selected = tab == selectedTab;
                if (tab.Button != null)
                    tab.Button.SetSelected(selected);
                if (tab.Panel != null)
                    tab.Panel.SetActive(selected);
            }
        }

        private MenuTabPanelBinding GetBinding(int index) =>
            IsValidIndex(index) ? _tabs[index] : null;

        private bool IsValidIndex(int index) => index >= 0 && index < _tabs.Count;
    }
}
