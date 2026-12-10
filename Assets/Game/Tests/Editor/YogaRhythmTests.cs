using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Мини-игра йоги: схема кругов, окна точности, очки с серией, промахи; картинки облачка и круга.
public class YogaRhythmTests
{
    [Test]
    public void Chart_InOrder_InsideTheField_NearThePrevious_SpeedsUp()
    {
        List<YogaRhythm.Note> notes = YogaRhythm.Chart(28, 2.5f, 0.95f, 0.6f, 7);
        Assert.AreEqual(28, notes.Count);
        Assert.AreEqual(2.5f, notes[0].time, 1e-4f, "первый круг -- после вступления");
        Assert.AreEqual(1, notes[0].number);
        float firstStep = notes[1].time - notes[0].EndTime, lastStep = notes[27].time - notes[26].EndTime;
        Assert.Greater(firstStep, lastStep, "к концу быстрее");
        Assert.LessOrEqual(lastStep, 0.65f);
        for (int i = 0; i < notes.Count; i++)
        {
            Vector2 p = notes[i].pos;
            Assert.IsTrue(p.x >= 0.12f - 1e-4f && p.x <= 0.88f + 1e-4f && p.y >= 0.12f - 1e-4f && p.y <= 0.88f + 1e-4f, i + ": в поле");
            Assert.AreEqual(i % 5 + 1, notes[i].number, "номера связками 1..5");
            if (i == 0) continue;
            Assert.Greater(notes[i].time, notes[i - 1].EndTime, "после конца предыдущей (и тянулки тоже)");
            YogaRhythm.Note prev = notes[i - 1];
            float d = Vector2.Distance(p, prev.slider ? prev.end : prev.pos);
            Assert.IsTrue(d > 0.1f && d < 0.35f, i + ": недалеко от предыдущего, но не на нём (" + d + ")");
        }
        Assert.AreEqual(notes[5].pos, YogaRhythm.Chart(28, 2.5f, 0.95f, 0.6f, 7)[5].pos, "один seed -- та же схема");
        int sliders = 0;
        foreach (YogaRhythm.Note n in notes)
        {
            if (!n.slider) { Assert.AreEqual(n.time, n.EndTime); continue; }
            sliders++;
            Assert.IsTrue(n.length >= 0.69f && n.length <= 0.91f, "тянулка катится 0.7..0.9 с");
            float len = Vector2.Distance(n.pos, n.end);
            Assert.IsTrue(len > 0.15f && len < 0.4f, "дорожка не точка и не через всё поле (" + len + ")");
            foreach (Vector2 q in new[] { n.end, n.ctrl })
                Assert.IsTrue(q.x >= 0.12f - 1e-4f && q.x <= 0.88f + 1e-4f && q.y >= 0.12f - 1e-4f && q.y <= 0.88f + 1e-4f, "дорожка в поле");
            Assert.AreEqual(n.pos, n.PointAt(0f));
            Assert.AreEqual(n.end, n.PointAt(1f));
        }
        Assert.AreEqual(7, sliders, "каждая 4-я -- тянулка");
        Assert.AreEqual(0, CountSliders(YogaRhythm.Chart(12, 0f, 1f, 1f, 7, sliderEvery: 0)), "можно без тянулок");
    }

    [Test]
    public void Judge_Windows_And_ComboPoints()
    {
        Assert.AreEqual(YogaRhythm.Grade.Perfect, YogaRhythm.Judge(0.05f));
        Assert.AreEqual(YogaRhythm.Grade.Perfect, YogaRhythm.Judge(-0.05f), "чуть раньше -- тоже точно");
        Assert.AreEqual(YogaRhythm.Grade.Good, YogaRhythm.Judge(0.12f));
        Assert.AreEqual(YogaRhythm.Grade.Meh, YogaRhythm.Judge(-0.2f));
        Assert.AreEqual(YogaRhythm.Grade.None, YogaRhythm.Judge(-0.4f));
        Assert.AreEqual(300, YogaRhythm.Points(YogaRhythm.Grade.Perfect, 0));
        Assert.AreEqual(450, YogaRhythm.Points(YogaRhythm.Grade.Perfect, 5));
        Assert.AreEqual(600, YogaRhythm.Points(YogaRhythm.Grade.Perfect, 50), "серия -- не больше двойных");
        Assert.AreEqual(0, YogaRhythm.Points(YogaRhythm.Grade.Miss, 3));
    }

