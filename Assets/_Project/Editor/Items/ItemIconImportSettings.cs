using UnityEditor;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// アイテムアイコンPNG(Art/UI/Items 配下)のインポート設定を標準へ自動で揃える AssetPostprocessor(冪等)。
    /// Sprite / Alpha Is Transparency ON; mipmaps OFF and Bilinear filtering.
    /// Inspector で変えても再インポートで戻る。武器プレースホルダ(他班素材)は対象外。
    /// </summary>
    public sealed class ItemIconImportSettings : AssetPostprocessor
    {
        // 対象フォルダ(アイテムアイコンの置き場)。
        private static readonly string[] TargetFolders =
        {
            "Assets/_Project/Art/UI/Items/Food/",
            "Assets/_Project/Art/UI/Items/Equipment/",
            "Assets/_Project/Art/UI/Items/Important/",
        };

        private void OnPreprocessTexture()
        {
            if (!IsTarget(assetPath))
                return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
        }

        private static bool IsTarget(string path)
        {
            if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                return false;
            foreach (var folder in TargetFolders)
                if (path.StartsWith(folder, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }
}
