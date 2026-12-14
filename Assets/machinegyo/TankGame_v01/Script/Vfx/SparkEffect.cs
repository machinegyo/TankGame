using UnityEngine;

/// <summary>
/// 火花のプレハブの、ルートに付ける。SparkModel の結果を受け取って、火花の粒を1回分だけ発生させる。
/// 粒ごとに、速度・大きさ・色を指定して発生させるので、プールで再利用しても、モジュールの設定が書き換わらない。
/// </summary>
public class SparkEffect : MonoBehaviour
{
    [Tooltip("火花の粒を出すParticleSystem。空なら、子から最初のものを使う")]
    [SerializeField] private ParticleSystem sparks;

    [Header("光源(任意)")]
    [SerializeField] private Light flashLight;
    [SerializeField, Min(0.01f)] private float lightDuration = 0.08f;

    [Header("粒のばらつき")]
    [SerializeField] private Vector2 speedJitter = new Vector2(0.6f, 1.2f);
    [SerializeField] private Vector2 sizeJitter = new Vector2(0.6f, 1.3f);

    private float baseLightIntensity;
    private float lightPeak;
    private float lightTimer;

    private void Awake()
    {
        if (sparks == null) sparks = GetComponentInChildren<ParticleSystem>(true);
        if (flashLight != null) baseLightIntensity = flashLight.intensity;
    }

    private void OnEnable()
    {
        lightTimer = 0f;
        if (flashLight != null) flashLight.enabled = false;
    }

    /// <summary>計算結果を反映して、火花を発生させる。VfxHub.Play の直後に呼ぶ。</summary>
    public void Apply(in SparkParams p)
    {
        // 大きさは、モデルが決める(VfxHub が設定した倍率は、戻す)
        transform.localScale = Vector3.one;

        if (sparks != null)
        {
            var main = sparks.main;
            bool world = main.simulationSpace == ParticleSystemSimulationSpace.World;
            Transform st = sparks.transform;

            var ep = new ParticleSystem.EmitParams();
            ep.position = world ? st.position : Vector3.zero;
            ep.startColor = p.color;

            int n = Mathf.Max(1, p.count);
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = RandomInCone(p.axis, p.angle);
                Vector3 vel = dir * (p.speed * Random.Range(speedJitter.x, speedJitter.y));
                ep.velocity = world ? vel : st.InverseTransformDirection(vel);
                ep.startSize = p.size * Random.Range(sizeJitter.x, sizeJitter.y);
                sparks.Emit(ep, 1);
            }

            // 自動の発生は止める。出した粒は、寿命まで残る(プールに戻るのは、粒が消えてから)
            sparks.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        if (flashLight != null)
        {
            flashLight.color = p.color;
            lightPeak = baseLightIntensity * p.lightMul;
            flashLight.intensity = lightPeak;
            lightTimer = lightDuration;
            flashLight.enabled = true;
        }
    }

    private void Update()
    {
        if (flashLight == null || !flashLight.enabled) return;

        lightTimer -= Time.deltaTime;
        if (lightTimer <= 0f)
        {
            flashLight.enabled = false;
            return;
        }
        flashLight.intensity = lightPeak * (lightTimer / lightDuration);
    }

    // axis を中心にした、半角 halfAngleDeg の円錐の中で、立体角が均等になる向きを返す
    private static Vector3 RandomInCone(Vector3 axis, float halfAngleDeg)
    {
        axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.up;
        float cosMax = Mathf.Cos(Mathf.Clamp(halfAngleDeg, 0f, 179f) * Mathf.Deg2Rad);
        float cosT = Mathf.Lerp(1f, cosMax, Random.value);
        float sinT = Mathf.Sqrt(Mathf.Max(0f, 1f - cosT * cosT));
        float phi = Random.value * Mathf.PI * 2f;
        Vector3 local = new Vector3(sinT * Mathf.Cos(phi), sinT * Mathf.Sin(phi), cosT);
        return Quaternion.LookRotation(axis) * local;
    }
}
