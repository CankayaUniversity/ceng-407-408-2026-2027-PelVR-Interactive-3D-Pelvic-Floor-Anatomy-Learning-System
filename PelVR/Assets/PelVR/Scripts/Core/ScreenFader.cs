using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Core
{
    public static class ScreenFader
    {
        static Image overlay;

        public static IEnumerator Fade(float from, float to, float seconds)
        {
            if (seconds <= 0f)
            {
                SetAlpha(to);
                yield break;
            }

            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetAlpha(Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            SetAlpha(to);
        }

        public static void SetAlpha(float alpha)
        {
            var image = GetOverlay();
            if (image == null)
                return;

            var color = image.color;
            color.a = alpha;
            image.color = color;
            image.enabled = alpha > 0.001f;
        }

        static Image GetOverlay()
        {
            var cam = Camera.main;
            if (cam == null)
                return null;

            if (overlay != null && overlay.canvas != null && overlay.canvas.transform.parent == cam.transform)
                return overlay;

            float distance = Mathf.Max(cam.nearClipPlane * 2f, 0.05f);
            float size = distance * 20f;

            var canvasGo = new GameObject("[ScreenFader]", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(cam.transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = short.MaxValue;

            var canvasRect = (RectTransform)canvasGo.transform;
            canvasRect.localPosition = new Vector3(0f, 0f, distance);
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one * 0.001f;
            canvasRect.sizeDelta = new Vector2(size * 1000f, size * 1000f);

            var imageGo = new GameObject("Black", typeof(RectTransform), typeof(Image));
            imageGo.transform.SetParent(canvasGo.transform, false);
            var imageRect = (RectTransform)imageGo.transform;
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = Vector2.zero;
            imageRect.offsetMax = Vector2.zero;

            overlay = imageGo.GetComponent<Image>();
            overlay.color = new Color(0f, 0f, 0f, 0f);
            overlay.raycastTarget = false;
            overlay.enabled = false;
            return overlay;
        }
    }
}
