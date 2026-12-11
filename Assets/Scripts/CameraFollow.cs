using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public float smoothTime = 0.04f;

    [Header("Granice Kamery")]
    [SerializeField] private SpriteRenderer mapRenderer;
    public float minX = -10f;
    public float maxX = 10f;
    public float minY = -5f;
    public float maxY = 5f;

    private Camera sceneCamera;
    private Vector3 velocity;
    private Vector3 basePosition;

    private void OnEnable()
    {
        sceneCamera = GetComponent<Camera>();
        basePosition = transform.position;
        velocity = Vector3.zero;
        CameraShake.Clear();
    }

    private void LateUpdate()
    {
        float left = minX, right = maxX, bottom = minY, top = maxY;
        if (mapRenderer != null && sceneCamera != null && sceneCamera.orthographic)
        {
            Bounds bounds = mapRenderer.bounds;
            float halfHeight = sceneCamera.orthographicSize;
            float travelX = Mathf.Max(0f, bounds.extents.x - halfHeight * sceneCamera.aspect);
            float travelY = Mathf.Max(0f, bounds.extents.y - halfHeight);
            left = bounds.center.x - travelX;
            right = bounds.center.x + travelX;
            bottom = bounds.center.y - travelY;
            top = bounds.center.y + travelY;
        }

        if (target != null)
        {
            Vector3 position = new Vector3(target.position.x, target.position.y, basePosition.z);
            position.x = Mathf.Clamp(position.x, left, right);
            position.y = Mathf.Clamp(position.y, bottom, top);
            basePosition = Vector3.SmoothDamp(basePosition, position, ref velocity, smoothTime);
        }

        Vector2 shake = CameraShake.GetOffset();
        transform.position = new Vector3(Mathf.Clamp(basePosition.x + shake.x, left, right),
            Mathf.Clamp(basePosition.y + shake.y, bottom, top), basePosition.z);
    }
}
