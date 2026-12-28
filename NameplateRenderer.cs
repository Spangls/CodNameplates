using UnityEngine;
using UObject = UnityEngine.Object;

namespace CodNameplates
{
    internal static class NameplateRenderer
    {
        private static readonly string[] FontCandidates = { "Bahnschrift", "Segoe UI", "Arial" };
        private static readonly Color DebugLongRangeColor = new Color(1f, 0.85f, 0.35f, 0.45f);

        private static Texture2D _whiteTex;
        private static Texture2D _backingTex;
        private static Texture2D _ringTex;
        private static Font _dynamicFont;
        private static GUIStyle _labelStyle;
        private static GUIContent _content = new GUIContent();
        private static int _cachedFontSize = -1;

        internal static void DrawNameplate(Vector2 anchorGui, string text, Color baseColor, float alpha, float scale)
        {
            float finalAlpha = Mathf.Clamp01(alpha * Plugin.Opacity.Value);
            if (finalAlpha <= 0.01f)
                return;

            EnsureResources();

            NameplateDisplayMode displayMode = Plugin.DisplayMode.Value;
            MarkerIconStyle iconStyle = Plugin.IconStyle.Value;
            float diamondSize = Mathf.Max(4f, 6f * scale);
            float dotSize = Mathf.Max(3.5f, 4.5f * scale);
            float iconGap = Mathf.Max(2f, 3f * scale);

            Color prevColor = GUI.color;
            Color iconColor = new Color(baseColor.r, baseColor.g, baseColor.b, finalAlpha);
            Color iconBorder = new Color(0f, 0f, 0f, 0.8f * finalAlpha);

            if (displayMode == NameplateDisplayMode.IconOnly)
            {
                if (iconStyle == MarkerIconStyle.DotBelow)
                    DrawDot(anchorGui, dotSize, iconColor, iconBorder);
                else
                    DrawDiamond(anchorGui, diamondSize, iconColor, iconBorder);

                GUI.color = prevColor;
                return;
            }

            if (string.IsNullOrEmpty(text))
            {
                GUI.color = prevColor;
                return;
            }

            int targetFontSize = Mathf.Clamp(Mathf.RoundToInt(Plugin.FontSize.Value * scale), 9, 48);
            EnsureStyle(targetFontSize);

            _content.text = text;
            Vector2 textSize = _labelStyle.CalcSize(_content);

            bool drawIcon = displayMode == NameplateDisplayMode.NameAndIcon && iconStyle != MarkerIconStyle.None;
            float textCenterX = anchorGui.x;
            float bottomY = anchorGui.y;

            if (drawIcon)
            {
                if (iconStyle == MarkerIconStyle.DiamondBelow)
                    bottomY -= (diamondSize + iconGap);
                else if (iconStyle == MarkerIconStyle.DotBelow)
                    bottomY -= (dotSize + iconGap);
                else if (iconStyle == MarkerIconStyle.DiamondLeft)
                    textCenterX += (diamondSize + iconGap) * 0.5f;
            }

            Rect textRect = new Rect(
                Mathf.Round(textCenterX - textSize.x * 0.5f),
                Mathf.Round(bottomY - textSize.y),
                Mathf.Ceil(textSize.x),
                Mathf.Ceil(textSize.y));

            // Subtle feathered MW 2019 dark horizontal backing
            if (Plugin.ShowBackingGradient.Value && _backingTex != null)
            {
                float padX = Mathf.Max(14f, 18f * scale);
                float padY = Mathf.Max(2f, 3f * scale);
                Rect bgRect = new Rect(
                    textRect.x - padX,
                    textRect.y - padY,
                    textRect.width + padX * 2f,
                    textRect.height + padY * 2f);
                GUI.color = new Color(0f, 0f, 0f, 0.38f * finalAlpha);
                GUI.DrawTexture(bgRect, _backingTex);
            }

            // Crisp shadow + subtle outline for bright outdoor backgrounds
            Color outlineColor = new Color(0f, 0f, 0f, 0.45f * finalAlpha);
            Color shadowColor = new Color(0f, 0f, 0f, 0.85f * finalAlpha);

            _labelStyle.normal.textColor = outlineColor;
            GUI.Label(new Rect(textRect.x - 1f, textRect.y, textRect.width, textRect.height), _content, _labelStyle);
            GUI.Label(new Rect(textRect.x, textRect.y - 1f, textRect.width, textRect.height), _content, _labelStyle);

            _labelStyle.normal.textColor = shadowColor;
            GUI.Label(new Rect(textRect.x + 1f, textRect.y + 1f, textRect.width, textRect.height), _content, _labelStyle);

            // Main colored nickname
            _labelStyle.normal.textColor = iconColor;
            GUI.Label(textRect, _content, _labelStyle);

            // MW 2019 marker icon
            if (drawIcon)
            {
                if (iconStyle == MarkerIconStyle.DiamondBelow)
                {
                    Vector2 center = new Vector2(anchorGui.x, textRect.yMax + iconGap * 0.5f + diamondSize * 0.5f - 1f);
                    DrawDiamond(center, diamondSize, iconColor, iconBorder);
                }
                else if (iconStyle == MarkerIconStyle.DiamondLeft)
                {
                    Vector2 center = new Vector2(textRect.x - iconGap - diamondSize * 0.5f, textRect.center.y);
                    DrawDiamond(center, diamondSize, iconColor, iconBorder);
                }
                else if (iconStyle == MarkerIconStyle.DotBelow)
                {
                    Vector2 center = new Vector2(anchorGui.x, textRect.yMax + iconGap * 0.5f + dotSize * 0.5f - 1f);
                    DrawDot(center, dotSize, iconColor, iconBorder);
                }
            }

            GUI.color = prevColor;
        }

