using UnityEngine;
using TMPro;

public class ResultUI : MonoBehaviour
{
    public TextMeshProUGUI resultText;
    public TextMeshProUGUI missionNameText;
    public TextMeshProUGUI clearTimeText;
    public TextMeshProUGUI shotCountText;
    public TextMeshProUGUI hitCountText;
    public TextMeshProUGUI hitRateText;
    public TextMeshProUGUI killCountText;

    void Start()
    {
        if (GameManager.instance == null) return;

        if (GameManager.instance.isVictory)
        {
            resultText.color = Color.green;
        }
        else
        {
            resultText.color = Color.red;
        }
        
        if (missionNameText != null)
        {
            missionNameText.text = GameManager.instance.CurrentMissionName;
        }
        resultText.text = GameManager.instance.isVictory ? "VICTORY" : "DEFEAT";
        clearTimeText.text = "Time: " + FormatTime(GameManager.instance.clearTime);
        shotCountText.text = "Rounds: " + GameManager.instance.shotCount;
        hitCountText.text = "Rounds on target: " + GameManager.instance.hitCount;
        hitRateText.text = "Accuracy rate: " + GameManager.instance.HitRate.ToString("F1") + "%";
        killCountText.text = "Kill: " + GameManager.instance.killCount;
    }

    private string FormatTime(float time)
    {
        int minutes = (int)(time / 60);
        int seconds = (int)(time % 60);
        return string.Format("{0:00}:{1:00}", minutes, seconds);
    }
}