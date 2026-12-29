using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CreativeAI.EditorTools;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 講堂の坂 `S` の読み込みと、片側だけ壁の扉の面揃えの検証。
    /// </summary>
    public sealed class MapAuditoriumDoorTests
    {
        [Test]
        public void 坂のマスは床なしになり脇のガラスの列まで段を広げる()
        {
            // 図は北(上)の行から書く。col 0 のガラスと坂の間に隙間が残らないよう、段は col 0 まで広がる
            var grid = Grid("#####", "$SSS#", "$SSS#", "$SSS#", "$...#");
            var auditoriums = Auditoriums(Auditorium(1, 3, 1, 3, "North", 40, 'C'));

            TestReflection.InvokeStatic(
                typeof(MapLayoutBuilder),
                "ClearSlopeCells",
                grid,
                auditoriums,
                "テスト"
            );

            for (var r = 1; r <= 3; r++)
            for (var c = 1; c <= 3; c++)
                Assert.That(grid[r, c], Is.EqualTo(' '), $"row {r} col {c}");
            var widened = auditoriums[0];
            Assert.That(TestReflection.GetField<int>(widened, "ColMin"), Is.EqualTo(0));
            Assert.That(TestReflection.GetField<int>(widened, "ColMax"), Is.EqualTo(3));
            Assert.That(TestReflection.GetField<int>(widened, "RowMin"), Is.EqualTo(1));
            Assert.That(TestReflection.GetField<int>(widened, "RowMax"), Is.EqualTo(3));
            Assert.That(TestReflection.GetField<int>(widened, "Steps"), Is.EqualTo(40));
        }

        [Test]
        public void 片側だけ壁の扉は廊下側の壁の面に揃う()
        {
            // 5F row 28 の col 100 と同じ形。扉の西はガラスの角、東は `#`。北が広い廊下
            var grid = Grid("......", "......", "......", "$C####", "$.....", "######");

            var offset = DoorOffset(grid, new Dictionary<(bool, int), int>(), 2, 1);

            Assert.That(offset, Is.EqualTo(SolidWallDoorOffset(true)));
        }

        [Test]
        public void 片側だけ壁の扉も本文の面揃えに従う()
        {
            var grid = Grid("......", "......", "......", "$C####", "$.....", "######");
            var faceSides = new Dictionary<(bool, int), int> { [(true, 2)] = -1 };

            var offset = DoorOffset(grid, faceSides, 2, 1);

            Assert.That(offset, Is.EqualTo(SolidWallDoorOffset(false)));
        }

        private static float DoorOffset(
            char[,] grid,
            Dictionary<(bool, int), int> faceSides,
            int row,
            int col
        )
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var floor = new bool[rows, cols];
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
                floor[r, c] = grid[r, c] != ' ';
            var layoutType = typeof(MapLayoutBuilder).GetNestedType(
                "LineLayout",
                BindingFlags.NonPublic
            );
            Assert.That(layoutType, Is.Not.Null);
            Func<char, bool> isPanel = ch => ch == '$' || ch == '&';
            var glassLayout = TestReflection.InvokeStatic(
                layoutType,
                "Build",
                grid,
                floor,
                rows,
                cols,
                isPanel
            );
            return (float)
                TestReflection.InvokeStatic(
                    typeof(MapLayoutBuilder),
                    "DoorOffset",
                    grid,
                    rows,
                    cols,
                    glassLayout,
                    faceSides,
                    row,
                    col,
                    true
                );
        }

        private static float SolidWallDoorOffset(bool facesPositive) =>
            (float)
                TestReflection.InvokeStatic(
                    typeof(MapLayoutBuilder),
                    "SolidWallDoorOffset",
                    facesPositive
                );

        private static object Auditorium(
            int colMin,
            int colMax,
            int rowMin,
            int rowMax,
            string up,
            int steps,
            char floorColor
        )
        {
            var type = NestedType("AuditoriumDef");
            var dir = Enum.Parse(NestedType("StairDir"), up);
            return Activator.CreateInstance(
                type,
                colMin,
                colMax,
                rowMin,
                rowMax,
                dir,
                steps,
                floorColor
            );
        }

        private static IList Auditoriums(params object[] items)
        {
            var list = (IList)
                Activator.CreateInstance(
                    typeof(List<>).MakeGenericType(NestedType("AuditoriumDef"))
                );
            foreach (var item in items)
                list.Add(item);
            return list;
        }

        private static Type NestedType(string name)
        {
            var type = typeof(MapLayoutBuilder).GetNestedType(name, BindingFlags.NonPublic);
            Assert.That(type, Is.Not.Null, name);
            return type;
        }

        // 図は北(上)の行から書く。grid[row, col] の row 0 が一番下の行
        private static char[,] Grid(params string[] map)
        {
            var grid = new char[map.Length, map[0].Length];
            for (var r = 0; r < map.Length; r++)
            for (var c = 0; c < map[0].Length; c++)
                grid[r, c] = map[map.Length - 1 - r][c];
            return grid;
        }
    }
}
