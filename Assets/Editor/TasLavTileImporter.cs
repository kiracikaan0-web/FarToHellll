using UnityEditor;
using UnityEngine;

/// <summary>
/// Assets/Sprites/Tiles/TasLav klasorundeki parcalari diger tileset (RedDungeonSetSmooth) ile ayni olcekte ice aktarir:
/// 192 px karo, 64 PPU = 3 birim = Map1 Grid hucresi (3x3). Kare karolar hucreye tam oturur; susler ayni oranda buyuk/kucuk.
/// Karolar ortadan, susler (kaya, agac, kemik, cali...) alttan (yere basacak sekilde) pivotlanir.
/// </summary>
public class TasLavTileImporter : AssetPostprocessor
{
    private const string Folder = "Assets/Sprites/Tiles/TasLav/";
    private static readonly string[] Tiles = { "Parca_01", "Parca_02", "Parca_08", "Parca_09", "Parca_15", "Parca_24", "Parca_26", "Parca_27" };

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var imp = (TextureImporter)assetImporter;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = 64f;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.wrapMode = TextureWrapMode.Clamp;

        bool isTile = false;
        foreach (var t in Tiles) if (assetPath.Contains(t)) { isTile = true; break; }
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)(isTile ? SpriteAlignment.Center : SpriteAlignment.BottomCenter);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(settings);
    }
}
