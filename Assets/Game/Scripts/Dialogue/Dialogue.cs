using System;
using System.Collections.Generic;
using UnityEngine;

// Диалог с НПС: реплики с id, у реплики -- текст, озвучка и либо варианты ответа, либо следующая реплика.
//  - первая реплика списка -- начало;
//  - есть варианты -- игрок выбирает, разговор идёт к реплике next выбранного варианта;
//  - нет вариантов -- после реплики идёт next (пусто -- разговор окончен);
//  - voice -- файл с голосом реплики; пока его нет, НПС «бормочет» заглушкой (DialogueBox);
//  - speaker у реплики -- кто её говорит, если не НПС (например «Ты» -- реплика игрока; НПС при ней не качается);
//  - loadScene -- после этой реплики (или после выбора этого варианта) разговор кончается и загружается эта сцена
//    (должна быть в Build Settings); cutscene -- видео перед загрузкой (пусто -- просто затемнение), SceneTransition;
//  - cameraShot / picture -- постановка (DialogueStage): камера улетает на точку DialogueCameraShot с этим id, на экране
//    фотокарточка; у следующей реплики без них камера возвращается, карточка пропадает;
//  - condition -- реплика, с которой НПС начинает разговор, если условие по флагам сюжета выполнено (GameFlags.Check:
//    «a,b,!c»); из реплик с условием берётся первая подходящая по списку, ни одна не подошла -- первая без условия.
//    Посреди разговора (по next / ответам) условие не мешает -- реплика просто идёт;
//  - setFlag -- флаги сюжета (через запятую), которые ставятся, как только реплика показана (GameFlags.Set).
// Создать: Assets > Create > BeerAndDragon > Dialogue. Голоса подставляет Tools > BeerAndDragon > Build Dialogue NPC
// из папки Sounds/Dialogue/<имя диалога>/<id реплики>.wav (или .ogg/.mp3).
[CreateAssetMenu(menuName = "BeerAndDragon/Dialogue", fileName = "Dialogue")]
public class Dialogue : ScriptableObject
{
    public string speaker = "???";
    public List<Line> lines = new List<Line>();

    [Serializable]
    public class Line
    {
        public string id;
        [Tooltip("Кто говорит, если не НПС (например «Ты»); пусто -- НПС (speaker диалога)")]
        public string speaker;
        [TextArea(2, 5)] public string text;
        public AudioClip voice;
        public List<Choice> choices = new List<Choice>();
        [Tooltip("Без вариантов: следующая реплика (пусто -- конец разговора)")]
        public string next;
        [Tooltip("После этой реплики -- загрузить сцену (имя из Build Settings), разговор на этом кончается")]
        public string loadScene;
        [Tooltip("Видео перед загрузкой сцены (пусто -- просто затемнение)")]
        public UnityEngine.Video.VideoClip cutscene;
        [Tooltip("Пока идёт реплика -- камера смотрит с точки DialogueCameraShot с этим id (пусто -- камера у игрока)")]
        public string cameraShot;
        [Tooltip("Пока идёт реплика -- на экране эта картинка (фотокарточка)")]
        public Texture2D picture;
        [Tooltip("Начать разговор с этой реплики, если флаги сюжета такие: «a,b,!c» (пусто -- обычная реплика)")]
        public string condition;
        [Tooltip("Реплика показана -- поставить эти флаги сюжета (через запятую)")]
        public string setFlag;
    }

    [Serializable]
    public class Choice
    {
        public string text;
        [Tooltip("Реплика после этого ответа (пусто -- конец разговора)")]
        public string next;
        [Tooltip("Выбрал этот ответ -- разговор кончается и загружается эта сцена (имя из Build Settings)")]
        public string loadScene;
        [Tooltip("Видео перед загрузкой сцены (пусто -- просто затемнение)")]
        public UnityEngine.Video.VideoClip cutscene;
    }

    public Line Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (Line l in lines)
            if (l.id == id) return l;
        return null;
    }

    // С какой реплики начать: первая с выполненным условием, иначе -- первая без условия
    public Line StartLine()
    {
        foreach (Line l in lines)
            if (!string.IsNullOrEmpty(l.condition) && GameFlags.Check(l.condition)) return l;
        foreach (Line l in lines)
            if (string.IsNullOrEmpty(l.condition)) return l;
        return null;
    }

    // Ссылки next, которых нет среди id реплик (для проверки в тестах и редакторе)
    public List<string> BrokenLinks()
    {
        var bad = new List<string>();
        foreach (Line l in lines)
        {
            if (!string.IsNullOrEmpty(l.next) && Find(l.next) == null) bad.Add(l.id + " -> " + l.next);
            foreach (Choice c in l.choices)
                if (!string.IsNullOrEmpty(c.next) && Find(c.next) == null) bad.Add(l.id + " [" + c.text + "] -> " + c.next);
        }
        return bad;
    }
}

// Ход разговора без интерфейса: какая реплика сейчас, выбор ответа, переход дальше
public class DialogueRunner
{
    public Dialogue Dialogue { get; }
    public Dialogue.Line Current { get; private set; }
    public bool Finished => Current == null;
    public bool HasChoices => Current != null && Current.choices.Count > 0;

    // Сменилась реплика (null -- разговор окончен)
    public event Action<Dialogue.Line> LineChanged;

    public DialogueRunner(Dialogue dialogue)
    {
        Dialogue = dialogue;
        Current = dialogue != null ? dialogue.StartLine() : null;
        if (Current != null) GameFlags.Set(Current.setFlag);
    }

    // Дальше по реплике без вариантов
    public void Advance()
    {
        if (Current == null || HasChoices) return;
        Go(Current.next);
    }

    // Выбор ответа; у ответа с loadScene разговор не продолжается -- сцену загружает окно (DialogueBox)
    public void Choose(int index)
    {
        if (!HasChoices || index < 0 || index >= Current.choices.Count) return;
        Dialogue.Choice c = Current.choices[index];
        Go(string.IsNullOrEmpty(c.loadScene) ? c.next : null);
    }

    public void Stop() => Go(null);

    private void Go(string id)
    {
        Current = Dialogue.Find(id);
        if (Current != null) GameFlags.Set(Current.setFlag);
        LineChanged?.Invoke(Current);
    }
}
