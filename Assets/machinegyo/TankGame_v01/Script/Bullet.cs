using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BulletController : MonoBehaviour
{

    public float lifeTime = 3.0f;
    public float damage = 40.0f;
    public float mass = 6.8f;       // 弾体質量(kg) Shooterから設定される
    public float caliber = 0.075f;  // 弾体直径(m) Shooterから設定される

    [Header("跳弾・貫通の挙動")]
    public int maxBounces = 2;              // 跳弾できる最大回数
    public float bounceSpeedRetain = 0.6f;  // 跳弾時に残る速度の割合
    public float minExitSpeed = 5.0f;       // これを下回ったら装甲内で止まる(めり込み扱い)
    private int bounceCount = 0;

    // 統計・通知用：この弾が、すでに当たった戦車（同じ戦車への2回目以降は、数えない）
    private readonly HashSet<TankController> notifiedTanks = new HashSet<TankController>();

    // 物理用：貫通して、中にいるコライダー（外へ出たら、衝突を元に戻す）
    private readonly List<Collider> passedColliders = new List<Collider>();
    private Collider[] bulletColliders;

    // 装甲の抵抗力の定数(N/m^2)。Tiger/Pantherの実測データから逆算した資料値の平均
    private const float ArmorResistance = 4700000000f;


    public int shooterTeamId = -1;    // 撃ったチーム。不明なら-1

    public GameObject particleObject;

    // Start is called before the first frame update
    void Start()
    {
    }
    void Awake()
    {
        bulletColliders = GetComponentsInChildren<Collider>();
    }

    // Update is called once per frame
    void Update()
    {
        RestoreExitedColliders();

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

        Debug.DrawRay(collision.contacts[0].point, Vector3.up * 10f, Color.red, 5f);

        if (tank == null) return;

        //// 撃たれた側に、被弾を知らせる（貫通でも跳弾でも、衝撃は感じる）。誤射では反応させない
        //if (shooterTag == "Player") tank.OnAttacked(transform.forward);
        VehicleIdentity victim = tank.GetComponent<VehicleIdentity>();
        if (victim != null && shooterTeamId >= 0
            && VehicleIdentity.GetRelation(shooterTeamId, victim.teamId) == Relation.Hostile)
        {
            // 同じ戦車（親）への接触は、1発につき1回だけ処理する
            if (notifiedTanks.Add(tank))
            {
                tank.OnAttacked(transform.forward);

                // 命中数は、プレイヤー側(チーム0)の弾だけ数える
                if (shooterTeamId == 0 && GameManager.instance != null)
                {
                    GameManager.instance.hitCount++;
                }
            }
        }

        ContactPoint contact = collision.contacts[0];
        Vector3 normal = contact.normal;    // 装甲面の法線（外向き）
        Vector3 impactDir = transform.forward;   // 弾の飛翔方向。relativeVelocityは向きが逆転するため、弾自身の進行方向(またはRigidbodyの速度)を使用
        float impactSpeed = collision.relativeVelocity.magnitude;

        // 弾の飛翔方向と法線の内積から入射角(法線からの角度)のcosを求める
        // 正面から垂直に当たった場合、-impactDirとnormalはほぼ同じ向きになりcosθ≈1(θ≈0°)
        float cosTheta = Mathf.Clamp(Vector3.Dot(-impactDir, normal), 0.0001f, 1f);    //  90°以上(かすめ当たり等)は貫通不可扱いにする
        float armorThicknessM = tank.vehicleData.armorThicknessMm / 1000f;

        // 入射角(法線基準)からの見かけ上の装甲厚(m) = 実際の装甲厚 / cosθ
        float apparentThicknessM = armorThicknessM / cosTheta;

        // 運動エネルギーと断面積から貫通深度(m)を算出
        float area = Mathf.PI * (caliber * caliber) / 4f;
        float kineticEnergy = 0.5f * mass * impactSpeed * impactSpeed;
        float penetrationDepthM = kineticEnergy / (area * ArmorResistance);
        //Debug.Log("1 / 2 * 質量(kg) * 速度(m/s) * 速度(m/s) = 断面積(m^2) * 抵抗力(N/m^2) * 侵徹長(m): ");
        //Debug.Log($"1 / 2 * {mass}(kg) * {impactSpeed}(m/s) * {impactSpeed}(m/s) = {area}(m^2) * {ArmorResistance}(N/m^2) * {penetrationDepthM}(m)");

        Rigidbody rb = GetComponent<Rigidbody>();

        if (penetrationDepthM >= apparentThicknessM)
        {
            // 貫通：命中数は、上の「同じ戦車（親）への接触」で数え済み
            // 通り抜けた面（コライダー）の中にいる間だけ、その面との衝突を無視する
            IgnoreCollider(collision.collider);

            tank.OnBulletHit(damage);
            Instantiate(particleObject, contact.point, Quaternion.identity);

            // 装甲を抜くのに使ったエネルギー分を差し引く
            float energyConsumed = area * ArmorResistance * apparentThicknessM;
            float remainingEnergy = Mathf.Max(0f, kineticEnergy - energyConsumed);
            float remainingSpeed = Mathf.Sqrt(2f * remainingEnergy / mass);

            if (remainingSpeed > minExitSpeed)
            {
                // 減速しつつ同じ方向へ飛び続ける
                rb.linearVelocity = impactDir * remainingSpeed;
                transform.position = contact.point + impactDir * 0.05f; // 装甲にめり込まないよう少し押し出す
            }
            else
            {
                // エネルギー切れ：装甲内で停止(めり込み)扱い
                Destroy(gameObject);
            }
        }
        else
        {
            // 非貫通：跳弾
            bounceCount++;
            //Debug.Log("跳弾 " + bounceCount + "回目: " + tank.name);

            if (bounceCount > maxBounces)
            {
                Instantiate(particleObject, contact.point, Quaternion.identity);
                Destroy(gameObject);
                return;
            }

            Vector3 reflectDir = Vector3.Reflect(impactDir, normal).normalized;
            float speedAfterBounce = impactSpeed * bounceSpeedRetain;
            rb.linearVelocity = reflectDir * speedAfterBounce;
            transform.rotation = Quaternion.LookRotation(reflectDir);
            transform.position = contact.point + reflectDir * 0.05f;
        }

        //bool isPenetrated = CheckPenetration(collision, tank);
        //if (isPenetrated)
        //{
        //    // プレイヤーの弾が敵に当たった場合のみカウント
        //    if (shooterTag == "Player" && collision.gameObject.CompareTag("Enemy"))
        //    {
        //        if (GameManager.instance != null)
        //        {
        //            GameManager.instance.hitCount++;
        //        }
        //    }

        //    // 貫通：ダメージを与える
        //    tank.OnBulletHit(damage);
        //    Debug.Log("装甲貫通: " + tank.name);
        //}
        //else
        //{
        //    // 非貫通：跳弾（ダメージなし）
        //    Debug.Log("弾かれた: " + tank.name);
        //}

        //// 貫通・跳弾どちらでも弾自体は消える（跳弾の見た目は後で専用エフェクトに差し替え）
        //Instantiate(particleObject, this.transform.position, Quaternion.identity);
        //Destroy(gameObject);
        ////Debug.Log("i hit "+ tank);
    }

    //// 装甲貫通判定
    //private bool CheckPenetration(Collision collision, TankController tank)
    //{
    //    // 1 / 2 * 質量(kg) * 速度(m/s) * 速度(m/s) = 断面積(m^2) * 抵抗力(N/m^2) * 侵徹長(m)

    //    ContactPoint contact = collision.contacts[0];
    //    Vector3 normal = contact.normal;                            // 装甲面の法線（外向き）
    //    //Vector3 impactDir = collision.relativeVelocity.normalized;  // 弾の飛翔方向
    //    Vector3 impactDir = transform.forward;   // 弾の飛翔方向。relativeVelocityは向きが逆転するため、弾自身の進行方向(またはRigidbodyの速度)を使用

    //    // 弾の飛翔方向と法線の内積から入射角(法線からの角度)のcosを求める
    //    // 正面から垂直に当たった場合、-impactDirとnormalはほぼ同じ向きになりcosθ≈1(θ≈0°)
    //    float cosTheta = Vector3.Dot(-impactDir, normal);
    //    cosTheta = Mathf.Clamp(cosTheta, 0.0001f, 1f); // 90°以上(かすめ当たり等)は貫通不可扱いにする

    //    // 見かけ上の装甲厚(m) = 実際の装甲厚 / cosθ
    //    float armorThicknessM = tank.vehicleData.armorThicknessMm / 1000f;
    //    float apparentThicknessM = armorThicknessM / cosTheta;

    //    // 運動エネルギーと断面積から貫通深度(m)を算出
    //    float speed = collision.relativeVelocity.magnitude;
    //    float kineticEnergy = 0.5f * mass * speed * speed;
    //    float area = Mathf.PI * (caliber * caliber) / 4f;
    //    float penetrationDepthM = kineticEnergy / (area * ArmorResistance);
    //    //Debug.Log("1 / 2 * 質量(kg) * 速度(m/s) * 速度(m/s) = 断面積(m^2) * 抵抗力(N/m^2) * 侵徹長(m): ");
    //    //Debug.Log($"1 / 2 * {mass}(kg) * {speed}(m/s) * {speed}(m/s) = {area}(m^2) * {ArmorResistance}(N/m^2) * {penetrationDepthM}(m)");
    //    //Debug.Log("見かけ上の装甲厚: " + apparentThicknessM);

    //    return penetrationDepthM >= apparentThicknessM;
    //}

    private void IgnoreCollider(Collider passed)
    {
        if (passed == null || passedColliders.Contains(passed)) return;
        passedColliders.Add(passed);
        foreach (Collider b in bulletColliders)
        {
            Physics.IgnoreCollision(b, passed, true);
        }
    }

    // Update() の中で呼ぶ：弾が、通り抜けたコライダーの外へ出たら、衝突を元に戻す
    private void RestoreExitedColliders()
    {
        for (int i = passedColliders.Count - 1; i >= 0; i--)
        {
            Collider c = passedColliders[i];
            if (c == null)
            {
                passedColliders.RemoveAt(i);
                continue;
            }
            if (!c.bounds.Contains(transform.position))
            {
                foreach (Collider b in bulletColliders)
                {
                    Physics.IgnoreCollision(b, c, false);
                }
                passedColliders.RemoveAt(i);
            }
        }
    }
}
