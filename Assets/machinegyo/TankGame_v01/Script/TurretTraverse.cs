using UnityEngine;

// 左右に旋回する機構。誰が操作しているかは知らず、指示されたとおりに動く
public class TurretTraverse : MonoBehaviour
{
    public float speed = 100.0f;

    // 照準点を調べるときの設定(操作側が読む。Inspectorの設定値を保つため、ここに置いている)
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    private bool hasAim = false;
    private Vector3 aimPosition;

    void FixedUpdate()
    {
        if (!hasAim) return;    // 狙う先がなければ、今の向きのまま
        RotateToward(aimPosition);
    }

    // この座標へ向け続ける
    public void SetAimPosition(Vector3 pos)
    {
        aimPosition = pos;
        hasAim = true;
    }

    public void ClearAim()
    {
        hasAim = false;
    }

    // 手動で回す。FixedUpdate から毎回呼ぶ
    public void RotateManually(float input)
    {
        ClearAim();
        float y = transform.localEulerAngles.y;
        if (y > 180f) y -= 360f;
        transform.localEulerAngles = new Vector3(0f, y + input * Time.deltaTime * speed * 0.01f, 0f);
    }

    private void RotateToward(Vector3 position)
    {
        // ワールド座標でターゲットへの方向を計算
        Vector3 worldDirection = (position - transform.position).normalized;

        // 親オブジェクトのローカル空間に変換
        Vector3 localDirection = transform.parent.InverseTransformDirection(worldDirection);

        // Y軸の角度のみ使用（左右角度）
        float targetAngle = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;

        float currentY = transform.localEulerAngles.y;
        if (currentY > 180f) currentY -= 360f;

        float newY = Mathf.MoveTowardsAngle(currentY, targetAngle, speed * Time.deltaTime);
        transform.localEulerAngles = new Vector3(0f, newY, 0f);
    }
}
