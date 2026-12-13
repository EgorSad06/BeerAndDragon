using System.Collections;
using UnityEngine;

// Сцена «Крыша башни» (Lvl3_Tower) -- арена финального босса. Сюда попадаешь через ворота башни на мосту
// (BridgeRun.EnterTower, после артобстрела): поднялся по лестнице -- вышел из башенки на краю огромной плоской крыши.
// Инвентарь и патроны -- как были на мосту (SceneCarry); АК -- в руки всегда (бой с Вендиго -- только с ним).
// Упал за парапет (не должен -- невидимая стена) или умер -- снова у башенки.
// Сам босс -- bossSpawn (центр круга), бой -- WendigoFight.
public class TowerRoof : MonoBehaviour
{
    public const string SceneName = "Lvl3_Tower";
    public const string BossDownFlag = "lvl3_boss_down";       // финальный босс побеждён (ставит бой с боссом)

    public Vector3 start;                        // у двери башенки с лестницей
    public float startYaw;
    public Transform bossSpawn;                  // центр ритуального круга -- здесь появится босс
    public float radius = 40f;                   // крыша -- круг такого радиуса
    public float killY = -30f;
    public string arriveText = "Крыша башни Вендиго";

    public GameObject akPrefab;                  // АК в руки
    public ItemDefinition akItem;

    private bool placed;

    void Update()
    {
        PlayerHealth p = PlayerReach.Player;
        if (p == null) return;
        if (!placed)
        {
            placed = true;
            StartCoroutine(Arrive(p));
        }
        if (p.transform.root.position.y < killY && !p.IsDead && !ScreenFade.Busy)
            ScreenFade.Run(() => CastleRun.Move(start, startYaw));
    }

    private IEnumerator Arrive(PlayerHealth p)
    {
        CastleRun.Move(start, startYaw);
        Inventory inv = p.transform.root.GetComponentInChildren<Inventory>();
        yield return null;
        SceneCarry.Restore(inv, SceneName);
        if (inv != null && akPrefab != null && akItem != null)
            WeaponGift.Give(inv, akPrefab, akItem, true, true);           // после инвентаря с моста -- чтобы остался в руках
        yield return new WaitForSeconds(0.6f);
        if (!string.IsNullOrEmpty(arriveText)) ScreenCaption.Show(arriveText, 3.5f, new Color(1f, 0.82f, 0.62f));
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, radius);
        Gizmos.DrawWireCube(start + Vector3.up, new Vector3(1f, 2f, 1f));
    }
}
