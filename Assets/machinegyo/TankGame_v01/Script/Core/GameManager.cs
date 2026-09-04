using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager instance;

    void Awake()
    {
        if (instance != null)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void LoadTitle()
    {
        Debug.Log("LoadTitle called from SceneTransitionButton");
        Debug.Log("GameManager.instance: " + GameManager.instance);
        SceneManager.LoadScene("Title");
    }

    public void LoadMissionSelect()
    {
        SceneManager.LoadScene("MissionSelect");
    }

    public void LoadBriefing()
    {
        SceneManager.LoadScene("Briefing");
    }

    public void LoadGame()
    {
        SceneManager.LoadScene("Game", LoadSceneMode.Single);
    }

    public void LoadResult()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        SceneManager.LoadScene("Result");
        Debug.Log("LoadResult called");

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public void Victory()
    {
        Debug.Log("èüóò");
        LoadResult();
    }

    public void Defeat()
    {
        Debug.Log("îsñk");
        LoadResult();
    }
}