    static int CountSliders(List<YogaRhythm.Note> notes) => notes.FindAll(n => n.slider).Count;

    static YogaRhythm Game(int count = 28, int sliderEvery = 4) =>
        new YogaRhythm(YogaRhythm.Chart(count, 2.5f, 0.95f, 0.6f, 3, sliderEvery: sliderEvery));

    // Сыграть ноту: клик с ошибкой err, у тянулки -- довести до конца, продержав курсор на шарике долю share
    static void Play(YogaRhythm r, float err, float share)
    {
        YogaRhythm.Note n = r.notes[r.Next];
        r.Click(n.time + err, true);
        if (!n.slider) return;
        r.Slide(n.time + n.length * 0.5f, n.length * share, true, true);
        r.Slide(n.EndTime, 0f, true, false);
    }

    [Test]
    public void Click_OnlyTheCurrentCircle_InItsWindow()
    {
        YogaRhythm r = Game(3, 0);
        float t0 = r.notes[0].time;
        Assert.AreEqual(YogaRhythm.Grade.None, r.Click(t0 - 0.5f, true), "рано -- ничего");
        Assert.AreEqual(YogaRhythm.Grade.None, r.Click(t0, false), "мимо круга -- ничего");
        Assert.AreEqual(0, r.Next);
        Assert.AreEqual(YogaRhythm.Grade.Perfect, r.Click(t0 + 0.02f, true));
        Assert.AreEqual(1, r.Next);
        Assert.AreEqual(1, r.Combo);
        Assert.AreEqual(300, r.Score);
    }

    [Test]
    public void Late_IsAMiss_AndBurnsTheCombo()
    {
        YogaRhythm r = Game(4, 0);
        r.Click(r.notes[0].time, true);
        r.Click(r.notes[1].time, true);
        Assert.AreEqual(2, r.Combo);
        Assert.AreEqual(0, r.Tick(r.notes[2].time + 0.2f), "окно ещё открыто");
        Assert.AreEqual(1, r.Tick(r.notes[2].time + 0.3f), "опоздал -- промах");
        Assert.AreEqual(0, r.Combo);
        Assert.AreEqual(1, r.Misses);
        Assert.AreEqual(1, r.Tick(r.notes[3].time + 5f), "последний тоже сгорел");
        Assert.IsTrue(r.Finished);
    }

    [Test]
    public void PerfectRun_BeatsTheGoal_SloppyRunDoesNot()
    {
        YogaRhythm best = Game(), sloppy = Game();
        while (!best.Finished) Play(best, 0f, 1f);
        while (!sloppy.Finished) Play(sloppy, 0.2f, 0.3f);
        Assert.AreEqual(35, best.MaxCombo, "28 нот, у 7 тянулок -- голова и конец");
        Assert.AreEqual(0, best.Misses + sloppy.Misses);
        Assert.Greater(best.Score, YogaRhythm.Goal, "без промахов -- больше 10000");
        Assert.Less(best.Score, YogaRhythm.Goal * 2);
        Assert.Less(sloppy.Score, YogaRhythm.Goal / 2, "всё «ну такое» -- далеко до цели");
    }

