using System;   
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEditor.PlayerSettings;
using UnityEngine.UIElements;

public class TankController : MonoBehaviour
{
    // 共通
    private Shooter shooter;
    public GameObject bulletPrefab;
    public GameObject firePoint;
    public GameObject particleObject;
    
    private Rigidbody rb;
    private bool isPlayer; // プレイヤーオブジェクトかどうかのフラグ
    public float tankSpeed = 15.0f;
    public float tankRotateSpeed = 80.0f;
    public float hitPoint = 100.0f;

    public float sphearCastRadius = 0.2f;       // 地形の法線取得時に使用（Sphearにしたのは細かい凹凸でスムーズになりそう？）
    public float huggingRotateSpeed = 0.1f;     // 地形追従時の回転速度
    public float hoverHeight = 0.1f;

    // NPC用
    private MoveBarrel barrel;
    public SpawnManager spawnManager;       // スポーンマネージャーに敵の破壊を教えるため
    private Transform target = null;        // 移動目標となるオブジェクト
    private Vector3 lastTargetPosition;     // 振動防止のため最後のオブジェクト位置を保存
    private float stopDistance = 100.0f;    // ターゲットの追尾を停止する距離
    private float safeDistance = 30.0f;     // ターゲットが近すぎたら距離を置く距離
    float maxFireDistance = 200.0f;         // 射撃可能距離

    private float separationRadius = 120.0f;            // 近隣エージェントを検出する範囲
    private float separationDistanceThreshold = 30.0f; // 分離を始める距離の閾値

    // プレイヤー用
    private bool isFiringButton = false;  // フラグ

    // Input System用
    private Vector2 moveInput = Vector2.zero;
    private UnityEngine.InputSystem.PlayerInput playerInput;
    private void Awake()
    {
        // PlayerInput コンポーネントは同 GameObject にアタッチしておく
        playerInput = GetComponent<UnityEngine.InputSystem.PlayerInput>();
    }
    void Start()
    {
        barrel = GetComponentInChildren<MoveBarrel>();
        shooter = new Shooter(bulletPrefab, firePoint);
        shooter.SetBulletType("75mm");

        rb = GetComponent<Rigidbody>();
        lastTargetPosition = transform.position;
        isPlayer = CompareTag("Player"); // タグでプレイヤーオブジェクトかどうかを判定


        // コールバック登録（プレイヤーのみ）
        if (isPlayer && playerInput != null)
        {
            // Action Maps の "Player" を有効化
            playerInput.actions.FindActionMap("Player").Enable();

            // Fire：押した瞬間 / 離した瞬間
            playerInput.actions["Fire"].performed += OnFirePerformed;
            playerInput.actions["Fire"].canceled += OnFireCanceled;

            // Move：値が変化するたびに呼ばれる
            playerInput.actions["Move"].performed += OnMovePerformed;
            playerInput.actions["Move"].canceled += OnMoveCanceled;
        }

        // NPCのターゲットとなるオブジェクトを取得し設定
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        SetTarget(playerObject);
    }

    private void OnFirePerformed(InputAction.CallbackContext context)
    {
        isFiringButton = true;
    }

    private void OnFireCanceled(InputAction.CallbackContext context)
    {
        isFiringButton = false;
    }

    private void OnMovePerformed(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }

    private void OnMoveCanceled(InputAction.CallbackContext context)
    {
        moveInput = Vector2.zero;
    }

    void FixedUpdate()
    {
        if (isPlayer)
        {
            HandlePlayerMovement();
        }
        else
        {
            HandleEnemyMovement();
        }
    }

