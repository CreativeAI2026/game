using System;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// PlayerModel の ⋮ メニュー「不足しているソケットを自動生成」。
    /// 未登録のソケットを既定の親(武器リグのボーン。無ければ手のボーン)の直下に位置・回転ゼロで作って登録する。
    /// 親の直下に同名({id}Socket)のオブジェクトが既にあれば、作らずにそれを位置・回転ごと登録する。登録済みのものは触らない。
    /// </summary>
    internal static class PlayerModelSocketGenerator
    {
        [MenuItem("CONTEXT/PlayerModel/不足しているソケットを自動生成")]
        private static void CreateMissingSockets(MenuCommand command)
        {
            var model = (PlayerModel)command.context;
            Animator animator = model.GetComponent<Animator>();
            if (animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogError(
                    $"{model.name}: Humanoid の Avatar を Animator に設定してから実行してください"
                );
                return;
            }

            var serialized = new SerializedObject(model);
            SerializedProperty sockets = serialized.FindProperty("_sockets");
            foreach (PlayerSocketId id in Enum.GetValues(typeof(PlayerSocketId)))
            {
                int index = IndexOf(sockets, id);
                if (index >= 0 && Socket(sockets, index).objectReferenceValue != null)
                    continue;

                Transform socket = FindOrCreateSocket(model, animator, id);
                if (socket == null)
                    continue;

                if (index < 0)
                {
                    index = sockets.arraySize;
                    sockets.InsertArrayElementAtIndex(index);
                    sockets.GetArrayElementAtIndex(index).FindPropertyRelative("id").intValue =
                        (int)id;
                }
                Socket(sockets, index).objectReferenceValue = socket;
            }
            serialized.ApplyModifiedProperties();
        }

        private static Transform FindOrCreateSocket(
            PlayerModel model,
            Animator animator,
            PlayerSocketId id
        )
        {
            Transform bone = FindDescendant(model.transform, PlayerModel.DefaultRigBoneNameOf(id));
            if (bone == null)
            {
                bone = animator.GetBoneTransform(PlayerModel.DefaultBoneOf(id));
                if (bone == null)
                {
                    Debug.LogError(
                        $"{model.name}: {PlayerModel.DefaultBoneOf(id)} ボーンが見つからないため {id} を作れませんでした"
                    );
                    return null;
                }
                Debug.LogWarning(
                    $"{model.name}: 武器リグのボーン {PlayerModel.DefaultRigBoneNameOf(id)} が無いため、{id} を {bone.name} の下に作ります。"
                        + "武器はアニメーションで振られません",
                    bone
                );
            }

            string socketName = $"{id}Socket";
            Transform socket = bone.Find(socketName);
            if (socket != null)
            {
                DevLog.Log($"{model.name}: 既存の {socketName} を {id} として登録しました", socket);
                return socket;
            }

            var go = new GameObject(socketName);
            Undo.RegisterCreatedObjectUndo(go, "Create Player Sockets");
            go.transform.SetParent(bone, false);
            DevLog.Log(
                $"{model.name}: ソケット {socketName} を {bone.name} の下に作成しました",
                go
            );
            return go.transform;
        }

        private static int IndexOf(SerializedProperty sockets, PlayerSocketId id)
        {
            for (int i = 0; i < sockets.arraySize; i++)
            {
                if (
                    sockets.GetArrayElementAtIndex(i).FindPropertyRelative("id").intValue == (int)id
                )
                    return i;
            }
            return -1;
        }

        private static SerializedProperty Socket(SerializedProperty sockets, int index) =>
            sockets.GetArrayElementAtIndex(index).FindPropertyRelative("socket");

        private static Transform FindDescendant(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                    return child;
                Transform found = FindDescendant(child, childName);
                if (found != null)
                    return found;
            }
            return null;
        }
    }
}
