using UnityEngine;
using UnityEngine.UI;

public class ReloadUI : MonoBehaviour
{
    public Image reloadImage;
    private Shooter shooter;

    void Start()
    {
        // PlayerÉ^ÉOÇÃêÌé‘Ç©ÇÁShooterÇéÊìæ
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
        {
            TankController tank = playerObject.GetComponent<TankController>();
            if (tank != null)
            {
                shooter = tank.GetShooter();
            }
        }
    }

    void Update()
    {
        if (shooter == null || reloadImage == null) return;

        if (shooter.IsReloading())
        {
            reloadImage.fillAmount = shooter.GetReloadProgress();
        }
        else
        {
            reloadImage.fillAmount = 1f;
        }
    }
}
