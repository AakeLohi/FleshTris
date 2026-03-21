using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Managers")]
    public GridManager gridManager;

    [Header("UI")]
    public GameObject loseScreen;

    public GameObject startScreen;

    [Header("Score")]
    public int score = 0;
    public int highScore = 0;

    public TextMeshProUGUI scoreText;

    public Material asciiMaterial;

    public MonoBehaviour[] gameplayScripts;

    void Awake()
    {
        // Singleton setup
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // Load highscore
        highScore = PlayerPrefs.GetInt("Highscore", 0);
    }

    void Start()
    {
        foreach (MonoBehaviour gameplayScript in gameplayScripts)
        {
            gameplayScript.enabled = false;    
        }

        if (loseScreen != null)
            loseScreen.SetActive(false);

        if (startScreen != null)
            startScreen.SetActive(true);

        score = 0;

        Camera.main.backgroundColor = new Color(Mathf.Clamp01(score / 500f), 0f, 0f, 1f);

        float blockSize = Mathf.Max(1, (Mathf.Clamp01(score / 2500f) * 5)-1);
        asciiMaterial.SetFloat("_BlockSize", blockSize);

        highScore = PlayerPrefs.GetInt("Highscore", 0);
        if (scoreText != null)
        {
            scoreText.text = score.ToString("F0") + "  H: " + highScore.ToString("F0");
        }
    }

    public void StartGame()
    {
        foreach (MonoBehaviour gameplayScript in gameplayScripts)
        {
            gameplayScript.enabled = true;    
        }
        if (startScreen != null)
            startScreen.SetActive(false);
        GridManager.Instance.StartGame();
    }

    public void AddScore(int amount)
    {
        score += amount;
        if (score > highScore)
        {
            highScore = score;
            PlayerPrefs.SetInt("Highscore", highScore);
            PlayerPrefs.Save();
        }
        if (scoreText != null)
        {
            scoreText.text = score.ToString("F0") + "  H: " + highScore.ToString("F0");
        }
        float blockSize = Mathf.Max(1, (Mathf.Clamp01(score / 2500f) * 5) - 1);
        asciiMaterial.SetFloat("_BlockSize", blockSize);

        Camera.main.backgroundColor = new Color(Mathf.Clamp(score / 500f, 0f, 1f), 0f, 0f, 1f);
    }

    public void LoseGame()
    {
        if (loseScreen != null)
            loseScreen.SetActive(true);

        // Optionally stop the game
        Time.timeScale = 0f;
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void ExitGame()
    {
    #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
    #else
        Application.Quit();
    #endif
    }
}
