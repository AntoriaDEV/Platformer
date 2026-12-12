using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneHandler : MonoBehaviour
{
    [SerializeField] string gameScene = "GameScene";
    [SerializeField] string gameOverScene = "GameOver";
    [SerializeField] string titleScene = "Title";


    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void PlayGame()
    {
        LoadScene(gameScene);
    }

    public void MainMenu()
    {
        LoadScene(titleScene);
    }

    public void DeathScreen()
    {
        LoadScene(gameOverScene);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public static bool LoadScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            return false;
        }

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        return true;
    }
}
