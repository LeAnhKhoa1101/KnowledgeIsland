using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Global switches for cosmetic motion, set by the active screen.
    public static class UiMotion
    {
        public static bool Reduced;   // "Giảm chuyển động" setting
        public static bool Frozen;    // game paused / guide open: ambient motion stops
    }

    // Buttons shrink a little while pressed and spring back (tactile feedback for children).
    public sealed class ButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private float target = 1, current = 1;
        private Selectable selectable;

        private void Awake() => selectable = GetComponent<Selectable>();

        public void OnPointerDown(PointerEventData e)
        {
            if (selectable == null || selectable.IsInteractable()) target = UiMotion.Reduced ? .97f : .9f;
        }

        public void OnPointerUp(PointerEventData e) => target = 1;
        public void OnPointerExit(PointerEventData e) => target = 1;

        private void OnDisable()
        {
            target = current = 1;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            if (Mathf.Approximately(current, target)) return;
            current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime * 1.6f);
            if (target >= 1 && current > .985f) current = 1;
            transform.localScale = new Vector3(current, current, 1);
        }
    }

    // Panels fade and grow in when shown, instead of popping.
    public sealed class PanelAppear : MonoBehaviour
    {
        private float t;
        private CanvasGroup group;

        private void OnEnable()
        {
            t = 0;
            if (group == null)
            {
                group = gameObject.GetComponent<CanvasGroup>();
                if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            }
            Apply();
        }

        private void Update()
        {
            if (t >= 1) return;
            t = Mathf.Min(1, t + Time.unscaledDeltaTime / .24f);
            Apply();
        }

        private void Apply()
        {
            float p = UiMotion.Reduced ? 1 : t;
            float ease = 1 - (1 - p) * (1 - p) * (1 - p);
            group.alpha = Mathf.Clamp01(p * 1.6f);
            float s = Mathf.Lerp(.9f, 1f, ease) + Mathf.Sin(p * Mathf.PI) * .025f;
            transform.localScale = new Vector3(s, s, 1);
        }
    }

    // Small looping motion on a decorative part (leaves, wings, tails, ripples). Never put it on an
    // object that gameplay code moves itself; put it on a child part instead.
    public sealed class Ambient : MonoBehaviour
    {
        public enum Mode { Bob, Sway, Pulse, Flap, DriftX, Squash }

        public Mode mode;
        public float amplitude = 1, speed = 1, phase;
        private Vector2 basePosition;
        private Quaternion baseRotation;
        private Vector3 baseScale;
        private float time;
        private RectTransform rect;

        public static Ambient Add(Component target, Mode mode, float amplitude, float speed, float phase = 0)
        {
            var a = target.gameObject.AddComponent<Ambient>();
            a.mode = mode; a.amplitude = amplitude; a.speed = speed; a.phase = phase;
            a.Capture();
            return a;
        }

        public void Capture()
        {
            rect = transform as RectTransform;
            basePosition = rect != null ? rect.anchoredPosition : (Vector2)transform.localPosition;
            baseRotation = transform.localRotation;
            baseScale = transform.localScale;
        }

        private void OnDisable()
        {
            if (rect == null) return;
            rect.anchoredPosition = basePosition;
            transform.localRotation = baseRotation;
            transform.localScale = baseScale;
        }

        private void LateUpdate()
        {
            if (rect == null || UiMotion.Frozen) return;
            time += Time.unscaledDeltaTime;
            float a = UiMotion.Reduced ? 0 : amplitude;
            float s = Mathf.Sin(time * speed + phase);
            switch (mode)
            {
                case Mode.Bob: rect.anchoredPosition = basePosition + new Vector2(0, s * a); break;
                case Mode.Sway: transform.localRotation = baseRotation * Quaternion.Euler(0, 0, s * a); break;
                case Mode.Pulse: transform.localScale = baseScale * (1 + s * a); break;
                case Mode.Flap:
                    transform.localRotation = baseRotation * Quaternion.Euler(0, 0, s * a);
                    transform.localScale = new Vector3(baseScale.x, baseScale.y * (1 - Mathf.Abs(s) * .12f * (a > 0 ? 1 : 0)), baseScale.z);
                    break;
                case Mode.DriftX: rect.anchoredPosition = basePosition + new Vector2(s * a, Mathf.Sin(time * speed * 1.7f + phase) * a * .15f); break;
                case Mode.Squash:
                    float k = s * a;
                    transform.localScale = new Vector3(baseScale.x * (1 - k * .5f), baseScale.y * (1 + k), baseScale.z);
                    break;
            }
        }
    }
}
