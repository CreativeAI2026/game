using System;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// プレイヤーの「モデル層」の窓口。仮モデル・本番モデルを差し替える単位のルートに置く(Animator と同じ GameObject)。
    ///
    /// ロジック層(PlayerController 等)はボーン名やボーンの軸を直接知らず、ここを経由して
    /// - Animator
    /// - Humanoid のボーン(<see cref="GetBone"/>。ボーン名が違っても同じ部位が取れる)
    /// - 取り付け点(<see cref="GetSocket"/>。武器の持ち手など。位置・向きはモデルごとにここで調整)
    /// を受け取る。モデルを差し替えるときは、新しいモデルにこのコンポーネントを付けてソケットを合わせるだけでよい。
    ///
    /// 前提: Avatar は Humanoid(Rig の Animation Type = Humanoid)。
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [DisallowMultipleComponent]
    public class PlayerModel : MonoBehaviour
    {
        [Serializable]
        private struct SocketEntry
        {
            public PlayerSocketId id;
            public Transform socket;
        }

        [Tooltip(
            "取り付け点の一覧。コンポーネントの ⋮ →「不足しているソケットを自動生成」で既定のボーンの下に作られる。"
                + "位置・向きはソケットの Transform で調整する"
        )]
        [SerializeField]
        private SocketEntry[] _sockets = Array.Empty<SocketEntry>();

        private Animator _animator;

        // 見た目の高さオフセットの基準(モデルの元の置き位置)
        private Vector3 _baseLocalPosition;

        // ロジック層の Awake から呼ばれることがあり、このコンポーネントの Awake より先になりうるため遅延取得する
        public Animator Animator =>
            _animator != null ? _animator : _animator = GetComponent<Animator>();

        private void Awake()
        {
            _baseLocalPosition = transform.localPosition;
            Assert.IsNotNull(Animator.avatar, $"{name}: Animator に Avatar が設定されていません");
            Assert.IsTrue(Animator.avatar.isHuman, $"{name}: Avatar が Humanoid ではありません");
            ValidateAnimatorParameters();
        }

        /// <summary>
        /// Controller に必須パラメータが揃っているかを検査する。名前の打ち間違いや消し忘れは
        /// SetTrigger 等が黙って無視されるため、起動時にまとめてエラーにする。
        /// </summary>
        private void ValidateAnimatorParameters()
        {
            AnimatorControllerParameter[] actual = Animator.parameters;
            foreach (var (paramName, type) in PlayerAnimatorParams.Required)
            {
                bool found = Array.Exists(actual, p => p.name == paramName && p.type == type);
                if (!found)
                    Debug.LogError(
                        $"{name}: Animator Controller にパラメータ「{paramName}」({type}) がありません。"
                            + "PlayerAnimatorParams と Animator の設定を揃えてください",
                        this
                    );
            }
        }

        /// <summary>
        /// プレイヤー配下の任意のコンポーネントから、そのプレイヤーのモデルを取得する。
        /// 武器が実行時にソケットへ付け替えられた後でも、ルートの PlayerController を経由して辿れる。
        /// </summary>
        public static PlayerModel Of(Component member)
        {
            var root = member.GetComponentInParent<PlayerController>(true);
            Assert.IsNotNull(root, $"{member.name}: 親階層に PlayerController が見つかりません");
            var model = root.GetComponentInChildren<PlayerModel>(true);
            Assert.IsNotNull(model, $"{root.name}: 子階層に PlayerModel が見つかりません");
            return model;
        }

        /// <summary>
        /// 見た目(モデル)だけを元の位置から上へずらす。0 で元に戻る。
        /// ルート(CharacterController)は動かさないので、接地判定・被弾判定・重力には影響しない。
        /// 跳躍演出のように、物理的に浮かせると接地判定と干渉する動きに使う。
        /// </summary>
        public void SetVisualHeightOffset(float height)
        {
            transform.localPosition = _baseLocalPosition + Vector3.up * height;
        }

        /// <summary>Humanoid のボーンを取得する(ボーン名に依存しない)。</summary>
        public Transform GetBone(HumanBodyBones bone)
        {
            Transform t = Animator.GetBoneTransform(bone);
            Assert.IsNotNull(
                t,
                $"{name}: Humanoid ボーン {bone} が Avatar に割り当てられていません"
            );
            return t;
        }

        public Transform GetSocket(PlayerSocketId id)
        {
            foreach (var entry in _sockets)
            {
                if (entry.id == id && entry.socket != null)
                    return entry.socket;
            }
            Debug.LogError(
                $"{name}: ソケット {id} が登録されていません。PlayerModel の ⋮ →「不足しているソケットを自動生成」を実行してください"
            );
            return null;
        }

        /// <summary>
        /// ソケットを自動生成するときの既定の親(武器リグのボーン名)。
        /// 武器リグのボーンはアニメーションで手からの角度が付くため、その子に置けば武器がアニメーション通りに振られる。
        /// モデルにこの名前のボーンが無い場合は <see cref="DefaultBoneOf"/> の手のボーンへ置く。
        /// </summary>
        public static string DefaultRigBoneNameOf(PlayerSocketId id) =>
            id switch
            {
                PlayerSocketId.SwordGrip => "Weapon_Root",
                PlayerSocketId.BowGrip => "Bow_Root",
                PlayerSocketId.ScytheGrip => "Weapon_Root",
                PlayerSocketId.ArrowHold => "Arrow_Root",
                PlayerSocketId.HammerGrip => "Weapon_Root",
                _ => throw new ArgumentOutOfRangeException(
                    nameof(id),
                    id,
                    "既定の武器リグボーンが未定義です"
                ),
            };

        /// <summary>武器リグのボーンが無いモデルで、ソケットを自動生成するときの親ボーン。</summary>
        public static HumanBodyBones DefaultBoneOf(PlayerSocketId id) =>
            id switch
            {
                PlayerSocketId.SwordGrip => HumanBodyBones.RightHand,
                PlayerSocketId.BowGrip => HumanBodyBones.LeftHand,
                PlayerSocketId.ScytheGrip => HumanBodyBones.RightHand,
                PlayerSocketId.ArrowHold => HumanBodyBones.RightHand,
                PlayerSocketId.HammerGrip => HumanBodyBones.RightHand,
                _ => throw new ArgumentOutOfRangeException(
                    nameof(id),
                    id,
                    "既定の親ボーンが未定義です"
                ),
            };
    }
}
