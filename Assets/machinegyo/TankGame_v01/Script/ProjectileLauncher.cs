using UnityEngine;

//射撃を行いたいタイミングで Fire() メソッドを呼び出し、装填中でなければ射撃
public class ProjectileLauncher
{
    public GameObject startPoint;
    private BulletData currentBullet;
    private float reloadTime;
    private bool isReloading;
    private float currentReloadTime;
    private float totalReloadTime;    // 装填時間リセット
    private GameObject muzzleFlashPrefab;

    public ProjectileLauncher(BulletData bulletData, GameObject startPoint, float reloadTime, GameObject muzzleFlashPrefab)
    {
        this.currentBullet = bulletData;
        this.startPoint = startPoint;
        this.reloadTime = reloadTime;
        this.muzzleFlashPrefab = muzzleFlashPrefab;
        isReloading = false;
        currentReloadTime = 0.0f;
    }

    public float GetProjectileSpeed()
    {
        if (currentBullet != null)
        {
            return currentBullet.speed;
        }

        return 0.0f; // もしくはデフォルトの速度を返す
    }

    public bool Fire(int teamId, bool triggeredByPlayer)
    {
        if (isReloading) return false;

        if (currentBullet == null)
        {
            Debug.LogWarning("No BulletData set.");
            return false;
        }

        GameObject bullet = GameObject.Instantiate(
            currentBullet.bulletPrefab,
            startPoint.transform.position,
            startPoint.transform.rotation
        );
        Rigidbody rb = bullet.GetComponent<Rigidbody>();
        rb.AddForce(startPoint.transform.forward * currentBullet.speed, ForceMode.VelocityChange);

        PlayMuzzleFlash();

        // 装填時間リセット
        StartReload(reloadTime);

        BulletController bc = bullet.GetComponent<BulletController>();
        if (bc != null)
        {
            bc.shooterTeamId = teamId;
            bc.triggerdByPlayer = triggeredByPlayer;
            bc.mass = currentBullet.mass;       // 貫通計算用の質量
            bc.caliber = currentBullet.caliber; // 貫通計算用の口径
            bc.damage = currentBullet.damage;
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
            startPoint.transform.position,
            startPoint.transform.rotation
        );
        ParticleSystem ps = flash.GetComponent<ParticleSystem>();
        float duration = ps != null ? ps.main.duration : 1.0f;
        GameObject.Destroy(flash, duration);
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
