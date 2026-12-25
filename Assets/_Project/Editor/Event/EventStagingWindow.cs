using System.Collections.Generic;
using System.Linq;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// イベント演出プレビュー。Play しないで、イベントのカメラ固定の場面ごとに、人物を仮の姿で目印に立たせ、
    /// そのカメラから見た絵と、構図の問題(頭切れ・重なり・遮り)を出す。
    /// 目印(<see cref="EventShotPoint"/>)に型と映す人物を決めてあれば、構図ルール(<see cref="ShotFramingRules"/>)で置き直せる。
    /// 家具などの見た目は Play 中に読み込まれる小物シーンにあるので、「小物シーンを開く」で重ねてから確かめる。
    /// 会話の立ち絵とウィンドウが覆う範囲も重ねて出し、顔がその裏に入っていないかも調べる。
    /// 中身の処理は <see cref="EventStagingSession"/> にある。
    /// </summary>
    public sealed class EventStagingWindow : EditorWindow
    {
        private EventDefinition[] _events = System.Array.Empty<EventDefinition>();
        private int _eventIndex = -1;
        private int _momentIndex = -1;
        private readonly Dictionary<int, List<string>> _issuesByMoment = new();
        private List<string> _issues = new();
        private Vector2 _listScroll;

        private EventStagingSession _session;
        private List<Scene> _openedPropScenes = new();
        private bool _showUi = true;

        private IReadOnlyList<StagedMoment> Moments => _session.Moments;

        [MenuItem("Tools/CreativeAI/イベント演出プレビュー")]
        private static void Open() => GetWindow<EventStagingWindow>("イベント演出プレビュー");

        private void OnEnable()
        {
            _session = new EventStagingSession(ConversationUiLayout.Load());
            _events = EventStagingSession.LoadEventAssets();
            AssemblyReloadEvents.beforeAssemblyReload += Cleanup;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private void OnDisable()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= Cleanup;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Cleanup();
        }

        private void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
                Cleanup();
        }

        // 仮の人物・一時的な当たり・プレビュー用のカメラと絵を消す(保存されるシーンに残さない)。
        private void Cleanup()
        {
            _session?.Dispose();
            _momentIndex = -1;
        }

        private void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox(
                    "Play 中は使えません。止めてから開いてください。",
                    MessageType.Info
                );
                return;
            }
            DrawToolbar();
            if (_eventIndex < 0)
                return;

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawMomentList();
                using (new EditorGUILayout.VerticalScope())
                {
                    DrawPreview();
                    DrawIssuesAndActions();
                }
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var names = _events.Select(e => e.Id).ToArray();
                var picked = EditorGUILayout.Popup(
                    _eventIndex,
                    names,
                    EditorStyles.toolbarPopup,
                    GUILayout.Width(260)
                );
                if (picked != _eventIndex)
                    SelectEvent(picked);
                if (GUILayout.Button("読み直す", EditorStyles.toolbarButton, GUILayout.Width(70)))
                {
                    _session.Ui = ConversationUiLayout.Load();
                    _events = EventStagingSession.LoadEventAssets();
                    SelectEvent(_eventIndex);
                }
                GUILayout.FlexibleSpace();
                _showUi = GUILayout.Toggle(
                    _showUi,
                    "立ち絵・ウィンドウを重ねる",
                    EditorStyles.toolbarButton,
                    GUILayout.Width(150)
                );
                var label = _openedPropScenes.Count > 0 ? "小物シーンを閉じる" : "小物シーンを開く";
                if (GUILayout.Button(label, EditorStyles.toolbarButton, GUILayout.Width(120)))
                    ToggleProps();
            }
        }

        private void SelectEvent(int index)
        {
            _eventIndex = index;
            _issuesByMoment.Clear();
            _momentIndex = -1;
            var valid = index >= 0 && index < _events.Length;
            _session.Load(valid ? _events[index] : null);
            if (Moments.Count > 0)
                SelectMoment(0);
        }

        private void DrawMomentList()
        {
            using var scroll = new EditorGUILayout.ScrollViewScope(
                _listScroll,
                GUILayout.Width(300)
            );
            _listScroll = scroll.scrollPosition;
            if (Moments.Count == 0)
                EditorGUILayout.HelpBox("camera.fix のある場面がありません。", MessageType.Info);
            for (var i = 0; i < Moments.Count; i++)
            {
                var m = Moments[i];
                var label = m.Part > 1 ? $"{m.ShotId} ({m.Part})" : m.ShotId;
                if (_issuesByMoment.TryGetValue(i, out var found))
                    label = found.Count == 0 ? $"✓ {label}" : $"⚠{found.Count} {label}";
                var style = i == _momentIndex ? EditorStyles.boldLabel : EditorStyles.label;
                if (GUILayout.Button(label, style))
                    SelectMoment(i);
                EditorGUILayout.LabelField(
                    "   " + string.Join(" → ", m.Speakers),
                    EditorStyles.miniLabel
                );
            }
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(Moments.Count == 0))
            {
                if (GUILayout.Button("このイベントを全部調べる"))
                    CheckAll();
            }
        }

        private void SelectMoment(int index)
        {
            // 場面の無いイベントや、選び直しで一覧が変わったあとの古い番号では何もしない。
            if (index < 0 || index >= Moments.Count)
                return;
            _momentIndex = index;
            _session.Show(index);
            _issues = _session.Check(index);
            _issuesByMoment[index] = _issues;
            _session.Render(index);
            Repaint();
        }

        private void CheckAll()
        {
            if (Moments.Count == 0)
                return;
            var keep = _momentIndex;
            for (var i = 0; i < Moments.Count; i++)
                SelectMoment(i);
            SelectMoment(Mathf.Clamp(keep, 0, Moments.Count - 1));
        }

        private void DrawPreview()
        {
            var width = Mathf.Max(320f, position.width - 320f);
            var rect = GUILayoutUtility.GetRect(
                width,
                width / ShotFramingRules.Aspect,
                GUILayout.ExpandWidth(true)
            );
            rect.height = rect.width / ShotFramingRules.Aspect;
            var texture = _session.Texture;
            if (texture == null || _momentIndex < 0)
            {
                EditorGUI.DrawRect(rect, Color.black);
                return;
            }
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, false);

            // 三分割の線と、頭を入れる上限の線。
            var guide = new Color(1f, 1f, 1f, 0.35f);
            for (var i = 1; i <= 2; i++)
            {
                EditorGUI.DrawRect(
                    new Rect(rect.x + rect.width * i / 3f, rect.y, 1, rect.height),
                    guide
                );
                EditorGUI.DrawRect(
                    new Rect(rect.x, rect.y + rect.height * i / 3f, rect.width, 1),
                    guide
                );
            }
            EditorGUI.DrawRect(
                new Rect(
                    rect.x,
                    rect.y + rect.height * (1f - ShotFramingRules.TopLimit),
                    rect.width,
                    1
                ),
                new Color(1f, 0.4f, 0.2f, 0.8f)
            );

            // 会話の UI が覆う範囲(半透明)。
            if (_showUi)
                foreach (var cover in _session.CoversFor(Moments[_momentIndex]))
                {
                    var box = ToGui(rect, cover.Rect);
                    Handles.DrawSolidRectangleWithOutline(
                        box,
                        new Color(0.2f, 0.4f, 1f, 0.25f),
                        new Color(0.4f, 0.6f, 1f, 0.8f)
                    );
                    GUI.Label(
                        new Rect(box.x + 4, box.yMax - 20, 160, 18),
                        cover.Label,
                        EditorStyles.whiteMiniLabel
                    );
                }

            // 人物の四角(頭の上の余白を含む)。
            var point = EventStagingScene.FindShot(Moments[_momentIndex].ShotId);
            if (point == null)
                return;
            var pose = EventStagingSession.PoseOf(point);
            foreach (var pair in _session.Subjects)
            {
                var r = ShotFramingRules.Rect(pose, pair.Value);
                if (r.Depth <= 0.5f)
                    continue;
                var box = ToGui(rect, r);
                Handles.DrawSolidRectangleWithOutline(
                    box,
                    Color.clear,
                    new Color(0.3f, 1f, 0.5f, 0.8f)
                );
                GUI.Label(
                    new Rect(box.x + 2, box.y + 2, 160, 18),
                    pair.Key,
                    EditorStyles.whiteMiniLabel
                );
            }
        }

        // 画面の 0〜1(下が 0)の四角を、プレビューの GUI の四角(上が 0)にする。
        private static Rect ToGui(Rect preview, ScreenRect r) =>
            new(
                preview.x + r.XMin * preview.width,
                preview.y + (1f - r.YMax) * preview.height,
                (r.XMax - r.XMin) * preview.width,
                (r.YMax - r.YMin) * preview.height
            );

        private void DrawIssuesAndActions()
        {
            if (_momentIndex < 0)
                return;
            var moment = Moments[_momentIndex];
            var point = EventStagingScene.FindShot(moment.ShotId);
            if (_issues.Count == 0)
                EditorGUILayout.HelpBox("問題は見つかりませんでした。", MessageType.Info);
            else
                EditorGUILayout.HelpBox(string.Join("\n", _issues), MessageType.Warning);

            var states = moment
                .Actors.Where(a => !string.IsNullOrEmpty(a.Value.State))
                .Select(a => $"{a.Key}: {a.Value.State}");
            EditorGUILayout.LabelField("人物", string.Join(" / ", moment.Actors.Keys));
            EditorGUILayout.LabelField("動き", string.Join(" / ", states));

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(point == null))
                {
                    if (GUILayout.Button("目印を選ぶ"))
                    {
                        Selection.activeGameObject = point.gameObject;
                        var view = SceneView.lastActiveSceneView;
                        if (view != null)
                            view.AlignViewToObject(point.transform);
                    }
                    if (GUILayout.Button("映し直す"))
                        SelectMoment(_momentIndex);
                }
                var canSolve = point != null && point.Framing != ShotFraming.Manual;
                using (new EditorGUI.DisabledScope(!canSolve))
                {
                    if (
                        GUILayout.Button(
                            canSolve
                                ? $"ルールで置き直す({point.Framing})"
                                : "ルールで置き直す(型が手置き)"
                        ) && _session.Solve(_momentIndex)
                    )
                        SelectMoment(_momentIndex);
                }
            }
        }

        // 小物シーン(家具などの見た目)を重ねて開く / 開いたものを閉じる。
        private void ToggleProps()
        {
            if (_openedPropScenes.Count > 0)
            {
                EventStagingSession.ClosePropScenes(_openedPropScenes);
                _openedPropScenes.Clear();
                return;
            }
            _openedPropScenes = EventStagingSession.OpenPropScenes();
            if (_momentIndex >= 0)
                SelectMoment(_momentIndex);
        }
    }
}
