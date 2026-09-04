using UnityEngine;

public class SceneTransitionButton : MonoBehaviour
{
    public void LoadMissionSelect()
    {
        GameManager.instance.LoadMissionSelect();
    }

    public void LoadBriefing()
    {
        GameManager.instance.LoadBriefing();
    }

    public void LoadGame()
    {
        GameManager.instance.LoadGame();
    }

    public void LoadResult()
    {
        GameManager.instance.LoadResult();
    }

    public void LoadTitle()
    {
        GameManager.instance.LoadTitle();
    }
}
