using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [Tooltip("Scene to load when Play is pressed.")]
    [SerializeField] private string gameSceneName = "Starter";

    public void PlayGame()
    {
        SceneManager.LoadScene(gameSceneName);
    }
}
