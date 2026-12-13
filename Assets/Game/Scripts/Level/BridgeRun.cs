using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Сцена «Мост» (Lvl3_Bridge), куда попадаешь из коридоров замка: выходишь из ворот замка, впереди -- очень высокий и
// длинный мост над пропастью, на том конце -- башня (там финальный босс).
//   Walk    -- игрок идёт по мосту к башне;
//   Reveal  -- на середине моста (revealTrigger) рог, камера разворачивается на ворота замка: оттуда валит гора скелетов;
//   Chase   -- погоня: армия бежит за игроком (догнали -- смерть), на том конце моста звонит красный телефон;
//   Call    -- снял трубку: армия встаёт строем, Астольфо говорит, что сейчас будут стрелять по мосту;
//   Battery -- экран темнеет, мини-игра LarpArtillery (солдат-ларпер у пушки, 5 очков);
//   Free    -- победа: обратно к телефону, батарея взрывает мост по всей длине -- скелеты падают в бездну;
//              ворота башни открыты -- на крышу башни к финальному боссу (bossScene, Lvl3_Tower).
// Инвентарь и патроны -- как были в замке (SceneCarry), АК -- если выдан (флаг BridgeCallout.GivenFlag).
// Флаги: RevealFlag -- погоню уже видел (после смерти -- сразу с середины моста, без ролика); WonFlag -- мост уже
// взорван (после смерти -- сразу у телефона, мост рухнул).
public class BridgeRun : MonoBehaviour
{
    public const string SceneName = "Lvl3_Bridge";
    public const string WonFlag = "lvl3_bridge_won";
    public const string CallFlag = "lvl3_bridge_call";          // Астольфо позвонил -- задание в журнале про пушку
    public const string RevealFlag = "lvl3_bridge_reveal";      // орду уже видел -- перезапуск с середины моста
    public enum State { Walk, Reveal, Chase, Call, Battery, Free }

    public Vector3 start;                        // у ворот замка
    public float startYaw = 90f;
    public Bounds revealTrigger;                 // середина моста: дошёл -- орда
    public Vector3 chaseStart;                   // перезапуск погони (после смерти) -- здесь
    public Vector3 castleGate;                   // ворота замка (на них смотрит камера)
    public Vector3 revealCam;                    // откуда снимает камера в ролике
    public Collider wall;                        // невидимая стена у края моста (после взрыва -- не шагнуть в пропасть)
    public Bounds towerDoor;
    public string bossScene = TowerRoof.SceneName;   // сцена финального босса (пусто -- Lvl3_Tower; нет в сборке -- endText)
    public float killY = -40f;                   // упал с моста -- обратно
    public float catchDistance = 1.3f;           // скелет ближе -- догнали
    public string endText = "Башня Вендиго. Финальный босс -- продолжение следует...";

    public SkeletonArmy army;
    public int armySize = 49;
    public SpriteCrowd heap;                     // «гора скелетов» у ворот замка
    public SpriteCrowd horde;                    // орда спрайтов за настоящей армией в погоне
    public float hordeLength = 46f;              // на сколько метров тянется орда
    public BridgePhone phone;
    public Vector3 afterCall;                    // где стоит игрок после победы (у телефона, лицом к мосту)
    public float afterCallYaw = 270f;
    public Dialogue call;                        // Астольфо по телефону
    public LarpArtillery battery;
    public BridgeCollapse collapse;
    public AudioClip horn;
    public Texture2D explosion;

    public GameObject akPrefab;                  // АК в руки, если выдан в лагере
    public ItemDefinition akItem;

    public State Now { get; private set; } = State.Walk;
    public bool Cutscene { get; private set; }   // идёт ролик (камера на воротах)
    public Camera CutsceneCam { get; private set; }
    public bool Caught { get; private set; }
    public bool Collapsed { get; private set; }  // мост рухнул до конца

    private bool placed, endShown, doorUsed;
    private float stateTime;
    private AudioSource sfx;

