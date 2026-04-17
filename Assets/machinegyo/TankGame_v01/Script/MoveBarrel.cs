using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MoveBarrel : MonoBehaviour
{
    // 共通
    private bool isPlayer; // プレイヤーオブジェクトかどうかのフラグ
    public float speed = 100.0f;
    Vector3 lastKnownPosition = Vector3.zero;
    Quaternion lookAtRotation;

    // プレイヤー用
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    // NPC用
    private Vector3 targetPosition = Vector3.zero;

    void Start()
    {
        isPlayer = transform.root.CompareTag("Player"); // 一番親のタグでプレイヤーオブジェクトかどうかを判定

        // NPCのターゲットとなるオブジェクトを取得し設定
        SetTargetPosition(new Vector3(100.0f, 100000.0f, 100.0f));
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
        Vector3 lookAtPos = TpsCamera.tpsCamera.GetLookAtPos(sphereCastRadius, maxDistance);
        lookAtRotation = Quaternion.LookRotation(lookAtPos - transform.position, Vector3.up);

        if (transform.rotation != lookAtRotation)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, lookAtRotation, speed * Time.deltaTime);

            // X軸のみ回転
            transform.localEulerAngles = new Vector3(transform.localEulerAngles.x, 0, 0);
        }
    }

    protected virtual void HandleEnemyBarrelMovement()
    {
        if (targetPosition != null)
        {
            lastKnownPosition = targetPosition;
            lookAtRotation = Quaternion.LookRotation(lastKnownPosition - transform.position, Vector3.up);
            
            if (transform.rotation != lookAtRotation)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, lookAtRotation, speed * Time.deltaTime);

                // X軸のみ回転
                transform.localEulerAngles = new Vector3(transform.localEulerAngles.x, 0, 0);
            }
        }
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
}
