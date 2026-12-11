using NUnit.Framework;
using UnityEngine;

// Зона-активатор (EventZone): срабатывает на игрока, показывает текст, once / cooldown, свои действия; выбор шрифта текста.
public class EventZoneTests
{
    private GameObject zoneGo;
    private EventZone zone;
    private int shown;
    private string lastText;

    private void OnText(string text, float seconds, Color color)
    {
        shown++;
        lastText = text;
    }

    [SetUp]
    public void SetUp()
    {
        zoneGo = new GameObject("Zone", typeof(BoxCollider));
        zone = zoneGo.AddComponent<EventZone>();
        zone.message = "Привет";
        shown = 0;
        EventZone.TextRequested += OnText;
    }

    [TearDown]
    public void TearDown()
    {
        EventZone.TextRequested -= OnText;
        Object.DestroyImmediate(zoneGo);
    }

    [Test]
    public void Once_ShowsTextOnlyFirstTime_AndRunsActions()
    {
        int actions = 0;
        zone.onEnter.AddListener(() => actions++);
        zone.once = true;
        Assert.IsTrue(zone.Enter());
        Assert.IsFalse(zone.Enter(), "второй раз -- нет");
        Assert.AreEqual(1, shown);
        Assert.AreEqual("Привет", lastText);
        Assert.AreEqual(1, actions);
        Assert.IsTrue(zone.Fired);
    }

    [Test]
    public void Repeating_RespectsCooldown()
    {
        zone.once = false;
        zone.cooldown = 1000f;   // в EditMode время почти стоит -- второй вход внутри паузы
        Assert.IsTrue(zone.Enter());
        Assert.IsFalse(zone.Enter(), "игрок задел зону вторым коллайдером -- не повторять");
        var fresh = new GameObject("Zone2", typeof(BoxCollider)).AddComponent<EventZone>();
        try
        {
            fresh.once = false;
            fresh.cooldown = 0f;
            fresh.message = "x";
            Assert.IsTrue(fresh.Enter());
            Assert.IsTrue(fresh.Enter(), "без паузы -- каждый раз");
        }
        finally
        {
            Object.DestroyImmediate(fresh.gameObject);
        }
    }

    [Test]
    public void EmptyMessage_NoText_ButActionsStillRun()
    {
        int actions = 0;
        zone.message = "  ";
        zone.onEnter.AddListener(() => actions++);
        zone.Enter();
        Assert.AreEqual(0, shown);
        Assert.AreEqual(1, actions);
    }

    [Test]
    public void OnlyPlayerCounts()
    {
        GameObject player = new GameObject("Player");
        GameObject body = new GameObject("Body", typeof(CapsuleCollider));
        body.transform.SetParent(player.transform);
        player.AddComponent<Rigidbody>();
        player.AddComponent<KnightMovement>();
        GameObject enemy = new GameObject("Enemy", typeof(CapsuleCollider));
        try
        {
            Assert.IsTrue(EventZone.IsPlayer(body.GetComponent<Collider>()), "коллайдер на дочернем объекте игрока");
            Assert.IsFalse(EventZone.IsPlayer(enemy.GetComponent<Collider>()));
            Assert.IsFalse(EventZone.IsPlayer(null));
        }
        finally
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(enemy);
        }
    }

    [Test]
    public void Caption_PicksFontByAlphabet()
    {
        Assert.IsTrue(ScreenCaption.HasCyrillic("Зона"));
        Assert.IsTrue(ScreenCaption.HasCyrillic("Lvl1: ёж"));
        Assert.IsFalse(ScreenCaption.HasCyrillic("SHATTERED!"));
    }
}
