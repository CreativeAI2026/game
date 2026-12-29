using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// セッション常駐の UI 一式(UIRoot Prefab)の根元。UI を1つだけ生成して残し、操作で開くパネル
    /// (キャラ / インベ / セーブ / 調合 / マップ)を排他で開け閉めする。開いてよいかは <see cref="GameModeManager"/> に尋ね、
    /// 開いている間はメニュー中(<see cref="GameModeManager.IsMenuOpen"/>)と伝える。
    /// 子の会話UIを <see cref="DialogueView"/> として会話イベントに渡すため、UI の型に触れずに Gameplay に置く。
    /// Prefab 編集時の注意: 常駐UIは各自の CanvasGroup で出し分けるため、GameObject をオフで保存しない
    /// (オフで保存すると実行時に二度と表示されない)。オン/オフで開閉するのはここが管理するパネルだけ。
    /// </summary>
    public sealed class UIRoot : MonoBehaviour
    {
        /// <summary>開け閉めするパネルの種類。</summary>
        public enum UIId
        {
            Character,
            Inventory,
            Save,
            Craft,
            Map,
        }

        /// <summary>セッション常駐のインスタンス。セッション開始前は null。</summary>
        public static UIRoot Instance { get; private set; }

        [SerializeField]
        private GameObject _characterUI;

        [SerializeField]
        private GameObject _inventoryUI;

        [SerializeField]
        private GameObject _saveUI;

        [SerializeField]
        private GameObject _craftUI; // 調合場所でのみ開く。未割当可

        [SerializeField]
        private GameObject _mapUI; // 全画面マップ。未割当可

        [SerializeField]
        [Tooltip("パネルの背景に透けて重ならないよう、セーブ以外を開いている間は隠す HUD")]
        private CanvasGroup[] _hudGroups = System.Array.Empty<CanvasGroup>();

        private readonly Dictionary<UIId, GameObject> _panels = new();

        // SetVisible(false) で消した Canvas。戻すときはこれだけ戻し、元から消えていたものは触らない。
        private readonly List<Canvas> _hiddenCanvases = new();

        private GameModeManager _gameMode;

        // 子に同梱された会話UI(ConversationPanel)。型は UI アセンブリにあるので契約で持つ
        private IDialogueView _dialogueView;

        /// <summary>会話UI。会話イベントの再生(EventPlayer)が使う。UI 一式に会話UIが無ければ null。</summary>
        public IDialogueView DialogueView => _dialogueView;

        /// <summary>いずれかのパネル(キャラ/インベ/セーブ/調合/マップ)が表示中か。</summary>
        public bool IsAnyPanelOpen
        {
            get
            {
                foreach (var kv in _panels)
                    if (kv.Value != null && kv.Value.activeSelf)
                        return true;
                return false;
            }
        }

        /// <summary>
        /// UI 一式を1つだけ生成して常駐させる(既存ならそれを返す)。
        /// GameSession からプレイの状態を作った後に呼ぶ(UI がそれを購読するため)。
        /// </summary>
        public static UIRoot EnsureResident(GameObject uiRootPrefab)
        {
            if (Instance != null)
                return Instance;
            if (uiRootPrefab == null)
            {
                Debug.LogWarning(
                    "[UIRoot] uiRootPrefab が未割当です。Resources/ResidentBootstrapConfig の uiRootPrefab に UIRoot Prefab を設定してください。"
                );
                return null;
            }

            var go = Instantiate(uiRootPrefab);
            go.name = uiRootPrefab.name; // "(Clone)" を避ける
            return go.GetComponent<UIRoot>();
        }

        /// <summary>
        /// UI 全体の表示を切り替える。タイトルの暗転が降りる前に HUD が見えないよう、生成した直後に隠し、
        /// 読み込みが終わって暗転が明ける前に戻す。
        /// </summary>
        public void SetVisible(bool visible)
        {
            if (visible)
            {
                foreach (var canvas in _hiddenCanvases)
                {
                    if (canvas != null)
                        canvas.enabled = true;
                }
                _hiddenCanvases.Clear();
                return;
            }

            foreach (var canvas in GetComponentsInChildren<Canvas>())
            {
                if (!canvas.enabled)
                    continue;
                canvas.enabled = false;
                _hiddenCanvases.Add(canvas);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject); // 二重生成をガード(冪等)
                return;
            }
            Instance = this;
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject); // EditMode では呼べない
            _dialogueView = GetComponentInChildren<IDialogueView>(true);

            Register(UIId.Character, _characterUI);
            Register(UIId.Inventory, _inventoryUI);
            Register(UIId.Save, _saveUI);
            Register(UIId.Craft, _craftUI);
            Register(UIId.Map, _mapUI);
            CloseAll(); // 起動時は全て隠しておき、操作で開く
        }

        private void OnDestroy()
        {
            foreach (var kv in _panels)
                if (kv.Value != null && kv.Value.TryGetComponent(out UIPanelActivityRelay relay))
                    relay.Changed -= SyncOpenState;
            if (Instance == this)
                Instance = null;
        }

        private void OnEnable()
        {
            _gameMode = SessionState.Current?.GameMode;
            if (_gameMode != null)
                _gameMode.Changed += OnModeChanged;
        }

        private void OnDisable()
        {
            if (_gameMode != null)
                _gameMode.Changed -= OnModeChanged;
            _gameMode = null;
            // 片付けで閉じるだけなので、閉じる音は鳴らさない
            var mode = SessionState.Current?.GameMode;
            if (mode != null)
                mode.CloseMenu();
        }

        // メニューが閉じられた(戦闘が始まった等)のにパネルが開いていれば閉じる。
        private void OnModeChanged()
        {
            if (!_gameMode.IsMenuOpen && IsAnyPanelOpen)
                CloseAll();
        }

        // HUD の出し入れを合わせ、パネルを全部閉じたらメニューを閉じたと伝える
        // (パネルが自分の戻るボタンで閉じたときもここを通る)。
        private void SyncOpenState()
        {
            bool showsHud = !IsAnyPanelOpen || IsOpen(UIId.Save);
            foreach (var group in _hudGroups)
            {
                group.alpha = showsHud ? 1f : 0f;
                group.blocksRaycasts = showsHud;
            }
            if (!IsAnyPanelOpen)
                LeaveMenu();
        }

        private bool IsOpen(UIId id) =>
            _panels.TryGetValue(id, out var panel) && panel != null && panel.activeSelf;

        private void LeaveMenu()
        {
            var mode = SessionState.Current?.GameMode;
            if (mode == null || !mode.IsMenuOpen)
                return;
            GameSounds.Play(s => s.MenuClose, this);
            mode.CloseMenu();
        }

        private void Register(UIId id, GameObject panel)
        {
            if (panel == null)
                return;
            _panels[id] = panel;
            // パネルは自分の戻るボタンなどで SetActive(false) して閉じることがあり、ここを通らない。
            // オン・オフの通知を受けて、開いているかどうかを伝え直す。
            if (!panel.TryGetComponent(out UIPanelActivityRelay relay))
                relay = panel.AddComponent<UIPanelActivityRelay>();
            relay.Changed += SyncOpenState;
        }

        /// <summary>
        /// 対象を開き、他を全て閉じる(排他)。探索中でなければ(会話・戦闘中)開かない。
        /// 対象が未登録なら何もしない。
        /// </summary>
        public void Open(UIId id)
        {
            // 未登録の対象では開くものがないので、今のパネルを閉じたり音を鳴らしたりしない
            if (!_panels.TryGetValue(id, out var target))
                return;
            var mode = SessionState.Current?.GameMode;
            if (mode != null && !mode.TryOpenMenu())
                return;
            // タブの切り替え(別のパネルが開いている)では鳴らさない
            if (!IsAnyPanelOpen)
                GameSounds.Play(s => s.MenuOpen, this);
            // 開く先を先に出してから他を閉じる。逆だと切り替えの途中で全部閉じた瞬間ができ、メニューが閉じた扱いになる
            target.SetActive(true);
            foreach (var kv in _panels)
            {
                if (kv.Key != id)
                    kv.Value.SetActive(false);
            }
            SyncOpenState();
        }

        /// <summary>全て閉じる。</summary>
        public void CloseAll()
        {
            foreach (var kv in _panels)
                kv.Value.SetActive(false);
            SyncOpenState();
        }

        /// <summary>
        /// 同じものが開いていれば閉じ、そうでなければ排他で開く(右上アイコン押下用)。
        /// 実際の表示状態(activeSelf)を見るので、パネル側の戻るボタンで閉じた後でも整合する。
        /// </summary>
        public void Toggle(UIId id)
        {
            if (_panels.TryGetValue(id, out var panel) && panel.activeSelf)
            {
                panel.SetActive(false);
                SyncOpenState();
            }
            else
                Open(id);
        }
    }
}
