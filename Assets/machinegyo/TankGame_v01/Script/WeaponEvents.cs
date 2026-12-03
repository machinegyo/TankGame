using System;

// 武器で起きた出来事の通知。統計などは、ここを購読する(通知する側は、購読者を知らない)
public static class WeaponEvents
{
    public static event Action<int, bool> Fired;      // 発射した(teamId, firedByPlayer)
    public static event Action<int, bool> HostileHit; // 敵対する対象に当たった(撃った側のteamId, firedByPlayer)

    public static void NotifyFired(int teamId, bool firedByPlayer) => Fired?.Invoke(teamId, firedByPlayer);
    public static void NotifyHostileHit(int teamId, bool firedByPlayer) => HostileHit?.Invoke(teamId, firedByPlayer);
}
