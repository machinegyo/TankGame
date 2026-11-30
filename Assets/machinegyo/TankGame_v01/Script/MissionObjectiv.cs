using UnityEngine;

public class MissionObjective : MonoBehaviour
{
    public static MissionObjective Current { get; private set; }

    [Header("勝利条件")]
    public bool winOnAllEnemiesDestroyed = true;    // 敵が全滅したら勝利
    public int playerTeamId = 0;                    // プレイヤー側のチーム番号

    private bool finished = false;

    void Awake()
    {
        Current = this;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    // 戦車が撃破されたときに呼ばれる
    public void ReportDestroyed(TankController tank, bool byPlayer = false)
    {
        if (finished) return;

        if (tank.Control == TankController.ControlMode.Player)
        {
            // 生存中の味方がいれば、操作が自動で移る。いなければ敗北
            if (PlayerController.Current != null && PlayerController.Current.TrySwitchOnDeath(tank)) return;
            Fail();
            return;
        }

        VehicleIdentity victim = tank.GetComponent<VehicleIdentity>();
        if (victim == null) return;
        if (VehicleIdentity.GetRelation(PlayerTeam, victim.teamId) != Relation.Hostile) return;

        if (byPlayer && GameManager.instance != null) GameManager.instance.killCount++;

        if (winOnAllEnemiesDestroyed && CountHostileAlive(victim) == 0)
        {
            Complete();
        }
    }

    // 撃破された個体(except)は、Destroyが次のフレームまで反映されないため、除いて数える
    private int CountHostileAlive(VehicleIdentity except)
    {
        int n = 0;
        foreach (VehicleIdentity v in VehicleIdentity.All)
        {
            if (v == null || v == except) continue;
            if (VehicleIdentity.GetRelation(PlayerTeam, v.teamId) != Relation.Hostile) continue;

            TankController t = v.GetComponent<TankController>();
            if (t != null && t.IsDead) continue;    // 同じフレームに撃破済みの車両は、数えない

            n++;
        }
        return n;
    }

    // TriggerZoneなどからも呼べる
    public void Complete()
    {
        if (finished) return;

        // 味方側が全滅していれば、勝利にしない(同じフレームの撃破の処理順で、勝敗が逆転しないように)
        if (!AnyPlayerSideAlive())
        {
            Fail();
            return;
        }

        finished = true;
        if (GameManager.instance != null) GameManager.instance.Victory();
    }

    public void Fail()
    {
        if (finished) return;
        finished = true;
        if (GameManager.instance != null) GameManager.instance.Defeat();
    }

    // 操作側のチームに、生存している車両が1つでもあるか。撃破済み(IsDead)は数えない
    private bool AnyPlayerSideAlive()
    {
        int team = PlayerTeam;
        foreach (VehicleIdentity v in VehicleIdentity.All)
        {
            if (v == null) continue;
            if (VehicleIdentity.GetRelation(team, v.teamId) != Relation.Friendly) continue;

            TankController t = v.GetComponent<TankController>();
            if (t != null && t.IsDead) continue;

            return true;
        }
        return false;
    }

    // 今操作している車両のチーム。まだ操作車両が決まっていなければ、Inspectorの値
    private int PlayerTeam
    {
        get
        {
            PlayerController pc = PlayerController.Current;
            if (pc != null && pc.possessed != null)
            {
                VehicleIdentity id = pc.possessed.GetComponent<VehicleIdentity>();
                if (id != null) return id.teamId;
            }
            return playerTeamId;
        }
    }
}
