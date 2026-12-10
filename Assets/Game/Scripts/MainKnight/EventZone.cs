using System;
using UnityEngine;
using UnityEngine.Events;

// Невидимая область-активатор: игрок зашёл -- что-то происходит.
//  - сейчас умеет показывать временный текст на экране (message на duration секунд, рисует UI ScreenCaption);
//  - "Другие действия" -- onEnter / onExit (UnityEvent): в инспекторе можно повесить что угодно -- включить объект,
//    проиграть звук, открыть дверь, заспавнить врагов (SkeletonSpawnZone) и т.д.;
//  - once -- сработать только в первый раз; иначе -- не чаще раза в cooldown секунд;
//  - реагирует только на игрока (KnightMovement), враги и предметы не считаются;
//  - в игре не видна; в редакторе -- полупрозрачный жёлтый ящик с текстом сообщения над ним.
//  - размер -- масштабом объекта; ноль -- посередине низа (ставь на землю).
// Префаб: Assets/Game/Prefabs/Level/EventZone; в сцену -- GameObject > BeerAndDragon > Event Zone.
[RequireComponent(typeof(BoxCollider))]
public class EventZone : MonoBehaviour
{
    [Header("Текст на экране")]
    [TextArea(2, 5)] public string message = "Текст";
    public float duration = 3f;
    public Color textColor = new Color(1f, 0.93f, 0.8f);

    [Header("Когда срабатывает")]
    public bool once = true;
    public float cooldown = 2f;               // если не once: пауза между срабатываниями

    [Header("Другие действия")]
    public UnityEvent onEnter = new UnityEvent();
    public UnityEvent onExit = new UnityEvent();

    [Header("Редактор")]
    public Color editorColor = new Color(1f, 0.85f, 0.2f, 0.18f);

    // Показать текст (подписан UI ScreenCaption): текст, секунд, цвет
    public static event Action<string, float, Color> TextRequested;

    public bool Fired { get; private set; }
    private float nextAllowed = float.MinValue;

    public static bool IsPlayer(Collider c) => c != null && c.GetComponentInParent<KnightMovement>() != null;

    void Reset()
    {
        gameObject.layer = InvisibleWall.Layer;   // Ignore Raycast: лучи и пули сквозь
        BoxCollider box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = Vector3.one;
        box.center = new Vector3(0f, 0.5f, 0f);
    }

    void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other)) Enter();
    }

    void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other)) onExit?.Invoke();
    }

    // Игрок вошёл (у игрока несколько коллайдеров -- повторы отсекают once / cooldown). true -- сработало
    public bool Enter()
    {
        if (once && Fired) return false;
        if (Time.time < nextAllowed) return false;
        Fired = true;
        nextAllowed = Time.time + cooldown;
        if (!string.IsNullOrWhiteSpace(message)) TextRequested?.Invoke(message, duration, textColor);
        onEnter?.Invoke();
        return true;
    }

    void OnDrawGizmos()
    {
        if (DebugGizmos.Hidden) return;   // в окне Game во время игры не рисуем
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = editorColor;
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = new Color(editorColor.r, editorColor.g, editorColor.b, 0.9f);
        Gizmos.DrawWireCube(box.center, box.size);
#if UNITY_EDITOR
        Vector3 top = transform.TransformPoint(box.center + Vector3.up * box.size.y * 0.5f);
        UnityEditor.Handles.Label(top + Vector3.up * 0.3f, string.IsNullOrWhiteSpace(message) ? name : "\"" + message + "\"");
#endif
    }
}
