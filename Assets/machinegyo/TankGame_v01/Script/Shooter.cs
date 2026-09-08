using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BulletType
{
    public GameObject bulletPrefab;
    public float speed;
    public float reloadTime;

    public BulletType(GameObject bulletPrefab, float speed, float reloadTime)
    {
        this.bulletPrefab = bulletPrefab;
        this.speed = speed;
        this.reloadTime = reloadTime;
    }
}

//射撃を行いたいタイミングで Fire() メソッドを呼び出し、装填中でなければ射撃
public class Shooter
{
    public GameObject bulletPrefab;
    public GameObject firePoint;
    private bool isReloading;
    private float currentReloadTime;
    private Dictionary<string, BulletType> bulletTypes;
    private BulletType currentBulletParameters;

    public Shooter(GameObject bulletPrefab, GameObject firePoint)
    {
        this.bulletPrefab = bulletPrefab;
        this.firePoint = firePoint;
        isReloading = false;
        currentReloadTime = 0.0f;
        bulletTypes = new Dictionary<string, BulletType>();
        
        // 弾種設定
        AddBulletType("Initialbullet", bulletPrefab, 1.0f, 1.0f);
        AddBulletType("75mm", bulletPrefab, 619.0f, 12.0f);
        AddBulletType("88mm", bulletPrefab, 800.0f, 1.0f);
        AddBulletType("test", bulletPrefab, 60.0f, 1.0f);

        // 初期の弾種を設定
        //SetBulletType("Initialbullet");
    }

    // 弾種追加
    public void AddBulletType(string typeName, GameObject bulletPrefab, float speed, float reloadTime)
    {
        BulletType bulletType = new BulletType(bulletPrefab, speed, reloadTime);
        bulletTypes.Add(typeName, bulletType);
    }

    // 弾種の切り替え
    public void SetBulletType(string typeName)
    {
        if (bulletTypes.ContainsKey(typeName))
        {
            currentBulletParameters = bulletTypes[typeName];
        }
        else
        {
            Debug.LogWarning($"BulletType type '{typeName}' does not exist.");
        }
    }

    public float GetBulletSpeed()
    {
        if (currentBulletParameters != null)
        {
            return currentBulletParameters.speed;
        }

        return 0.0f; // もしくはデフォルトの速度を返す
    }

    public bool Fire()
    {
        if (!isReloading)
        {
            if (currentBulletParameters != null)
            {
                GameObject bullet = GameObject.Instantiate(
                    currentBulletParameters.bulletPrefab,
                    firePoint.transform.position,
                    firePoint.transform.rotation
                );
                Rigidbody rb = bullet.GetComponent<Rigidbody>();
                rb.AddForce(firePoint.transform.forward * currentBulletParameters.speed, ForceMode.VelocityChange);

                // 装填時間リセット
                StartReload(currentBulletParameters.reloadTime);

                BulletController bc = bullet.GetComponent<BulletController>();
                if (bc != null)
                {
                    bc.shooterTag = firePoint.transform.root.tag;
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

    // 装填時間リセット
    private float totalReloadTime;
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