    void Update()
    {

    }

    
    protected virtual void HandlePlayerMovement()
    {
        float x = moveInput.x;   // 旋回 (A/D)
        float z = moveInput.y;   // 前後 (W/S)

        if (isFiringButton)
        {
            shooter.Fire();
        }
        shooter.Update();
        
        // 前後移動
        Vector3 wantedPosition = transform.position + (transform.forward * z * tankSpeed * Time.deltaTime);

        // 地形の高さに合わせる
        wantedPosition.y = Terrain.activeTerrain.SampleHeight(transform.position) + hoverHeight;    // 地形から一定の高さを確保
        transform.position = wantedPosition;

        // 旋回
        Quaternion TurnedRotation = transform.rotation * Quaternion.Euler(Vector3.up * x * tankRotateSpeed * Time.deltaTime);

        // 地形の法線に合わせる
        int layerMask = ~LayerMask.GetMask("Vehicle");
        RaycastHit hitvalue;
        if (Physics.SphereCast(transform.position + Vector3.up * 2f, sphearCastRadius, Vector3.down, out hitvalue, 10f, layerMask))
        {
            Debug.DrawRay(hitvalue.point, hitvalue.normal * 3f, Color.red);

            Vector3 newForward = Vector3.ProjectOnPlane(TurnedRotation * Vector3.forward, hitvalue.normal).normalized;
            Quaternion huggedRotation = Quaternion.LookRotation(newForward, hitvalue.normal);
            Quaternion finalRotation = Quaternion.Slerp(TurnedRotation, huggedRotation, huggingRotateSpeed);
            transform.rotation = finalRotation;
        }   
        else
        {
            transform.rotation = TurnedRotation;
        }

        // レティクルの先の座標を取得
        Vector3 lookAtPos = TpsCamera.tpsCamera.GetLookAtPos(sphearCastRadius, 3000.0f);
        Debug.DrawRay(lookAtPos, Vector3.right, Color.red);
        Debug.DrawRay(lookAtPos, Vector3.up, Color.green);
        Debug.DrawRay(lookAtPos, Vector3.forward, Color.blue);

        // 弾道計算して必要な仰角thetaを作る
        float bulletSpeed = shooter.GetBulletSpeed();
        //float targetHeight = lookAtPos.y - barrel.transform.position.y;
        //float targetDistance = Vector3.Distance(transform.position, lookAtPos);

        float targetHeight = lookAtPos.y - firePoint.transform.position.y;
        Vector3 horizontalDir = new Vector3(
            lookAtPos.x - firePoint.transform.position.x,
            0,
            lookAtPos.z - firePoint.transform.position.z);
        //Vector3 horizontalDiff = new Vector3(
        //    lookAtPos.x - barrel.transform.position.x,
        //    0,
        //    lookAtPos.z - barrel.transform.position.z);    // 水平距離のみ
        float targetDistance = horizontalDir.magnitude;

        float? theta = CalculateFiringAngle(bulletSpeed, targetHeight, targetDistance);
        Debug.Log("theta(度): " + Mathf.Rad2Deg * theta + " 距離: " + targetDistance + " 高さ: " + targetHeight + "targetDistance" + targetDistance);

        if (theta.HasValue)
        {
            //// 砲身を向ける座標を算出
            //Vector3 directionToTarget = (lookAtPos - transform.position).normalized;
            //Quaternion rotation = Quaternion.LookRotation(directionToTarget);
            //Vector3 targetPosition = transform.position + rotation * Vector3.forward * 1000.0f;
            //Vector3 targetVector = Quaternion.Euler(-Mathf.Rad2Deg * theta, 0, 0) * (targetPosition - transform.position);
            //Vector3 localTargetVector = barrel.transform.parent.InverseTransformPoint(transform.position + targetVector);

            // 座標をもとに砲角度調整
            //barrel.SetTargetPosition(targetVector);
            //barrel.SetTargetPosition(firePoint.transform.position + targetVector);
            //barrel.transform.localEulerAngles = new Vector3(-Mathf.Rad2Deg * theta, 0, 0);

            // Quaternion.AngleAxisで水平方向にthetaの仰角をつける
            Vector3 aimDirection = horizontalDir.normalized;
            aimDirection = Quaternion.AngleAxis(Mathf.Rad2Deg * (float)theta, Vector3.Cross(aimDirection, Vector3.up)) * aimDirection;

            // firePointPos + aimDirection * 1000fをワールド座標としてSetTargetPositionに渡す
            barrel.SetTargetPosition(firePoint.transform.position + aimDirection * 1000f);
        }
    }

