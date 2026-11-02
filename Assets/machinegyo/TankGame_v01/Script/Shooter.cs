using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BulletType
{
    public GameObject bulletPrefab;
    public float speed;
    public float reloadTime;
    public float mass;      // 弾体質量(kg)
    public float caliber;   // 弾体直径(m)

    public BulletType(GameObject bulletPrefab, float speed, float reloadTime, float mass, float caliber)
    {
        this.bulletPrefab = bulletPrefab;
        this.speed = speed;
        this.reloadTime = reloadTime;
        this.mass = mass;
        this.caliber = caliber;
    }
}

//射撃を行いたいタイミングで Fire() メソッドを呼び出し、装填中でなければ射撃
public class Shooter
{
    //public GameObject bulletPrefab;
    public GameObject firePoint;
    private BulletData currentBullet;
    private float reloadTime;
    private bool isReloading;
    private float currentReloadTime;
    private float totalReloadTime;    // 装填時間リセット
    private Dictionary<string, BulletType> bulletTypes;
    //private BulletType currentBulletParameters;
    private GameObject muzzleFlashPrefab;

    public Shooter(BulletData bulletData, GameObject firePoint, float reloadTime, GameObject muzzleFlashPrefab)
    {
        this.currentBullet = bulletData;
        //this.bulletPrefab = bulletPrefab;
        this.firePoint = firePoint;
        this.reloadTime = reloadTime;
        this.muzzleFlashPrefab = muzzleFlashPrefab;
        isReloading = false;
        currentReloadTime = 0.0f;
        //bulletTypes = new Dictionary<string, BulletType>();

        //// 弾種設定（名前, プレハブ, 初速, 装填時間, 質量kg, 口径m）
        //AddBulletType("Initialbullet", bulletPrefab, 1.0f, 1.0f, 6.8f, 0.075f);
        //AddBulletType("75mm", bulletPrefab, 619.0f, 12.0f, 6.8f, 0.075f);
        //AddBulletType("88mm", bulletPrefab, 800.0f, 1.0f, 10.2f, 0.088f);
        //AddBulletType("test", bulletPrefab, 60.0f, 1.0f, 6.8f, 0.075f);

        // 初期の弾種を設定
        //SetBulletType("Initialbullet");
    }

    // 弾種追加
    //public void AddBulletType(string typeName, GameObject bulletPrefab, float speed, float reloadTime, float mass, float caliber)
    //{
    //    BulletType bulletType = new BulletType(bulletPrefab, speed, reloadTime, mass, caliber);
    //    bulletTypes.Add(typeName, bulletType);
    //}

    // 弾種の切り替え
    //public void SetBulletType(string typeName)
    //{
    //    if (bulletTypes.ContainsKey(typeName))
    //    {
    //        currentBulletParameters = bulletTypes[typeName];
    //    }
    //    else
    //    {
    //        Debug.LogWarning($"BulletType type '{typeName}' does not exist.");
    //    }
    //}

    public float GetBulletSpeed()
    {
        if (currentBullet != null)
        {
            return currentBullet.speed;
        }

        return 0.0f; // もしくはデフォルトの速度を返す
    }

    public bool Fire()
    {
        if (!isReloading)
        {
            if (currentBullet != null)
            {
                GameObject bullet = GameObject.Instantiate(
                    currentBullet.bulletPrefab,
                    firePoint.transform.position,
                    firePoint.transform.rotation
                );
                Rigidbody rb = bullet.GetComponent<Rigidbody>();
                rb.AddForce(firePoint.transform.forward * currentBullet.speed, ForceMode.VelocityChange);

                // マズルフラッシュ再生
                if (muzzleFlashPrefab != null)
                {
                    GameObject flash = GameObject.Instantiate(
                        muzzleFlashPrefab,
                        firePoint.transform.position,
                        firePoint.transform.rotation
                    );
                    ParticleSystem ps = flash.GetComponent<ParticleSystem>();
                    float duration = ps != null ? ps.main.duration : 1.0f;
                    GameObject.Destroy(flash, duration);
                }

                // 装填時間リセット
                StartReload(reloadTime);

                BulletController bc = bullet.GetComponent<BulletController>();
                if (bc != null)
                {
                    VehicleIdentity id = firePoint.GetComponentInParent<VehicleIdentity>();
                    bc.shooterTeamId = id != null ? id.teamId : -1;
                    TankController shooterTank = firePoint.GetComponentInParent<TankController>();
                    bc.firedByPlayer = shooterTank != null && shooterTank.Control == TankController.ControlMode.Player;
                    bc.mass = currentBullet.mass;       // 貫通計算用の質量
                    bc.caliber = currentBullet.caliber; // 貫通計算用の口径
                    bc.damage = currentBullet.damage;
                }

                return true;
            }
            else
            {
                Debug.LogWarning("No BulletType type set.");
                return false;
            }
        }
        return false;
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
