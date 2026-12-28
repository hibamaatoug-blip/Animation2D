// Assets/_Project/Editor/CreateEnemy.cs
// Menu: Tools > Create Enemy
// Unity 6 (6000.x) – C# – no warnings.
// Idempotent: safe to run multiple times.
// [InitializeOnLoad] : s'execute automatiquement apres chaque compilation,
// une seule fois grace a EditorPrefs (cle "EnemyCreated_v1").
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class CreateEnemy
{
    const string SPRITE_PATH  = "Assets/_Project/Art/Enemy_Idle.png";
    const string PREFAB_PATH  = "Assets/_Project/Prefabs/Enemy.prefab";
    const string ENEMY_NAME   = "Enemy";
    const string PREF_KEY     = "EnemyCreated_v1";

    // ── Auto-run once after compilation ───────────────────────────────────
    static CreateEnemy()
    {
        if (EditorPrefs.GetBool(PREF_KEY, false)) return; // deja fait
        // Differer d'une frame pour laisser Unity finir de charger
        EditorApplication.delayCall += AutoRun;
    }

    static void AutoRun()
    {
        EditorApplication.delayCall -= AutoRun;
        if (EditorPrefs.GetBool(PREF_KEY, false)) return;
        Execute();
        EditorPrefs.SetBool(PREF_KEY, true);
    }

    // ── Menu entry (toujours disponible pour relancer manuellement) ───────
    [MenuItem("Tools/Create Enemy")]
    static void MenuExecute()
    {
        EditorPrefs.DeleteKey(PREF_KEY); // reset flag pour permettre relance
        Execute();
        EditorPrefs.SetBool(PREF_KEY, true);
    }

    // ── Logique principale ────────────────────────────────────────────────
    static void Execute()
    {
        // 1. Configure texture import
        ConfigureSprite();

        // 2. Load the sprite
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_PATH);
        if (sprite == null)
        {
            Debug.LogError("[CreateEnemy] Cannot load sprite at " + SPRITE_PATH);
            return;
        }

        // 3. Find or create "Enemy" GameObject
        GameObject go = GameObject.Find(ENEMY_NAME);
        bool isNew = go == null;
        if (isNew)
        {
            go = new GameObject(ENEMY_NAME);
            Undo.RegisterCreatedObjectUndo(go, "Create Enemy");
        }

        // 4. SpriteRenderer
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) sr = go.AddComponent<SpriteRenderer>();
        sr.sprite       = sprite;
        sr.color        = Color.white;
        sr.sortingOrder = 0;

        // 5. Transform
        go.transform.position   = new Vector3(5f, 3f, 0f);
        go.transform.localScale = new Vector3(1.5f, 1.5f, 1f);

        // 6. Rigidbody2D
        Rigidbody2D rb = go.GetComponent<Rigidbody2D>();
        if (rb == null) rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType       = RigidbodyType2D.Dynamic;
        rb.gravityScale   = 0f;
        rb.freezeRotation = true;

        // 7. CircleCollider2D
        CircleCollider2D cc = go.GetComponent<CircleCollider2D>();
        if (cc == null) cc = go.AddComponent<CircleCollider2D>();
        cc.isTrigger = false;
        cc.radius    = 0.4f;

        // 8. Save as prefab
        EnsureDirectory("Assets/_Project/Prefabs");
        PrefabUtility.SaveAsPrefabAssetAndConnect(
            go, PREFAB_PATH, InteractionMode.UserAction);

        // 9. Mark scene dirty
        EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        Debug.Log("[CreateEnemy] Done. GameObject '" + ENEMY_NAME
            + "' in scene, prefab at " + PREFAB_PATH
            + (isNew ? " (created)" : " (updated)"));
    }

    // ── Configure Enemy_Idle.png import settings ──────────────────────────
    static void ConfigureSprite()
    {
        TextureImporter ti =
            AssetImporter.GetAtPath(SPRITE_PATH) as TextureImporter;
        if (ti == null)
        {
            Debug.LogWarning("[CreateEnemy] TextureImporter not found for "
                + SPRITE_PATH + ". Has the file been imported yet?");
            return;
        }

        bool dirty = false;

        if (ti.textureType != TextureImporterType.Sprite)
        { ti.textureType = TextureImporterType.Sprite; dirty = true; }

        if (ti.spriteImportMode != SpriteImportMode.Single)
        { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }

        if (ti.spritePixelsPerUnit != 64f)
        { ti.spritePixelsPerUnit = 64f; dirty = true; }

        if (ti.filterMode != FilterMode.Point)
        { ti.filterMode = FilterMode.Point; dirty = true; }

        if (!ti.alphaIsTransparency)
        { ti.alphaIsTransparency = true; dirty = true; }

        TextureImporterPlatformSettings ps = ti.GetDefaultPlatformTextureSettings();
        if (ps.textureCompression != TextureImporterCompression.Uncompressed)
        {
            ps.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SetPlatformTextureSettings(ps);
            dirty = true;
        }

        if (dirty)
        {
            EditorUtility.SetDirty(ti);
            ti.SaveAndReimport();
            Debug.Log("[CreateEnemy] Enemy_Idle.png import settings applied.");
        }
        else
        {
            Debug.Log("[CreateEnemy] Enemy_Idle.png import settings already correct.");
        }
    }

    // ── Utility ───────────────────────────────────────────────────────────
    static void EnsureDirectory(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string folder = System.IO.Path.GetFileName(path);
        EnsureDirectory(parent);
        AssetDatabase.CreateFolder(parent, folder);
    }
}