    protected virtual void HandleEnemyMovement()
    {
        if (target != null)
        {
            if (CanFireAtTarget(target))
            {
                // Debug.Log("射撃可能");
                //shooter.Fire();
            }
            shooter.Update();

            Vector3 targetDirection = (target.position - transform.position).normalized;    // 自身から目標への方向ベクトル

            // 目標との距離に応じて近づくか離れるかを決める
            float distanceToTarget = Vector3.Distance(transform.position, target.position); // 目標までの距離を計算
            if (distanceToTarget > stopDistance)
            {
                //targetDirection;
            }
            else if (safeDistance < stopDistance)
            {
                targetDirection = Vector3.zero;
            }
            if (distanceToTarget < safeDistance)
            {
                targetDirection = -(targetDirection);
            }
            
            // 目標が左右どちらにあるか判断
            Vector3 separationDirection = CalculateSeparationDirection();                   // 分離ベクトル
            Vector3 finalDirection =  targetDirection + separationDirection;                
            finalDirection.Normalize();
            float crossProductLR = Vector3.Cross(transform.forward, finalDirection).y;        // 自身の前方ベクトルと移動方向の外積で左右判断
            // if (crossProductLR > 0.0f)
            // {
            //     // 目標は右側にある
            //     Debug.Log("Target is on the right side.");
            // }
            // else if (crossProductLR < 0.0f)
            // {
            //     // 目標は左側にある
            //     Debug.Log("Target is on the left side.");
            // }
            // else
            // {
            //     // 目標は前後にある
            //     Debug.Log("Target is in front or back.");
            // }

            // 目標が前後どちらにあるか判断
            float crossProductFB = Vector3.Cross(-(transform.right), finalDirection).y;  // 自身の横方向ベクトルと移動方向の外積で前後判断
            crossProductFB = Mathf.Clamp(crossProductFB, 1.0f, -1.0f);  // 正規化することで振動防止
            // if (crossProductFB > 0.0f)
            // {
            //     // 目標は後ろ側にある
            //     Debug.Log("Target is in back." + crossProductFB);
            // }
            // else if (crossProductFB < 0.0f)
            // {
            //     // 目標は前側にある
            //     Debug.Log("Target is in front." + crossProductFB);
            // }
            // else
            // {
            //     // 目標は真横にある
            //     Debug.Log("Target is on the side." + crossProductFB);
            // }

            // 前後移動
            Vector3 wantedPosition = transform.position;
            wantedPosition = transform.position + (transform.forward * crossProductFB * tankSpeed * Time.deltaTime);

            // 地形の高さに合わせる
            wantedPosition.y = Terrain.activeTerrain.SampleHeight(transform.position) + hoverHeight;    // 地形から一定の高さを確保
            transform.position = wantedPosition;

            // 旋回
            Quaternion TurnedRotation = transform.rotation * Quaternion.Euler(Vector3.up * crossProductLR * tankRotateSpeed * Time.deltaTime);

            // 地形の法線に合わせる
            int layerMask = ~LayerMask.GetMask("Vehicle");
            RaycastHit hitvalue;
            if (Physics.SphereCast(transform.position + Vector3.up * 2f, sphearCastRadius, Vector3.down, out hitvalue, 10f, layerMask))
            {
                Debug.DrawRay(hitvalue.point, hitvalue.normal * 3f, Color.red);

                Vector3 newForward = Vector3.ProjectOnPlane(TurnedRotation * Vector3.forward, hitvalue.normal).normalized;
                Quaternion huggedRotation = Quaternion.LookRotation(newForward, hitvalue.normal);
                Quaternion finalRotation = Quaternion.Slerp(TurnedRotation, huggedRotation, huggingRotateSpeed);
                transform.rotation = finalRotation;
            }
            else
            {
                transform.rotation = TurnedRotation;
            }

            // 移動目標の位置が変わったら新しい位置を保存
            if (target.position != lastTargetPosition)
            {
                lastTargetPosition = target.position;
            }
        }
    }

    private bool CanFireAtTarget(Transform target)
    {
        float distanceToTarget = Vector3.Distance(transform.position, target.position);

        // 射撃可能な範囲内にターゲットがいる場合弾道を計算して射撃可能かどうかを判定
        if (distanceToTarget <= maxFireDistance)
        {
            float bulletSpeed = shooter.GetBulletSpeed();
            float targetHeight = target.position.y - transform.position.y;

            // 弾道計算して射撃可能ならその角度thetaを得る
            float? theta = CalculateFiringAngle(bulletSpeed, targetHeight, distanceToTarget);

            if (theta.HasValue)
            {
                // thetaをもとに砲身を向ける座標を算出
                Vector3 directionToTarget = (target.position - transform.position).normalized;  // ターゲットへの方向ベクトルを計算し正規化する
                Quaternion rotation = Quaternion.LookRotation(directionToTarget);  // 方向ベクトルを考慮した回転クォータニオンを生成
                Vector3 targetPosition = transform.position + rotation * Vector3.forward * 1000.0f;  // 正面方向のベクトルを指定した距離に拡大
                Vector3 targetVector = Quaternion.Euler(-Mathf.Rad2Deg * (float)theta, 0, 0) * (targetPosition - transform.position);  // 仰角 theta に基づく回転を適用したベクトルを計算

                // 座標をもとに砲角度調整
                barrel.SetTargetPosition(targetVector);
                // Debug.Log("targetVector + " + targetVector);

                // // 現在の砲角度と比較して近似していれば発射
                // Quaternion barrelRotation = barrel.GetBarrelRotation(); // moveBarrelの角度を取得
                // Vector3 barrelEulerAngles = barrelRotation.eulerAngles; // Quaternionをベクトルに変換
                // Debug.Log("targetVector + " + targetVector);
                // Debug.Log("barrelEulerAngles + " + barrelEulerAngles);
                // return AreVectorsApproximatelyEqual(targetVector, barrelEulerAngles);

                // // 障害物チェックを行う場合
                // RaycastHit hit;
                // if (Physics.Raycast(transform.position, target.position - transform.position, out hit, distanceToTarget))
                // {
                //     if (hit.transform.CompareTag("Player"))
                //     {
                //         // ターゲットとの間に障害物がなく、プレイヤーである場合に射撃可能とする
                //         return true;
                //     }
                // }
                return true;
            }
        }

        return false;
    }

