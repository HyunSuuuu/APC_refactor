using System.IO;
using UnityEditor;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("APC.Tests")] // CharacterShadeMaskTests가 TryApply를 본다

namespace APC.EditorTools
{
    /// <summary>
    /// 캐릭터 그늘 마스크: 색은 PSD에, 모델러가 칠한 그늘 구역(알파)은 같은 이름 TGA에만 있는 텍스처가 있어, PSD를 가져올 때 TGA의 알파를 옮겨 담는다.
    /// `APC/Toon`이 그 알파로 따뜻한 그늘(0, 얼굴 · 피부) ↔ 차가운 그늘(1)을 고른다. PSD에 알파가 있으면 그대로 둔다.
    /// GetVersion을 넣거나 올리면 프로젝트의 모든 텍스처를 다시 가져온다 (약 1,500장 1.5분).
    /// </summary>
    sealed class CharacterShadeMask : AssetPostprocessor
    {
        const string Folder = "Assets/Art/Model/Worker/";
        const int Header = 18;

        string MaskPath => assetPath.StartsWith(Folder) && assetPath.EndsWith(".psd") && File.Exists(Path.ChangeExtension(assetPath, ".tga"))
            && !((TextureImporter)assetImporter).DoesSourceTextureHaveAlpha() ? Path.ChangeExtension(assetPath, ".tga") : null;

        void OnPreprocessTexture()
        {
            if (MaskPath != null) ((TextureImporter)assetImporter).alphaSource = TextureImporterAlphaSource.FromGrayScale; // 알파 있는 압축 형식을 고르게. 값은 아래에서 덮는다
        }

        void OnPostprocessTexture(Texture2D texture)
        {
            if (MaskPath is not { } path) return;
            context.DependsOnSourceAsset(path);
            var pixels = texture.GetPixels32();
            if (!TryApply(File.ReadAllBytes(path), pixels, texture.width, texture.height))
            {
                for (var i = 0; i < pixels.Length; i++) pixels[i].a = 255; // 마스크 없음 = 모두 차가운 그늘 (밝기가 마스크로 남지 않게)
                context.LogImportWarning($"[CharacterShadeMask] {path}: 압축 안 한 32비트 TGA가 아니라 그늘 마스크를 못 읽음");
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
        }

        /// <summary>압축 안 한 32비트 TGA의 알파를 `pixels`(아래 줄부터)에 옮긴다. 크기가 다르면 가까운 점.</summary>
        internal static bool TryApply(byte[] tga, Color32[] pixels, int width, int height)
        {
            if (tga.Length < Header || tga[2] != 2 || tga[16] != 32) return false;
            var (w, h, start) = (tga[12] | tga[13] << 8, tga[14] | tga[15] << 8, Header + tga[0]);
            if (w == 0 || h == 0 || tga.Length < start + w * h * 4) return false;
            var topFirst = (tga[17] & 0x20) != 0;
            for (var y = 0; y < height; y++)
            {
                var row = y * h / height;
                if (topFirst) row = h - 1 - row;
                for (var x = 0; x < width; x++) pixels[y * width + x].a = tga[start + (row * w + x * w / width) * 4 + 3];
            }
            return true;
        }
    }
}
