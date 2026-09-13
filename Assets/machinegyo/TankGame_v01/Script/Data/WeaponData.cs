using UnityEngine;

[CreateAssetMenu(fileName = "WeaponData", menuName = "TankGame/WeaponData")]
public class WeaponData : ScriptableObject
{
    [Header("武装")]
    public string weaponName;
    public float reloadTime = 12.0f;
    public BulletData[] compatibleBullets;  // 将来「1つの砲で複数弾種」に対応
    public int defaultBulletIndex = 0;
    public GameObject muzzleFlashPrefab;
}
