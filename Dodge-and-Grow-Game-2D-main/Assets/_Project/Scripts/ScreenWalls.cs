using UnityEngine;

/// <summary>
/// Ajuste automatiquement les 4 colliders de murs sur les bords visibles de l'écran à l'exécution.
/// </summary>
public class ScreenWalls : MonoBehaviour
{
    [SerializeField] private float thickness = 1f;

    private void Awake()
    {
        UpdateWalls();
    }

    public void UpdateWalls()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;
        Vector3 camPos = cam.transform.position;

        float horizWidth = (halfWidth * 2f) + (thickness * 2f);
        float vertHeight = halfHeight * 2f;

        SetWall("Wall_Top", new Vector3(camPos.x, camPos.y + halfHeight + (thickness * 0.5f), 0f), new Vector2(horizWidth, thickness));
        SetWall("Wall_Bottom", new Vector3(camPos.x, camPos.y - halfHeight - (thickness * 0.5f), 0f), new Vector2(horizWidth, thickness));
        SetWall("Wall_Left", new Vector3(camPos.x - halfWidth - (thickness * 0.5f), camPos.y, 0f), new Vector2(thickness, vertHeight));
        SetWall("Wall_Right", new Vector3(camPos.x + halfWidth + (thickness * 0.5f), camPos.y, 0f), new Vector2(thickness, vertHeight));
    }

    private void SetWall(string wallName, Vector3 position, Vector2 size)
    {
        Transform child = transform.Find(wallName);
        if (child == null)
        {
            GameObject wallObj = new GameObject(wallName);
            wallObj.transform.SetParent(transform);
            child = wallObj.transform;
        }

        child.position = position;
        BoxCollider2D col = child.GetComponent<BoxCollider2D>();
        if (col == null)
        {
            col = child.gameObject.AddComponent<BoxCollider2D>();
        }
        col.isTrigger = false;
        col.size = size;
    }
}
