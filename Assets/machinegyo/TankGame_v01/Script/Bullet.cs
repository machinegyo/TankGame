using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BulletController : MonoBehaviour
{

    public float lifeTime = 3.0f;
    public float damage = 40.0f;
    public float gravity = -(Physics.gravity.y);    // 重力加速度
    //private Vector3 velocity;       // 速度ベクトル（重力用）

    public GameObject particleObject;

    // Start is called before the first frame update
    void Start()
    {
        //velocity = Vector3.zero;
    }

    // Update is called once per frame
    void Update()
    {
        lifeTime -= Time.deltaTime;
        if (lifeTime <= 0)
        {
            Destroy(gameObject);
        }

        //// 弾の速度に重力の影響を加える
        //velocity += Vector3.down * gravity * Time.deltaTime;

        //// 弾の位置を更新
        //transform.position += velocity * Time.deltaTime;

        //Rigidbody rb = GetComponent<Rigidbody>();
        //rb.AddForce(Vector3.down * gravity, ForceMode.Acceleration);

        // 重力はRigidbodyのUse Gravityに任せる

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
            // オブジェクトに弾が当たったことを通知
            tank.OnBulletHit(damage);

            // 弾オブジェクトを破壊する
            Destroy(gameObject);
            Instantiate(particleObject, this.transform.position, Quaternion.identity);

            //Debug.Log("i hit "+ tank);
        }
    }
}
