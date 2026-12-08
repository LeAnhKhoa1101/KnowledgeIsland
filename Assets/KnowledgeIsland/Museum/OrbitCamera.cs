using UnityEngine;
using UnityEngine.EventSystems;

namespace KnowledgeIsland
{
    // Orbit camera for the museum: one finger / mouse drag rotates, pinch / mouse wheel zooms,
    // with inertia; it slowly turns by itself after a few idle seconds. Drags that begin on UI
    // or outside the camera's viewport are ignored, so panels and the drawing board work normally.
    [RequireComponent(typeof(Camera))]
    public sealed class OrbitCamera : MonoBehaviour
    {
        public Vector3 Target = new Vector3(0, .7f, 0);
        public float Yaw = -35, Pitch = 14, Distance = 3.4f;
        public float MinDistance = 1.8f, MaxDistance = 5.5f, MinPitch = -5, MaxPitch = 60;
        public bool InputEnabled = true;

        private const float DefaultYaw = -35, DefaultPitch = 14;
        public float DefaultDistance = 3.4f;
        private Camera cam;
        private Vector2 velocity;
        private bool dragging;
        private Vector2 lastPointer;
        private float lastPinch, idle, lastTap;

        private void Awake() => cam = GetComponent<Camera>();

        public void ResetView()
        {
            Yaw = DefaultYaw; Pitch = DefaultPitch; Distance = DefaultDistance;
            velocity = Vector2.zero;
            idle = 0;
        }

        private static bool OverUi(int pointerId)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            return pointerId < 0 ? es.IsPointerOverGameObject() : es.IsPointerOverGameObject(pointerId);
        }

        private bool InView(Vector2 screen) => cam.pixelRect.Contains(screen);

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            bool touched = false;
            if (InputEnabled)
            {
                if (Input.touchCount >= 2)
                {
                    var a = Input.GetTouch(0); var b = Input.GetTouch(1);
                    float d = Vector2.Distance(a.position, b.position);
                    if (b.phase == TouchPhase.Began) lastPinch = d;
                    else if (dragging || InView((a.position + b.position) * .5f))
                    {
                        Distance = Mathf.Clamp(Distance * (lastPinch / Mathf.Max(1, d)), MinDistance, MaxDistance);
                        lastPinch = d;
                        dragging = true;
                    }
                    touched = true;
                    velocity = Vector2.zero;
                }
                else if (Input.touchCount == 1)
                {
                    var t = Input.GetTouch(0);
                    if (t.phase == TouchPhase.Began)
                    {
                        dragging = InView(t.position) && !OverUi(t.fingerId);
                        if (dragging && Time.unscaledTime - lastTap < .3f) ResetView();
                        if (dragging) lastTap = Time.unscaledTime;
                        lastPointer = t.position;
                    }
                    else if (dragging && (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary))
                    {
                        Rotate(t.position - lastPointer, dt);
                        lastPointer = t.position;
                        touched = true;
                    }
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) dragging = false;
                }
                else
                {
                    Vector2 mouse = Input.mousePosition;
                    if (Input.GetMouseButtonDown(0))
                    {
                        dragging = InView(mouse) && !OverUi(-1);
                        if (dragging && Time.unscaledTime - lastTap < .3f) ResetView();
                        if (dragging) lastTap = Time.unscaledTime;
                        lastPointer = mouse;
                    }
                    else if (dragging && Input.GetMouseButton(0))
                    {
                        Rotate(mouse - lastPointer, dt);
                        lastPointer = mouse;
                        touched = true;
                    }
                    if (Input.GetMouseButtonUp(0)) dragging = false;
                    float wheel = Input.mouseScrollDelta.y;
                    if (Mathf.Abs(wheel) > .01f && InView(mouse) && !OverUi(-1))
                    {
                        Distance = Mathf.Clamp(Distance * (1 - wheel * .1f), MinDistance, MaxDistance);
                        touched = true;
                    }
                }
            }

            if (!touched)
            {
                // inertia, then a gentle auto turn after 4 s without input
                Yaw += velocity.x * dt;
                Pitch = Mathf.Clamp(Pitch - velocity.y * dt, MinPitch, MaxPitch);
                velocity = Vector2.Lerp(velocity, Vector2.zero, 1 - Mathf.Exp(-4 * dt));
                idle += dt;
                if (idle > 4 && !UiMotion.Reduced) Yaw += 8 * dt;
            }
            else idle = 0;

            var rotation = Quaternion.Euler(Pitch, Yaw, 0);
            transform.position = Target + rotation * new Vector3(0, 0, -Distance);
            transform.rotation = rotation;
        }

        private void Rotate(Vector2 delta, float dt)
        {
            // degrees per screen height, so it feels the same on every resolution
            float k = 220f / Mathf.Max(1, Screen.height);
            Yaw += delta.x * k;
            Pitch = Mathf.Clamp(Pitch - delta.y * k, MinPitch, MaxPitch);
            if (dt > 0) velocity = Vector2.Lerp(velocity, delta * k / dt, .5f);
        }
    }
}
