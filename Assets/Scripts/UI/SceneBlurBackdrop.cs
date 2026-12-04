using UnityEngine;

namespace SaveWaterEG
{
    // Grabs what the game camera is showing right now and turns it into a small,
    // heavily downsampled texture. Stretched back over the screen with bilinear
    // filtering it reads as a soft blur of the live city, so a white card can sit
    // on top of it. If the capture fails for any reason this returns null and the
    // caller simply leaves the live scene visible.
    public static class SceneBlurBackdrop
    {
        public static Texture2D Grab(int width = 56)
        {
            Texture2D shot = null;
            RenderTexture rt = null;
            Texture2D small = null;
            var prev = RenderTexture.active;
            try
            {
                shot = ScreenCapture.CaptureScreenshotAsTexture();
                if (shot == null) return null;

                int w = Mathf.Max(8, width);
                int h = Mathf.Max(8, Mathf.RoundToInt((float)w * shot.height / Mathf.Max(1, shot.width)));

                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                rt.filterMode = FilterMode.Bilinear;
                Graphics.Blit(shot, rt);

                RenderTexture.active = rt;
                small = new Texture2D(w, h, TextureFormat.RGB24, false);
                small.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                small.Apply();
                small.filterMode = FilterMode.Bilinear;
                small.wrapMode = TextureWrapMode.Clamp;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[SaveWaterEG] blur backdrop skipped: " + e.Message);
                small = null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (shot != null) Object.Destroy(shot);
            }
            return small;
        }
    }
}
