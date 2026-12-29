using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>構図を調べる・探すときの人物1人(足元の位置・高さの範囲・幅・正面の向き)。</summary>
    public readonly struct FramingSubject
    {
        /// <summary>人物を作る。</summary>
        public FramingSubject(
            string name,
            Vector3 feet,
            float bottom,
            float top,
            float width,
            float yaw
        )
        {
            Name = name;
            Feet = feet;
            Bottom = bottom;
            Top = top;
            Width = width;
            Yaw = yaw;
        }

        /// <summary>人物の名前(表示用)。</summary>
        public string Name { get; }

        /// <summary>足元(水平の位置に使う)。</summary>
        public Vector3 Feet { get; }

        /// <summary>見た目の下端の高さ(ワールド)。</summary>
        public float Bottom { get; }

        /// <summary>見た目の上端(頭)の高さ(ワールド)。</summary>
        public float Top { get; }

        /// <summary>体の幅(m)。</summary>
        public float Width { get; }

        /// <summary>正面の向き(度、Y 軸まわり)。</summary>
        public float Yaw { get; }

        /// <summary>下端から上端までの割合 <paramref name="t"/> の高さにある、体の中心の点。</summary>
        public Vector3 At(float t) => new(Feet.x, Bottom + t * (Top - Bottom), Feet.z);
    }

    /// <summary>カメラの置き方(位置・水平の向き・見下ろす角度・画角)。</summary>
    public readonly struct ShotPose
    {
        /// <summary>置き方を作る。<paramref name="pitch"/> は下向きが正。</summary>
        public ShotPose(Vector3 position, float yaw, float pitch, float fieldOfView)
        {
            Position = position;
            Yaw = yaw;
            Pitch = pitch;
            FieldOfView = fieldOfView;
        }

        /// <summary>カメラの位置。</summary>
        public Vector3 Position { get; }

        /// <summary>水平の向き(度)。</summary>
        public float Yaw { get; }

        /// <summary>見下ろす角度(度、下向きが正)。</summary>
        public float Pitch { get; }

        /// <summary>縦の画角(度)。</summary>
        public float FieldOfView { get; }

        /// <summary>カメラの回転。</summary>
        public Quaternion Rotation => Quaternion.Euler(Pitch, Yaw, 0f);
    }

    /// <summary>人物1人の、画面の上の四角(0〜1)とカメラからの奥行き。</summary>
    public readonly struct ScreenRect
    {
        /// <summary>四角を作る。</summary>
        public ScreenRect(float xMin, float xMax, float yMin, float yMax, float depth)
        {
            XMin = xMin;
            XMax = xMax;
            YMin = yMin;
            YMax = yMax;
            Depth = depth;
        }

        /// <summary>左端。</summary>
        public float XMin { get; }

        /// <summary>右端。</summary>
        public float XMax { get; }

        /// <summary>下端(足元)。</summary>
        public float YMin { get; }

        /// <summary>上端(頭の上の余白まで)。</summary>
        public float YMax { get; }

        /// <summary>カメラからの奥行き(m)。</summary>
        public float Depth { get; }

        /// <summary>横の中心。</summary>
        public float XCenter => (XMin + XMax) / 2f;

        /// <summary>面積。</summary>
        public float Area => Mathf.Max(0f, XMax - XMin) * Mathf.Max(0f, YMax - YMin);

        /// <summary>ほかの四角と重なっている面積。</summary>
        public float OverlapArea(ScreenRect other)
        {
            var w = Mathf.Min(XMax, other.XMax) - Mathf.Max(XMin, other.XMin);
            var h = Mathf.Min(YMax, other.YMax) - Mathf.Max(YMin, other.YMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        /// <summary>点(x, y)が四角の中にあるか。</summary>
        public bool Contains(float x, float y) => x >= XMin && x <= XMax && y >= YMin && y <= YMax;
    }

    /// <summary>会話中に画面を覆う UI 1つ(立ち絵1枚・ウィンドウ)。</summary>
    public readonly struct ScreenCover
    {
        /// <summary>覆う範囲を作る。</summary>
        public ScreenCover(ScreenRect rect, string label)
        {
            Rect = rect;
            Label = label;
        }

        /// <summary>画面の上の範囲(0〜1、奥行きは使わない)。</summary>
        public ScreenRect Rect { get; }

        /// <summary>問題の文に出す名前(「aoi の立ち絵」「ウィンドウ」など)。</summary>
        public string Label { get; }
    }

    /// <summary>
    /// イベントの演出カメラの構図ルール(ペルソナ5風)。Unity のシーンに頼らない計算だけを持つ。
    /// 型A(肩越し): 手前の人物を画面の x 0.15〜0.25、相手を x 0.6 に置き、少し上から見る。
    /// 型B(引き): 20〜30° 見下ろし、映す人物を全員入れ、横一列にしない(奥行きを 1.5m 以上ずらす)。
    /// 共通: 頭の上 0.3m が画面の上 8% より内側、人物どうしの重なりは小さいほうの 10% まで、カメラは天井の 0.5m 下まで。
    /// 会話の UI(立ち絵・ウィンドウ)を渡すと、誰の顔もその裏に入らないようにし、体も半分より多くは隠さない(本人の立ち絵でも、肩越しの手前の人でも)。
    /// 地形の遮りとカメラを置けるかは、呼び出し側が関数で渡す(エディタでは当たり判定で調べる)。
    /// </summary>
    public static class ShotFramingRules
    {
        /// <summary>画面の縦横比(ゲーム画面に合わせる)。</summary>
        public const float Aspect = 16f / 9f;

        /// <summary>頭の上に残す余白(m)。</summary>
        public const float HeadMargin = 0.3f;

        /// <summary>頭の上の余白がここより上に出たら「頭が切れている」(画面の下から 0〜1)。</summary>
        public const float TopLimit = 0.92f;

        /// <summary>人物どうしの重なりが、小さいほうの面積のこの割合を超えたら「重なっている」。</summary>
        public const float OverlapLimit = 0.10f;

        /// <summary>肩越しで、手前の人物の右端をここまでに収める(画面の真ん中をふさがない)。</summary>
        public const float ForegroundMaxX = 0.45f;

        /// <summary>引きで、人物の奥行きをこれ以上ずらす(横一列にしない)。</summary>
        public const float MinDepthSpread = 1.5f;

        /// <summary>顔の四角のこの割合より多く UI に覆われたら「顔が隠れる」(縁にかかるのも避ける)。</summary>
        public const float FaceCoverLimit = 0.1f;

        /// <summary>体の四角のこの割合より多く UI に覆われたら「体が隠れる」(肩越しの手前の人も含む)。</summary>
        public const float BodyCoverLimit = 0.5f;

        /// <summary>人物の顔(上から 2 割・体の幅の半分)の、画面の上の四角。</summary>
        public static ScreenRect FaceRect(ShotPose pose, FramingSubject subject)
        {
            var body = Rect(pose, subject);
            var halfWidth = (body.XMax - body.XMin) * 0.25f;
            return new ScreenRect(
                body.XCenter - halfWidth,
                body.XCenter + halfWidth,
                Viewport(pose, subject.At(0.8f)).y,
                Viewport(pose, subject.At(1f)).y,
                body.Depth
            );
        }

        // 人物の顔を隠している UI の名前(無ければ null)。
        private static string CoveringLabel(
            ShotPose pose,
            FramingSubject subject,
            IReadOnlyList<ScreenCover> covers
        )
        {
            if (covers == null || covers.Count == 0)
                return null;
            var face = FaceRect(pose, subject);
            foreach (var cover in covers)
                if (face.OverlapArea(cover.Rect) > FaceCoverLimit * face.Area)
                    return cover.Label;
            return null;
        }

        // 人物の体を半分より多く隠している UI の名前(無ければ null)。UI どうしが重なっても二重に数えないよう、点を並べて数える。
        private static string HidingBodyLabel(
            ShotPose pose,
            FramingSubject subject,
            IReadOnlyList<ScreenCover> covers
        )
        {
            if (covers == null || covers.Count == 0)
                return null;
            var body = Rect(pose, subject);
            // 画面の外の分は見えないので、画面の中だけで数える。
            var x0 = Mathf.Max(body.XMin, 0f);
            var x1 = Mathf.Min(body.XMax, 1f);
            var y0 = Mathf.Max(body.YMin, 0f);
            var y1 = Mathf.Min(body.YMax, 1f);
            if (x1 <= x0 || y1 <= y0)
                return null;
            const int steps = 12;
            var hidden = 0;
            var byCover = new int[covers.Count];
            for (var ix = 0; ix < steps; ix++)
            for (var iy = 0; iy < steps; iy++)
            {
                var x = Mathf.Lerp(x0, x1, (ix + 0.5f) / steps);
                var y = Mathf.Lerp(y0, y1, (iy + 0.5f) / steps);
                var under = -1;
                for (var c = 0; c < covers.Count && under < 0; c++)
                    if (covers[c].Rect.Contains(x, y))
                        under = c;
                if (under < 0)
                    continue;
                hidden++;
                byCover[under]++;
            }
            if (hidden <= BodyCoverLimit * steps * steps)
                return null;
            var most = 0;
            for (var c = 1; c < covers.Count; c++)
                if (byCover[c] > byCover[most])
                    most = c;
            return covers[most].Label;
        }

        /// <summary>点が画面のどこに映るか(x, y は 0〜1、z は奥行き m)。</summary>
        public static Vector3 Viewport(ShotPose pose, Vector3 point)
        {
            var local = Quaternion.Inverse(pose.Rotation) * (point - pose.Position);
            var tanV = Mathf.Tan(pose.FieldOfView * 0.5f * Mathf.Deg2Rad);
            var tanH = tanV * Aspect;
            var z = Mathf.Max(local.z, 1e-3f);
            return new Vector3(
                0.5f + local.x / (2f * z * tanH),
                0.5f + local.y / (2f * z * tanV),
                local.z
            );
        }

        /// <summary>人物の画面の上の四角。上端は頭の上の余白まで含める。</summary>
        public static ScreenRect Rect(ShotPose pose, FramingSubject subject)
        {
            var mid = Viewport(pose, subject.At(0.5f));
            var top = Viewport(pose, subject.At(1f) + Vector3.up * HeadMargin);
            var bottom = Viewport(pose, subject.At(0f));
            var tanH = Mathf.Tan(pose.FieldOfView * 0.5f * Mathf.Deg2Rad) * Aspect;
            var halfWidth = subject.Width / 2f / (2f * Mathf.Max(mid.z, 1e-3f) * tanH);
            return new ScreenRect(mid.x - halfWidth, mid.x + halfWidth, bottom.y, top.y, mid.z);
        }

        /// <summary>
        /// 構図の問題を調べて、見つかったものを文で返す(無ければ空)。
        /// <paramref name="foreground"/> の人物(肩越しの手前)は、頭が切れていても問題にしない。
        /// <paramref name="isBlocked"/> はカメラから点までが遮られているか(null なら調べない)。
        /// <paramref name="covers"/> は会話の UI(null なら調べない)。
        /// </summary>
        public static List<string> FindIssues(
            ShotPose pose,
            IReadOnlyList<FramingSubject> subjects,
            int foreground = -1,
            Func<Vector3, Vector3, bool> isBlocked = null,
            IReadOnlyList<ScreenCover> covers = null
        )
        {
            var issues = new List<string>();
            var rects = new ScreenRect[subjects.Count];
            for (var i = 0; i < subjects.Count; i++)
            {
                rects[i] = Rect(pose, subjects[i]);
                if (rects[i].Depth <= 0.5f && i == foreground)
                    continue;
                var body = HidingBodyLabel(pose, subjects[i], covers);
                if (body != null)
                    issues.Add($"{subjects[i].Name}: 体の半分より多くが{body}に隠れる");
                if (i == foreground)
                    continue;
                var r = rects[i];
                if (r.Depth <= 0.5f)
                {
                    issues.Add($"{subjects[i].Name}: カメラの後ろにいる");
                    continue;
                }
                if (r.XMax < 0f || r.XMin > 1f)
                {
                    issues.Add($"{subjects[i].Name}: 画面の外にいる");
                    continue;
                }
                if (r.YMax > TopLimit)
                    issues.Add($"{subjects[i].Name}: 頭が切れている(上端 {r.YMax:0.00})");
                if (r.XMin < 0f || r.XMax > 1f)
                    issues.Add($"{subjects[i].Name}: 体が横にはみ出している");
                if (isBlocked != null && IsHidden(pose, subjects, i, isBlocked))
                    issues.Add($"{subjects[i].Name}: 何かに遮られている");
                var cover = CoveringLabel(pose, subjects[i], covers);
                if (cover != null)
                    issues.Add($"{subjects[i].Name}: 顔が{cover}に隠れる");
            }
            for (var i = 0; i < subjects.Count; i++)
            for (var j = i + 1; j < subjects.Count; j++)
            {
                if (i == foreground || j == foreground)
                    continue;
                var limit = OverlapLimit * Mathf.Min(rects[i].Area, rects[j].Area);
                if (rects[i].OverlapArea(rects[j]) > limit)
                    issues.Add($"{subjects[i].Name} と {subjects[j].Name}: 重なっている");
            }
            return issues;
        }

        // 頭・胸のどちらかが、地形かほかの人物に遮られているか。
        private static bool IsHidden(
            ShotPose pose,
            IReadOnlyList<FramingSubject> subjects,
            int index,
            Func<Vector3, Vector3, bool> isBlocked
        )
        {
            foreach (var t in new[] { 0.9f, 0.65f })
            {
                var point = subjects[index].At(t);
                if (isBlocked(pose.Position, point))
                    return true;
                for (var k = 0; k < subjects.Count; k++)
                    if (k != index && CrossesBody(pose.Position, point, subjects[k]))
                        return true;
            }
            return false;
        }

        /// <summary>線分 from→to が、人物の体(縦の円柱)を通るか。</summary>
        public static bool CrossesBody(Vector3 from, Vector3 to, FramingSubject body)
        {
            var d = to - from;
            var d2 = new Vector2(d.x, d.z);
            var len2 = d2.sqrMagnitude;
            var rel = new Vector2(body.Feet.x - from.x, body.Feet.z - from.z);
            var t = len2 > 1e-9f ? Mathf.Clamp01(Vector2.Dot(rel, d2) / len2) : 0f;
            if (t >= 0.97f)
                return false;
            var closest = new Vector2(from.x, from.z) + d2 * t;
            var dist = Vector2.Distance(closest, new Vector2(body.Feet.x, body.Feet.z));
            var y = from.y + d.y * t;
            return dist < body.Width / 2f * 0.85f && y > body.Bottom && y < body.Top;
        }

        /// <summary>
        /// 型B(引き)のカメラを探す。主役(<paramref name="main"/>)を三分割の線の近くに置き、全員を入れる。
        /// <paramref name="side"/> が 0 以外なら、<paramref name="axisFrom"/>→<paramref name="axisTo"/> の線のその側だけから探す(180度ルール)。
        /// <paramref name="covers"/> を渡すと、誰の顔も会話の UI に隠れない案だけにする。
        /// 見つからなければ null。
        /// </summary>
        public static ShotPose? SolveWide(
            IReadOnlyList<FramingSubject> subjects,
            int main,
            Func<Vector3, Vector3, bool> isBlocked,
            Func<Vector3, bool> isCameraSpotFree,
            Vector3 axisFrom = default,
            Vector3 axisTo = default,
            int side = 0,
            IReadOnlyList<ScreenCover> covers = null
        )
        {
            var center = Vector3.zero;
            float floor = float.MaxValue,
                top = float.MinValue;
            foreach (var s in subjects)
            {
                center += s.Feet;
                floor = Mathf.Min(floor, s.Feet.y);
                top = Mathf.Max(top, s.Top);
            }
            center /= subjects.Count;
            var aim = new Vector3(center.x, floor + 0.5f * (top - floor), center.z);

            var candidates = new List<(float cost, ShotPose pose)>();
            for (var yaw = 0f; yaw < 360f; yaw += 6f)
                foreach (var pitch in new[] { 20f, 24f, 28f })
                foreach (var fov in new[] { 40f, 45f, 50f })
                {
                    var rotation = Quaternion.Euler(pitch, yaw, 0f);
                    var forward = rotation * Vector3.forward;
                    var right = rotation * Vector3.right;
                    for (var distance = 5f; distance <= 21.5f; distance += 0.75f)
                    for (var shift = -2f; shift <= 2f; shift += 1f)
                    {
                        var pose = new ShotPose(
                            aim - forward * distance + right * shift,
                            yaw,
                            pitch,
                            fov
                        );
                        if (side != 0 && SideOf(axisFrom, axisTo, pose.Position) != side)
                            continue;
                        var cost = WideCost(pose, subjects, main, covers);
                        if (cost < float.MaxValue)
                            candidates.Add((cost, pose));
                    }
                }
            return PickFirstClear(
                candidates,
                subjects,
                AllIndices(subjects.Count),
                isBlocked,
                isCameraSpotFree
            );
        }

        /// <summary>
        /// 型A(肩越し)のカメラを探す。手前(<paramref name="foreground"/>)を x 0.2 前後、相手(<paramref name="target"/>)を x 0.6 に置く。
        /// 手前の人物は画面の x <see cref="ForegroundMaxX"/> より内側へ張り出さない。手前からの水平距離は 1.5〜4m、高さは相手の目と手前の肩の高いほう +0.5〜1m(<paramref name="maxHeight"/> を超えない)。
        /// 相手の体を画面の x 0.6 に、頭の上の余白を y 0.86 に置くように、向きと見下ろす角度(5〜40°)を決める。
        /// <paramref name="covers"/> を渡すと、相手の顔が会話の UI に隠れない案だけにする。見つからなければ null。
        /// </summary>
        public static ShotPose? SolveOverShoulder(
            IReadOnlyList<FramingSubject> subjects,
            int foreground,
            int target,
            Func<Vector3, Vector3, bool> isBlocked,
            Func<Vector3, bool> isCameraSpotFree,
            float maxHeight = float.MaxValue,
            Vector3 axisFrom = default,
            Vector3 axisTo = default,
            int side = 0,
            IReadOnlyList<ScreenCover> covers = null
        )
        {
            var fg = subjects[foreground];
            var tg = subjects[target];
            var targetPoint = tg.At(0.6f);
            var targetHead = tg.At(1f) + Vector3.up * HeadMargin;
            // 相手の目の高さより上、かつ手前の肩より上から見る(低いと手前の頭が画面をふさぐ)。
            var eye = tg.At(0.92f).y;
            var shoulder = fg.At(0.85f).y;
            var candidates = new List<(float cost, ShotPose pose)>();
            foreach (var reach in new[] { 1.5f, 2f, 2.5f, 3f, 3.5f, 4f })
                for (var bearing = 0f; bearing < 360f; bearing += 4f)
                    foreach (var lift in new[] { 0.5f, 1f })
                    foreach (var fov in new[] { 40f, 42.5f, 45f })
                    {
                        var b = bearing * Mathf.Deg2Rad;
                        var height = Mathf.Min(Mathf.Max(eye, shoulder) + lift, maxHeight);
                        var position = new Vector3(
                            fg.Feet.x + Mathf.Sin(b) * reach,
                            height,
                            fg.Feet.z + Mathf.Cos(b) * reach
                        );
                        if (side != 0 && SideOf(axisFrom, axisTo, position) != side)
                            continue;
                        var pose = AimAt(position, fov, targetPoint, 0.6f, targetHead, 0.86f);
                        // かがんだ相手を肩の上から見るときは深く見下ろす。
                        if (pose.Pitch < 5f || pose.Pitch > 40f)
                            continue;
                        var cost = OverShoulderCost(
                            pose,
                            subjects,
                            foreground,
                            target,
                            reach,
                            covers
                        );
                        if (cost < float.MaxValue)
                            candidates.Add((cost, pose));
                    }
            return PickFirstClear(
                candidates,
                subjects,
                new[] { target },
                isBlocked,
                isCameraSpotFree
            );
        }

        // pointX が画面の x = screenX に、pointY が y = screenY に来るように、水平の向きと見下ろす角度を合わせる。
        private static ShotPose AimAt(
            Vector3 position,
            float fov,
            Vector3 pointX,
            float screenX,
            Vector3 pointY,
            float screenY
        )
        {
            var flat = new Vector2(pointX.x - position.x, pointX.z - position.z);
            var yaw = Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg;
            var pitch = Mathf.Atan2(position.y - pointY.y, flat.magnitude) * Mathf.Rad2Deg;
            for (var i = 0; i < 6; i++)
            {
                var pose = new ShotPose(position, yaw, pitch, fov);
                yaw += (Viewport(pose, pointX).x - screenX) * fov * Aspect * 0.9f;
                // 点が狙いより上に映っていたら、見上げる(下向きを減らす)。
                pitch -= (Viewport(pose, pointY).y - screenY) * fov * 0.9f;
            }
            return new ShotPose(position, Mathf.Repeat(yaw, 360f), pitch, fov);
        }

        /// <summary>点が a→b の線のどちら側にあるか(+1 / -1、線の上なら 0)。</summary>
        public static int SideOf(Vector3 a, Vector3 b, Vector3 point) =>
            Math.Sign((b.x - a.x) * (point.z - a.z) - (b.z - a.z) * (point.x - a.x));

        // 正面からカメラへの向きの角度(度)。0 なら真正面から映っている。
        private static float FacingAngle(FramingSubject s, Vector3 camera)
        {
            var to = new Vector2(camera.x - s.Feet.x, camera.z - s.Feet.z).normalized;
            var yaw = s.Yaw * Mathf.Deg2Rad;
            var front = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
            return Vector2.Angle(to, front);
        }

        // 縦に長い UI(立ち絵)の間の、空いている横の幅(left〜right)。立ち絵が無ければ 0〜1。
        private static (float left, float right) FreeBand(IReadOnlyList<ScreenCover> covers)
        {
            float left = 0f,
                right = 1f;
            if (covers == null)
                return (left, right);
            foreach (var cover in covers)
            {
                var r = cover.Rect;
                if (r.YMax - r.YMin < 0.5f)
                    continue;
                if (r.XCenter < 0.5f)
                    left = Mathf.Max(left, r.XMax);
                else
                    right = Mathf.Min(right, r.XMin);
            }
            return right - left > 0.1f ? (left, right) : (0f, 1f);
        }

        private static float WideCost(
            ShotPose pose,
            IReadOnlyList<FramingSubject> subjects,
            int main,
            IReadOnlyList<ScreenCover> covers
        )
        {
            var (left, right) = FreeBand(covers);
            var rects = new ScreenRect[subjects.Count];
            float xMin = 1f,
                xMax = 0f,
                yTop = 0f,
                zMin = float.MaxValue,
                zMax = float.MinValue;
            for (var i = 0; i < subjects.Count; i++)
            {
                var r = rects[i] = Rect(pose, subjects[i]);
                if (
                    r.Depth < 1f
                    || r.XMin < 0.04f
                    || r.XMax > 0.96f
                    || r.YMax > TopLimit
                    || r.YMin < 0.05f
                )
                    return float.MaxValue;
                if (
                    CoveringLabel(pose, subjects[i], covers) != null
                    || HidingBodyLabel(pose, subjects[i], covers) != null
                )
                    return float.MaxValue;
                // 顔は立ち絵の縁にもかけない。主役は体ごと立ち絵の間に収める。
                var face = FaceRect(pose, subjects[i]);
                if (face.XMin < left || face.XMax > right)
                    return float.MaxValue;
                if (i == main && (r.XMin < left || r.XMax > right))
                    return float.MaxValue;
                xMin = Mathf.Min(xMin, r.XMin);
                xMax = Mathf.Max(xMax, r.XMax);
                yTop = Mathf.Max(yTop, r.YMax);
                zMin = Mathf.Min(zMin, r.Depth);
                zMax = Mathf.Max(zMax, r.Depth);
            }
            for (var i = 0; i < rects.Length; i++)
            for (var j = i + 1; j < rects.Length; j++)
                if (
                    rects[i].OverlapArea(rects[j])
                    > OverlapLimit * Mathf.Min(rects[i].Area, rects[j].Area)
                )
                    return float.MaxValue;
            if (subjects.Count >= 3 && zMax - zMin < MinDepthSpread)
                return float.MaxValue;

            // 三分割・広がり・真ん中は、立ち絵の間の空いた幅の中で見る(立ち絵が無ければ画面全体)。
            var width = right - left;
            var mainX = (rects[main].XCenter - left) / width;
            var cost = Mathf.Min(Mathf.Abs(mainX - 1f / 3f), Mathf.Abs(mainX - 2f / 3f)) * 3f;
            var span = (xMax - xMin) / width;
            cost += Mathf.Max(0f, 0.45f - span) * 4f + Mathf.Max(0f, span - 0.8f) * 4f;
            cost += Mathf.Abs(((xMin + xMax) / 2f - left) / width - 0.5f) * 1.5f;
            cost += (yTop - 0.84f) * (yTop - 0.84f) * 8f;
            var facing = 0f;
            foreach (var s in subjects)
                facing += Mathf.Max(0f, FacingAngle(s, pose.Position) - 60f) / 120f;
            cost += facing / subjects.Count * 2f;
            cost += Mathf.Max(0f, FacingAngle(subjects[main], pose.Position) - 50f) / 90f;
            cost +=
                Mathf.Abs(pose.Pitch - 24f) * 0.01f + Mathf.Abs(pose.FieldOfView - 45f) * 0.005f;
            cost += Vector3.Distance(pose.Position, subjects[main].Feet) * 0.01f;
            return cost;
        }

        private static float OverShoulderCost(
            ShotPose pose,
            IReadOnlyList<FramingSubject> subjects,
            int foreground,
            int target,
            float reach,
            IReadOnlyList<ScreenCover> covers
        )
        {
            var fgPoint = Viewport(pose, subjects[foreground].At(0.75f));
            if (fgPoint.z < 0.8f || fgPoint.x < 0.12f || fgPoint.x > 0.28f)
                return float.MaxValue;
            // 手前の人物は画面の端の肩だけにする(真ん中まで張り出して画面をふさがない)。
            var fgRect = Rect(pose, subjects[foreground]);
            if (fgRect.XMax > ForegroundMaxX)
                return float.MaxValue;
            var t = Rect(pose, subjects[target]);
            if (Mathf.Abs(t.XCenter - 0.6f) > 0.03f || t.YMax > TopLimit || t.XMax > 0.95f)
                return float.MaxValue;
            if (t.Depth < 4f || t.Depth > 10f)
                return float.MaxValue;
            if (t.YMin < -0.25f)
                return float.MaxValue;
            if (
                CoveringLabel(pose, subjects[target], covers) != null
                || HidingBodyLabel(pose, subjects[target], covers) != null
                || HidingBodyLabel(pose, subjects[foreground], covers) != null
            )
                return float.MaxValue;
            for (var k = 0; k < subjects.Count; k++)
            {
                if (k == foreground || k == target)
                    continue;
                var other = Rect(pose, subjects[k]);
                if (other.Depth > 0.5f && other.OverlapArea(t) > OverlapLimit * t.Area)
                    return float.MaxValue;
            }
            var cost = Mathf.Abs(fgPoint.x - 0.2f) * 3f + (t.YMax - 0.85f) * (t.YMax - 0.85f) * 8f;
            cost += Mathf.Abs(pose.Pitch - 10f) * 0.02f + Mathf.Abs(reach - 3f) * 0.1f;
            cost += (fgRect.XMax - fgRect.XMin) * 1.5f; // 手前が小さいほうがよい
            cost += Mathf.Max(0f, FacingAngle(subjects[target], pose.Position) - 35f) / 60f;
            cost += Mathf.Abs(pose.FieldOfView - 42.5f) * 0.01f;
            return cost;
        }

        // 安い順に、カメラを置けて、見せたい人物が遮られていない最初の案を返す。
        private static ShotPose? PickFirstClear(
            List<(float cost, ShotPose pose)> candidates,
            IReadOnlyList<FramingSubject> everyone,
            IReadOnlyList<int> mustSee,
            Func<Vector3, Vector3, bool> isBlocked,
            Func<Vector3, bool> isCameraSpotFree
        )
        {
            isBlocked ??= (_, _) => false;
            candidates.Sort((a, b) => a.cost.CompareTo(b.cost));
            foreach (var (_, pose) in candidates)
            {
                if (isCameraSpotFree != null && !isCameraSpotFree(pose.Position))
                    continue;
                var clear = true;
                foreach (var index in mustSee)
                    if (IsHidden(pose, everyone, index, isBlocked))
                    {
                        clear = false;
                        break;
                    }
                if (clear)
                    return pose;
            }
            return null;
        }

        private static int[] AllIndices(int count)
        {
            var indices = new int[count];
            for (var i = 0; i < count; i++)
                indices[i] = i;
            return indices;
        }
    }
}
