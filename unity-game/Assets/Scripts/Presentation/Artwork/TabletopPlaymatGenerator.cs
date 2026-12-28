using UnityEngine;
using UnityEngine.Rendering;

namespace Munchkin.Presentation.Artwork
{
    public static class TabletopPlaymatGenerator
    {
        private static Texture2D _cachedPlaymat;

        public static Texture2D GetOrCreate(Texture2D baseTable)
        {
            if (_cachedPlaymat != null) return _cachedPlaymat;

            bool hasGpu = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            int w = hasGpu ? 1280 : 640;
            int h = hasGpu ? 720 : 360;

            Color32[] pixels = ExtractOrCreateBaseOak(baseTable, w, h, hasGpu);
            PaintPlaymatOverlay(pixels, w, h);

            var result = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = "TavernTablePlaymat",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            result.SetPixels32(pixels);
            result.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            _cachedPlaymat = result;
            return _cachedPlaymat;
        }

        private static Color32[] ExtractOrCreateBaseOak(Texture2D baseTable, int w, int h, bool hasGpu)
        {
            if (baseTable != null && hasGpu)
            {
                RenderTexture prev = RenderTexture.active;
                RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                try
                {
                    Graphics.Blit(baseTable, rt);
                    RenderTexture.active = rt;
                    var readable = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false);
                    readable.ReadPixels(new Rect(0, 0, w, h), 0, 0, recalculateMipMaps: false);
                    readable.Apply(false, false);
                    Color32[] copied = readable.GetPixels32();
                    Object.Destroy(readable);
                    return copied;
                }
                finally
                {
                    RenderTexture.active = prev;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }

            var fallback = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)w;
                    float dx = (nx - 0.5f) * 1.6f;
                    float dy = (ny - 0.5f) * 1.6f;
                    float vignette = Mathf.Clamp01(1f - (dx * dx + dy * dy) * 0.45f);
                    int grain = ((x * 197 + y * 911) & 7) - 3;
                    byte r = (byte)Mathf.Clamp((int)(88 * vignette + 24 + grain), 0, 255);
                    byte g = (byte)Mathf.Clamp((int)(48 * vignette + 12 + grain / 2), 0, 255);
                    byte b = (byte)Mathf.Clamp((int)(22 * vignette + 6), 0, 255);
                    fallback[y * w + x] = new Color32(r, g, b, 255);
                }
            }
            return fallback;
        }

        private static void PaintPlaymatOverlay(Color32[] pixels, int w, int h)
        {
            float aspect = w / (float)h;

            // Screen-space normalized playmat rectangle (sy=0 top, sy=1 bottom), clear of all 6 player seats
            const float matLeft = 0.248f;
            const float matRight = 0.752f;
            const float matTop = 0.335f;
            const float matBottom = 0.665f;
            const float outerRadius = 0.022f;

            const float feltLeft = 0.260f;
            const float feltRight = 0.740f;
            const float feltTop = 0.355f;
            const float feltBottom = 0.645f;
            const float innerRadius = 0.015f;

            for (int py = 0; py < h; py++)
            {
                float sy = 1f - (py + 0.5f) / h;
                if (sy < matTop - 0.02f || sy > matBottom + 0.025f) continue;

                for (int px = 0; px < w; px++)
                {
                    float sx = (px + 0.5f) / w;
                    if (sx < matLeft - 0.02f || sx > matRight + 0.02f) continue;

                    int idx = py * w + px;
                    Color32 baseCol = pixels[idx];

                    float outerDist = SignedRoundedBox(sx, sy, matLeft, matTop, matRight, matBottom, outerRadius, aspect);
                    if (outerDist > 0f)
                    {
                        // Soft contact shadow around outer leather rim onto oak table
                        if (outerDist < 0.014f)
                        {
                            float shadow = 1f - (outerDist / 0.014f);
                            pixels[idx] = Multiply(baseCol, 1f - shadow * 0.42f);
                        }
                        continue;
                    }

                    int weave = (((px * 73856093) ^ (py * 19349663)) & 7) - 3;
                    float innerDist = SignedRoundedBox(sx, sy, feltLeft, feltTop, feltRight, feltBottom, innerRadius, aspect);

                    if (innerDist >= 0f)
                    {
                        // Dark saddle-leather border + brass corner accents + gold stitch line
                        bool isCornerBrass =
                            (Mathf.Abs(sx - matLeft) < 0.026f || Mathf.Abs(sx - matRight) < 0.026f) &&
                            (Mathf.Abs(sy - matTop) < 0.038f || Mathf.Abs(sy - matBottom) < 0.038f) &&
                            outerDist < -0.003f;

                        Color32 leather = isCornerBrass
                            ? new Color32((byte)Mathf.Clamp(184 + weave * 2, 0, 255), (byte)Mathf.Clamp(136 + weave * 2, 0, 255), 58, 255)
                            : new Color32((byte)Mathf.Clamp(52 + weave, 0, 255), (byte)Mathf.Clamp(30 + weave, 0, 255), 17, 255);

                        // Dashed gold stitching midway along the leather border
                        if (!isCornerBrass && Mathf.Abs(innerDist - 0.0065f) < 0.0018f)
                        {
                            int stitchPhase = ((px / 6) + (py / 6)) & 3;
                            if (stitchPhase < 2)
                                leather = new Color32(212, 164, 78, 255);
                        }

                        pixels[idx] = Blend(baseCol, leather, 0.92f);
                        continue;
                    }

                    // Inside felt playfield: check left/right recessed deck wells vs central encounter felt
                    float leftWellDist = SignedRoundedBox(sx, sy, 0.264f, 0.368f, 0.382f, 0.632f, 0.011f, aspect);
                    float rightWellDist = SignedRoundedBox(sx, sy, 0.618f, 0.368f, 0.736f, 0.632f, 0.011f, aspect);

                    if (leftWellDist <= 0f || rightWellDist <= 0f)
                    {
                        float wd = Mathf.Min(leftWellDist, rightWellDist);
                        bool trim = wd > -0.0028f;
                        Color32 wellCol = trim
                            ? new Color32(174, 128, 58, 255)
                            : new Color32((byte)Mathf.Clamp(40 + weave, 0, 255), (byte)Mathf.Clamp(24 + weave / 2, 0, 255), 15, 255);
                        pixels[idx] = Blend(baseCol, wellCol, 0.86f);
                        continue;
                    }

                    // Central emerald-olive tavern felt with warm candlelit radial glow & engraved encounter ring
                    float cdx = (sx - 0.50f) * aspect;
                    float cdy = sy - 0.508f;
                    float cRad = Mathf.Sqrt(cdx * cdx + cdy * cdy);
                    float centerGlow = Mathf.Clamp01(1f - cRad / 0.32f);

                    int fr = Mathf.Clamp((int)(30 + centerGlow * 18 + weave), 0, 255);
                    int fg = Mathf.Clamp((int)(58 + centerGlow * 28 + weave), 0, 255);
                    int fb = Mathf.Clamp((int)(40 + centerGlow * 14 + weave / 2), 0, 255);
                    Color32 feltCol = new Color32((byte)fr, (byte)fg, (byte)fb, 255);

                    // Subtle recessed shadow right inside the leather inner seam
                    if (innerDist > -0.008f)
                    {
                        float seamShade = 1f - ((innerDist + 0.008f) / 0.008f) * 0.32f;
                        feltCol = Multiply(feltCol, seamShade);
                    }

                    // Engraved antique-gold central Encounter Ring (double circle)
                    if (Mathf.Abs(cRad - 0.118f) < 0.0024f || Mathf.Abs(cRad - 0.106f) < 0.0016f)
                    {
                        feltCol = Blend(feltCol, new Color32(204, 158, 76, 255), 0.68f);
                    }

                    pixels[idx] = Blend(baseCol, feltCol, 0.84f);
                }
            }
        }

        private static float SignedRoundedBox(float sx, float sy, float left, float top, float right, float bottom, float r, float aspect)
        {
            float cx = (left + right) * 0.5f;
            float cy = (top + bottom) * 0.5f;
            float hx = (right - left) * 0.5f * aspect - r;
            float hy = (bottom - top) * 0.5f - r;
            float dx = Mathf.Abs(sx - cx) * aspect - hx;
            float dy = Mathf.Abs(sy - cy) - hy;
            float outLen = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
            float inLen = Mathf.Min(Mathf.Max(dx, dy), 0f);
            return outLen + inLen - r;
        }

        private static Color32 Multiply(Color32 c, float factor)
        {
            factor = Mathf.Clamp01(factor);
            return new Color32(
                (byte)(c.r * factor),
                (byte)(c.g * factor),
                (byte)(c.b * factor),
                c.a);
        }

        private static Color32 Blend(Color32 a, Color32 b, float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return new Color32(
                (byte)(a.r * inv + b.r * t),
                (byte)(a.g * inv + b.g * t),
                (byte)(a.b * inv + b.b * t),
                255);
        }
    }
}
