using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// EventSystem のアクション資産にある UI アクションマップを最初から有効にする。
    /// 入力モジュールが使う決定・移動などに加え、タブ切り替えや会話の操作も最初の1回目から受け付けるため。
    /// </summary>
    [RequireComponent(typeof(EventSystem))]
    public sealed class UIActionMapEnabler : MonoBehaviour
    {
        private void Awake()
        {
            if (
                TryGetComponent<InputSystemUIInputModule>(out var module)
                && module.actionsAsset != null
            )
            {
                module.actionsAsset.FindActionMap(UIInputActionMap.UIMapName, false)?.Enable();
            }
        }
    }
}
