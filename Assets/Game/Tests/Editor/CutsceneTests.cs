using NUnit.Framework;
using UnityEngine;

// Кат-сцена: печать текста, проявление; слайды ждут пробела (CutsceneFlow) -- дописать текст, следующий слайд,
// подсказка через 3 с после того, как текст дописан, конец; вступление игры собрано целиком.
public class CutsceneTests
{
    private Cutscene scene;

    [SetUp]
    public void SetUp()
    {
        scene = ScriptableObject.CreateInstance<Cutscene>();
        scene.slides.Add(new Cutscene.Slide { fadeIn = 0.5f, text = "one" });       // печатается 0.5 + 3/10 = 0.8 с
        scene.slides.Add(new Cutscene.Slide { fadeIn = 0f, text = "two two" });     // 0.5 + 0.7 = 1.2 с
        scene.startFade = 1f;
        scene.endFade = 2f;
        scene.textDelay = 0.5f;
        scene.charsPerSecond = 10f;
        scene.hintDelay = 3f;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(scene);
    }

    [Test]
    public void Text_TypesOutAfterDelay()
    {
        Assert.AreEqual(0, scene.VisibleChars("one", 0.3f));
        Assert.AreEqual(2, scene.VisibleChars("one", 0.75f));
        Assert.AreEqual(3, scene.VisibleChars("one", 10f));
        Assert.AreEqual(0, scene.VisibleChars(null, 10f));
        Assert.AreEqual(0.8f, scene.TypingTime("one"), 1e-4f);
        scene.charsPerSecond = 0f;
        Assert.AreEqual(3, scene.VisibleChars("one", 0f), "без скорости -- сразу целиком");
    }

    [Test]
    public void SlideAlpha_FromBlackAndCuts()
    {
        Assert.AreEqual(0.5f, scene.SlideAlpha(0, 0.5f), 1e-4f, "первый -- из черноты за startFade");
        Assert.AreEqual(1f, scene.SlideAlpha(1, 0f), 1e-4f, "fadeIn 0 -- резкая склейка");
    }

    [Test]
    public void Slide_WaitsForSpace_NoMatterHowLong()
    {
        var flow = new CutsceneFlow(scene, 100f);
        Assert.AreEqual(0, flow.Index);
        Assert.IsTrue(flow.TextDone(100f + 60f));
        Assert.AreEqual(0, flow.Index, "без пробела слайд не меняется");
        Assert.IsFalse(flow.Ending);
    }

    [Test]
    public void Space_WhileTyping_CompletesText_ThenNextSlide()
    {
        var flow = new CutsceneFlow(scene, 0f);
        Assert.AreEqual(CutsceneFlow.Step.None, flow.Advance(0.1f), "нажатие сразу после появления не считается");
        Assert.AreEqual(CutsceneFlow.Step.CompletedText, flow.Advance(0.6f));
        Assert.AreEqual(3, flow.VisibleChars(0.6f), "текст дописан сразу");
        Assert.AreEqual(0, flow.Index);
        Assert.AreEqual(CutsceneFlow.Step.NextSlide, flow.Advance(0.7f));
        Assert.AreEqual(1, flow.Index);
        Assert.AreEqual(0.7f, flow.SlideStart, 1e-4f);
        Assert.AreEqual(0, flow.VisibleChars(0.8f), "новый слайд печатается заново");
    }

    [Test]
    public void Hint_AppearsThreeSecondsAfterTextIsDone()
    {
        var flow = new CutsceneFlow(scene, 0f);
        Assert.AreEqual(0f, flow.HintAlpha(0.5f), "текст ещё печатается");
        Assert.AreEqual(0f, flow.HintAlpha(0.8f + 2.9f), "дописан, но 3 с ещё не прошло");
        Assert.Greater(flow.HintAlpha(0.8f + 3.1f), 0f);
        Assert.AreEqual(1f, flow.HintAlpha(0.8f + 3f + CutsceneFlow.HintFade), 1e-4f);

        var forced = new CutsceneFlow(scene, 0f);
        forced.Advance(0.4f);   // дописали пробелом в 0.4 -- отсчёт от нажатия
        Assert.AreEqual(0f, forced.HintAlpha(3.3f));
        Assert.Greater(forced.HintAlpha(3.5f), 0f);
    }

    [Test]
    public void LastSpace_EndsWithFadeToBlack()
    {
        var flow = new CutsceneFlow(scene, 0f);
        flow.Advance(1f);                    // текст 1 уже дописан -> слайд 2
        Assert.AreEqual(CutsceneFlow.Step.Ended, flow.Advance(3f), "на последнем слайде текст дописан -- конец");
        Assert.IsTrue(flow.Ending);
        Assert.AreEqual(0f, flow.HintAlpha(10f), "в конце подсказки нет");
        Assert.AreEqual(CutsceneFlow.Step.None, flow.Advance(3.5f));
        Assert.AreEqual(0.5f, flow.EndBlack(4f), 1e-4f);
        Assert.IsFalse(flow.Finished(4.9f));
        Assert.IsTrue(flow.Finished(5f));
    }

    [Test]
    public void Intro_HasFiveEnglishSlidesWithPicturesAndMusic()
    {
        Cutscene intro = Resources.Load<Cutscene>(MainMenu.IntroPath);
        Assert.IsNotNull(intro, "Resources/" + MainMenu.IntroPath);
        Assert.AreEqual(5, intro.slides.Count);
        Font font = Resources.Load<Font>(MainMenu.Folder + "PirataOne-Regular");
        Assert.IsNotNull(font);
        foreach (Cutscene.Slide s in intro.slides)
        {
            Assert.IsNotNull(s.image, "картинка");
            Assert.AreEqual(FilterMode.Point, s.image.filterMode, "пиксели без размытия");
            Assert.IsFalse(string.IsNullOrWhiteSpace(s.text));
            foreach (char c in s.text)
                Assert.IsTrue(c == ' ' || font.HasCharacter(c), "в шрифте игры нет символа '" + c + "': " + s.text);
            Assert.IsNotNull(s.loop, "музыкальная петля слайда");
        }
        StringAssert.StartsWith("Queen Teto", intro.slides[0].text);
        StringAssert.Contains("save her", intro.slides[4].text);
        Assert.IsNotNull(intro.endSting, "финальный аккорд");
        Assert.AreEqual(3f, intro.hintDelay, 1e-4f);
    }
}