    void Awake()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        if (phone != null) phone.OnAnswered += OnAnswered;
        if (battery != null) battery.Finished += OnBatteryDone;
    }

    void OnDestroy()
    {
        if (phone != null) phone.OnAnswered -= OnAnswered;
        if (battery != null) battery.Finished -= OnBatteryDone;
        if (Cutscene) PlayerInputLock.Locked = false;
    }

    void Update()
    {
        PlayerHealth p = PlayerReach.Player;
        if (p == null) return;
        if (!placed)
        {
            placed = true;
            StartCoroutine(Arrive(p));
        }
        Vector3 pos = p.transform.root.position;
        if (pos.y < killY && !p.IsDead && Now != State.Battery && !ScreenFade.Busy)
            ScreenFade.Run(() => CastleRun.Move(Now == State.Free ? afterCall : Now == State.Walk ? start : chaseStart,
                                                Now == State.Free ? afterCallYaw : startYaw));

        switch (Now)
        {
            case State.Walk:
                if (revealTrigger.Contains(pos)) StartCoroutine(Reveal());
                break;
            case State.Chase:
                if (horde != null && army != null) Follow();
                if (!p.IsDead && !Caught && army != null && army.Nearest(pos) < catchDistance)
                {
                    Caught = true;                                   // догнали -- смерть, перезапуск с середины моста
                    ScreenCaption.Show("Скелеты догнали!", 2.5f, new Color(1f, 0.4f, 0.35f));
                    p.TakeDamage(100000f);
                }
                if (towerDoor.Contains(pos) && !endShown) ScreenCaption.Show("Заперто! Позвони по телефону -- он звонит у края моста.", 3f, new Color(1f, 0.85f, 0.6f));
                endShown = towerDoor.Contains(pos);
                break;
            case State.Call:
                if (!DialogueBox.IsOpen && !ScreenFade.Busy && Time.time - stateTime > 0.3f)
                {
                    Set(State.Battery);
                    ScreenFade.Run(() =>
                    {
                        ShowCrowds(false);
                        if (battery != null) battery.Begin();
                    }, 0.8f, 0.6f, 0.8f);
                }
                break;
            case State.Free:
                bool atDoor = towerDoor.Contains(pos);
                if (atDoor && Collapsed && !doorUsed) EnterTower();
                if (!atDoor) endShown = false;
                break;
        }
    }

    private void Set(State s)
    {
        Now = s;
        stateTime = Time.time;
    }

    // Пришёл из замка (или перезапуск после смерти): АК, инвентарь, на старт
    private IEnumerator Arrive(PlayerHealth p)
    {
        bool won = GameFlags.Has(WonFlag), seen = GameFlags.Has(RevealFlag);
        CastleRun.Move(won ? afterCall : seen ? chaseStart : start, won ? afterCallYaw : startYaw);
        Inventory inv = p.transform.root.GetComponentInChildren<Inventory>();
        if (inv != null && GameFlags.Has(BridgeCallout.GivenFlag) && akPrefab != null && akItem != null)
            WeaponGift.Give(inv, akPrefab, akItem, true, true);
        if (wall != null) wall.enabled = won;
        if (won)
        {
            Set(State.Free);
            if (collapse != null) collapse.Instant();
            Collapsed = true;
        }
        yield return null;
        SceneCarry.Restore(inv, SceneName);
        if (!won && seen)                                       // погибал в погоне -- сразу бежать, без ролика
        {
            Set(State.Reveal);
            StartChase(true);
        }
    }

    // Середина моста: рог, камера -- на ворота замка, оттуда валит гора скелетов; потом -- беги
    private IEnumerator Reveal()
    {
        if (Now != State.Walk) yield break;
        Set(State.Reveal);
        GameFlags.Set(RevealFlag);
        if (horn != null) sfx.PlayOneShot(horn, 0.95f);
        if (heap != null) heap.Show(true);
        StartChase(false);
        Cutscene = true;
        PlayerInputLock.Locked = true;
        Camera eye = FurryEnemy.ViewCamera();
        CutsceneCam = MakeCam(eye);
        // 1) из глаз игрока -- разворот назад, на ворота замка, с наездом (телевик)
        Vector3 from = eye != null ? eye.transform.position : revealCam;
        Quaternion r0 = eye != null ? eye.transform.rotation : Quaternion.identity;
        Quaternion r1 = Quaternion.LookRotation(castleGate + Vector3.up * 3f - from);
        float fov0 = eye != null ? eye.fieldOfView : 60f;
        ScreenCaption.Show("Позади -- рог...", 1.6f, new Color(1f, 0.7f, 0.5f));
        for (float t = 0f; t < 1.4f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 1.4f);
            CutsceneCam.transform.SetPositionAndRotation(from, Quaternion.Slerp(r0, r1, k));
            CutsceneCam.fieldOfView = Mathf.Lerp(fov0, 14f, k * k);
            yield return null;
        }
        yield return new WaitForSeconds(0.6f);
        // 2) близко у ворот: гора скелетов, лезут друг через друга, бегут на мост
        CameraBob.Shake(0.4f);
        ScreenCaption.Show("Из замка валит армия скелетов!", 2.6f, new Color(1f, 0.45f, 0.35f));
        for (float t = 0f; t < 2.8f; t += Time.deltaTime)
        {
            float k = t / 2.8f;
            Vector3 at = Vector3.Lerp(revealCam, revealCam + new Vector3(4f, 0.6f, 0f), k);
            CutsceneCam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(castleGate + Vector3.up * (2.5f + k) - at));
            CutsceneCam.fieldOfView = Mathf.Lerp(52f, 46f, k);
            yield return null;
        }
        // 3) обратно в глаза -- и бежать
        Destroy(CutsceneCam.gameObject);
        CutsceneCam = null;
        Cutscene = false;
        PlayerInputLock.Locked = false;
        Set(State.Chase);
        ScreenCaption.Show("Беги к телефону! Ctrl -- бежать", 3.5f, new Color(1f, 0.85f, 0.6f));
    }

    private Camera MakeCam(Camera like)
    {
        var go = new GameObject("RevealCam");
        go.transform.SetParent(transform, false);
        Camera cam = go.AddComponent<Camera>();
        if (like != null)
        {
            cam.CopyFrom(like);
            cam.targetTexture = null;
            cam.depth = like.depth + 10f;
        }
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = Mathf.Max(cam.farClipPlane, 1200f);
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        return cam;
    }

    // Армия выбегает из ворот замка и бежит за игроком; телефон на том конце звонит
    private void StartChase(bool now)
    {
        if (army != null)
        {
            army.facing = 1f;
            army.March(armySize, now ? 2f : 3.5f);
            army.Chase(PlayerReach.Player != null ? PlayerReach.Player.transform.root : null);
        }
        if (horde != null)
        {
            horde.running = true;
            horde.Show(true);
            Follow();
        }
        if (heap != null) heap.Show(true);
        if (phone != null) phone.Ring();
        if (now)
        {
            Set(State.Chase);
            ScreenCaption.Show("Беги к телефону! Ctrl -- бежать", 3.5f, new Color(1f, 0.85f, 0.6f));
        }
    }

    // орда спрайтов -- за спинами настоящей армии
    private void Follow()
    {
        float rear = army.Alive > 0 ? army.RearX : castleGate.x;
        Vector3 p = horde.transform.position;
        float x = Mathf.Max(rear - 0.8f, castleGate.x + 2f);
        horde.transform.position = new Vector3(Mathf.MoveTowards(p.x, x, 20f * Time.deltaTime), p.y, p.z);
    }

    private void ShowCrowds(bool on)
    {
        if (heap != null) heap.Show(false);
        if (horde != null) horde.Show(on);
    }

    private void OnAnswered()
    {
        if (Now != State.Chase) return;
        Set(State.Call);
        GameFlags.Set(CallFlag);
        if (army != null)
        {
            float front = Mathf.Clamp(army.LeadX, 120f, 186f);
            army.Halt(front);
            if (battery != null && battery.crowd != null)    // толпа для записи дрона -- за строем, где он встал
                battery.crowd.Arrange(new Vector3(front - 56f, army.deckY, -army.halfWidth - 0.45f),
                                      new Vector3(front - 0.6f, army.deckY, army.halfWidth + 0.45f));
        }
        if (horde != null) horde.running = false;
        if (call != null) DialogueBox.Get().Open(call, null);
    }

    private void OnBatteryDone(bool won)
    {
        if (!won) return;
        GameFlags.Set(WonFlag);
        ScreenFade.Run(() =>
        {
            if (battery != null) battery.Leave();
            if (phone != null) phone.HangUp();
            CastleRun.Move(afterCall, afterCallYaw);
            if (wall != null) wall.enabled = true;
            if (horde != null && army != null)              // орда снова стоит за строем -- смотреть, как рухнет
            {
                horde.running = false;
                horde.Show(true);
                horde.transform.position = new Vector3(army.RearX - 0.8f, horde.transform.position.y, horde.transform.position.z);
            }
            Set(State.Free);
            StartCoroutine(BlowBridge());
        }, 0.8f, 0.5f, 0.9f);
    }

    // Батарея взрывает мост по всей длине: разрывы бегут от строя к замку, куски настила падают, скелеты -- в бездну
    private IEnumerator BlowBridge()
    {
        yield return null;                                       // камера успевает повернуться к мосту (CameraPOV)
        var pov = FindFirstObjectByType<CameraPOV>();
        if (pov != null) pov.Pitch = 7f;                         // чуть вниз -- видно настил и пропасть
        yield return null;
        yield return null;
        PlayerInputLock.Locked = true;
        yield return new WaitForSeconds(1.4f);
        ScreenCaption.Show("Батарея -- огонь по мосту!", 2f, new Color(1f, 0.8f, 0.4f));
        float x1 = 201f, x0 = -3f, step = 7f;                   // весь мост: крайние арки -- до самых балконов
        Vector3 me = afterCall;
        int n = 0;
        for (float x = x1; x > x0; x -= step, n++)
        {
            float a = x - step, b = x;
            for (int k = 0; k < 2; k++)
            {
                var c = new Vector3(Random.Range(a, b), Random.Range(-1f, 1.5f), Random.Range(-3f, 3f));
                float near = Mathf.InverseLerp(120f, 10f, Vector3.Distance(c, me));
                if (n % 2 == 0 || k == 0) ExplosionFx.Spawn(explosion, c, Mathf.Lerp(9f, 14f, near), 18f, Color.white, null, 2.2f);
            }
            if (collapse != null) collapse.Blast(a, b, new Vector3(x, -10f, 0f));
            if (army != null) army.Fall(a, b);
            if (horde != null) horde.Drop(a, b);
            if (battery != null && battery.blastSound != null && n % 2 == 0)
                sfx.PlayOneShot(battery.blastSound, Mathf.Lerp(0.25f, 0.85f, Mathf.InverseLerp(200f, 20f, Vector3.Distance(new Vector3(x, 0f, 0f), me))));
            CameraBob.Shake(Mathf.Lerp(0.08f, 0.5f, Mathf.InverseLerp(150f, 0f, Vector3.Distance(new Vector3(x, 0f, 0f), me))));
            yield return new WaitForSeconds(0.11f);
        }
        if (army != null) army.Fall(-500f, 500f);                // кто остался на мосту -- тоже вниз
        if (horde != null) horde.Drop(-500f, 500f);
        if (heap != null) heap.Show(false);
        Collapsed = true;
        yield return new WaitForSeconds(1.6f);
        PlayerInputLock.Locked = false;
        ScreenCaption.Show("Мост рухнул вместе с армией. Путь в башню открыт!", 4f, new Color(0.6f, 1f, 0.5f));
    }

    // Ворота башни -- к финальному боссу
    private void EnterTower()
    {
        string scene = string.IsNullOrEmpty(bossScene) ? TowerRoof.SceneName : bossScene;
        if (Application.CanStreamedLevelBeLoaded(scene))
        {
            doorUsed = true;
            PlayerHealth p = PlayerReach.Player;
            Inventory inv = p != null ? p.transform.root.GetComponentInChildren<Inventory>() : null;
            ScreenFade.Run(() =>
            {
                SceneCarry.Save(inv, scene);
                SceneManager.LoadScene(scene);
            }, 0.8f, 0.4f, 0.8f);
            return;
        }
        if (!endShown) ScreenCaption.Show(endText, 4f, new Color(1f, 0.85f, 0.6f));
        endShown = true;
    }
}
