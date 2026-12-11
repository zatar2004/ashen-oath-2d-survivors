using UnityEngine;

namespace AshenOath.World
{
    /// <summary>
    /// Orthographic follow camera. The orthographic size is derived from the current aspect ratio
    /// so that at least MinVisible units are always on screen (16:9 desktop, 4:3 tablets and wide
    /// phones all work), and it is re-evaluated whenever the screen size changes.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        public Vector2 minVisible = new Vector2(22f, 12.5f);
        public float followSharpness = 9f;
        public float lookAhead = 0.6f;

        Camera _camera;
        Vector2 _target;
        Vector2 _velocityHint;
        Vector2 _shakeOffset;
        float _shake;
        int _lastWidth, _lastHeight;

        public Camera Camera => _camera;
        public Vector2 ViewCenter => (Vector2)transform.position - _shakeOffset;
        public Vector2 HalfExtents { get; private set; } = new Vector2(12f, 7f);
        public float ShakeScale = 1f;

        public Rect ViewRect => new Rect(ViewCenter - HalfExtents, HalfExtents * 2f);

        void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            RefreshSize(true);
        }

        public void Snap(Vector2 position)
        {
            _target = position;
            transform.position = new Vector3(position.x, position.y, -10f);
        }

        public void Follow(Vector2 target, Vector2 velocity)
        {
            _target = target;
            _velocityHint = velocity;
        }

        public void AddShake(float amount) => _shake = Mathf.Min(1f, _shake + amount * ShakeScale);

        void LateUpdate()
        {
            RefreshSize(false);
            float dt = Time.unscaledDeltaTime;
            Vector2 desired = _target + _velocityHint * (lookAhead * 0.1f);
            Vector2 current = ViewCenter;
            Vector2 next = Vector2.Lerp(current, desired, 1f - Mathf.Exp(-followSharpness * Mathf.Min(dt, 0.1f)));
            if (Time.timeScale <= 0f) next = current;

            if (_shake > 0f && Time.timeScale > 0f)
            {
                float mag = _shake * _shake * 0.35f;
                _shakeOffset = new Vector2(Mathf.PerlinNoise(Time.time * 31f, 0.3f) - 0.5f,
                                           Mathf.PerlinNoise(0.7f, Time.time * 29f) - 0.5f) * (2f * mag);
                _shake = Mathf.Max(0f, _shake - dt * 2.8f);
            }
            else _shakeOffset = Vector2.zero;

            transform.position = new Vector3(next.x + _shakeOffset.x, next.y + _shakeOffset.y, -10f);
        }

        void RefreshSize(bool force)
        {
            if (!force && Screen.width == _lastWidth && Screen.height == _lastHeight) return;
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            float aspect = _camera.aspect > 0.01f ? _camera.aspect : 16f / 9f;
            float size = Mathf.Max(minVisible.y * 0.5f, minVisible.x / (2f * aspect));
            _camera.orthographicSize = size;
            HalfExtents = new Vector2(size * aspect, size);
        }
    }
}
