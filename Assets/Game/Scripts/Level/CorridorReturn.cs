using System.Collections;
using UnityEngine;

// Коридор перед вторым уровнем, когда задание второго уровня выполнено (QuestKeys: doneKey, или флаг doneFlag --
// Свинтус повержен, музыка починена; на Lvl2 сюда везёт поезд от кассы, TicketBooth):
//  - невидимой стены перед дверью больше нет, кот отходит в сторону;
//  - разговор с котом -- thanks («Спасибо, всё работает, проходи»); игрок подошёл к коту -- кот благодарит сам (один раз);
//  - дверь в конце (ExitDoor с тем же ключом) открывается и ведёт на следующий уровень.
// Пока задание не выполнено -- ничего не делает. Ставит Tools > BeerAndDragon > Level 2 Corridor (Cat).
public class CorridorReturn : MonoBehaviour
{
    public const string DefaultDoneKey = "lvl2_music";

    public string doneKey = DefaultDoneKey;
    [Tooltip("Флаг сюжета «музыка починена» (победа над Свинтусом): стоит -- задание выполнено, даже если ключа нет (загрузка)")]
    public string doneFlag = "lvl2_music_fixed";
    public DialogueNpc cat;
    public GameObject wall;
    public Dialogue thanks;
    public Vector3 catAside = new Vector3(1.1f, 0f, 10.6f);    // куда отходит кот (локально в коридоре)
    public float stepTime = 1.2f;
    public bool autoThanks = true;

    public bool Returned { get; private set; }
    private bool thanked;

    void Start()
    {
        if (!QuestKeys.Has(doneKey) && GameFlags.Has(doneFlag)) QuestKeys.Add(doneKey);    // дверь (ExitDoor) -- по тому же ключу
        if (!QuestKeys.Has(doneKey)) return;
        Returned = true;
        if (wall != null) wall.SetActive(false);
        if (cat != null)
        {
            if (thanks != null) cat.dialogue = thanks;
            StartCoroutine(StepAside(cat.transform));
        }
    }

    private IEnumerator StepAside(Transform t)
    {
        Vector3 from = t.localPosition;
        for (float k = 0f; k < 1f; k += Time.deltaTime / Mathf.Max(0.01f, stepTime))
        {
            t.localPosition = Vector3.Lerp(from, catAside, Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        t.localPosition = catAside;
    }

    void Update()
    {
        if (!Returned || thanked || !autoThanks || cat == null || DialogueBox.IsOpen || SceneTransition.Busy) return;
        if (!cat.CanTalkNow()) return;
        thanked = true;
        cat.Talk();
    }
}
