using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BulletController : MonoBehaviour
{

    public float lifeTime = 3.0f;
    public float damage = 40.0f;
    public float mass = 6.8f;       // 弾体質量(kg) Shooterから設定される
    public float caliber = 0.075f;  // 弾体直径(m) Shooterから設定される

    // 装甲の抵抗力の定数(N/m^2)。Tiger/Pantherの実測データから逆算した資料値の平均
    private const float ArmorResistance = 4700000000f;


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
            bool isPenetrated = CheckPenetration(collision, tank);
            if (isPenetrated)
            {
                // プレイヤーの弾が敵に当たった場合のみカウント
                if (shooterTag == "Player" && collision.gameObject.CompareTag("Enemy"))
                {
                    if (GameManager.instance != null)
                    {
                        GameManager.instance.hitCount++;
                    }
                }

                // 貫通：ダメージを与える
                tank.OnBulletHit(damage);
                Debug.Log("装甲貫通: " + tank.name);
            }
            else
            {
                // 非貫通：跳弾（ダメージなし）
                Debug.Log("弾かれた: " + tank.name);
            }

            // 貫通・跳弾どちらでも弾自体は消える（跳弾の見た目は後で専用エフェクトに差し替え）
            Instantiate(particleObject, this.transform.position, Quaternion.identity);
            Destroy(gameObject);
            //Debug.Log("i hit "+ tank);
        }
    }

    // 装甲貫通判定
    private bool CheckPenetration(Collision collision, TankController tank)
    {
        // 1 / 2 * 質量(kg) * 速度(m/s) * 速度(m/s) = 断面積(m^2) * 抵抗力(N/m^2) * 侵徹長(m)

        ContactPoint contact = collision.contacts[0];
        Vector3 normal = contact.normal;                            // 装甲面の法線（外向き）
        //Vector3 impactDir = collision.relativeVelocity.normalized;  // 弾の飛翔方向
        Vector3 impactDir = transform.forward;   // 弾の飛翔方向。relativeVelocityは向きが逆転するため、弾自身の進行方向(またはRigidbodyの速度)を使用

        // 弾の飛翔方向と法線の内積から入射角(法線からの角度)のcosを求める
        // 正面から垂直に当たった場合、-impactDirとnormalはほぼ同じ向きになりcosθ≈1(θ≈0°)
        float cosTheta = Vector3.Dot(-impactDir, normal);
        cosTheta = Mathf.Clamp(cosTheta, 0.0001f, 1f); // 90°以上(かすめ当たり等)は貫通不可扱いにする

        // 見かけ上の装甲厚(m) = 実際の装甲厚 / cosθ
        float armorThicknessM = tank.vehicleData.armorThicknessMm / 1000f;
        float apparentThicknessM = armorThicknessM / cosTheta;

        // 運動エネルギーと断面積から貫通深度(m)を算出
        float speed = collision.relativeVelocity.magnitude;
        float kineticEnergy = 0.5f * mass * speed * speed;
        float area = Mathf.PI * (caliber * caliber) / 4f;
        float penetrationDepthM = kineticEnergy / (area * ArmorResistance);
        //Debug.Log("1 / 2 * 質量(kg) * 速度(m/s) * 速度(m/s) = 断面積(m^2) * 抵抗力(N/m^2) * 侵徹長(m): ");
        //Debug.Log($"1 / 2 * {mass}(kg) * {speed}(m/s) * {speed}(m/s) = {area}(m^2) * {ArmorResistance}(N/m^2) * {penetrationDepthM}(m)");
        //Debug.Log("見かけ上の装甲厚: " + apparentThicknessM);
        
        return penetrationDepthM >= apparentThicknessM;
    }
}
