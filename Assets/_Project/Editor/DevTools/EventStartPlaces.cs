#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using CreativeAI.DevTools;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CreativeAI.EditorTools
{
    /// <summary>イベントの始まり方。</summary>
    public enum EventStartKind
    {
        /// <summary>範囲に入ると始まる(EventTrigger)。</summary>
        Area,

        /// <summary>話しかける・調べると始まる(EventInteractor)。</summary>
        Talk,

        /// <summary>扉を開けようとすると始まる(DoorEvents)。</summary>
        Door,
    }

    /// <summary>
    /// イベントを始める場所。シーンを閉じたあとも使えるよう、値だけを持つ。
    /// 話しかける相手が進行度で移る人物なら、移った先へずらして使う(<see cref="At"/>)。
    /// </summary>
    public readonly struct EventStartPlace
    {
        /// <summary>場所を作る。</summary>
        public EventStartPlace(
            EventStartKind kind,
            Bounds area,
            Vector3 lookAt,
            Vector3? standSide = null,
            Vector3 movedOffset = default,
            int movedFromProgress = 0
        )
        {
            Kind = kind;
            Area = area;
            LookAt = lookAt;
            StandSide = standSide;
            MovedOffset = movedOffset;
            MovedFromProgress = movedFromProgress;
        }

        /// <summary>始まり方。</summary>
        public EventStartKind Kind { get; }

        /// <summary>入ると始まる範囲・話しかけられる範囲(ワールド)。</summary>
        public Bounds Area { get; }

        /// <summary>立ったときに向く点(トリガーの中心・話しかける相手・扉)。</summary>
        public Vector3 LookAt { get; }

        /// <summary>立ってほしい側の点(話しかける相手の正面の先)。決まっていなければ null。</summary>
        public Vector3? StandSide { get; }

        /// <summary>相手が移ったあとの、位置のずれ。</summary>
        public Vector3 MovedOffset { get; }

        /// <summary>この進行度から相手が移る(0 なら移らない)。</summary>
        public int MovedFromProgress { get; }

        /// <summary>その進行度のときの場所(相手が移っていればずらす)。</summary>
        public EventStartPlace At(int progress)
        {
            if (MovedFromProgress <= 0 || progress < MovedFromProgress)
                return this;
            var area = Area;
            area.center += MovedOffset;
            return new EventStartPlace(
                Kind,
                area,
                LookAt + MovedOffset,
                StandSide + MovedOffset,
                MovedOffset,
                MovedFromProgress
            );
        }
    }

    /// <summary>
    /// 開発用の開始位置を、イベントを始める場所から決める(Dev State ウィンドウ用)。
    /// 場所は Events・Bosses シーンのトリガー・話しかける相手と、扉に付けたイベントから探す。
    /// 立つ所は歩ける床(NavMesh)の上で、場所まで歩いて行ける所だけにする。
    /// </summary>
    public static class EventStartPlaces
    {
        private const string EventsScenePath =
            "Assets/_Project/Scenes/Field/Field_Area01_Events.unity";
        private const string BossesScenePath =
            "Assets/_Project/Scenes/Field/Field_Area01_Bosses.unity";

        /// <summary>そばに立つとき、入ると始まる範囲からこれだけ離す(m。体の太さより大きく)。</summary>
        public const float OutsideGap = 2f;

        /// <summary>話しかけるとき、話しかけられる範囲の半径のこの割合の所に立つ(相手と体が重ならないよう、範囲の端寄り)。</summary>
        public const float InsideFraction = 0.7f;

        private const int Directions = 16;

        // 当たった面と、その上の NavMesh の高さの差の許し(m)。机の脚に当たって天板の NavMesh を拾わないように。
        private const float SurfaceTolerance = 0.5f;

        // 真ん中が周りとつながらない台のとき、台とまわりの床の高さの差の許し(m)。机の天板のような高い所は外す。
        private const float IslandStepTolerance = 1f;

        private static readonly RaycastHit[] HitBuffer = new RaycastHit[16];
        private static readonly IComparer<RaycastHit> HitByDistance = Comparer<RaycastHit>.Create(
            (a, b) => a.distance.CompareTo(b.distance)
        );

        /// <summary>
        /// 全イベントの始める場所を集める。Events・Bosses シーンが開いていなければ、読むあいだだけ開く(Play 中は開かない)。
        /// 扉は、扉のあるシーン(Field 本体)が開いているときだけ見つかる。
        /// </summary>
        public static Dictionary<EventDefinition, EventStartPlace> Collect()
        {
            var result = new Dictionary<EventDefinition, EventStartPlace>();
            var opened = new List<Scene>();
            try
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                    foreach (var path in new[] { EventsScenePath, BossesScenePath })
                        if (File.Exists(path) && !SceneManager.GetSceneByPath(path).isLoaded)
                            opened.Add(EditorSceneManager.OpenScene(path, OpenSceneMode.Additive));

                foreach (
                    var trigger in UnityEngine.Object.FindObjectsByType<EventTrigger>(
                        FindObjectsInactive.Include
                    )
                )
                    if (
                        EventOf(trigger, "_event") is { } ev
                        && trigger.TryGetComponent(out Collider area)
                    )
                    {
                        var bounds = WorldBounds(area);
                        result[ev] = new EventStartPlace(
                            EventStartKind.Area,
                            bounds,
                            bounds.center
                        );
                    }

                foreach (
                    var talk in UnityEngine.Object.FindObjectsByType<EventInteractor>(
                        FindObjectsInactive.Include
                    )
                )
                    if (
                        EventOf(talk, "_event") is { } ev
                        && talk.TryGetComponent(out Collider area)
                    )
                        result[ev] = TalkPlace(talk, WorldBounds(area));

                foreach (
                    var door in UnityEngine.Object.FindObjectsByType<DoorEvents>(
                        FindObjectsInactive.Include
                    )
                )
                {
                    var place = DoorPlace(door.Door);
                    if (place == null)
                        continue;
                    foreach (
                        var ev in new[] { door.UnlockEvent, door.LockedEvent, door.BlockEvent }
                    )
                        if (ev != null)
                            result[ev] = place.Value;
                }
            }
            finally
            {
                foreach (var scene in opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
            return result;
        }

        private static EventDefinition EventOf(UnityEngine.Object component, string field) =>
            new SerializedObject(component).FindProperty(field)?.objectReferenceValue
            as EventDefinition;

        // 話しかける相手の場所。人物に付いていれば、その正面の側に立ち、進行度で移る先も覚える。
        private static EventStartPlace TalkPlace(EventInteractor talk, Bounds area)
        {
            var presence = talk.GetComponentInParent<EventCharacterPresence>(true);
            if (presence == null)
                return new EventStartPlace(EventStartKind.Talk, area, talk.transform.position);

            var body = presence.transform;
            var so = new SerializedObject(presence);
            var moved = so.FindProperty("_movedPoint")?.objectReferenceValue as Transform;
            var movedFrom = so.FindProperty("_movedFromProgress")?.intValue ?? 0;
            return new EventStartPlace(
                EventStartKind.Talk,
                area,
                talk.transform.position,
                body.position + body.forward * 20f,
                moved != null ? moved.position - body.position : Vector3.zero,
                moved != null ? movedFrom : 0
            );
        }

        // 扉の場所。扉は図から作り直されるので、シーンの階層のパスで探す。
        private static EventStartPlace? DoorPlace(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;
            var split = path.IndexOf('/');
            var rootName = split < 0 ? path : path[..split];
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                {
                    if (root.name != rootName)
                        continue;
                    var door =
                        split < 0 ? root.transform : root.transform.Find(path[(split + 1)..]);
                    if (door == null)
                        continue;
                    var interactor = door.GetComponentInChildren<DoorInteractor>(true);
                    var area =
                        interactor != null && interactor.TryGetComponent(out Collider c)
                            ? WorldBounds(c)
                            : new Bounds(door.position, Vector3.one * 6f);
                    return new EventStartPlace(EventStartKind.Door, area, area.center);
                }
            }
            return null;
        }

        // 当たりの範囲。無効なものは bounds が空になるので、形から求める(回転は見ない)。
        private static Bounds WorldBounds(Collider collider)
        {
            if (collider.enabled && collider.gameObject.activeInHierarchy)
                return collider.bounds;
            var t = collider.transform;
            var scale = t.lossyScale;
            return collider switch
            {
                BoxCollider box => new Bounds(
                    t.TransformPoint(box.center),
                    Vector3.Scale(box.size, scale)
                ),
                SphereCollider sphere => new Bounds(
                    t.TransformPoint(sphere.center),
                    (sphere.radius * 2f * Mathf.Max(scale.x, scale.y, scale.z)) * Vector3.one
                ),
                _ => new Bounds(t.position, Vector3.one * 4f),
            };
        }

        /// <summary>
        /// 開始位置(足元と向き)を決める。<paramref name="cameFrom"/> は前のイベントの場所(来た側に立つため。無ければ null)。
        /// イベントの位置は、入ると始まる範囲の中心の床(向きはそばに立つときと同じ)。見つからなければ null。
        /// </summary>
        public static (Vector3 position, float yaw)? Resolve(
            EventStartPlace place,
            DevSpawnMode mode,
            Vector3? cameFrom
        )
        {
            // 踏む範囲の真ん中は、机や人物の上でなく下端の床で見る。
            var ground =
                place.Kind == EventStartKind.Area
                    ? new Vector3(place.Area.center.x, place.Area.min.y + 1f, place.Area.center.z)
                    : place.LookAt;
            var target = Floor(ground, null, place.Area);
            Func<Vector3, Vector3?> toFloor = p => Floor(p, target, place.Area);
            var prefer = place.StandSide ?? cameFrom;
            switch (mode)
            {
                case DevSpawnMode.Beside:
                    return PickSpot(
                        place.Area,
                        place.Kind == EventStartKind.Area,
                        place.LookAt,
                        prefer,
                        toFloor
                    );
                case DevSpawnMode.EventPosition when place.Kind == EventStartKind.Area:
                    if (target == null)
                        return null;
                    var beside = PickSpot(place.Area, true, place.LookAt, prefer, toFloor);
                    return (target.Value, beside?.yaw ?? 0f);
                default:
                    return null;
            }
        }

        /// <summary>
        /// 範囲のまわり(<paramref name="outside"/>)か中に立つ所を、16 方向から選ぶ。<paramref name="prefer"/> があれば、その方向に近い所。
        /// <paramref name="toFloor"/> は点の下の立てる床(立てなければ null)。向きは <paramref name="lookAt"/> の方。
        /// </summary>
        public static (Vector3 position, float yaw)? PickSpot(
            Bounds area,
            bool outside,
            Vector3 lookAt,
            Vector3? prefer,
            Func<Vector3, Vector3?> toFloor
        )
        {
            var c = area.center;
            var ext = area.extents;
            var preferDir = prefer.HasValue
                ? new Vector3(prefer.Value.x - c.x, 0f, prefer.Value.z - c.z)
                : Vector3.zero;
            (Vector3 position, float score)? best = null;
            for (var i = 0; i < Directions; i++)
            {
                var angle = i * 360f / Directions * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var reach = outside
                    ? ExitDistance(ext, dir) + OutsideGap
                    : InsideFraction * Mathf.Min(ext.x, ext.z);
                var floor = toFloor(new Vector3(c.x + dir.x * reach, c.y, c.z + dir.z * reach));
                if (floor == null)
                    continue;
                var inside = InsideFlat(area, floor.Value, outside ? OutsideGap * 0.5f : 0f);
                if (inside == outside)
                    continue;
                var score = preferDir.sqrMagnitude > 0.01f ? Vector3.Angle(dir, preferDir) : i;
                if (best == null || score < best.Value.score)
                    best = (floor.Value, score);
            }
            if (best == null)
                return null;
            var p = best.Value.position;
            return (p, Mathf.Atan2(lookAt.x - p.x, lookAt.z - p.z) * Mathf.Rad2Deg);
        }

        // 中心から方向 dir へ進んで、範囲(箱)の横の面に出るまでの距離。
        private static float ExitDistance(Vector3 ext, Vector3 dir)
        {
            var x = Mathf.Abs(dir.x) > 1e-4f ? ext.x / Mathf.Abs(dir.x) : float.MaxValue;
            var z = Mathf.Abs(dir.z) > 1e-4f ? ext.z / Mathf.Abs(dir.z) : float.MaxValue;
            return Mathf.Min(x, z);
        }

        // 点が範囲の真上から見て中にあるか(margin だけ広げて見る)。
        private static bool InsideFlat(Bounds area, Vector3 p, float margin) =>
            Mathf.Abs(p.x - area.center.x) <= area.extents.x + margin
            && Mathf.Abs(p.z - area.center.z) <= area.extents.z + margin;

        // 点の下の、歩ける床(上から順に当たった面のうち、その面に NavMesh があるもの)。
        // reachTo があれば、そこまで歩いて行ける床だけ。真ん中が台の上で周りとつながっていなくても、範囲の中までは行ければよい。
        private static Vector3? Floor(Vector3 point, Vector3? reachTo, Bounds area)
        {
            var count = Physics.RaycastNonAlloc(
                point + Vector3.up,
                Vector3.down,
                HitBuffer,
                12f,
                ~0,
                QueryTriggerInteraction.Ignore
            );
            Array.Sort(HitBuffer, 0, count, HitByDistance);
            NavMeshHit nav = default;
            var found = false;
            for (var i = 0; i < count && !found; i++)
                found =
                    NavMesh.SamplePosition(HitBuffer[i].point, out nav, 2f, NavMesh.AllAreas)
                    && Mathf.Abs(nav.position.y - HitBuffer[i].point.y) <= SurfaceTolerance;
            if (!found && !NavMesh.SamplePosition(point, out nav, 2f, NavMesh.AllAreas))
                return null;
            if (reachTo == null)
                return nav.position;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(nav.position, reachTo.Value, NavMesh.AllAreas, path))
                return null;
            var reached =
                path.status == NavMeshPathStatus.PathComplete
                || path.status == NavMeshPathStatus.PathPartial
                    && path.corners.Length > 0
                    && InsideFlat(area, path.corners[^1], 0f)
                    && Mathf.Abs(nav.position.y - reachTo.Value.y) <= IslandStepTolerance;
            return reached ? nav.position : null;
        }
    }
}
#endif
