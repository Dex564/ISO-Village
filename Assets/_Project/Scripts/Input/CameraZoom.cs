using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Camera))]
public class CameraZoom : MonoBehaviour
{
    [Tooltip("Zoom speed")]
    public float zoomSpeed = 5f;

    [Tooltip("Min zoom")]
    public float minSize = 2f;

    [Tooltip("Max zoom")]
    public float maxSize = 32f;

    [Tooltip("Zoom smooth")]
    public float smoothTime = 0.05f;
    private Camera cam;
    [Tooltip("Zoom when the world opens")]
    public float startSize = 7f;
    private float targetSize;
    private float velocity;

    void Start()
    {
        cam = GetComponent<Camera>();
        targetSize = Mathf.Clamp(startSize, minSize, maxSize);
        cam.orthographicSize = targetSize;
    }

    public void SetZoom(float size, bool instant = true)
    {
        if (cam == null) cam = GetComponent<Camera>();
        targetSize = Mathf.Clamp(size, minSize, maxSize);
        velocity = 0f;
        if (instant && cam != null)
        {
            cam.orthographicSize = targetSize;
        }
    }

    void Update()
    {
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (!BuildingInteractionUI.IsAnyOpen && !GamePause.IsPaused && !overUi)
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");

            if (Mathf.Abs(scroll) > 0.01f)
            {
                targetSize -= scroll * zoomSpeed;
                targetSize = Mathf.Clamp(targetSize, minSize, maxSize);
            }

            if (smoothTime > 0f)
            {
                // unscaledDeltaTime: на паузе deltaTime = 0, и SmoothDamp с ним может выдать NaN
                cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, targetSize, ref velocity, smoothTime,
                    Mathf.Infinity, Time.unscaledDeltaTime);
            }
            else
            {
                cam.orthographicSize = targetSize;
            }
        }
    }
}