using System;
using System.Linq;
using System.Reflection;
using CreativeAI.EditorTools;
using NUnit.Framework;
using UnityEditor.IMGUI.Controls;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>Dev State ウィンドウのイベント一覧で選んだとき、選んだ行の番号が返ることの検証。</summary>
    public class DevStateEventDropdownTests
    {
        [Test]
        public void ItemSelected_ReturnsTheIndexOfThePickedRow()
        {
            // AdvancedDropdownItem の id は名前から作り直されるので、id に入れた番号は当てにならない。
            var type = typeof(DevStateWindow).GetNestedType(
                "EventDropdown",
                BindingFlags.NonPublic
            );
            var picked = -1;
            var dropdown = Activator.CreateInstance(
                type,
                new AdvancedDropdownState(),
                new[] { "0_a", "1_b", "2_c", "3_d" },
                (Action<int>)(index => picked = index)
            );
            var root = (AdvancedDropdownItem)TestReflection.Invoke(dropdown, "BuildRoot");

            TestReflection.Invoke(dropdown, "ItemSelected", root.children.ElementAt(2));

            Assert.AreEqual(2, picked);
        }
    }
}
