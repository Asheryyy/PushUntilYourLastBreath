using UnityEngine;

// Moves a cloud-shadow sprite slowly across the map and wraps it around.
public class CloudDrift : MonoBehaviour
{
    public Vector2 velocity = new Vector2(0.4f, 0.05f);
    public float wrapMinX = -26f;
    public float wrapMaxX = 26f;

    void Update()
    {
        transform.position += (Vector3)(velocity * Time.deltaTime);
        if (transform.position.x > wrapMaxX)
            transform.position = new Vector3(wrapMinX, transform.position.y, transform.position.z);
    }
}
