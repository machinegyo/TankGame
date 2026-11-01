using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class MoveBarrel : MonoBehaviour
{
    // 共通
    private TankController tank;
    private bool isPlayer => tank != null && tank.Control == TankController.ControlMode.Player;

    public float speed = 100.0f;
    Vector3 lastKnownPosition = Vector3.zero;
    Quaternion lookAtRotation;
    public float maxElevation = 25.0f;   // 仰角上限（度）
    public float maxDepression = 10.0f;  // 俯角下限（度）

    // プレイヤー用
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    // NPC用
    private Vector3 targetPosition = Vector3.zero;

    void Start()
    {
        tank = GetComponentInParent<TankController>();

        // NPCのターゲットとなるオブジェクトを取得し設定
        //SetTargetPosition(new Vector3(100.0f, 100000.0f, 100.0f));
        SetTargetPosition(transform.position + transform.forward * 1000f);    // 初期目標の設定
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (isPlayer)
        {
            HandlePlayerBarrelMovement();
        }
        else
        {
            HandleEnemyBarrelMovement();
        }
    }

    protected virtual void HandlePlayerBarrelMovement()
    {
        // スコープ時はマウスで直接回転
        if (TpsCamera.tpsCamera != null && TpsCamera.tpsCamera.isScoping)
        {
            float mouseY = Mouse.current.delta.y.ReadValue() * Time.deltaTime * speed * 0.01f;
            float scopeX = transform.localEulerAngles.x;
            if (scopeX > 180f) scopeX -= 360f;
            transform.localEulerAngles = new Vector3(scopeX - mouseY, 0f, 0f);
            ClampBarrelAngle();
            return;
        }

        if (targetPosition != null)
        {
            lastKnownPosition = targetPosition;

            // ワールド座標でターゲットへの方向を計算
            Vector3 worldDirection = (lastKnownPosition - transform.position).normalized;

            // 親オブジェクト（砲塔）のローカル空間に変換
            Vector3 localDirection = transform.parent.InverseTransformDirection(worldDirection);

            // X軸の角度のみ使用（上下角度）
            float targetAngle = Mathf.Atan2(-localDirection.y, localDirection.z) * Mathf.Rad2Deg;

            float currentX = transform.localEulerAngles.x;
            if (currentX > 180f)
            {
                currentX -= 360f;
            }

            float newX = Mathf.MoveTowardsAngle(currentX, targetAngle, speed * Time.deltaTime);
            transform.localEulerAngles = new Vector3(newX, 0f, 0f);
        }
        ClampBarrelAngle();
    }

    protected virtual void HandleEnemyBarrelMovement()
    {
        if (targetPosition != null)
        {
            lastKnownPosition = targetPosition;

            // ワールド座標でターゲットへの方向を計算
            Vector3 worldDirection = (lastKnownPosition - transform.position).normalized;

            // 親オブジェクト（砲塔）のローカル空間に変換
            Vector3 localDirection = transform.parent.InverseTransformDirection(worldDirection);

            // X軸の角度のみ使用（上下角度）
            float targetAngle = Mathf.Atan2(-localDirection.y, localDirection.z) * Mathf.Rad2Deg;

            float currentX = transform.localEulerAngles.x;
            if (currentX > 180f)
            {
                currentX -= 360f;
            }

            float newX = Mathf.MoveTowardsAngle(currentX, targetAngle, speed * Time.deltaTime);
            transform.localEulerAngles = new Vector3(newX, 0f, 0f);
        }
        ClampBarrelAngle();
    }

    // 移動目標を座標で設定
    public void SetTargetPosition(Vector3 newPosition)
    {
        targetPosition = newPosition;
    }

    // 現在の角度
    public Quaternion GetBarrelRotation()
    {
        return transform.rotation;
    }

    //仰角・俯角制限
    private void ClampBarrelAngle()
    {
        float x = transform.localEulerAngles.x;
        if (x > 180f) x -= 360f;          // 350° → -10° に変換

        // 仰角（上）は -maxElevation、俯角（下）は +maxDepression
        x = Mathf.Clamp(x, -maxElevation, maxDepression);

        transform.localEulerAngles = new Vector3(x, 0, 0);
    }

    // 目標の方向が、仰角・俯角の範囲に入っているか（砲塔のローカルで判定）
    // localAngle: 負=上向き(仰角)、正=下向き(俯角)
    public bool IsDirectionWithinLimits(Vector3 worldDirection, float margin, out float localAngle)
    {
        Vector3 local = transform.parent.InverseTransformDirection(worldDirection.normalized);
        localAngle = Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
        return localAngle >= -(maxElevation - margin) && localAngle <= (maxDepression - margin);
    }
}
