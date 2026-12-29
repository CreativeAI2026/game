#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CreativeAI.DevTools;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// 好きなイベントの発火直前の状態から Play するためのウィンドウ。イベントを選ぶと、発火条件を満たす進行度・フラグ・
    /// 大事なものと、それ以前のイベントで渡される武器・アイテムを入れ、開始位置も決めて、すぐ保存する。
    /// 保存先は個人用の dev_state.local.json(.gitignore 済み)。反映は Field シーンを直接 Play したとき(FieldDevBootstrap)。
    /// 開始位置は、踏むと始まるイベントなら「イベントの位置(すぐ始まる)」か「そば」、話しかける・扉のイベントは「そば」から選ぶ。
    /// </summary>
    public sealed class DevStateWindow : EditorWindow
    {
        private const string EventDataDir = "Assets/_Project/Features/Event/Data";

        private static readonly (DevSpawnMode mode, string label)[] SpawnModes =
        {
            (DevSpawnMode.EventPosition, "イベントの位置"),
            (DevSpawnMode.Beside, "そば"),
            (DevSpawnMode.Custom, "自分で指定"),
            (DevSpawnMode.SceneDefault, "シーンの既定"),
        };

        private List<EventDefinition> _events = new();
        private Dictionary<EventDefinition, EventStartPlace> _places; // まだ集めていなければ null
        private int _selected = -1;
        private DevState _state = new();
        private readonly AdvancedDropdownState _dropdownState = new();
        private string _status;
        private Vector2 _scroll;

        [MenuItem("Tools/CreativeAI/Dev State Window")]
        public static void Open() => GetWindow<DevStateWindow>("Dev State");

        private void OnEnable()
        {
            ReloadEvents();
            LoadFromFile();
            CollectPlacesLater();
        }

        // 始める場所を集める。シーンを開け閉めするので、画面を描いている最中ではなく、描き終えてから行う。
        private void CollectPlacesLater()
        {
            EditorApplication.delayCall += () =>
            {
                if (this == null || EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                _places = EventStartPlaces.Collect();
                // 調べ終える前に選んだイベントは開始位置が決まっていないので、ここで決めて保存し直す。
                if (_selected >= 0)
                {
                    ApplySpawn();
                    Save();
                }
                Repaint();
            };
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.HelpBox(
                "Field シーンを開いて Play すると、ここで選んだ状態から始まります(Title 経由では使われません)。選ぶとすぐ保存されます。",
                MessageType.Info
            );
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                DrawEventPicker();
                EditorGUILayout.Space();
                DrawSummary();
                EditorGUILayout.Space();
                DrawSpawn();
                EditorGUILayout.Space();
                if (GUILayout.Button("Play", GUILayout.Height(28f)))
                    EditorApplication.EnterPlaymode();
            }
            if (!string.IsNullOrEmpty(_status))
                EditorGUILayout.HelpBox(_status, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        private void DrawEventPicker()
        {
            EditorGUILayout.LabelField("イベント", EditorStyles.boldLabel);
            if (_events.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    $"{EventDataDir} にイベントがありません。Tools > CreativeAI > Import Events を実行してください。",
                    MessageType.Warning
                );
                return;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(_selected <= 0))
                {
                    if (GUILayout.Button("◀", GUILayout.Width(28f)))
                        Select(_selected - 1);
                }
                var label = _selected >= 0 ? Label(_selected) : "(選んでください)";
                var rect = GUILayoutUtility.GetRect(
                    new GUIContent(label),
                    EditorStyles.popup,
                    GUILayout.ExpandWidth(true)
                );
                if (EditorGUI.DropdownButton(rect, new GUIContent(label), FocusType.Keyboard))
                    new EventDropdown(
                        _dropdownState,
                        Enumerable.Range(0, _events.Count).Select(Label).ToArray(),
                        // 一覧で選んだ通知は画面を描いている外で来るので、描き直さないと選んだ名前が出ない
                        index =>
                        {
                            Select(index);
                            Repaint();
                        }
                    ).Show(rect);
                using (new EditorGUI.DisabledScope(_selected >= _events.Count - 1))
                {
                    if (GUILayout.Button("▶", GUILayout.Width(28f)))
                        Select(_selected + 1);
                }
                if (
                    GUILayout.Button(
                        new GUIContent("↻", "イベントの一覧と場所を読み直す"),
                        GUILayout.Width(28f)
                    )
                )
                {
                    ReloadEvents();
                    _places = null;
                    CollectPlacesLater();
                }
            }
        }

        // 入るもの(読むだけ)。
        private void DrawSummary()
        {
            EditorGUILayout.LabelField("入るもの", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("進行度", _state.progress.ToString());
            var flags = (_state.flags ?? Array.Empty<DevState.FlagEntry>()).Select(f =>
                $"{f.key} = {f.value}"
            );
            EditorGUILayout.LabelField("フラグ", Join(flags), EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(
                "大事なもの",
                Join(_state.importantItems),
                EditorStyles.wordWrappedLabel
            );
            EditorGUILayout.LabelField("武器", Join(_state.weapons));
        }

        private static string Join(IEnumerable<string> values)
        {
            var list = values?.ToList() ?? new List<string>();
            return list.Count == 0 ? "なし" : string.Join(", ", list);
        }

        private void DrawSpawn()
        {
            EditorGUILayout.LabelField("開始位置", EditorStyles.boldLabel);
            var place = SelectedPlace();
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (var (mode, label) in SpawnModes)
                {
                    using (new EditorGUI.DisabledScope(!IsAllowed(mode, place)))
                    {
                        var on = _state.spawnMode == mode;
                        if (GUILayout.Toggle(on, label, EditorStyles.miniButtonMid) && !on)
                        {
                            _state.spawnMode = mode;
                            ApplySpawn();
                            Save();
                        }
                    }
                }
            }
            if (_places == null)
                EditorGUILayout.LabelField("イベントの場所を調べています…", EditorStyles.miniLabel);
            else if (place == null && _selected >= 0)
                EditorGUILayout.HelpBox(
                    "このイベントを始める場所(トリガー・話しかける相手・扉)がシーンに見つからないので、「イベントの位置」「そば」は選べません。",
                    MessageType.None
                );
            else if (place?.Kind != EventStartKind.Area)
                EditorGUILayout.LabelField(
                    "話しかける・扉のイベントは、話しかけられる所(そば)から始めます。",
                    EditorStyles.miniLabel
                );

            if (_state.spawnMode == DevSpawnMode.Custom)
                DrawCustomSpawn();
            else if (_state.useSpawn)
                EditorGUILayout.LabelField(
                    "位置・向き",
                    $"{_state.spawnPosition}  /  {_state.spawnYaw:0}°"
                );

            using (new EditorGUI.DisabledScope(!_state.useSpawn))
            {
                if (GUILayout.Button("開始位置をシーンビューで見る"))
                    ShowInSceneView();
            }
        }

        private void DrawCustomSpawn()
        {
            EditorGUI.BeginChangeCheck();
            var position = EditorGUILayout.Vector3Field("位置(足元)", _state.spawnPosition);
            var yaw = EditorGUILayout.FloatField("向き(Y 角度)", _state.spawnYaw);
            var picked = Selection.activeTransform;
            using (new EditorGUI.DisabledScope(picked == null))
            {
                if (GUILayout.Button("Hierarchy で選んだ物の位置・向きにする"))
                {
                    position = picked.position;
                    yaw = picked.eulerAngles.y;
                    GUI.changed = true;
                }
            }
            if (!EditorGUI.EndChangeCheck())
                return;
            _state.useSpawn = true;
            _state.spawnPosition = position;
            _state.spawnYaw = yaw;
            Save();
        }

        private void ShowInSceneView()
        {
            var view = SceneView.lastActiveSceneView;
            if (view == null)
                return;
            view.LookAt(
                _state.spawnPosition + Vector3.up * 2f,
                Quaternion.Euler(25f, _state.spawnYaw, 0f),
                12f
            );
        }

        // イベントを選んで、発火直前の状態と開始位置を入れて保存する。開始位置の決め方と自分で決めた位置は引き継ぐ。
        private void Select(int index)
        {
            if (index < 0 || index >= _events.Count)
                return;
            _selected = index;
            var before = _state;
            _state = DevStateBuilder.ForEvent(_events[index], _events);
            _state.spawnMode = before.spawnMode;
            _state.spawnPosition = before.spawnPosition;
            _state.spawnYaw = before.spawnYaw;
            _status = null;
            ApplySpawn();
            Save();
        }

        private EventStartPlace? SelectedPlace()
        {
            if (_selected < 0 || _places == null)
                return null;
            return _places.TryGetValue(_events[_selected], out var place)
                ? place.At(_state.progress)
                : null;
        }

        private static bool IsAllowed(DevSpawnMode mode, EventStartPlace? place) =>
            mode switch
            {
                DevSpawnMode.EventPosition => place?.Kind == EventStartKind.Area,
                DevSpawnMode.Beside => place != null,
                _ => true,
            };

        // 開始位置の決め方から位置・向きを決める。選べない決め方なら「そば」(無理ならシーンの既定)に替える。
        private void ApplySpawn()
        {
            if (_places == null)
                return; // まだ場所を調べ終えていない(決め方は替えない)
            var place = SelectedPlace();
            if (!IsAllowed(_state.spawnMode, place))
                _state.spawnMode = place != null ? DevSpawnMode.Beside : DevSpawnMode.SceneDefault;

            switch (_state.spawnMode)
            {
                case DevSpawnMode.SceneDefault:
                    _state.useSpawn = false;
                    return;
                case DevSpawnMode.Custom:
                    _state.useSpawn = true;
                    return;
            }

            var spot = EventStartPlaces.Resolve(place.Value, _state.spawnMode, CameFrom());
            if (spot == null)
            {
                _state.useSpawn = false;
                _status =
                    "開始位置: 歩ける床で、イベントの所まで行ける場所が見つかりませんでした。シーンの既定の位置から始まります。";
                return;
            }
            _state.useSpawn = true;
            _state.spawnPosition = spot.Value.position;
            _state.spawnYaw = spot.Value.yaw;
        }

        // 来た側: 選んだイベントより前で、場所の分かる一番近いイベントの場所。
        private Vector3? CameFrom()
        {
            if (_places == null)
                return null;
            for (var i = _selected - 1; i >= 0; i--)
                if (_places.TryGetValue(_events[i], out var place))
                    return place.At(_state.progress).LookAt;
            return null;
        }

        private string Label(int index)
        {
            var ev = _events[index];
            var kind =
                _places != null && _places.TryGetValue(ev, out var place)
                    ? place.Kind switch
                    {
                        EventStartKind.Area => "踏む",
                        EventStartKind.Talk => "話す",
                        _ => "扉",
                    }
                    : "場所なし";
            return $"{ev.Id}  [進行度 {DevStateBuilder.StartProgress(ev)}・{kind}]";
        }

        private void Save()
        {
            try
            {
                File.WriteAllText(DevState.LocalAssetPath, JsonUtility.ToJson(_state, true));
                AssetDatabase.ImportAsset(DevState.LocalAssetPath);
            }
            catch (Exception e)
            {
                _status = $"保存に失敗しました: {e.Message}";
            }
        }

        private void LoadFromFile()
        {
            try
            {
                var path = DevState.ResolvePath();
                if (File.Exists(path))
                    _state = DevState.Parse(File.ReadAllText(path)) ?? new DevState();
            }
            catch (Exception e)
            {
                _status = $"読み込みに失敗しました: {e.Message}";
            }
            _selected = _events.FindIndex(ev => ev.Id == _state.eventId);
            // 決め方を書いていない古いファイルで開始位置を使っていたら、自分で決めた位置として扱う。
            if (_state.useSpawn && _state.spawnMode == DevSpawnMode.SceneDefault)
                _state.spawnMode = DevSpawnMode.Custom;
        }

        private void ReloadEvents()
        {
            var loaded = AssetDatabase
                .FindAssets("t:EventDefinition", new[] { EventDataDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<EventDefinition>)
                .Where(ev => ev != null);
            _events = DevStateBuilder.SortByProgress(loaded);
            _selected = _events.FindIndex(ev => ev.Id == _state.eventId);
        }

        // 文字で絞り込めるイベントの一覧。
        private sealed class EventDropdown : AdvancedDropdown
        {
            private readonly string[] _labels;
            private readonly Action<int> _picked;

            public EventDropdown(AdvancedDropdownState state, string[] labels, Action<int> picked)
                : base(state)
            {
                _labels = labels;
                _picked = picked;
                minimumSize = new Vector2(360f, 420f);
            }

            protected override AdvancedDropdownItem BuildRoot()
            {
                var root = new AdvancedDropdownItem("イベント(文字で絞り込めます)");
                for (var i = 0; i < _labels.Length; i++)
                    root.AddChild(new EventItem(_labels[i], i));
                return root;
            }

            protected override void ItemSelected(AdvancedDropdownItem item)
            {
                if (item is EventItem picked)
                    _picked(picked.Index);
            }

            // 行の番号を持つ項目。AdvancedDropdownItem の id は名前から作り直されるので、番号は別に持つ。
            private sealed class EventItem : AdvancedDropdownItem
            {
                public readonly int Index;

                public EventItem(string name, int index)
                    : base(name) => Index = index;
            }
        }
    }
}
#endif
