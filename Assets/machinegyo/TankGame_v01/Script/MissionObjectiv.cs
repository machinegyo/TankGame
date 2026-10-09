using System.Collections.Generic;
using UnityEngine;

public class MissionObjective : MonoBehaviour
{
    // シーン内で1つだけ存在する前提の参照（TpsCameraと同じ方式）
    public static MissionObjective Current { get; private set; }

    [Header("勝利条件")]
    public bool winOnAllEnemiesDestroyed = true;    // 敵が全滅したら勝利

    private readonly HashSet<TankController> enemies = new HashSet<TankController>();
    private bool finished = false;

    void Awake()
    {
        Current = this;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    // 敵が起動時に自分を登録する
    public void RegisterEnemy(TankController enemy)
    {
        enemies.Add(enemy);
    }

    // 戦車が撃破されたときに呼ばれる
    public void ReportDestroyed(TankController tank)
    {
        if (finished) return;

        if (tank.CompareTag("Player"))
        {
            Fail();
            return;
        }

        // 登録されていた敵を取り除けたときだけ処理する（同じ敵の二重報告を防ぐ）
        if (!enemies.Remove(tank)) return;

        if (GameManager.instance != null) GameManager.instance.killCount++;

        if (winOnAllEnemiesDestroyed && enemies.Count == 0)
        {
            Complete();
        }
    }

    // TriggerZoneなどからも呼べる
    public void Complete()
    {
        if (finished) return;
        finished = true;
        if (GameManager.instance != null) GameManager.instance.Victory();
    }

    public void Fail()
    {
        if (finished) return;
        finished = true;
        if (GameManager.instance != null) GameManager.instance.Defeat();
    }
}
