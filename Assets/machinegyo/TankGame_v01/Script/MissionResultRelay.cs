using UnityEngine;
/*
 * GameManagerはDontDestroyOnLoadで永続化されているため、Gameシーン上には実体として置かれていないことが多いはずです。
 * この場合、Editor上でInspectorのOn Triggered()に直接GameManagerをドラッグしようとしても、
 * シーンにオブジェクトが存在しないため選択できません。
 * これを解決するために、Gameシーン内に置ける仲介役
 */

public class MissionResultRelay : MonoBehaviour
{
    public void ReportVictory()
    {
        if (GameManager.instance != null)
        {
            GameManager.instance.Victory();
        }
    }

    public void ReportDefeat()
    {
        if (GameManager.instance != null)
        {
            GameManager.instance.Defeat();
        }
    }
}
