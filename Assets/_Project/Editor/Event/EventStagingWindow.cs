using System.Collections.Generic;
using System.IO;
using System.Linq;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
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
    /// </summary>
    public sealed class EventStagingWindow : EditorWindow
    {
        private const string EventDataFolder = "Assets/_Project/Features/Event/Data";
        private const int PreviewWidth = 960;
        private const int PreviewHeight = 540;

        // 立ち絵の顔の名前の先頭 → その人物の名前の先頭(立ち絵の本人を、場面の人物から探すため)。
        private static readonly Dictionary<string, string> PortraitOwners = new()
        {
            ["aoi"] = EventStagingSimulator.Player,
            ["sumire"] = "Sumire",
            ["haribote"] = "Haribote",
            ["tikuonki"] = "Gramophone",
        };

        private EventDefinition[] _events = System.Array.Empty<EventDefinition>();
        private int _eventIndex = -1;
        private List<StagedMoment> _moments = new();
        private int _momentIndex = -1;
        private readonly Dictionary<int, List<string>> _issuesByMoment = new();
        private List<string> _issues = new();
        private Vector2 _listScroll;

        private EventStagingScene _stage;
        private Camera _previewCamera;
        private RenderTexture _texture;
        private readonly List<Scene> _openedPropScenes = new();
        private ConversationUiLayout _ui; // 会話の UI の範囲(読めなければ null で、UI の重なりは調べない)
        private bool _showUi = true;

        [MenuItem("Tools/CreativeAI/イベント演出プレビュー")]
        private static void Open() => GetWindow<EventStagingWindow>("イベント演出プレビュー");

        private void OnEnable()
        {
            _stage = new EventStagingScene();
            _ui = ConversationUiLayout.Load();
            LoadEvents();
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
            _stage?.Dispose();
            if (_previewCamera != null)
                DestroyImmediate(_previewCamera.gameObject);
            if (_texture != null)
            {
                _texture.Release();
                DestroyImmediate(_texture);
            }
            _previewCamera = null;
            _texture = null;
            _momentIndex = -1;
        }

        private void LoadEvents()
        {
            _events = AssetDatabase
                .FindAssets("t:EventDefinition", new[] { EventDataFolder })
                .Select(guid =>
                    AssetDatabase.LoadAssetAtPath<EventDefinition>(
                        AssetDatabase.GUIDToAssetPath(guid)
                    )
                )
                .Where(e => e != null)
                .OrderBy(e => LeadingNumber(e.Id))
                .ThenBy(e => e.Id)
                .ToArray();
        }

        private static int LeadingNumber(string id)
        {
            var digits = new string((id ?? "").TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(digits, out var n) ? n : int.MaxValue;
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
                    _ui = ConversationUiLayout.Load();
                    LoadEvents();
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
            _stage.Dispose();
            _momentIndex = -1;
            if (index < 0 || index >= _events.Length)
            {
                _moments = new List<StagedMoment>();
                return;
            }
            var definition = _events[index];
            _moments = EventStagingSimulator.Run(
                definition.Steps,
                EventStagingScene.FindPoint,
                EventStagingScene.InitialActors(definition),
                _ui != null ? _ui.IsLeft : null
            );
            if (_moments.Count > 0)
                SelectMoment(0);
        }

        private void DrawMomentList()
        {
            using var scroll = new EditorGUILayout.ScrollViewScope(
                _listScroll,
                GUILayout.Width(300)
            );
            _listScroll = scroll.scrollPosition;
            if (_moments.Count == 0)
                EditorGUILayout.HelpBox("camera.fix のある場面がありません。", MessageType.Info);
            for (var i = 0; i < _moments.Count; i++)
            {
                var m = _moments[i];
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
            using (new EditorGUI.DisabledScope(_moments.Count == 0))
            {
                if (GUILayout.Button("このイベントを全部調べる"))
                    CheckAll();
            }
        }

        private void SelectMoment(int index)
        {
            // 場面の無いイベントや、選び直しで一覧が変わったあとの古い番号では何もしない。
            if (index < 0 || index >= _moments.Count)
                return;
            _momentIndex = index;
            var moment = _moments[index];
            _stage.Stage(moment);
            _issues = Check(moment);
            _issuesByMoment[index] = _issues;
            Render(moment);
            Repaint();
        }

        private void CheckAll()
        {
            if (_moments.Count == 0)
                return;
            var keep = _momentIndex;
            for (var i = 0; i < _moments.Count; i++)
                SelectMoment(i);
            SelectMoment(Mathf.Clamp(keep, 0, _moments.Count - 1));
        }

        // 場面の構図の問題を調べる。
        private List<string> Check(StagedMoment moment)
        {
            var point = EventStagingScene.FindShot(moment.ShotId);
            if (point == null)
                return new List<string> { $"カメラの目印 '{moment.ShotId}' がシーンにありません" };
            var pose = PoseOf(point);
            var (subjects, foreground, main) = SubjectsFor(point, pose);
            if (subjects.Count == 0)
                return new List<string> { "映っている人物がいません" };
            _stage.AddTempColliders(subjects[0].Feet);
            try
            {
                return ShotFramingRules.FindIssues(
                    pose,
                    subjects,
                    foreground,
                    EventStagingScene.IsBlocked,
                    CoversFor(moment),
                    main
                );
            }
            finally
            {
                _stage.RemoveTempColliders();
            }
        }

        // 調べる人物。目印に映す人物が決めてあればその人たち、無ければ画面の中にいる全員。
        // 肩越しは先頭が手前で2人目が主役、引きは先頭が主役。決めていなければ主役なし。
        private (List<FramingSubject> subjects, int foreground, int main) SubjectsFor(
            EventShotPoint point,
            ShotPose pose
        )
        {
            var all = _stage.Subjects;
            if (point.Subjects.Count > 0)
            {
                var named = point.Subjects.Where(all.ContainsKey).Select(n => all[n]).ToList();
                return point.Framing switch
                {
                    ShotFraming.OverShoulder => (named, 0, 1),
                    ShotFraming.Wide => (named, -1, 0),
                    _ => (named, -1, -1),
                };
            }
            var inFrame = all
                .Values.Where(s =>
                {
                    var v = ShotFramingRules.Viewport(pose, s.At(0.5f));
                    return v.z > 0.5f && v.x >= 0f && v.x <= 1f;
                })
                .ToList();
            return (inFrame, -1, -1);
        }

        // 場面で画面を覆う会話の UI。台詞が無ければ何も出ない。立ち絵は人ごとに1枚(表情違いは同じ範囲)。
        private List<ScreenCover> CoversFor(StagedMoment moment)
        {
            var covers = new List<ScreenCover>();
            if (_ui == null || moment.Speakers.Count == 0)
                return covers;
            covers.Add(new ScreenCover(_ui.Window, "ウィンドウ"));
            var seen = new HashSet<string>();
            foreach (var key in moment.Portraits.OrderBy(k => k))
            {
                var who = key.Split('_')[0];
                if (seen.Add(who))
                    covers.Add(
                        new ScreenCover(_ui.Portrait(key), $"{who} の立ち絵", OwnerOf(who, moment))
                    );
            }
            return covers;
        }

        // 立ち絵の本人を、場面の人物から探す(見つからなければ null で、誰の顔が隠れても問題にする)。
        private static string OwnerOf(string who, StagedMoment moment)
        {
            if (!PortraitOwners.TryGetValue(who, out var prefix))
                return null;
            return moment.Actors.Keys.FirstOrDefault(name => name.StartsWith(prefix));
        }

        private static ShotPose PoseOf(EventShotPoint point)
        {
            var euler = point.transform.eulerAngles;
            return new ShotPose(
                point.transform.position,
                euler.y,
                Mathf.DeltaAngle(0f, euler.x),
                point.FieldOfView
            );
        }

        private void Render(StagedMoment moment)
        {
            var point = EventStagingScene.FindShot(moment.ShotId);
            if (point == null)
                return;
            if (_previewCamera == null)
            {
                var go = new GameObject("[Preview] EventStagingCamera")
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
                _previewCamera = go.AddComponent<Camera>();
                _previewCamera.enabled = false;
                _previewCamera.nearClipPlane = 0.1f;
                _previewCamera.farClipPlane = 500f;
            }
            if (_texture == null)
                _texture = new RenderTexture(PreviewWidth, PreviewHeight, 24)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
            _previewCamera.transform.SetPositionAndRotation(
                point.transform.position,
                point.transform.rotation
            );
            _previewCamera.fieldOfView = point.FieldOfView;
            _previewCamera.aspect = ShotFramingRules.Aspect;
            _previewCamera.targetTexture = _texture;
            _previewCamera.Render();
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
            if (_texture == null || _momentIndex < 0)
            {
                EditorGUI.DrawRect(rect, Color.black);
                return;
            }
            GUI.DrawTexture(rect, _texture, ScaleMode.ScaleToFit, false);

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
                foreach (var cover in CoversFor(_moments[_momentIndex]))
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
            var point = EventStagingScene.FindShot(_moments[_momentIndex].ShotId);
            if (point == null)
                return;
            var pose = PoseOf(point);
            foreach (var pair in _stage.Subjects)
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
            var moment = _moments[_momentIndex];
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
                        )
                    )
                        Solve(point);
                }
            }
        }

        // 目印の型と映す人物から、構図ルールでカメラを探して目印を動かす(元に戻せる)。
        private void Solve(EventShotPoint point)
        {
            var all = _stage.Subjects;
            var names = point.Subjects.Count > 0 ? point.Subjects.ToList() : all.Keys.ToList();
            var subjects = names.Where(all.ContainsKey).Select(n => all[n]).ToList();
            if (
                subjects.Count == 0
                || (point.Framing == ShotFraming.OverShoulder && subjects.Count < 2)
            )
            {
                Debug.LogWarning(
                    $"[EventStaging] {point.Id}: 映す人物が足りません(肩越しは手前と相手の2人)。"
                );
                return;
            }

            var (axisFrom, axisTo, side) = PreviousSide(subjects);
            var covers = CoversFor(_moments[_momentIndex]);
            _stage.AddTempColliders(subjects[0].Feet);
            ShotPose? found;
            try
            {
                found =
                    point.Framing == ShotFraming.OverShoulder
                        ? ShotFramingRules.SolveOverShoulder(
                            subjects,
                            0,
                            1,
                            EventStagingScene.IsBlocked,
                            EventStagingScene.IsCameraSpotFree,
                            EventStagingScene.CeilingAbove(subjects[0].At(0.5f)) - 0.5f,
                            axisFrom,
                            axisTo,
                            side,
                            covers
                        )
                        : ShotFramingRules.SolveWide(
                            subjects,
                            0,
                            EventStagingScene.IsBlocked,
                            EventStagingScene.IsCameraSpotFree,
                            axisFrom,
                            axisTo,
                            side,
                            covers
                        );
            }
            finally
            {
                _stage.RemoveTempColliders();
            }
            if (found == null)
            {
                Debug.LogWarning(
                    $"[EventStaging] {point.Id}: ルールに合うカメラの位置が見つかりませんでした。人物の位置を見直してください。"
                );
                return;
            }

            var pose = found.Value;
            Undo.RecordObject(point.transform, "ルールで置き直す");
            point.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            var so = new SerializedObject(point);
            so.FindProperty("_fieldOfView").floatValue = pose.FieldOfView;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(point.gameObject.scene);
            SelectMoment(_momentIndex);
        }

        // 180度ルール: 前の場面で同じ2人が同じ所にいたら、その場面のカメラと同じ側から探す。
        private (Vector3 from, Vector3 to, int side) PreviousSide(List<FramingSubject> subjects)
        {
            if (subjects.Count < 2)
                return (default, default, 0);
            var a = subjects[0];
            var b = subjects[1];
            for (var i = _momentIndex - 1; i >= 0; i--)
            {
                var prev = _moments[i];
                if (prev.ShotId == _moments[_momentIndex].ShotId)
                    continue;
                if (!SameSpot(prev, a) || !SameSpot(prev, b))
                    continue;
                var shot = EventStagingScene.FindShot(prev.ShotId);
                if (shot == null)
                    continue;
                var side = ShotFramingRules.SideOf(a.Feet, b.Feet, shot.transform.position);
                return (a.Feet, b.Feet, side);
            }
            return (default, default, 0);
        }

        private static bool SameSpot(StagedMoment moment, FramingSubject s) =>
            moment.Actors.TryGetValue(s.Name, out var actor)
            && (actor.Position - s.Feet).sqrMagnitude < 0.01f;

        // 小物シーン(家具などの見た目)を重ねて開く / 開いたものを閉じる。
        private void ToggleProps()
        {
            if (_openedPropScenes.Count > 0)
            {
                foreach (var scene in _openedPropScenes)
                {
                    if (!scene.IsValid() || !scene.isLoaded)
                        continue;
                    // 小物を動かしていたら、保存せずに閉じると消えるので残す。
                    if (scene.isDirty)
                    {
                        Debug.LogWarning(
                            $"[EventStaging] {scene.name} は変更があるので閉じません。保存してから閉じてください。"
                        );
                        continue;
                    }
                    EditorSceneManager.CloseScene(scene, true);
                }
                _openedPropScenes.Clear();
                return;
            }
            foreach (var part in PropSceneWorkflow.Parts)
            {
                var path = PropSceneWorkflow.ScenePath(part);
                if (!File.Exists(path) || SceneManager.GetSceneByPath(path).isLoaded)
                    continue;
                _openedPropScenes.Add(EditorSceneManager.OpenScene(path, OpenSceneMode.Additive));
            }
            if (_momentIndex >= 0)
                SelectMoment(_momentIndex);
        }
    }
}
