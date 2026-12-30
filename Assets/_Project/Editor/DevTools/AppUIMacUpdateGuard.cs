#if UNITY_EDITOR_WIN && UNITY_STANDALONE_OSX
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// Windows の Unity で Build Profile を macOS にしている間だけ、App UI パッケージの毎フレームの処理を止める。
    /// App UI はこの組み合わせで macOS 用の部品を呼ぼうとして毎フレーム失敗し、
    /// エラーが Editor.log に書かれ続けて数 GB になるため。App UI は Inference Engine の依存で入っているだけで、
    /// このプロジェクトでは使っていない。書き出したゲームには影響しない（エディターだけの処理）。
    /// </summary>
    [InitializeOnLoad]
    internal static class AppUIMacUpdateGuard
    {
        private const string AppUITypeName = "Unity.AppUI.Core.AppUI, Unity.AppUI";
        private const string UpdateMethodName = "EditorUpdate";

        static AppUIMacUpdateGuard()
        {
            Type appUI = Type.GetType(AppUITypeName);
            if (appUI == null)
                return; // パッケージが外されていれば、止める物も無い

            MethodInfo update = appUI.GetMethod(
                UpdateMethodName,
                BindingFlags.Static | BindingFlags.NonPublic
            );
            if (update == null)
            {
                Debug.LogWarning(
                    $"[AppUIMacUpdateGuard] App UI の {UpdateMethodName} が見つかりません。macOS を選んでいる間、Editor.log が増え続けるおそれがあります"
                );
                return;
            }

            // App UI が処理を登録するのは初期化の時なので、先に済ませてから外す
            RuntimeHelpers.RunClassConstructor(appUI.TypeHandle);
            EditorApplication.update -= (EditorApplication.CallbackFunction)
                Delegate.CreateDelegate(typeof(EditorApplication.CallbackFunction), update);
        }
    }
}
#endif
