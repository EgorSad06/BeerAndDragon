using System;
using System.Collections.Generic;
using UnityEngine;

// Кат-сцена из картинок с текстом и музыкой (играет CutscenePlayer, порядок -- CutsceneFlow). Ассет: Create > BeerAndDragon > Cutscene.
// Вступление игры -- Resources/UI/Intro/IntroCutscene (показывается при выборе пустого слота в меню).
//  - каждый слайд ждёт игрока: текст печатается по буквам (charsPerSecond, через textDelay после появления),
//    пробел во время печати -- дописать сразу, после -- следующий слайд; последний пробел -- конец сцены;
//  - через hintDelay секунд после того, как текст дописан, внизу по центру подсказка «нажми пробел»;
//  - fadeIn -- за сколько секунд слайд проявляется поверх предыдущего (0 -- резкая склейка);
//    flash -- белая вспышка на склейке, shake -- тряска картинки (для ударов);
//  - картинка за moveTime секунд наезжает (zoom) и сдвигается (pan), дальше стоит -- «живая» сцена;
//  - музыка: loop -- петля слайда (играет, пока он на экране), sting -- удар при его появлении;
//    endSting -- финальный аккорд после последнего пробела.
// Текст -- шрифтом игры (Pirata One, в нём только латиница), поэтому по-английски.
[CreateAssetMenu(menuName = "BeerAndDragon/Cutscene", fileName = "Cutscene")]
public class Cutscene : ScriptableObject
{
    [Serializable]
    public class Slide
    {
        public Texture2D image;
        [TextArea(2, 4)] public string text;
        public float fadeIn = 0.6f;
        public bool flash;
        public float shake;
        [Tooltip("Во сколько раз картинка увеличится")] public float zoom = 1.1f;
        [Tooltip("Куда смещается кадр (-1..1 по осям)")] public Vector2 pan = new Vector2(0.3f, 0f);
        [Tooltip("За сколько секунд картинка доедет (наезд и сдвиг)")] public float moveTime = 9f;
        public AudioClip loop;
        public AudioClip sting;
    }

    public List<Slide> slides = new List<Slide>();
    public AudioClip endSting;
    [Range(0f, 1f)] public float musicVolume = 0.9f;
    public float startFade = 1.2f;     // из черноты в первый слайд
    public float endFade = 2.5f;       // в черноту после последнего пробела
    public float textDelay = 0.35f;
    public float charsPerSecond = 28f;
    public float hintDelay = 3f;       // подсказка «пробел» -- через столько секунд после того, как текст дописан

    // Сколько букв текста видно через local секунд после появления слайда
    public int VisibleChars(string text, float local)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        if (charsPerSecond <= 0f) return text.Length;
        return Mathf.Clamp(Mathf.FloorToInt((local - textDelay) * charsPerSecond), 0, text.Length);
    }

    // Через сколько секунд после появления слайда текст дописан сам
    public float TypingTime(string text)
    {
        if (string.IsNullOrEmpty(text) || charsPerSecond <= 0f) return 0f;
        return textDelay + text.Length / charsPerSecond;
    }

    // Непрозрачность слайда поверх предыдущего (первый -- из черноты за startFade)
    public float SlideAlpha(int index, float local)
    {
        float fade = index == 0 ? startFade : slides[index].fadeIn;
        return fade <= 0f ? 1f : Mathf.Clamp01(local / fade);
    }
}
