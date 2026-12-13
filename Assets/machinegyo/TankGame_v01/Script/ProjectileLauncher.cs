using UnityEngine;

// 発射を行いたいタイミングで Fire() メソッドを呼び出し、装填中でなければ発射
public class ProjectileLauncher
{
    public GameObject emitPoint;
    private ProjectileData currentProjectile;
    private float reloadTime;
    private bool isReloading;
    private float currentReloadTime;
    private float totalReloadTime;    // 装填時間リセット
    private GameObject muzzleFlashPrefab;

    public ProjectileLauncher(ProjectileData projectileData, GameObject emitPoint, float reloadTime, GameObject muzzleFlashPrefab)
    {
        this.currentProjectile = projectileData;
        this.emitPoint = emitPoint;
        this.reloadTime = reloadTime;
        this.muzzleFlashPrefab = muzzleFlashPrefab;
        isReloading = false;
        currentReloadTime = 0.0f;
    }

    public float GetProjectileSpeed()
    {
        if (currentProjectile != null)
        {
            return currentProjectile.speed;
        }

        return 0.0f; // もしくはデフォルトの速度を返す
    }

    public bool Fire(int teamId, bool triggeredByPlayer)
    {
        if (isReloading) return false;

        if (currentProjectile == null)
        {
            Debug.LogWarning("No ProjectileData set.");
            return false;
        }

        GameObject projectile = GameObject.Instantiate(
            currentProjectile.projectilePrefab,
            emitPoint.transform.position,
            emitPoint.transform.rotation
        );
        Rigidbody rb = projectile.GetComponent<Rigidbody>();
        rb.AddForce(emitPoint.transform.forward * currentProjectile.speed, ForceMode.VelocityChange);

        PlayMuzzleFlash();

        // 装填時間リセット
        StartReload(reloadTime);

        ProjectileController bc = projectile.GetComponent<ProjectileController>();
        if (bc != null)
        {
            bc.shooterTeamId = teamId;
            bc.triggerdByPlayer = triggeredByPlayer;
            bc.mass = currentProjectile.mass;       // 貫通計算用の質量
            bc.caliber = currentProjectile.caliber; // 貫通計算用の口径
            bc.damage = currentProjectile.damage;
        }

        ProjectileEvents.NotifyTriggered(teamId, triggeredByPlayer);

        return true;
    }

    // マズルフラッシュ再生
    private void PlayMuzzleFlash()
    {
        if (muzzleFlashPrefab == null) return;

        GameObject flash = GameObject.Instantiate(
            muzzleFlashPrefab,
            emitPoint.transform.position,
            emitPoint.transform.rotation
        );
        ParticleSystem ps = flash.GetComponent<ParticleSystem>();
        if (ps != null)
        {
            // 「発生時間(duration)」＋「粒子の最大寿命(startLifetime)」分だけ待つ
            float totalDuration = ps.main.duration + ps.main.startLifetime.constantMax;
            GameObject.Destroy(flash, totalDuration);
        }
        else
        {
            GameObject.Destroy(flash, 2.0f);
        }
    }

    // 装填時間カウント
    public void Update()
    {
        if (isReloading)
        {
            currentReloadTime -= Time.deltaTime;
            if (currentReloadTime <= 0.0f)
            {
                isReloading = false;
            }
        }
    }

    private void StartReload(float reloadTime)
    {
        isReloading = true;
        currentReloadTime = reloadTime;
        totalReloadTime = reloadTime;
    }

    // 装填中かどうかを確認
    public bool IsReloading()
    {
        return isReloading;
    }

    // 装填進捗を0〜1で返す
    public float GetReloadProgress()
    {
        if (currentReloadTime <= 0f)
        {
            return 1f;
        }
        return 1f - (currentReloadTime / totalReloadTime);
    }
}
