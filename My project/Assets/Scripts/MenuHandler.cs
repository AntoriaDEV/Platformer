using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuHandler : MonoBehaviour
{
    [SerializeField] string gameSceneName = "Level 01";
    public void StartGame()
    {

        if (!Application.CanStreamedLevelBeLoaded(gameSceneName))
        {
            Debug.LogError("Scene not in Build Profile List");
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(gameSceneName);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