    float? CalculateFiringAngle(float bulletSpeed, float targetHeight, float targetDistance)
    {
        // 放物線で目標に当てる角度thetaを求める
        float g = -(Physics.gravity.y);             // 重力加速度(m/s^2)

        float v = bulletSpeed;      // 初速(m/s)
        float h = targetHeight;     // 目標までの高度(m)
        float s = targetDistance;   // 目標までの距離(m)

        float b = -1 * (2 * v * v * s) / (g * s * s);
        float c = 1 + (2 * v * v * h) / (g * s * s);

        float discriminant = b * b - 4 * c;    // 判別式

        if (discriminant >= 0)
        {
            // 解がある場合
            float tanTheta0 = (float)Math.Atan((-b - (float)Math.Sqrt(discriminant)) / 2);
            float tanTheta1 = (float)Math.Atan((-b + (float)Math.Sqrt(discriminant)) / 2);

            // 鋭角を選ぶ場合
            float theta = Math.Min(tanTheta0, tanTheta1);
            // Debug.Log("弾速: " + bulletSpeed);
            // Debug.Log("高度: " + targetHeight);
            // Debug.Log("距離: " + targetDistance);
            // Debug.Log("角度: " + Mathf.Rad2Deg * theta);    // 変換してDebug表示

            return theta;
        }
        else
        {
            // 解がない場合の処理
            Debug.Log("解が存在しません");

            return null; // 仮の値を返す
        }
    }

    bool AreVectorsApproximatelyEqual(Vector3 vector1, Vector3 vector2, float tolerance = 0.001f)
    {
        // ベクトルの要素ごとの差を2乗し、その結果がtoleranceの2乗以下であれば、2つのベクトルは近似とする
        // toleranceは許容される誤差の範囲を指定とりま0.001ぐらい？
        vector1.Normalize();
        vector2.Normalize();
        Debug.Log("vector1 + " + vector1);
        Debug.Log("vector2 + " + vector2);

        float sqrMagnitudeDifference = (vector1 - vector2).sqrMagnitude;
        return sqrMagnitudeDifference <= tolerance * tolerance;
    }

    private Vector3 CalculateSeparationDirection()
    {
        Vector3 separationDirection = Vector3.zero;
        Collider[] colliders = Physics.OverlapSphere(transform.position, separationRadius);
        foreach (Collider collider in colliders)
        {
            if (collider.gameObject != gameObject)
            {
                Vector3 separationVector = transform.position - collider.transform.position;
                float separationDistance = separationVector.magnitude;

                // 分離距離内にある場合、遠ざかる方向ベクトルを加算
                if (separationDistance < separationDistanceThreshold)
                {
                     float normalizedDistance = 1 - (separationDistance / separationDistanceThreshold); // 距離が近い程強く分離させる
                    separationDirection += separationVector.normalized;
                }
            }
        }

        separationDirection.Normalize();

        return separationDirection;
    }

    // 弾によるダメージ
    public void OnBulletHit(float damage)
    {
        hitPoint -= damage; // ヒットポイントを減らす

        if (hitPoint <= 0)
        {
            // 破壊
            Destroy(gameObject);
            Instantiate(particleObject, this.transform.position, Quaternion.identity);


            if (isPlayer)
            {
                GameManager.instance.Defeat();
            }
            else    // プレイヤーではなかったらスポーンマネージャーに敵の破壊を通知する
            {
                if (spawnManager != null)
                {
                    spawnManager.EnemyDestroyed();
                }
            }

        }
    }

    void OnDestroy()
    {
        if (isPlayer && playerInput != null)
        {
            playerInput.actions["Fire"].performed -= OnFirePerformed;
            playerInput.actions["Fire"].canceled -= OnFireCanceled;
            playerInput.actions["Move"].performed -= OnMovePerformed;
            playerInput.actions["Move"].canceled -= OnMoveCanceled;
            playerInput.actions.Disable();
        }
    }

    // 移動目標を設定
    public void SetTarget(GameObject newTarget)
    {
        if (newTarget == null)
        {
            target = null;
            Debug.LogWarning("Invalid target. Target must have the 'Player' tag.");
        }
        else if (newTarget.CompareTag("Player"))
        {
            target = newTarget.transform;
        }
    }
}
