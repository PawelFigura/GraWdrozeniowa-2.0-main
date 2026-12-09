using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public float smoothTime = 0.04f;
    private Vector3 velocity = Vector3.zero;

    // TUTAJ SĄ NASZE GRANICE MAPY
    [Header("Granice Kamery")]
    public float minX = -10f;
    public float maxX = 10f;
    public float minY = -5f;
    public float maxY = 5f;

    // Pozycja "bazowa" bez shake'u. Wygładzanie liczymy z niej, żeby offset nie sprzęgał się zwrotnie.
    private Vector3 basePosition;

    private void OnEnable()
    {
        basePosition = transform.position;
        velocity = Vector3.zero;
        CameraShake.Clear();
    }

    private void LateUpdate()
    {
        if (target != null)
        {
            // Standardowy ruch za graczem
            Vector3 targetPosition = new Vector3(target.position.x, target.position.y, basePosition.z);
            Vector3 newPos = Vector3.SmoothDamp(basePosition, targetPosition, ref velocity, smoothTime);

            // KLUCZOWE: Obcinamy pozycję kamery, żeby nie wyjechała poza min/max
            newPos.x = Mathf.Clamp(newPos.x, minX, maxX);
            newPos.y = Mathf.Clamp(newPos.y, minY, maxY);

            basePosition = newPos;
        }

        Vector2 shake = CameraShake.GetOffset();
        transform.position = new Vector3(basePosition.x + shake.x, basePosition.y + shake.y, basePosition.z);
    }
}