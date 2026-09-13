using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager instance;

    bool isInGame = false;
    public bool IsInGame => isInGame;   // 外部から読み取り専用で参照できるようにする

    // リザルトデータ
    public bool isVictory;
    public float clearTime;
    public int shotCount;
    public int hitCount;
    public int killCount;
    public float HitRate => shotCount > 0 ? (float)hitCount / shotCount * 100f : 0f;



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
    void Update()
    {
        if (isInGame)
        {
            clearTime += Time.deltaTime;
        }
    }

    // リザルトデータをリセット
    private void ResetStats()
    {
        isVictory = false;
        clearTime = 0f;
        shotCount = 0;
        hitCount = 0;
        killCount = 0;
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

    public void LoadGame(string missionSceneName)
    {
        ResetStats();   // ミッション開始直前に必ずリセット
        SceneManager.LoadScene(missionSceneName, LoadSceneMode.Single);
        isInGame = true;
    }
    // 後方互換用（既存のGameシーンをそのまま使う場合はこちらも残せる）
    public void LoadGame()
    {
        ResetStats();   // ミッション開始直前に必ずリセット
        SceneManager.LoadScene("Game", LoadSceneMode.Single);
        isInGame = true;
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
        Debug.Log("勝利");
        LoadResult();

        isInGame = false;
        isVictory = true;
    }

    public void Defeat()
    {
        Debug.Log("敗北");
        LoadResult();

        isInGame = false;
        isVictory = false;
    }
}