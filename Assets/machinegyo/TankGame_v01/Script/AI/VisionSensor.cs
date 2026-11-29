using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.UI.Image;

public class VisionSensor : MonoBehaviour
{
    [Header("センサーの設定")]
    public Transform eye;                   // 位置と向きの基準（車体や砲塔の子オブジェクト、空なら設置した階層自身のTransform が起点）
    public float horizontalFov = 120f;      // 水平視野角（全体の角度）
    public float verticalFov = 60f;         // 垂直視野角（全体の角度）
    public float maxDistance = 300f;        // 最大視認距離
    public float checkInterval = 0.2f;      // 判定の間隔（秒）

    [Header("サンプル点")]
    public int samplesPerAxis = 2;          // 各面の格子数（2なら1面4点、3なら1面9点）

    [Header("デバッグ")]
    public bool debugDraw = true;

    [Header("結果（確認用。外から書き換えない）")]
    public bool canSee;
    public float exposure;                  // 見えているサンプル点の割合（0〜1）

    public Transform Target => target;

    private Transform target;
    private VehicleIdentity myIdentity;
    private TargetMemory memory;               // いれば、標的の決定は TargetMemory に任せる(車長と砲手で標的が食い違わないように)
    private Collider[] targetColliders;
    private float nextCheckTime;
    private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
    private readonly List<Vector3> points = new List<Vector3>();
    void Awake()
    {
        myIdentity = GetComponentInParent<VehicleIdentity>();
        memory = GetComponentInParent<TargetMemory>();
    }

    // TargetMemory から、標的を設定する。null なら標的なし(見えない扱い)
    public void SetTarget(VehicleIdentity v)
    {
        if (v == null)
        {
            target = null;
            targetColliders = null;
            canSee = false;
            exposure = 0f;
            return;
        }
        target = v.transform;
        targetColliders = v.GetComponentsInChildren<Collider>();
        canSee = false;
        exposure = 0f;
        nextCheckTime = 0f;    // すぐ判定する
    }

    // 標的とは関係なく、指定の車両が今見えるかを調べる(標的の選び直し用。呼び出しは間引くこと)
    public bool TestVisible(VehicleIdentity v)
    {
        if (v == null) return false;
        Collider[] cols = v.GetComponentsInChildren<Collider>();
        return MeasureExposure(v.transform, cols, false) > 0f;
    }

    void Update()
    {
        if (Time.time < nextCheckTime) return;
        nextCheckTime = Time.time + checkInterval;
        Evaluate();
    }

    private void AcquireTarget()
    {
        target = null;
        if (myIdentity == null) return;

        float best = float.MaxValue;
        VehicleIdentity bestV = null;

        foreach (VehicleIdentity v in VehicleIdentity.All)
        {
            if (v == null || v == myIdentity) continue;
            if (VehicleIdentity.GetRelation(myIdentity.teamId, v.teamId) != Relation.Hostile) continue;

            float d = (v.transform.position - transform.position).sqrMagnitude;
            if (d < best) { best = d; bestV = v; }
        }

        if (bestV == null) return;
        target = bestV.transform;
        targetColliders = bestV.GetComponentsInChildren<Collider>();
    }

    private void Evaluate()
    {
        // TargetMemory がある場合、標的は TargetMemory が決める(ここでは探さない)
        if (target == null && memory == null) AcquireTarget();
        if (target == null)
        {
            canSee = false;
            exposure = 0f;
            return;
        }

        exposure = MeasureExposure(target, targetColliders, debugDraw);
        canSee = exposure > 0f;
    }

    // 指定の車両(ルートのTransformとコライダー)の、見えているサンプル点の割合(0〜1)
    private float MeasureExposure(Transform targetRoot, Collider[] cols, bool draw)
    {
        if (cols == null) return 0f;
        Transform origin = eye != null ? eye : transform;
        CollectSamplePoints(cols);

        int visible = 0;
        foreach (Vector3 p in points)
        {
            bool v = IsPointVisible(origin, p, targetRoot);
            if (v) visible++;
            if (draw) Debug.DrawLine(origin.position, p, v ? Color.green : Color.red, checkInterval);
        }
        return points.Count > 0 ? (float)visible / points.Count : 0f;
    }

