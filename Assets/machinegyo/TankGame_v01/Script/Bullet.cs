using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BulletController : MonoBehaviour
{

    public float lifeTime = 3.0f;
    public float damage = 40.0f;

    public string shooterTag;    // 誰が撃ったかを判定するタグ

    public GameObject particleObject;

    // Start is called before the first frame update
    void Start()
    {
    }

    // Update is called once per frame
    void Update()
    {
        lifeTime -= Time.deltaTime;
        if (lifeTime <= 0)
        {
            Destroy(gameObject);
        }

        // 弾が一定の高さ以下になった場合は削除する（オプション）
        if (transform.position.y < -100.0f)
        {
            Destroy(gameObject);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        // 衝突したオブジェクトがtankであるかを判定
        TankController tank = collision.gameObject.GetComponent<TankController>();

        Debug.DrawRay(collision.contacts[0].point, Vector3.up * 10f, Color.brown, 5f);

        if (tank != null)
        {
            // プレイヤーの弾が敵に当たった場合のみカウント
            if (shooterTag == "Player" && collision.gameObject.CompareTag("Enemy"))
            {
                if (GameManager.instance != null)
                {
                    GameManager.instance.hitCount++;
                }
            }

            // オブジェクトに弾が当たったことを通知
            tank.OnBulletHit(damage);

            // 弾オブジェクトを破壊する
            Destroy(gameObject);
            Instantiate(particleObject, this.transform.position, Quaternion.identity);

            //Debug.Log("i hit "+ tank);
        }
    }
}
