using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class CreateScreenWalls
{
    private const float WallThickness = 1f;

    [MenuItem("Tools/Create Screen Walls")]
    public static void CreateWalls()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            Debug.LogError("CreateScreenWalls : Aucune caméra principale (Camera.main) trouvée dans la scène.");
            return;
        }

        if (!cam.orthographic)
        {
            Debug.LogWarning("CreateScreenWalls : La caméra principale n'est pas orthographique.");
        }

        // 1. Calcul de la demi-hauteur et de la demi-largeur visibles
        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;
        Vector3 camPos = cam.transform.position;

        // 2. Suppression d'un éventuel parent "Walls" existant pour éviter les doublons
        GameObject existingWalls = GameObject.Find("Walls");
        if (existingWalls != null)
        {
            Undo.DestroyObjectImmediate(existingWalls);
        }

        // 3. Création du GameObject parent vide "Walls" en position (0,0,0)
        GameObject wallsParent = new GameObject("Walls");
        wallsParent.transform.position = Vector3.zero;

        // 4. Dimensions des murs (haut/bas couvrent toute la largeur + coins)
        float horizontalWallWidth = (halfWidth * 2f) + (WallThickness * 2f);
        float verticalWallHeight = halfHeight * 2f;

        // Wall_Top
        CreateWall(
            "Wall_Top",
            wallsParent.transform,
            new Vector3(camPos.x, camPos.y + halfHeight + (WallThickness * 0.5f), 0f),
            new Vector2(horizontalWallWidth, WallThickness)
        );

        // Wall_Bottom
        CreateWall(
            "Wall_Bottom",
            wallsParent.transform,
            new Vector3(camPos.x, camPos.y - halfHeight - (WallThickness * 0.5f), 0f),
            new Vector2(horizontalWallWidth, WallThickness)
        );

        // Wall_Left
        CreateWall(
            "Wall_Left",
            wallsParent.transform,
            new Vector3(camPos.x - halfWidth - (WallThickness * 0.5f), camPos.y, 0f),
            new Vector2(WallThickness, verticalWallHeight)
        );

        // Wall_Right
        CreateWall(
            "Wall_Right",
            wallsParent.transform,
            new Vector3(camPos.x + halfWidth + (WallThickness * 0.5f), camPos.y, 0f),
            new Vector2(WallThickness, verticalWallHeight)
        );

        // 5. Enregistrement Undo et marquage de la scène
        Undo.RegisterCreatedObjectUndo(wallsParent, "Create Screen Walls");
        EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);

        Debug.Log($"CreateScreenWalls : 4 murs créés avec succès (demi-largeur: {halfWidth:F2}, demi-hauteur: {halfHeight:F2}).");
    }

    private static void CreateWall(string name, Transform parent, Vector3 position, Vector2 size)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent);
        wall.transform.position = position;

        BoxCollider2D collider = wall.AddComponent<BoxCollider2D>();
        collider.isTrigger = false;
        collider.size = size;
    }
}
