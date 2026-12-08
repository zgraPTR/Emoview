using System;
using System.IO;
using UnityEngine;

namespace EmoviewTool
{
    public static class EmoviewCaptureService
    {
        /// <summary>Renders a camera view and writes it as a PNG, restoring RenderTexture state on exit.</summary>
        public static void CaptureToPng(Camera camera, string outputPath, int width, int height)
        {
            if (camera == null)
            {
                Debug.LogError("[Emoview] Camera is null, cannot capture image.");
                return;
            }

            if (width <= 0 || height <= 0)
            {
                Debug.LogError($"[Emoview] Invalid capture dimensions specified: {width}x{height}. Dimensions must be positive.");
                return;
            }

            string directoryPath = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directoryPath) && !Directory.Exists(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;

            RenderTexture renderTexture = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, false);

            try
            {
                camera.targetTexture = renderTexture;
                camera.Render();

                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();

                File.WriteAllBytes(outputPath, texture.EncodeToPNG());
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Emoview] Failed to capture image to '{outputPath}': {ex.Message}");
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;

                RenderTexture.ReleaseTemporary(renderTexture);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
