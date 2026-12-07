using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 画像のサイズのルール(UI は縦横 4 の倍数、全体で 4096 以下)の検証。
    /// 4 の倍数でない UI 画像は圧縮が効かず非圧縮のままメモリに載り、大きすぎる画像はリポジトリを重くする。
    /// </summary>
    public sealed class TextureSizeRulesTests
    {
        private const string ProjectRoot = "Assets/_Project";
        private const string UIArtRoot = "Assets/_Project/Art/UI";
        private const int MaxSourceSize = 4096;

        [Test]
        public void UITextures_HaveSizesMultipleOfFour()
        {
            List<string> violations = FindTextures(UIArtRoot)
                .Where(texture => texture.Width % 4 != 0 || texture.Height % 4 != 0)
                .Select(texture => texture.ToString())
                .ToList();

            Assert.That(
                violations,
                Is.Empty,
                "縦横が 4 の倍数でない UI 画像(透明な余白を足して直す):\n"
                    + string.Join("\n", violations)
            );
        }

        [Test]
        public void Textures_AreNotLargerThanMaxSize()
        {
            List<string> violations = FindTextures(ProjectRoot)
                .Where(texture => texture.Width > MaxSourceSize || texture.Height > MaxSourceSize)
                .Select(texture => texture.ToString())
                .ToList();

            Assert.That(
                violations,
                Is.Empty,
                $"{MaxSourceSize}px を超える画像(縮めてから入れる):\n"
                    + string.Join("\n", violations)
            );
        }

        private static List<SourceTexture> FindTextures(string folder)
        {
            List<SourceTexture> textures = AssetDatabase
                .FindAssets("t:Texture2D", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct()
                .Select(path => (path, importer: AssetImporter.GetAtPath(path) as TextureImporter))
                .Where(pair => pair.importer != null)
                .Select(pair =>
                {
                    pair.importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                    return new SourceTexture(pair.path, width, height);
                })
                .OrderBy(texture => texture.Path, StringComparer.Ordinal)
                .ToList();

            // フォルダを移して 0 枚になり、何も検証せずに通るのを防ぐ
            Assert.That(textures, Is.Not.Empty, $"{folder} に画像が見つからない");
            return textures;
        }

        private readonly struct SourceTexture
        {
            public SourceTexture(string path, int width, int height)
            {
                Path = path;
                Width = width;
                Height = height;
            }

            public string Path { get; }
            public int Width { get; }
            public int Height { get; }

            public override string ToString() => $"{Path}({Width}×{Height})";
        }
    }
}
