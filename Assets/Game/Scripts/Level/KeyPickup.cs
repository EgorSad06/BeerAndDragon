using UnityEngine;

// Ключ на земле: крутится и покачивается, светится; игрок вошёл в триггер -- ключ подобран (QuestKeys),
// сообщение в HUD, ключ пропадает. Им открывается ExitDoor с тем же keyId.
// Префаб и место на уровне «Лес» -- Tools > BeerAndDragon > Key, Exit Door & Level 2.
[RequireComponent(typeof(SphereCollider))]
public class KeyPickup : MonoBehaviour
{
    public string keyId = "lvl1_exit";
    public string message = "Подобран ключ от выхода";
    public Transform visual;
    public AudioClip pickupSound;
    public float spinSpeed = 90f;
    public float bobHeight = 0.12f;

    private Vector3 visualBase;

    void Awake()
    {
        GetComponent<SphereCollider>().isTrigger = true;
        if (visual != null) visualBase = visual.localPosition;
        if (QuestKeys.Has(keyId)) gameObject.SetActive(false);    // уже подобран
    }

    void Update()
    {
        if (visual == null) return;
        visual.localRotation = Quaternion.Euler(0f, Time.time * spinSpeed, 0f);
        visual.localPosition = visualBase + Vector3.up * Mathf.Sin(Time.time * 2.2f) * bobHeight;
    }

    void OnTriggerEnter(Collider other)
    {
        PlayerHealth p = other.GetComponentInParent<PlayerHealth>();
        if (p == null || p.IsDead) return;
        Collect();
    }

    public void Collect()
    {
        if (!gameObject.activeSelf) return;
        QuestKeys.Add(keyId);
        HudMessages.Post(message);
        if (pickupSound != null) AudioSource.PlayClipAtPoint(pickupSound, transform.position);
        gameObject.SetActive(false);
    }
}
