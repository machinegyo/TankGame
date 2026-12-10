using UnityEngine;

// 砲塔と砲身で共通の、1軸だけ回るジョイントの設定
public static class HingeDrive
{
    // 静止と回転の切り替え(度/秒)。幅を持たせて、境目で行き来しないようにする
    private const float BreakawaySpeed = 0.2f;
    private const float StickSpeed = 0.05f;

    public static T GetOrAdd<T>(GameObject target) where T : Component
    {
        T found = target.GetComponent<T>();
        return found != null ? found : target.AddComponent<T>();
    }

    // localAxis の回りだけ回れるようにする。移動と、ほかの軸の回転は固定。回転の中心は、部品の原点
    public static ConfigurableJoint Connect(Rigidbody body, Rigidbody mount, Vector3 localAxis, Vector3 secondaryAxis)
    {
        ConfigurableJoint joint = GetOrAdd<ConfigurableJoint>(body.gameObject);
        // 部品の Rigidbody に、動きを止める設定が残っていたら解除する
        body.isKinematic = false;
        body.constraints = RigidbodyConstraints.None;
        body.angularDamping = 0f;    // 抵抗はジョイントだけで作る(二重にしない)

        joint.connectedBody = mount;
        joint.anchor = Vector3.zero;
        joint.autoConfigureConnectedAnchor = true;
        joint.axis = localAxis;
        joint.secondaryAxis = secondaryAxis;

        joint.xMotion = ConfigurableJointMotion.Locked;
        joint.yMotion = ConfigurableJointMotion.Locked;
        joint.zMotion = ConfigurableJointMotion.Locked;
        joint.angularXMotion = ConfigurableJointMotion.Free;
        joint.angularYMotion = ConfigurableJointMotion.Locked;
        joint.angularZMotion = ConfigurableJointMotion.Locked;

        // 強い外力でジョイントがずれたら、引き戻す
        joint.projectionMode = JointProjectionMode.PositionAndRotation;
        joint.projectionDistance = 0.01f;
        joint.projectionAngle = 1f;
        joint.enableCollision = false;
        joint.rotationDriveMode = RotationDriveMode.XYAndZ;

        body.solverIterations = mount.solverIterations = 20;
        body.solverVelocityIterations = mount.solverVelocityIterations = 10;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        foreach (MeshCollider mesh in body.GetComponentsInChildren<MeshCollider>())
        {
            if (!mesh.convex) Debug.LogError($"{mesh.name}: MeshCollider を Convex にしてください", mesh);
        }
        return joint;
    }

    // 駆動: speed(度/秒)を保とうとする。出せるトルクは torque まで。それを超える外力には、押し負ける
    public static void Drive(ConfigurableJoint joint, float speed, float torque)
    {
        // 符号は実機のログで確認(正の値で、軸の正の向きに回る)
        Set(joint, speed, torque, 0.02f);
    }

    // 受動的な抵抗: 静止摩擦、または 動摩擦 + 粘性。moving は部品ごとの状態、speed は今の相対速度(度/秒)
    public static void Resist(ConfigurableJoint joint, MountDriveData data, float speed, ref bool moving)
    {
        float abs = Mathf.Abs(speed);
        if (moving && abs < StickSpeed) moving = false;
        else if (!moving && abs > BreakawaySpeed) moving = true;

        float torque = moving ? data.kineticFriction + data.viscous * abs * Mathf.Deg2Rad
                              : data.staticFriction;
        Set(joint, 0f, torque, 0.0005f);    // 上限未満の外力では、約0.03度/秒以下しか動かない
    }

    // slip(rad/s)だけ速度がずれたら、上限のトルクを出す。戻りバネは使わない
    private static void Set(ConfigurableJoint joint, float speed, float torque, float slip)
    {
        JointDrive drive = joint.angularXDrive;
        drive.positionSpring = 0f;
        drive.positionDamper = torque / slip;
        drive.maximumForce = torque;
        joint.angularXDrive = drive;
        joint.targetAngularVelocity = new Vector3(speed * Mathf.Deg2Rad, 0f, 0f);
    }
}
