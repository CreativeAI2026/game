using System;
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
    /// イベント演出プレビューの中身。1つのイベントの場面ごとに、人物を立たせ、構図の問題を調べ、ルールで目印を置き直し、
    /// カメラから見た絵を作る。窓(<see cref="EventStagingWindow"/>)とまとめて判定する処理(<see cref="EventStagingBatch"/>)が使う。
    /// </summary>
    public sealed class EventStagingSession : IDisposable
    {
        private const string EventDataFolder = "Assets/_Project/Features/Event/Data";
        private const int ImageWidth = 960;
        private const int ImageHeight = 540;

        private readonly EventStagingScene _stage = new();
        private List<StagedMoment> _moments = new();
        private Camera _camera;
        private RenderTexture _texture;

        /// <summary>
        /// 会話の UI の範囲(読めなければ null で、UI の重なりは調べない)。<paramref name="ui"/> は後から差し替えられる。
        /// </summary>
        public EventStagingSession(ConversationUiLayout ui) => Ui = ui;

        /// <summary>会話の UI の範囲(null なら UI の重なりは調べない)。</summary>
        public ConversationUiLayout Ui { get; set; }

        /// <summary>読み込んだイベントの、カメラ固定の場面。</summary>
        public IReadOnlyList<StagedMoment> Moments => _moments;

        /// <summary>いま立たせている人物。</summary>
        public IReadOnlyDictionary<string, FramingSubject> Subjects => _stage.Subjects;

        /// <summary>最後に描いた絵(まだ描いていなければ null)。</summary>
        public RenderTexture Texture => _texture;

        /// <summary>イベントの .asset を、先頭の数字の順に読む。</summary>
        public static EventDefinition[] LoadEventAssets() =>
            AssetDatabase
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

        private static int LeadingNumber(string id)
        {
            var digits = new string((id ?? "").TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(digits, out var n) ? n : int.MaxValue;
        }

        /// <summary>イベントを読み、場面の一覧を作り直す(立たせていた人物は消す)。null なら空にする。</summary>
        public void Load(EventDefinition definition)
        {
            _stage.Dispose();
            _moments =
                definition == null
                    ? new List<StagedMoment>()
                    : EventStagingSimulator.Run(
                        definition.Steps,
                        EventStagingScene.FindPoint,
                        EventStagingScene.InitialActors(definition),
                        Ui != null ? Ui.IsLeft : null
                    );
        }

        /// <summary>場面の人物を立たせる。</summary>
        public void Show(int index) => _stage.Stage(_moments[index]);

        /// <summary>場面の構図の問題を調べる(先に <see cref="Show"/> しておく)。</summary>
        public List<string> Check(int index)
        {
            var moment = _moments[index];
            var point = EventStagingScene.FindShot(moment.ShotId);
            if (point == null)
                return new List<string> { $"カメラの目印 '{moment.ShotId}' がシーンにありません" };
            var pose = PoseOf(point);
            var (named, foreground) = SubjectsFor(point, pose);
            if (named.Count == 0)
                return new List<string> { "映っている人物がいません" };
            // 映す人物に入れていなくても、画面に入っている人は UI に隠れないかなども見る。
            var subjects = named.Concat(InFrame(pose).Where(s => !named.Contains(s))).ToList();
            _stage.AddTempColliders(subjects[0].Feet);
            try
            {
                return ShotFramingRules.FindIssues(
                    pose,
                    subjects,
                    foreground,
                    EventStagingScene.IsBlocked,
                    CoversFor(moment)
                );
            }
            finally
            {
                _stage.RemoveTempColliders();
            }
        }

        // 調べる人物。目印に映す人物が決めてあればその人たち、無ければ画面の中にいる全員。
        // 肩越しは先頭が手前。決めていなければ手前なし。
        private (List<FramingSubject> subjects, int foreground) SubjectsFor(
            EventShotPoint point,
            ShotPose pose
        )
        {
            var all = _stage.Subjects;
            if (point.Subjects.Count == 0)
                return (InFrame(pose), -1);
            var named = point.Subjects.Where(all.ContainsKey).Select(n => all[n]).ToList();
            return (named, point.Framing == ShotFraming.OverShoulder ? 0 : -1);
        }

        // 画面の中にいる人物(体の真ん中が映っている人)。
        private List<FramingSubject> InFrame(ShotPose pose) =>
            _stage
                .Subjects.Values.Where(s =>
                {
                    var v = ShotFramingRules.Viewport(pose, s.At(0.5f));
                    return v.z > 0.5f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
                })
                .ToList();

        /// <summary>場面で画面を覆う会話の UI。台詞が無ければ何も出ない。立ち絵は人ごとに1枚(表情違いは同じ範囲)。</summary>
        public List<ScreenCover> CoversFor(StagedMoment moment)
        {
            var covers = new List<ScreenCover>();
            if (Ui == null || moment.Speakers.Count == 0)
                return covers;
            covers.Add(new ScreenCover(Ui.Window, "ウィンドウ"));
            var seen = new HashSet<string>();
            foreach (var key in moment.Portraits.OrderBy(k => k))
            {
                var who = key.Split('_')[0];
                if (seen.Add(who))
                    covers.Add(new ScreenCover(Ui.Portrait(key), $"{who} の立ち絵"));
            }
            return covers;
        }

        /// <summary>目印の位置・向き・画角。</summary>
        public static ShotPose PoseOf(EventShotPoint point)
        {
            var euler = point.transform.eulerAngles;
            return new ShotPose(
                point.transform.position,
                euler.y,
                Mathf.DeltaAngle(0f, euler.x),
                point.FieldOfView
            );
        }

        /// <summary>
        /// 場面の目印を、型と映す人物から構図ルールで置き直す(元に戻せる。先に <see cref="Show"/> しておく)。
        /// 型が手置きなら何もしない。置き直せたら true。
        /// </summary>
        public bool Solve(int index)
        {
            var point = EventStagingScene.FindShot(_moments[index].ShotId);
            if (point == null || point.Framing == ShotFraming.Manual)
                return false;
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
                return false;
            }

            var (axisFrom, axisTo, side) = PreviousSide(index, subjects);
            // 同じカメラを使う場面の UI をまとめて避ける(台詞が進んで出る立ち絵が変わっても隠れないように)。
            var covers = _moments
                .Where(m => m.ShotId == point.Id)
                .SelectMany(CoversFor)
                .GroupBy(c => c.Label)
                .Select(g => g.First())
                .ToList();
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
                return false;
            }

            var pose = found.Value;
            Undo.RecordObject(point.transform, "ルールで置き直す");
            point.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            var so = new SerializedObject(point);
            so.FindProperty("_fieldOfView").floatValue = pose.FieldOfView;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(point.gameObject.scene);
            return true;
        }

        // 180度ルール: 前の場面で同じ2人が同じ所にいたら、その場面のカメラと同じ側から探す。
        private (Vector3 from, Vector3 to, int side) PreviousSide(
            int index,
            List<FramingSubject> subjects
        )
        {
            if (subjects.Count < 2)
                return (default, default, 0);
            var a = subjects[0];
            var b = subjects[1];
            for (var i = index - 1; i >= 0; i--)
            {
                var prev = _moments[i];
                if (prev.ShotId == _moments[index].ShotId)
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

        /// <summary>場面の目印から見た絵を <see cref="Texture"/> に描く。目印が無ければ false。</summary>
        public bool Render(int index)
        {
            var point = EventStagingScene.FindShot(_moments[index].ShotId);
            if (point == null)
                return false;
            if (_camera == null)
            {
                var go = new GameObject("[Preview] EventStagingCamera")
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
                _camera = go.AddComponent<Camera>();
                _camera.enabled = false;
                _camera.nearClipPlane = 0.1f;
                _camera.farClipPlane = 500f;
            }
            if (_texture == null)
                _texture = new RenderTexture(ImageWidth, ImageHeight, 24)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
            _camera.transform.SetPositionAndRotation(
                point.transform.position,
                point.transform.rotation
            );
            _camera.fieldOfView = point.FieldOfView;
            _camera.aspect = ShotFramingRules.Aspect;
            _camera.targetTexture = _texture;
            _camera.Render();
            return true;
        }

        /// <summary>
        /// 場面の絵を PNG に書き出す。会話の UI が覆う範囲(青)と人物の四角(緑)も重ねる。目印が無ければ false。
        /// </summary>
        public bool SaveImage(int index, string path)
        {
            if (!Render(index))
                return false;
            var image = new Texture2D(ImageWidth, ImageHeight, TextureFormat.RGB24, false);
            try
            {
                var previous = RenderTexture.active;
                RenderTexture.active = _texture;
                image.ReadPixels(new Rect(0, 0, ImageWidth, ImageHeight), 0, 0);
                RenderTexture.active = previous;

                foreach (var cover in CoversFor(_moments[index]))
                    Fill(image, cover.Rect, new Color(0.2f, 0.4f, 1f), 0.3f);
                var pose = PoseOf(EventStagingScene.FindShot(_moments[index].ShotId));
                foreach (var subject in _stage.Subjects.Values)
                {
                    var r = ShotFramingRules.Rect(pose, subject);
                    if (r.Depth > 0.5f)
                        Outline(image, r, new Color(0.3f, 1f, 0.5f));
                }
                image.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                File.WriteAllBytes(path, image.EncodeToPNG());
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        // 画面の 0〜1(下が 0)の四角を、画素の範囲にする(はみ出しは切る)。
        private static RectInt Pixels(Texture2D image, ScreenRect r)
        {
            var xMin = Mathf.Clamp(Mathf.RoundToInt(r.XMin * image.width), 0, image.width);
            var xMax = Mathf.Clamp(Mathf.RoundToInt(r.XMax * image.width), 0, image.width);
            var yMin = Mathf.Clamp(Mathf.RoundToInt(r.YMin * image.height), 0, image.height);
            var yMax = Mathf.Clamp(Mathf.RoundToInt(r.YMax * image.height), 0, image.height);
            return new RectInt(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        private static void Fill(Texture2D image, ScreenRect r, Color color, float alpha)
        {
            var box = Pixels(image, r);
            for (var y = box.yMin; y < box.yMax; y++)
            for (var x = box.xMin; x < box.xMax; x++)
                image.SetPixel(x, y, Color.Lerp(image.GetPixel(x, y), color, alpha));
        }

        private static void Outline(Texture2D image, ScreenRect r, Color color)
        {
            var box = Pixels(image, r);
            for (var x = box.xMin; x < box.xMax; x++)
            {
                image.SetPixel(x, box.yMin, color);
                image.SetPixel(x, Mathf.Max(box.yMin, box.yMax - 1), color);
            }
            for (var y = box.yMin; y < box.yMax; y++)
            {
                image.SetPixel(box.xMin, y, color);
                image.SetPixel(Mathf.Max(box.xMin, box.xMax - 1), y, color);
            }
        }

        /// <summary>
        /// 小物シーン(家具などの見た目)のうち、まだ開いていないものを重ねて開き、開いたものを返す。
        /// </summary>
        public static List<Scene> OpenPropScenes()
        {
            var opened = new List<Scene>();
            foreach (var part in PropSceneWorkflow.Parts)
            {
                var path = PropSceneWorkflow.ScenePath(part);
                if (!File.Exists(path) || SceneManager.GetSceneByPath(path).isLoaded)
                    continue;
                opened.Add(EditorSceneManager.OpenScene(path, OpenSceneMode.Additive));
            }
            return opened;
        }

        /// <summary>
        /// <see cref="OpenPropScenes"/> で開いた小物シーンを閉じる。変更のあるものは、保存せずに閉じると消えるので残す。
        /// </summary>
        public static void ClosePropScenes(IEnumerable<Scene> scenes)
        {
            foreach (var scene in scenes)
            {
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;
                if (scene.isDirty)
                {
                    Debug.LogWarning(
                        $"[EventStaging] {scene.name} は変更があるので閉じません。保存してから閉じてください。"
                    );
                    continue;
                }
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>仮の人物・一時的な当たり・描画用のカメラと絵を消す(保存されるシーンに残さない)。</summary>
        public void Dispose()
        {
            _stage.Dispose();
            if (_camera != null)
                UnityEngine.Object.DestroyImmediate(_camera.gameObject);
            if (_texture != null)
            {
                _texture.Release();
                UnityEngine.Object.DestroyImmediate(_texture);
            }
            _camera = null;
            _texture = null;
        }
    }
}