        internal static void DrawDebugCones(CameraHelper camHelper, bool isAiming)
        {
            if (!Plugin.ShowDebugCones.Value)
                return;

            Camera coneCam = camHelper.GetConeCamera();
            if (coneCam == null)
                return;

            EnsureResources();
            if (_ringTex == null)
                return;

            Vector2 center = camHelper.GetConeCenterGui();
            float outerDeg = isAiming ? Plugin.AdsOuterConeAngle.Value : Plugin.HipfireOuterConeAngle.Value;
            float innerDeg = Mathf.Min(isAiming ? Plugin.AdsInnerConeAngle.Value : Plugin.HipfireInnerConeAngle.Value, outerDeg);

            Color prev = GUI.color;
            if (outerDeg < 179.5f)
                DrawRing(center, camHelper.ConeRadiusPx(coneCam, outerDeg), Plugin.DebugOuterColor.Value);

            if (innerDeg < 179.5f)
                DrawRing(center, camHelper.ConeRadiusPx(coneCam, innerDeg), Plugin.DebugInnerColor.Value);

            if (isAiming && Plugin.LongRangeAdsEnabled.Value)
            {
                float lrRadius = camHelper.ConeRadiusPx(coneCam, Plugin.LongRangeAdsAngle.Value);
                if (lrRadius >= 3f)
                    DrawRing(center, lrRadius, DebugLongRangeColor);
            }

            GUI.color = prev;
        }

        internal static void Dispose()
        {
            DestroyObj(ref _whiteTex);
            DestroyObj(ref _backingTex);
            DestroyObj(ref _ringTex);
            DestroyObj(ref _dynamicFont);
            _labelStyle = null;
            _cachedFontSize = -1;
        }

        private static void DrawRing(Vector2 center, float radius, Color color)
        {
            if (radius < 2f || color.a <= 0.005f)
                return;

            float d = radius * 2f;
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, d, d), _ringTex);
        }

        private static void DrawDot(Vector2 center, float size, Color fill, Color border)
        {
            float x = Mathf.Round(center.x - size * 0.5f);
            float y = Mathf.Round(center.y - size * 0.5f);
            GUI.color = border;
            GUI.DrawTexture(new Rect(x - 1f, y - 1f, size + 2f, size + 2f), _whiteTex);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(x, y, size, size), _whiteTex);
        }

        private static void DrawDiamond(Vector2 center, float size, Color fill, Color border)
        {
            Matrix4x4 prevMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, center);

            float half = size * 0.5f;
            float borderSize = size + 2f;
            float borderHalf = borderSize * 0.5f;

            GUI.color = border;
            GUI.DrawTexture(new Rect(center.x - borderHalf, center.y - borderHalf, borderSize, borderSize), _whiteTex);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(center.x - half, center.y - half, size, size), _whiteTex);

            GUI.matrix = prevMatrix;
        }

        private static void EnsureResources()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Point
                };
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }

            if (_backingTex == null)
                _backingTex = BuildBackingTexture(64, 16);

            if (_ringTex == null)
                _ringTex = BuildRingTexture(256, 2.0f);
        }

        private static void EnsureStyle(int fontSize)
        {
            if (_labelStyle != null && _cachedFontSize == fontSize)
                return;

            if (_cachedFontSize != fontSize)
            {
                DestroyObj(ref _dynamicFont);
                _dynamicFont = CreateBestOsFont(fontSize);
                _cachedFontSize = fontSize;
            }

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };

            if (_dynamicFont != null)
                _labelStyle.font = _dynamicFont;
        }

        private static Font CreateBestOsFont(int size)
        {
            for (int i = 0; i < FontCandidates.Length; i++)
            {
                try
                {
                    Font f = Font.CreateDynamicFontFromOSFont(FontCandidates[i], size);
                    if (f != null)
                    {
                        f.hideFlags = HideFlags.HideAndDontSave;
                        return f;
                    }
                }
                catch
                {
                    // Try next candidate
                }
            }

            return null;
        }

        private static Texture2D BuildBackingTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            for (int y = 0; y < height; y++)
            {
                float ny = (y + 0.5f) / height * 2f - 1f;
                float ay = 1f - Mathf.SmoothStep(0.35f, 1f, Mathf.Abs(ny));
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f) / width * 2f - 1f;
                    float ax = 1f - Mathf.SmoothStep(0.25f, 1f, Mathf.Abs(nx));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, ax * ay));
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D BuildRingTexture(int size, float thicknessPx)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = size * 0.5f;
            float targetR = half - thicknessPx - 2f;
            float halfThick = thicknessPx * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Abs(dist - targetR);
                    float a = Mathf.Clamp01(1f - (edge - halfThick) / 1.25f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            tex.Apply();
            return tex;
        }

        private static void DestroyObj<T>(ref T obj) where T : UObject
        {
            if (obj != null)
            {
                UObject.Destroy(obj);
                obj = null;
            }
        }
    }
}
