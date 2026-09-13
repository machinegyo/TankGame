using UnityEngine;

[CreateAssetMenu(fileName = "BulletData", menuName = "TankGame/BulletData")]
public class BulletData : ScriptableObject
{
    public string bulletName;
    public GameObject bulletPrefab;
    public float speed = 619.0f;
    public float mass = 6.8f;      // kg
    public float caliber = 0.075f; // m
    public float damage = 40.0f;
}
