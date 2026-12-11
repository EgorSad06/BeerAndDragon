// Ход кат-сцены по нажатиям (без Unity-объектов -- проверяется тестами): какой слайд, сколько букв видно,
// когда показать подсказку, что делает пробел. Время передаётся снаружи (CutscenePlayer -- Time.unscaledTime).
//  - пробел, пока текст печатается -- дописать сразу;
//  - пробел, когда текст дописан -- следующий слайд (на последнем -- конец);
//  - нажатия в первые MinShow секунд слайда не считаются (двойное нажатие не пролистывает слайд не глядя).
public class CutsceneFlow
{
    public enum Step { None, CompletedText, NextSlide, Ended }

    public const float MinShow = 0.3f;
    public const float HintFade = 0.4f;

    private readonly Cutscene scene;
    private float forcedAt = -1f;

    public int Index { get; private set; }
    public float SlideStart { get; private set; }
    public float EndAt { get; private set; } = -1f;
    public bool Ending => EndAt >= 0f;

    public CutsceneFlow(Cutscene scene, float now)
    {
        this.scene = scene;
        SlideStart = now;
    }

    public Cutscene.Slide Slide => scene.slides[Index];
    public bool IsLast => Index >= scene.slides.Count - 1;
    private string Text => Slide.text ?? "";

    public int VisibleChars(float now) => forcedAt >= 0f ? Text.Length : scene.VisibleChars(Text, now - SlideStart);

    public bool TextDone(float now) => VisibleChars(now) >= Text.Length;

    // Когда текст оказался дописан (сам или по пробелу)
    public float TextDoneAt
    {
        get
        {
            float natural = SlideStart + scene.TypingTime(Text);
            return forcedAt >= 0f && forcedAt < natural ? forcedAt : natural;
        }
    }

    // Подсказка «пробел -- дальше»: через hintDelay после того, как текст дописан, плавно за HintFade
    public float HintAlpha(float now)
    {
        if (Ending || !TextDone(now)) return 0f;
        float t = now - TextDoneAt - scene.hintDelay;
        return t <= 0f ? 0f : (t >= HintFade ? 1f : t / HintFade);
    }

    public Step Advance(float now)
    {
        if (Ending || now - SlideStart < MinShow) return Step.None;
        if (!TextDone(now))
        {
            forcedAt = now;
            return Step.CompletedText;
        }
        if (IsLast)
        {
            EndAt = now;
            return Step.Ended;
        }
        Index++;
        SlideStart = now;
        forcedAt = -1f;
        return Step.NextSlide;
    }

    // Затемнение в конце: 0 -- нет, 1 -- чёрный экран (сцена закончена)
    public float EndBlack(float now)
    {
        if (!Ending) return 0f;
        if (scene.endFade <= 0f) return 1f;
        float k = (now - EndAt) / scene.endFade;
        return k >= 1f ? 1f : k;
    }

    public bool Finished(float now) => Ending && EndBlack(now) >= 1f;
}
