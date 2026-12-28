using EFT.CameraControl;
using UnityEngine;

namespace CodNameplates
{
    internal sealed class CameraHelper
    {
        private readonly Vector3[] _corners = new Vector3[8];

        internal Camera MainCamera { get; private set; }
        internal Camera OpticCamera { get; private set; }
        internal OpticSight CurrentOpticSight { get; private set; }
        internal bool OpticActive { get; private set; }
        internal bool LensValid { get; private set; }
        internal Vector2 LensCenterGui { get; private set; }
        internal Vector2 LensRadiusGui { get; private set; }

        internal void Refresh()
        {
            MainCamera = null;
            OpticCamera = null;
            CurrentOpticSight = null;
            OpticActive = false;
            LensValid = false;

            if (CameraManager.Exist)
            {
                ICameraManager cm = CameraManager.Instance;
                if (cm != null)
                {
                    MainCamera = cm.Camera;
                    IOpticCameraManager opticMgr = cm.OpticCameraManager;
                    if (opticMgr != null)
                    {
                        OpticCamera = opticMgr.Camera;
                        CurrentOpticSight = opticMgr.CurrentOpticSight;
                    }
                }
            }

            if (MainCamera == null)
                MainCamera = Camera.main;

            OpticActive = MainCamera != null
                && OpticCamera != null && OpticCamera.isActiveAndEnabled
                && CurrentOpticSight != null && CurrentOpticSight.isActiveAndEnabled;

            if (OpticActive)
                LensValid = ComputeLensGuiBounds();
        }

        internal Camera GetConeCamera() => (OpticActive && OpticCamera != null) ? OpticCamera : MainCamera;

        internal bool WorldToGuiPoint(Vector3 worldPos, out Vector2 guiPos, out bool viaOptic)
        {
            guiPos = Vector2.zero;
            viaOptic = false;

            if (MainCamera == null)
                return false;

            if (OpticActive && LensValid && OpticCamera != null)
            {
                Vector3 ovp = OpticCamera.WorldToViewportPoint(worldPos);
                if (ovp.z > 0.01f && ovp.x >= 0f && ovp.x <= 1f && ovp.y >= 0f && ovp.y <= 1f)
                {
                    float x = LensCenterGui.x + (ovp.x - 0.5f) * 2f * LensRadiusGui.x;
                    float y = LensCenterGui.y + (0.5f - ovp.y) * 2f * LensRadiusGui.y;
                    Vector2 candidate = new Vector2(x, y);
                    if (IsInsideLens(candidate))
                    {
                        guiPos = candidate;
                        viaOptic = true;
                        return true;
                    }
                }
            }

            Vector3 vp = MainCamera.WorldToViewportPoint(worldPos);
            if (vp.z <= 0.01f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f)
                return false;

            guiPos = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);

            // Prevent non-optic projections from drawing through the active scope lens
            if (OpticActive && LensValid && IsInsideLens(guiPos))
                return false;

            return true;
        }

        internal float ConeRadiusPx(Camera cam, float fullAngleDeg)
        {
            if (cam == null || fullAngleDeg >= 179.5f)
                return 0f;

            float halfDeg = Mathf.Clamp(fullAngleDeg * 0.5f, 0.1f, 89f);
            float camHalfFov = Mathf.Clamp(cam.fieldOfView * 0.5f, 1f, 89f);
            float refHalfHeight = (OpticActive && LensValid) ? LensRadiusGui.y : Screen.height * 0.5f;
            return (Mathf.Tan(halfDeg * Mathf.Deg2Rad) / Mathf.Tan(camHalfFov * Mathf.Deg2Rad)) * refHalfHeight;
        }

        internal Vector2 GetConeCenterGui()
        {
            if (OpticActive && LensValid)
                return LensCenterGui;

            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        private bool IsInsideLens(Vector2 guiPos)
        {
            if (LensRadiusGui.x <= 1f || LensRadiusGui.y <= 1f)
                return false;

            float dx = (guiPos.x - LensCenterGui.x) / LensRadiusGui.x;
            float dy = (guiPos.y - LensCenterGui.y) / LensRadiusGui.y;
            return (dx * dx + dy * dy) <= 1.0f;
        }

        private bool ComputeLensGuiBounds()
        {
            Renderer lens = CurrentOpticSight.LensRenderer;
            if (lens == null || !lens.enabled)
                return false;

            Bounds b = lens.bounds;
            Vector3 min = b.min;
            Vector3 max = b.max;

            _corners[0] = new Vector3(min.x, min.y, min.z);
            _corners[1] = new Vector3(max.x, min.y, min.z);
            _corners[2] = new Vector3(min.x, max.y, min.z);
            _corners[3] = new Vector3(max.x, max.y, min.z);
            _corners[4] = new Vector3(min.x, min.y, max.z);
            _corners[5] = new Vector3(max.x, min.y, max.z);
            _corners[6] = new Vector3(min.x, max.y, max.z);
            _corners[7] = new Vector3(max.x, max.y, max.z);

            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            int validCount = 0;

            for (int i = 0; i < 8; i++)
            {
                Vector3 vp = MainCamera.WorldToViewportPoint(_corners[i]);
                if (vp.z <= 0.01f)
                    continue;

                float gx = vp.x * Screen.width;
                float gy = (1f - vp.y) * Screen.height;
                if (gx < minX) minX = gx;
                if (gx > maxX) maxX = gx;
                if (gy < minY) minY = gy;
                if (gy > maxY) maxY = gy;
                validCount++;
            }

            if (validCount < 4)
                return false;

            float rx = (maxX - minX) * 0.5f;
            float ry = (maxY - minY) * 0.5f;
            if (rx < 12f || ry < 12f || rx > Screen.width || ry > Screen.height)
                return false;

            LensCenterGui = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            LensRadiusGui = new Vector2(rx, ry);
            return true;
        }
    }
}