    // 目標のコライダーの表面に、格子状のサンプル点を作る
    private void CollectSamplePoints(Collider[] cols)
    {
        points.Clear();
        int n = Mathf.Max(1, samplesPerAxis);

        foreach (Collider col in cols)
        {
            if (col == null || col.isTrigger) continue;
            Bounds b = col.bounds;

            for (int axis = 0; axis < 3; axis++)
                for (int side = 0; side < 2; side++)
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < n; j++)
                        {
                            Vector3 t = Vector3.zero;
                            t[axis] = side;
                            t[(axis + 1) % 3] = n <= 1 ? 0.5f : (float)i / (n - 1);
                            t[(axis + 2) % 3] = n <= 1 ? 0.5f : (float)j / (n - 1);

                            Vector3 p = b.min + Vector3.Scale(t, b.size);
                            points.Add(col.ClosestPoint(p));    // コライダーの表面に寄せる
                        }
        }
    }

    private bool IsPointVisible(Transform origin, Vector3 point, Transform targetRoot)
    {
        Vector3 toPoint = point - origin.position;
        float dist = toPoint.magnitude;
        if (dist > maxDistance || dist < 0.01f) return false;
        Vector3 dir = toPoint / dist;

        // 視野角の判定（originの向き基準なので、車体や砲の傾きにも追従する）
        Vector3 local = origin.InverseTransformDirection(dir);
        float h = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        float v = Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z)) * Mathf.Rad2Deg;
        if (Mathf.Abs(h) > horizontalFov * 0.5f) return false;
        if (Mathf.Abs(v) > verticalFov * 0.5f) return false;

        // 遮蔽の判定：自分以外で、一番手前に当たったものが目標なら見えている
        int count = Physics.RaycastNonAlloc(origin.position, dir, hitBuffer, dist + 0.05f, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        Transform nearestRoot = null;
        for (int k = 0; k < count; k++)
        {
            Transform root = hitBuffer[k].collider.transform.root;
            if (root == transform.root) continue;       // 自分自身は無視
            if (hitBuffer[k].distance < nearest)
            {
                nearest = hitBuffer[k].distance;
                nearestRoot = root;
            }
        }
        return nearestRoot == targetRoot.root;
    }

    // シーンビューで視野の水平範囲を表示（選択中のみ）
    //void OnDrawGizmosSelected()
    //{
    //    Transform o = eye != null ? eye : transform;
    //    float half = horizontalFov * 0.5f;
    //    Gizmos.color = Color.yellow;
    //    Gizmos.DrawRay(o.position, Quaternion.AngleAxis(-half, o.up) * o.forward * maxDistance);
    //    Gizmos.DrawRay(o.position, Quaternion.AngleAxis(half, o.up) * o.forward * maxDistance);
    //}

    // シーンビューで視野の立体範囲を表示（選択中のみ）
    void OnDrawGizmosSelected()
    {
        Transform o = eye != null ? eye : transform;

#if UNITY_EDITOR
        // ① 視野角から、先端（maxDistance）における四隅のローカル座標を計算
        float hRad = horizontalFov * 0.5f * Mathf.Deg2Rad;
        float vRad = verticalFov * 0.5f * Mathf.Deg2Rad;

        float farH = Mathf.Tan(hRad) * maxDistance;
        float farV = Mathf.Tan(vRad) * maxDistance;

        // 目（起点）の位置
        Vector3 origin = o.position;

        // 四隅のローカルベクトルをワールド座標に変換
        Vector3 topRight = o.TransformPoint(new Vector3(farH, farV, maxDistance));
        Vector3 topLeft = o.TransformPoint(new Vector3(-farH, farV, maxDistance));
        Vector3 bottomRight = o.TransformPoint(new Vector3(farH, -farV, maxDistance));
        Vector3 bottomLeft = o.TransformPoint(new Vector3(-farH, -farV, maxDistance));

        // ② 半透明の「面」を塗る（上下左右と奥の5面）
        UnityEditor.Handles.color = new Color(1f, 0.92f, 0.016f, 0.3f); // 色と透明度

        // 左面
        UnityEditor.Handles.DrawAAConvexPolygon(origin, topLeft, bottomLeft);
        // 右面
        UnityEditor.Handles.DrawAAConvexPolygon(origin, bottomRight, topRight);
        // 上面
        UnityEditor.Handles.DrawAAConvexPolygon(origin, topRight, topLeft);
        // 下面
        UnityEditor.Handles.DrawAAConvexPolygon(origin, bottomLeft, bottomRight);
        // 奥の面（底面）
        UnityEditor.Handles.DrawAAConvexPolygon(topLeft, topRight, bottomRight, bottomLeft);

        // ③ クッキリした「枠線」を描く
        UnityEditor.Handles.color = new Color(1f, 0.92f, 0.016f, 0.5f); // 枠線は濃いめ

        // 起点から四隅への直線
        UnityEditor.Handles.DrawLine(origin, topRight);
        UnityEditor.Handles.DrawLine(origin, topLeft);
        UnityEditor.Handles.DrawLine(origin, bottomRight);
        UnityEditor.Handles.DrawLine(origin, bottomLeft);

        // 先端の四角い枠線
        UnityEditor.Handles.DrawLine(topRight, topLeft);
        UnityEditor.Handles.DrawLine(topLeft, bottomLeft);
        UnityEditor.Handles.DrawLine(bottomLeft, bottomRight);
        UnityEditor.Handles.DrawLine(bottomRight, topRight);
#endif
    }

    // 目標の全コライダーを囲む箱の中心（底面ではなく車体の中心あたり）
    public bool TryGetTargetCenter(out Vector3 center)
    {
        center = Vector3.zero;
        if (target == null || targetColliders == null) return false;

        bool init = false;
        Bounds b = default;
        foreach (Collider c in targetColliders)
        {
            if (c == null || c.isTrigger) continue;
            if (!init) { b = c.bounds; init = true; }
            else b.Encapsulate(c.bounds);
        }
        if (!init) return false;

        center = b.center;
        return true;
    }

}