    [Test]
    public void Slider_HoldToTheEnd_Or_ReleaseAndBreak()
    {
        var notes = new List<YogaRhythm.Note>
        {
            new YogaRhythm.Note { time = 1f, pos = new Vector2(0.3f, 0.5f), end = new Vector2(0.6f, 0.5f), ctrl = new Vector2(0.45f, 0.6f), slider = true, length = 0.8f, number = 1 },
            new YogaRhythm.Note { time = 3f, pos = new Vector2(0.3f, 0.5f), end = new Vector2(0.6f, 0.5f), ctrl = new Vector2(0.45f, 0.6f), slider = true, length = 0.8f, number = 2 },
            new YogaRhythm.Note { time = 5f, pos = new Vector2(0.3f, 0.5f), end = new Vector2(0.6f, 0.5f), ctrl = new Vector2(0.45f, 0.6f), slider = true, length = 0.8f, number = 3 },
        };
        var r = new YogaRhythm(notes);
        Assert.AreEqual(YogaRhythm.Grade.None, r.Slide(1f, 0.1f, true, true), "не нажал голову -- не тянем");
        Assert.AreEqual(YogaRhythm.Grade.Perfect, r.Click(1f, true));
        Assert.IsTrue(r.Sliding);
        Assert.AreEqual(0, r.Tick(1.5f), "пока тянем -- не промах");
        Assert.AreEqual(YogaRhythm.Grade.None, r.Slide(1.4f, 0.4f, true, true), "ещё едем");
        Assert.AreEqual(YogaRhythm.Grade.Perfect, r.Slide(1.8f, 0.4f, true, true), "довёл до конца, всё время на шарике");
        Assert.AreEqual(1, r.Next);
        Assert.AreEqual(2, r.Combo, "голова и конец -- два попадания");

        r.Click(3f, true);
        Assert.AreEqual(YogaRhythm.Grade.Miss, r.Slide(3.3f, 0.3f, false, true), "отпустил на середине -- сорвался");
        Assert.AreEqual(0, r.Combo);
        Assert.AreEqual(1, r.Misses);
        Assert.AreEqual(2, r.Next);

        r.Click(5f, true);
        r.Slide(5.4f, 0.4f, true, false);                                   // курсор ушёл с шарика
        Assert.AreEqual(YogaRhythm.Grade.Meh, r.Slide(5.75f, 0.1f, false, true), "отпустил у самого конца -- не срыв, но мало вёл");
        Assert.IsTrue(r.Finished);
        Assert.AreEqual(YogaRhythm.Grade.Good, YogaRhythm.TailGrade(0.6f));
    }

    [Test]
    public void Pictures_BubbleHasATail_CircleIsRound()
    {
        Texture2D b = YogaMiniGame.BubbleTexture();
        Color mid = b.GetPixel(180, 118);
        Assert.IsTrue(mid.r > 0.95f && mid.b > 0.95f && mid.a > 0.9f, "внутри -- белое");
        Assert.AreEqual(0f, b.GetPixel(310, 5).a, 1e-3f, "угол -- прозрачный");
        Assert.Greater(b.GetPixel(34, 13).a, 0.9f, "хвостик тянется к лимону (вниз-влево)");
        Assert.Less(b.GetPixel(180, 196).r, 0.1f, "сверху -- чёрная обводка");
        Texture2D d = YogaMiniGame.DiscTexture();
        Assert.Greater(d.GetPixel(64, 64).a, 0.99f);
        Assert.Greater(d.GetPixel(64, 64).r, d.GetPixel(64, 64).g + 0.3f, "середина красная");
        Assert.Less(d.GetPixel(2, 2).a, 0.01f, "углы прозрачные");
        Assert.AreEqual("ОМ!", YogaMiniGame.GradeText(YogaRhythm.Grade.Perfect), "точное попадание");
        Texture2D dot = YogaMiniGame.DotTexture();
        Assert.Greater(dot.GetPixel(32, 32).a, 0.99f, "кружок дорожки -- сплошной в середине");
        Assert.Less(dot.GetPixel(0, 0).a, 0.01f);
    }
}
