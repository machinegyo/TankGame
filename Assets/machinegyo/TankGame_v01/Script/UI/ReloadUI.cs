using UnityEngine;
using UnityEngine.UI;

public class ReloadUI : MonoBehaviour
{
    public Image reloadImage;
    private Shooter shooter;

    void Update()
    {
        if (reloadImage == null) return;

        // 今操作している車両のShooterを使う（乗り換えにも追従する）
        if (PlayerController.Current != null && PlayerController.Current.possessed != null)
        {
            shooter = PlayerController.Current.possessed.GetShooter();
        }
        if (shooter == null) return;

        reloadImage.fillAmount = shooter.IsReloading() ? shooter.GetReloadProgress() : 1f;
    }
}
