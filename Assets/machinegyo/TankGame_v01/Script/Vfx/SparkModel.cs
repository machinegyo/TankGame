using System;
using UnityEngine;

/// <summary>
/// 火花の見た目を決めるための、素材ごとの設定。
/// 値は「見た目の予算」に合わせた調整用の数値で、物理定数ではない。
/// </summary>
[Serializable]
public struct MaterialSparkProfile
{
    [Header("基準")]
    [Tooltip("この消費エネルギー(J)のとき、基準の見た目(本数・速度・色)になる")]
    public float referenceEnergy;

    [Header("本数")]
    [Tooltip("基準のエネルギーのときの本数")]
    public float baseCount;
    [Tooltip("エネルギー比に対する本数の増え方。1より小さくして、大きな衝撃で粒子が爆発しないようにする(0.5〜0.7ほど)")]
    public float countExponent;
    [Tooltip("本数の上限")]
    public int maxCount;

    [Header("速度")]
    [Tooltip("基準のエネルギーのときの初速(m/s)。エネルギー比の平方根で増減する")]
    public float baseSpeed;
    [Tooltip("初速の上限(m/s)")]
    public float maxSpeed;
    [Tooltip("衝突速度に対する、初速の上限の割合(破片は、衝突の速さを超えない)")]
    public float maxSpeedRatio;

    [Header("大きさ")]
    [Tooltip("粒の表示サイズ(m)。素材で決まり、エネルギーにはほぼ依存させない")]
    public float grainSize;
    [Tooltip("エネルギー比に対する、大きさの増え方(0に近いほど、エネルギーに依存しない)")]
    public float sizeExponent;

    [Header("広がり")]
    [Tooltip("破砕率(0〜1)。大きいほど、正面から当たったときに、広く散る")]
    [Range(0f, 1f)] public float brittleness;
    [Tooltip("広がり角の最小(度)。かすめたとき")]
    public float minAngle;
    [Tooltip("広がり角の最大(度)。垂直に当たって、完全に砕けるとき")]
    public float maxAngle;

    [Header("色と明るさ")]
    [Tooltip("エネルギー比が、この値のとき、色が冷たい色と熱い色の中間になる")]
    public float whiteHalfPoint;
    [Tooltip("光源の強さの倍率の上限")]
    public float maxLightMul;
    public Color coolColor;    // 小さな衝撃の色(橙)
    public Color hotColor;     // 大きな衝撃の色(白に近い黄)

    /// <summary>鉄の装甲用の、仮の既定値。見た目を見ながら調整する。</summary>
    public static MaterialSparkProfile Steel => new MaterialSparkProfile
    {
        referenceEnergy = 1000000f,
        baseCount = 24f,
        countExponent = 0.6f,
        maxCount = 120,
        baseSpeed = 10f,
        maxSpeed = 30f,
        maxSpeedRatio = 0.5f,
        grainSize = 0.06f,
        sizeExponent = 0.1f,
        brittleness = 0.6f,
        minAngle = 2f,
        maxAngle = 85f,
        whiteHalfPoint = 2f,
        maxLightMul = 3f,
        coolColor = new Color(1f, 0.45f, 0.1f, 1f),
        hotColor = new Color(1f, 0.95f, 0.8f, 1f)
    };
}

/// <summary>火花の計算の入力。</summary>
public struct SparkInput
{
    public float consumedEnergy;    // 装甲に奪われたエネルギー(J)
    public float impactSpeed;       // 衝突速度(m/s)
    public float alignment;         // 正面度(0=かすめた 〜 1=垂直)
    public Vector3 normal;          // 当たった面の外向きの法線
    public Vector3 outDirection;    // 跳ね返った(または抜けた)後の進行方向
    public bool penetrated;         // 貫通したか
}

/// <summary>火花の計算の結果。</summary>
public struct SparkParams
{
    public int count;       // 本数
    public float speed;     // 初速(m/s)
    public float size;      // 粒の大きさ(m)
    public float angle;     // 広がりの半角(度)
    public Vector3 axis;    // 広がりの中心の向き
    public float heat;      // 熱さ(0〜1)。色の補間に使う
    public float lightMul;  // 光源の強さの倍率
    public Color color;     // 粒の色
}

/// <summary>
/// 消費エネルギーを基本に、火花の本数・速度・大きさ・広がり・向き・色を決める、純粋な関数。
/// Unityのオブジェクトに依存しないので、数値だけを変えて、結果を確かめられる。
/// </summary>
public static class SparkModel
{
    private const float MinRatio = 0.02f;
    private const float MaxRatio = 50f;

    public static SparkParams Compute(in SparkInput input, in MaterialSparkProfile m)
    {
        // エネルギー比(基準に対する倍率)。極端な値で、見た目が壊れないように制限する
        float r = Mathf.Clamp(input.consumedEnergy / Mathf.Max(1f, m.referenceEnergy), MinRatio, MaxRatio);
        float a = Mathf.Clamp01(input.alignment);

        // 本数・初速・大きさ
        int count = Mathf.Clamp(Mathf.RoundToInt(m.baseCount * Mathf.Pow(r, m.countExponent)), 1, Mathf.Max(1, m.maxCount));
        float speed = m.baseSpeed * Mathf.Sqrt(r);
        if (input.impactSpeed > 0f) speed = Mathf.Min(speed, input.impactSpeed * m.maxSpeedRatio);
        speed = Mathf.Min(speed, m.maxSpeed);
        float size = m.grainSize * Mathf.Pow(r, m.sizeExponent);

        // 広がり: かすめるほど細く、垂直で砕けやすいほど広く
        float angle = Mathf.Lerp(m.minAngle, m.maxAngle, a * Mathf.Clamp01(m.brittleness));

        // 向き: 貫通は、手前(法線)側へ散る。跳弾は、かすめるほど反射方向へ流れ、垂直に近いほど法線方向へ散る
        Vector3 n = input.normal.sqrMagnitude > 1e-6f ? input.normal.normalized : Vector3.up;
        Vector3 axis = n;
        if (!input.penetrated && input.outDirection.sqrMagnitude > 1e-6f)
        {
            axis = Vector3.Slerp(input.outDirection.normalized, n, a);
        }

        // 色と明るさ
        float heat = r / (r + Mathf.Max(0.01f, m.whiteHalfPoint));
        float lightMul = Mathf.Clamp(Mathf.Sqrt(r), 0.5f, Mathf.Max(0.5f, m.maxLightMul));
        Color c = Color.Lerp(m.coolColor, m.hotColor, heat);
        float v = Mathf.Lerp(0.6f, 1f, heat);    // 小さな衝撃は、少し暗く
        c = new Color(c.r * v, c.g * v, c.b * v, 1f);

        return new SparkParams
        {
            count = count,
            speed = speed,
            size = size,
            angle = angle,
            axis = axis,
            heat = heat,
            lightMul = lightMul,
            color = c
        };
    }
}
