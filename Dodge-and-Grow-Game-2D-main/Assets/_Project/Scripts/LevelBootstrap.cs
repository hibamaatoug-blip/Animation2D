// Assets/_Project/Scripts/LevelBootstrap.cs
// Ajout automatique des composants MazeLevel et LevelCompleteScreen dans les scènes de labyrinthe.
// Niveau 2 : composants ajoutés automatiquement, inutile de les placer à la main dans la scène.
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LevelBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnFirstSceneLoaded()
    {
        // Traiter la scène déjà chargée
        TryBootstrapScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        // S'abonner aux chargements futurs
        SceneManager.sceneLoaded -= TryBootstrapScene;
        SceneManager.sceneLoaded += TryBootstrapScene;
    }

    private static void TryBootstrapScene(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Level2") return;

        // MazeLevel
        MazeLevel maze = Object.FindAnyObjectByType<MazeLevel>();
        if (maze == null)
        {
            GameObject mazeGo = new GameObject("MazeLevel");
            maze = mazeGo.AddComponent<MazeLevel>();
            // Initialize() est appelé dans Awake du composant, mais comme on l'ajoute
            // après le chargement de la scène, Awake s'exécute immédiatement lors de AddComponent.
            // Si Awake n'a pas eu le temps de tout faire (composants pas encore prêts),
            // Start prendra le relais grâce au guard _initialized dans Initialize().
        }

        // LevelCompleteScreen
        LevelCompleteScreen lcs = Object.FindAnyObjectByType<LevelCompleteScreen>();
        if (lcs == null)
        {
            GameObject lcsGo = new GameObject("LevelCompleteScreen");
            lcsGo.AddComponent<LevelCompleteScreen>();
        }
    }
}
