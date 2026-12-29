using System;
using System.Collections.Generic;
using System.Linq;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// イベント演出プレビューの、シーンを読む・仮の人物を立たせる・遮りを調べる処理。
    /// 仮の人物と一時的な当たり判定は保存されないオブジェクトで作り、<see cref="Dispose"/> で必ず消す。
    /// </summary>
    public sealed class EventStagingScene : IDisposable
    {
        private const string PlayerRigPath =
            "Assets/_Project/Features/Player/Prefabs/PlayerRig.prefab";

        // 遮りを調べるとき、当たり判定の無い見た目に一時的な当たりを足す範囲(人物からの距離 m)。
        private const float TempColliderRange = 40f;

        // 遮りとカメラの置き場所を調べるときの、当たりの受け皿(多数の候補を調べるので使い回す)。
        private static readonly RaycastHit[] HitBuffer = new RaycastHit[64];
        private static readonly Collider[] ColliderBuffer = new Collider[64];

        private readonly List<GameObject> _proxies = new();
        private readonly List<MeshCollider> _tempColliders = new();
        private readonly Dictionary<string, FramingSubject> _subjects = new();
        private bool? _hitBackfacesBefore; // 一時的な当たりを足す前の設定(足していなければ null)

        /// <summary>いま立たせている人物(名前 → 構図を調べるための大きさ)。</summary>
        public IReadOnlyDictionary<string, FramingSubject> Subjects => _subjects;

        /// <summary>ロード済みのシーンから、ID で到着位置の目印を探す。</summary>
        public static (Vector3 position, float yaw)? FindPoint(string id)
        {
            var point = SpawnPoint.Find(id);
            if (point == null)
                return null;
            return (point.transform.position, point.transform.eulerAngles.y);
        }

        /// <summary>ロード済みのシーンから、ID でカメラの目印を探す(編集中は登録されないので総なめする)。</summary>
        public static EventShotPoint FindShot(string id) =>
            UnityEngine
                .Object.FindObjectsByType<EventShotPoint>(FindObjectsInactive.Include)
                .FirstOrDefault(p => p.Id == id);

        /// <summary>
        /// イベントの始めから出ている、シーンに置いた人物(進行度で出るもの)。
        /// 人物の設定(出す進行度・フラグ・消すイベント・移る先)を、イベントの発火条件と照らして決める。
        /// </summary>
        public static Dictionary<string, StagedActor> InitialActors(EventDefinition definition)
        {
            var result = new Dictionary<string, StagedActor>();
            var progress = -1;
            var flags = new Dictionary<string, string>();
            foreach (var condition in definition.Conditions)
            {
                if (condition.Negated)
                    continue;
                if (condition.Type == ConditionType.Progress && !condition.IsRange)
                    progress = condition.ProgressValue;
                if (condition.Type == ConditionType.Flag)
                    flags[condition.FlagKey] = condition.FlagValue;
            }
            if (progress < 0)
                return result;

            foreach (
                var presence in UnityEngine.Object.FindObjectsByType<EventCharacterPresence>(
                    FindObjectsInactive.Include
                )
            )
            {
                var so = new SerializedObject(presence);
                if (so.FindProperty("_onlyByCommand").boolValue)
                    continue;
                if (so.FindProperty("_fromProgress").intValue > progress)
                    continue;
                var flagKey = so.FindProperty("_requiredFlagKey").stringValue;
                if (
                    !string.IsNullOrEmpty(flagKey)
                    && (
                        !flags.TryGetValue(flagKey, out var value)
                        || value != so.FindProperty("_requiredFlagValue").stringValue
                    )
                )
                    continue;
                if (HiddenByEvents(so, definition, progress))
                    continue;

                var t = presence.transform;
                var moved = so.FindProperty("_movedPoint").objectReferenceValue as Transform;
                var movedFrom = so.FindProperty("_movedFromProgress").intValue;
                if (moved != null && movedFrom > 0 && progress >= movedFrom)
                    t = moved;
                result[presence.name] = new StagedActor(t.position, t.eulerAngles.y);
            }
            return result;
        }

        // 消すイベントのうち、もう終わったもの(進行度が過ぎた)か、このイベント自身(終わってから消すもの以外)があれば消えている。
        private static bool HiddenByEvents(
            SerializedObject so,
            EventDefinition definition,
            int progress
        )
        {
            var list = so.FindProperty("_hideOnEvents");
            var afterEnd = so.FindProperty("_hideOnlyAfterEnd").boolValue;
            for (var i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is not EventDefinition hide)
                    continue;
                if (hide == definition)
                {
                    if (!afterEnd)
                        return true;
                    continue;
                }
                if (hide.AdvancesProgress && hide.NextProgress <= progress)
                    return true;
            }
            return false;
        }

        /// <summary>場面の人物を、仮の姿で立たせる(前に立たせたものは消す)。</summary>
        public void Stage(StagedMoment moment)
        {
            ClearProxies();
            foreach (var pair in moment.Actors)
            {
                var source = ModelSource(pair.Key);
                if (source == null)
                    continue;
                var proxy = UnityEngine.Object.Instantiate(source);
                proxy.name = $"[Preview] {pair.Key}";
                proxy.hideFlags = HideFlags.HideAndDontSave;
                proxy.transform.SetPositionAndRotation(
                    pair.Value.Position,
                    Quaternion.Euler(0f, pair.Value.Yaw, 0f)
                );
                proxy.transform.localScale = source.transform.lossyScale;
                proxy.SetActive(true);
                foreach (var collider in proxy.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(collider);
                Pose(proxy, pair.Value.State);
                _proxies.Add(proxy);
                _subjects[pair.Key] = Measure(pair.Key, proxy, pair.Value);
            }
        }

        // 人物の見た目の元。プレイヤーはプレハブのモデル、ほかは EventCharacterPresence のモデル。
        private static GameObject ModelSource(string name)
        {
            if (name == EventStagingSimulator.Player)
            {
                var rig = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPath);
                var animator = rig != null ? rig.GetComponentInChildren<Animator>(true) : null;
                return animator != null ? animator.gameObject : null;
            }
            var presence = UnityEngine
                .Object.FindObjectsByType<EventCharacterPresence>(FindObjectsInactive.Include)
                .FirstOrDefault(p => p.name == name);
            return presence != null ? presence.ModelRoot : null;
        }

        // 動き(無ければ既定の状態)の姿勢にする。次の状態へ移る動きは移った先、それ以外は半分の時点の姿勢を取る。
        private static void Pose(GameObject proxy, string state)
        {
            var animator = proxy.GetComponentInChildren<Animator>(true);
            if (
                animator == null
                || animator.runtimeAnimatorController is not AnimatorController controller
            )
                return;
            var clip = FindClip(controller, state);
            if (clip == null)
                return;
            clip.SampleAnimation(
                animator.gameObject,
                string.IsNullOrEmpty(state) ? 0f : clip.length * 0.5f
            );
        }

        private static AnimationClip FindClip(AnimatorController controller, string state)
        {
            foreach (var layer in controller.layers)
            {
                var found = string.IsNullOrEmpty(state)
                    ? layer.stateMachine.defaultState
                    : SettledState(FindState(layer.stateMachine, state));
                var clip = ClipOf(found != null ? found.motion : null);
                if (clip != null)
                    return clip;
                if (string.IsNullOrEmpty(state))
                    break;
            }
            return null;
        }

        // 終わると次の状態へ移る動き(うずくまる → 震え、立ち上がる → 待機)は、移った先の姿勢がそのあと続くので、その状態を使う。
        private static AnimatorState SettledState(AnimatorState state)
        {
            for (var i = 0; i < 4 && state != null; i++)
            {
                var next = state.transitions.FirstOrDefault(t =>
                    t.hasExitTime && t.destinationState != null
                );
                if (next == null)
                    break;
                state = next.destinationState;
            }
            return state;
        }

        private static AnimatorState FindState(AnimatorStateMachine machine, string name)
        {
            foreach (var child in machine.states)
                if (child.state.name == name)
                    return child.state;
            foreach (var sub in machine.stateMachines)
            {
                var found = FindState(sub.stateMachine, name);
                if (found != null)
                    return found;
            }
            return null;
        }

        private static AnimationClip ClipOf(Motion motion) =>
            motion switch
            {
                AnimationClip clip => clip,
                BlendTree tree when tree.children.Length > 0 => ClipOf(tree.children[0].motion),
                _ => null,
            };

        // 見た目の大きさを測る。骨のある人物は姿勢を付けたメッシュの高さと骨に付けた部品、骨の無いものは描画の範囲を使う。
        // 骨のある人物の描画の範囲は、姿勢を付ける前(腕を広げた形)のままなので使わない。
        private static FramingSubject Measure(string name, GameObject proxy, StagedActor actor)
        {
            if (proxy.GetComponentInChildren<SkinnedMeshRenderer>() == null)
            {
                var renderers = proxy.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0)
                    return new FramingSubject(
                        name,
                        actor.Position,
                        actor.Position.y,
                        actor.Position.y + 1f,
                        1f,
                        actor.Yaw
                    );
                var bounds = renderers[0].bounds;
                foreach (var r in renderers)
                    bounds.Encapsulate(r.bounds);
                var size = Mathf.Clamp(Mathf.Min(bounds.size.x, bounds.size.z), 0.6f, 2.5f);
                return new FramingSubject(
                    name,
                    actor.Position,
                    bounds.min.y,
                    bounds.max.y,
                    size,
                    actor.Yaw
                );
            }

            // 高さは、姿勢を付けたメッシュの頂点の一番上(蓄音機のラッパのように骨より高く出る形も入る)。
            var bottom = actor.Position.y;
            var top = bottom + 0.5f;
            foreach (var skinned in proxy.GetComponentsInChildren<SkinnedMeshRenderer>())
                top = Mathf.Max(top, PosedTop(skinned));
            // 骨に付けた部品(持ち物など)の描画の範囲も入れる。
            foreach (var part in proxy.GetComponentsInChildren<MeshRenderer>())
                top = Mathf.Max(top, part.bounds.max.y);
            // 横の広がりは腕や揺れ物で安定しないので、幅は高さから決める。
            // 人は高さの 3 割(肩幅の目安)、低いもの(かがんだ人・ハリボテ)は 1.2m を下限にする。
            var height = top - bottom;
            var width = Mathf.Max(height * 0.3f, Mathf.Min(height, 1.2f));
            return new FramingSubject(name, actor.Position, bottom, top, width, actor.Yaw);
        }

        // 今の姿勢での、メッシュの一番高い頂点のワールドの高さ。骨の行列と重みで頂点を動かして求める
        // (BakeMesh はモデルの拡大率の扱いが入り組んでいて、高さが合わないことがある)。
        private static float PosedTop(SkinnedMeshRenderer skinned)
        {
            var mesh = skinned.sharedMesh;
            var bones = skinned.bones;
            if (mesh == null || bones.Length == 0)
                return float.MinValue;
            var bindposes = mesh.bindposes;
            var rows = new Vector4[bones.Length]; // 骨ごとの、頂点から高さを出す行列の行
            for (var i = 0; i < bones.Length && i < bindposes.Length; i++)
            {
                if (bones[i] == null)
                    continue;
                var m = bones[i].localToWorldMatrix * bindposes[i];
                rows[i] = new Vector4(m.m10, m.m11, m.m12, m.m13);
            }
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            if (weights.Length != vertices.Length)
                return float.MinValue;
            var top = float.MinValue;
            for (var v = 0; v < vertices.Length; v++)
            {
                var p = new Vector4(vertices[v].x, vertices[v].y, vertices[v].z, 1f);
                var w = weights[v];
                var y =
                    w.weight0 * Vector4.Dot(rows[w.boneIndex0], p)
                    + w.weight1 * Vector4.Dot(rows[w.boneIndex1], p)
                    + w.weight2 * Vector4.Dot(rows[w.boneIndex2], p)
                    + w.weight3 * Vector4.Dot(rows[w.boneIndex3], p);
                top = Mathf.Max(top, y);
            }
            return top;
        }

        /// <summary>
        /// 当たり判定の無い見た目(家具・ガラスなど)に、一時的な当たりを足す(遮りを調べるため)。
        /// <see cref="RemoveTempColliders"/> か <see cref="Dispose"/> で消す。
        /// </summary>
        public void AddTempColliders(Vector3 around)
        {
            RemoveTempColliders();
            foreach (
                var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(
                    FindObjectsInactive.Exclude
                )
            )
            {
                if (!renderer.enabled || renderer.GetComponent<Collider>() != null)
                    continue;
                if (
                    (renderer.bounds.ClosestPoint(around) - around).sqrMagnitude
                    > TempColliderRange * TempColliderRange
                )
                    continue;
                if (renderer.GetComponentInParent<Animator>() != null)
                    continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                    continue;
                var collider = renderer.gameObject.AddComponent<MeshCollider>();
                collider.hideFlags = HideFlags.HideAndDontSave;
                collider.sharedMesh = filter.sharedMesh;
                _tempColliders.Add(collider);
            }
            _hitBackfacesBefore ??= Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true; // ガラスなど片面の見た目も当たるように
            Physics.SyncTransforms();
        }

        /// <summary>一時的に足した当たりを消す。</summary>
        public void RemoveTempColliders()
        {
            foreach (var collider in _tempColliders)
                if (collider != null)
                    UnityEngine.Object.DestroyImmediate(collider);
            _tempColliders.Clear();
            if (_hitBackfacesBefore != null)
                Physics.queriesHitBackfaces = _hitBackfacesBefore.Value;
            _hitBackfacesBefore = null;
        }

        /// <summary>カメラから点までが、地形や置き物に遮られているか(人物の当たりは見ない)。</summary>
        public static bool IsBlocked(Vector3 from, Vector3 to)
        {
            var count = Physics.RaycastNonAlloc(
                from,
                (to - from).normalized,
                HitBuffer,
                Vector3.Distance(from, to) - 0.3f,
                ~0,
                QueryTriggerInteraction.Ignore
            );
            for (var i = 0; i < count; i++)
                if (!IsCharacter(HitBuffer[i].collider))
                    return true;
            return false;
        }

        /// <summary>カメラを置けるか(周り 0.5m と、上 0.5m までが空いている = 天井の 0.5m 下まで)。</summary>
        public static bool IsCameraSpotFree(Vector3 position)
        {
            var count = Physics.OverlapSphereNonAlloc(
                position,
                0.5f,
                ColliderBuffer,
                ~0,
                QueryTriggerInteraction.Ignore
            );
            for (var i = 0; i < count; i++)
                if (!IsCharacter(ColliderBuffer[i]))
                    return false;
            return !Physics.Raycast(position, Vector3.up, 0.5f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>点の真上の天井の高さ(無ければ float.MaxValue)。</summary>
        public static float CeilingAbove(Vector3 point) =>
            Physics.Raycast(point, Vector3.up, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y
                : float.MaxValue;

        private static bool IsCharacter(Collider collider) =>
            collider.GetComponentInParent<EventCharacterPresence>() != null
            || collider.GetComponentInParent<Animator>() != null;

        private void ClearProxies()
        {
            foreach (var proxy in _proxies)
                if (proxy != null)
                    UnityEngine.Object.DestroyImmediate(proxy);
            _proxies.Clear();
            _subjects.Clear();
        }

        /// <summary>仮の人物と一時的な当たりを消す。</summary>
        public void Dispose()
        {
            ClearProxies();
            RemoveTempColliders();
        }
    }
}
