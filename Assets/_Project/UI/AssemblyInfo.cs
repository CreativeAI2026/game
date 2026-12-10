using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("CreativeAI.Tests.EditMode")]
[assembly: InternalsVisibleTo("CreativeAI.Tests.PlayMode")]
// Editor の DialogueDebugSkipHotkey が DialogueDebugSkip を立てるため。
[assembly: InternalsVisibleTo("CreativeAI.EditorTools")]
// DevTools の DialogueSkipDebugLabel が同じ旗を読むため。
[assembly: InternalsVisibleTo("CreativeAI.DevTools")]
