#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// マップ(<see cref="MapLayoutBuilder"/> の生成物)の上に手で置いたもの(戦闘エリア・イベント・スポーン位置・アイテム・柱)が、
    /// 作り直したマップとずれていないかを調べて Console に警告を出す。直すのは人(自動では動かさない。置き方に意図があるため)。
    /// Rebuild のたびに最後に呼ばれる。単独でもメニューから実行できる。
    /// </summary>
    public static class AreaPlacementValidator
    {
        const string Tag = "[AreaPlacementValidator]";
        const string SceneDir = "Assets/_Project/Scenes/Field";

        // マップの上に重ねる手置きのシーン(柱は小物シーンの区切りの1つ)
        static readonly string[] Overlays =
        {
            "Field_Area01_Bosses",
            "Field_Area01_Events",
            "Field_Area01_Items",
            PropSceneWorkflow.SceneName("Pillars"),
        };

        const float PointFloorDrop = 4f; // 点の真下この距離までに床があればよい(アイテム・スポーン・トリガーは床から少し浮かせて置く。階高 8u の半分)
        const float WallProbeHeight = 1f; // 壁に埋まっていないかを見る高さ(床から)
        const float WallProbeRadius = 0.3f;
        const float ArenaSampleStep = 2f; // 戦闘エリアの床を調べる間隔(u)

        [MenuItem("Tools/CreativeAI/Map/手置きのずれを調べる(Field_Area01)")]
        public static void ValidateArea01()
        {
            var scene = MapLayoutBuilder.FindOpenScene(MapLayoutBuilder.MapScenePath);
            if (!scene.IsValid())
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;
                scene = EditorSceneManager.OpenScene(
                    MapLayoutBuilder.MapScenePath,
                    OpenSceneMode.Single
                );
            }
            Validate(scene);
        }

        /// <summary>手置きのシーンを重ねて調べ、見つかったずれの数を返す(開いたシーンは閉じる)。</summary>
        public static int Validate(Scene mapScene)
        {
            var map = mapScene
                .GetRootGameObjects()
                .FirstOrDefault(g => g.name == MapLayoutBuilder.MapRoot);
            if (map == null)
            {
                Debug.LogError(
                    $"{Tag} {mapScene.path} に {MapLayoutBuilder.MapRoot} がありません。"
                );
                return 0;
            }

            var opened = new List<Scene>();
            var overlays = new List<Scene>();
            foreach (var name in Overlays)
            {
                var path = $"{SceneDir}/{name}.unity";
                if (!File.Exists(path))
                    continue;
                var s = SceneManager.GetSceneByPath(path);
                if (!s.isLoaded)
                {
                    s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    opened.Add(s);
                }
                overlays.Add(s);
            }
            SceneManager.SetActiveScene(mapScene);

            var issues = new List<string>();
            var summary = "";
            try
            {
                Physics.SyncTransforms();
                var probe = new Probe(map.transform);
                var all = overlays.SelectMany(s => s.GetRootGameObjects()).ToArray();
                int Count<T>()
                    where T : Component => all.Sum(r => r.GetComponentsInChildren<T>(true).Length);
                summary =
                    $"戦闘エリア {Count<BattleEncounter>()}・イベント {Count<EventTrigger>()}・スポーン {Count<SpawnPoint>()}"
                    + $"・アイテム {Count<FieldItemPickup>()}・柱 {overlays.Where(IsPillars).Sum(s => s.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<MeshRenderer>(true).Length))}";
                foreach (var s in overlays)
                {
                    var roots = s.GetRootGameObjects();
                    if (IsPillars(s))
                        CheckPillars(roots, probe, issues);
                    else
                        CheckGameplay(roots, probe, issues);
                }
            }
            finally
            {
                foreach (var s in opened)
                    EditorSceneManager.CloseScene(s, true);
            }

            if (issues.Count == 0)
                Debug.Log($"{Tag} 手置きのもの({summary})はマップとずれていません。");
            else
                Debug.LogWarning(
                    $"{Tag} 手置きのもの({summary})のうち {issues.Count} 件がマップとずれています。図を変えたなら置き直してください。\n"
                        + string.Join("\n", issues.Select(i => "・" + i))
                );
            return issues.Count;
        }

        static bool IsPillars(Scene s) => s.name == PropSceneWorkflow.SceneName("Pillars");

        /// <summary>戦闘エリア・イベントのトリガー・スポーン位置・アイテム。</summary>
        static void CheckGameplay(GameObject[] roots, Probe probe, List<string> issues)
        {
            foreach (var root in roots)
            {
                foreach (var encounter in root.GetComponentsInChildren<BattleEncounter>(true))
                {
                    var b = encounter.GetComponent<BoxCollider>().bounds;
                    var label = $"戦闘エリア {encounter.name}";
                    if (b.size.x < ArenaSampleStep || b.size.z < ArenaSampleStep)
                    {
                        CheckPoint(
                            label,
                            new Vector3(b.center.x, b.min.y, b.center.z),
                            probe,
                            issues
                        );
                        continue;
                    }
                    // 広いエリアは床が全面にあるかだけ見る(縁の柵・壁はエリアの境目として含めてよい)
                    int total = 0,
                        missing = 0;
                    for (
                        var x = b.min.x + ArenaSampleStep * 0.5f;
                        x < b.max.x;
                        x += ArenaSampleStep
                    )
                    for (
                        var z = b.min.z + ArenaSampleStep * 0.5f;
                        z < b.max.z;
                        z += ArenaSampleStep
                    )
                    {
                        total++;
                        if (!probe.FloorBelow(new Vector3(x, b.min.y, z), 0.5f))
                            missing++;
                    }
                    if (missing > 0)
                        issues.Add(
                            $"{label}: 範囲の {missing * 100 / total}% に床がありません"
                                + $"(中心 {Fmt(b.center)}、{b.size.x:0.#} × {b.size.z:0.#}u)"
                        );
                }

                foreach (var trigger in root.GetComponentsInChildren<EventTrigger>(true))
                {
                    var b = trigger.GetComponent<Collider>().bounds;
                    CheckPoint(
                        $"イベント {trigger.name}",
                        new Vector3(b.center.x, b.min.y, b.center.z),
                        probe,
                        issues
                    );
                }

                foreach (var spawn in root.GetComponentsInChildren<SpawnPoint>(true))
                    CheckPoint($"スポーン {spawn.name}", spawn.transform.position, probe, issues);

                foreach (var item in root.GetComponentsInChildren<FieldItemPickup>(true))
                    CheckPoint($"アイテム {item.name}", item.transform.position, probe, issues);
            }
        }

        /// <summary>柱。同じ所に重なっていないか・屋根を突き抜けていないか・扉や階段に食い込んでいないか。</summary>
        static void CheckPillars(GameObject[] roots, Probe probe, List<string> issues)
        {
            var pillars = roots
                .SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true))
                .ToList();

            foreach (
                var dup in pillars
                    .GroupBy(p => (Fmt(p.bounds.center), Fmt(p.bounds.size)))
                    .Where(g => g.Count() > 1)
            )
                issues.Add($"柱: {dup.Count()} 本が同じ位置に重なっています({dup.Key.Item1})");

            foreach (var p in pillars)
            {
                var b = p.bounds;
                var owner = p.transform.parent != null ? p.transform.parent : p.transform;
                var label = $"柱 {owner.name}({Fmt(b.center)})";
                if (b.max.y > probe.RoofTop + 0.05f)
                    issues.Add(
                        $"{label}: 屋根({probe.RoofTop:0.#})より {b.max.y - probe.RoofTop:0.#}u 上に出ています"
                    );
                var blocked = probe
                    .MapOverlaps(b.center, b.extents - Vector3.one * 0.05f)
                    .Select(BlockingName)
                    .Where(n => n != null)
                    .Distinct()
                    .ToList();
                if (blocked.Count > 0)
                    issues.Add($"{label}: {string.Join("・", blocked)} に食い込んでいます");
            }
        }

        /// <summary>柱が食い込んではいけない当たり(扉・階段)なら表示名、それ以外(壁・床など)は null。</summary>
        static string BlockingName(Collider c)
        {
            var t = c.transform;
            if (t.name.StartsWith("AutoDoor_"))
                return t.name;
            if (t.name.StartsWith("StairsRamp_"))
                return "階段";
            var door = t.GetComponentInParent<SwingDoor>();
            return door != null ? door.name : null;
        }

        /// <summary>1点(床に立つもの)。真下に床があり、壁に埋まっていないか。</summary>
        static void CheckPoint(string label, Vector3 p, Probe probe, List<string> issues)
        {
            if (!probe.TryFloorBelow(p, PointFloorDrop, out var floorY))
                issues.Add($"{label}: 真下に床がありません({Fmt(p)})");
            else if (probe.InWall(new Vector3(p.x, floorY, p.z)))
                issues.Add($"{label}: 壁に埋まっています({Fmt(p)})");
        }

        static string Fmt(Vector3 v) => $"{v.x:0.#}, {v.y:0.#}, {v.z:0.#}";

        /// <summary>マップの当たりだけを相手にする問い合わせ。</summary>
        sealed class Probe
        {
            readonly Transform _map;
            readonly RaycastHit[] _hits = new RaycastHit[32];
            readonly Collider[] _overlaps = new Collider[256];

            /// <summary>マップでいちばん高い所(屋根・外周壁の上端)。</summary>
            public readonly float RoofTop;

            public Probe(Transform map)
            {
                _map = map;
                RoofTop = map.GetComponentsInChildren<Collider>(true)
                    .Where(c => !c.isTrigger)
                    .Select(c => c.bounds.max.y)
                    .DefaultIfEmpty(float.PositiveInfinity)
                    .Max();
            }

            public bool IsMap(Collider c) => !c.isTrigger && c.transform.IsChildOf(_map);

            /// <summary>p の少し上から真下へ、drop 以内にマップの上向きの面(床・階段)があるか。</summary>
            public bool FloorBelow(Vector3 p, float drop) => TryFloorBelow(p, drop, out _);

            /// <summary><see cref="FloorBelow"/> と同じ。見つかればいちばん上の床の高さを返す。</summary>
            public bool TryFloorBelow(Vector3 p, float drop, out float floorY)
            {
                const float lift = 0.5f;
                floorY = float.NegativeInfinity;
                var count = Physics.RaycastNonAlloc(
                    p + Vector3.up * lift,
                    Vector3.down,
                    _hits,
                    lift + drop,
                    ~0,
                    QueryTriggerInteraction.Ignore
                );
                for (var i = 0; i < count; i++)
                    if (IsMap(_hits[i].collider) && _hits[i].normal.y > 0.5f)
                        floorY = Mathf.Max(floorY, _hits[i].point.y);
                return !float.IsNegativeInfinity(floorY);
            }

            /// <summary>箱に重なるマップの当たり。</summary>
            public List<Collider> MapOverlaps(Vector3 center, Vector3 halfExtents)
            {
                var count = Physics.OverlapBoxNonAlloc(
                    center,
                    halfExtents,
                    _overlaps,
                    Quaternion.identity,
                    ~0,
                    QueryTriggerInteraction.Ignore
                );
                var result = new List<Collider>();
                for (var i = 0; i < count; i++)
                    if (IsMap(_overlaps[i]))
                        result.Add(_overlaps[i]);
                return result;
            }

            /// <summary>床面 <paramref name="p"/> から少し上でマップの当たり(壁など)に重なっているか。開閉する扉板は除く。</summary>
            public bool InWall(Vector3 p)
            {
                var count = Physics.OverlapSphereNonAlloc(
                    p + Vector3.up * WallProbeHeight,
                    WallProbeRadius,
                    _overlaps,
                    ~0,
                    QueryTriggerInteraction.Ignore
                );
                for (var i = 0; i < count; i++)
                    if (
                        IsMap(_overlaps[i])
                        && _overlaps[i].GetComponentInParent<SwingDoor>() == null
                    )
                        return true;
                return false;
            }
        }
    }
}
#endif
