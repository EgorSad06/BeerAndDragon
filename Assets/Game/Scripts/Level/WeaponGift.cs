using UnityEngine;

// Выдать игроку новое огнестрельное оружие посреди уровня (АК-47 от Астольфо): копия префаба ложится в держатель
// оружия (WeaponSwitcher) под именем item.weaponObjectName, предмет -- в инвентарь, дальше оно выбирается как
// остальные (цифры, колесо мыши). Ссылки на камеру, тело игрока, звук, вспышку и дырки от пуль -- как у уже
// имеющегося огнестрела (дробовика): префаб создаётся в выключенном родителе, чтобы Weapon.Awake увидел их сразу.
public static class WeaponGift
{
    public static Weapon Give(Inventory inv, GameObject prefab, ItemDefinition item, bool equip, bool silent = false)
    {
        if (inv == null || prefab == null || item == null || string.IsNullOrEmpty(item.weaponObjectName)) return null;
        WeaponSwitcher sw = inv.weaponSwitcher != null ? inv.weaponSwitcher : inv.GetComponentInChildren<WeaponSwitcher>(true);
        if (sw == null) sw = Object.FindFirstObjectByType<WeaponSwitcher>(FindObjectsInactive.Include);
        if (sw == null) return null;

        Transform have = sw.transform.Find(item.weaponObjectName);
        Weapon w = have != null ? have.GetComponent<Weapon>() : null;
        if (have == null)
        {
            Weapon donor = null;
            foreach (Weapon d in sw.GetComponentsInChildren<Weapon>(true)) { donor = d; break; }
            var hold = new GameObject("WeaponGift_Hold");
            hold.SetActive(false);
            hold.transform.SetParent(sw.transform, false);
            GameObject go = Object.Instantiate(prefab, hold.transform, false);
            go.name = item.weaponObjectName;
            w = go.GetComponent<Weapon>();
            if (w != null && donor != null)
            {
                w.aimOrigin = donor.aimOrigin;
                w.owner = donor.owner;
                w.cameraLook = donor.cameraLook;
                w.playerBody = donor.playerBody;
                w.audioSource = donor.audioSource;
                if (w.muzzleFlashPrefab == null) w.muzzleFlashPrefab = donor.muzzleFlashPrefab;
                if (w.bulletHolePrefab == null)
                {
                    w.bulletHolePrefab = donor.bulletHolePrefab;
                    w.flipDecalNormal = donor.flipDecalNormal;
                }
            }
            go.SetActive(false);
            sw.Register(go.transform);
            Object.Destroy(hold);
        }
        if (inv.CountOf(item) == 0) inv.Add(item, 1, silent);
        if (equip)
            for (int i = 0; i < inv.HotbarSize; i++)
                if (inv.Slots[i].item == item) { inv.SelectHotbar(i); break; }
        return w;
    }
}
