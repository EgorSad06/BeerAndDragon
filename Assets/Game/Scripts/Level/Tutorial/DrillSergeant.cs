using UnityEngine;

// Сержант Гвоздёв из сна-обучения (TutorialDirector): плоская картинка (инструктор в шляпе, вырезан из картинки
// автора), как остальные
// НПС, всегда повёрнута к камере (только вокруг вертикали). Yell -- орёт: кадры calm / yell (чуть крупнее)
// сменяются, картинку подбрасывает и трясёт; молчит -- лёгкое покачивание.
public class DrillSergeant : MonoBehaviour
{
    public Transform sprite;                  // квадрат с картинкой (низ -- у земли)
    public Renderer spriteRenderer;
    public Texture2D calm, yell;
    public float frameTime = 0.11f;

    public bool Yelling => Time.time < yellUntil;
    public int Yells { get; private set; }

    private float yellUntil, punch, nextFrame;
    private bool open;
    private Vector3 baseScale, basePos;
    private MaterialPropertyBlock block;

    void Start()
    {
        if (sprite != null) { baseScale = sprite.localScale; basePos = sprite.localPosition; }
        block = new MaterialPropertyBlock();
        SetFrame(false);
    }

    // Орать seconds секунд; big -- сильнее подбросить
    public void Yell(float seconds, bool big = false)
    {
        yellUntil = Time.time + seconds;
        punch = big ? 0.22f : 0.12f;
        Yells++;
    }

    void LateUpdate()
    {
        // к игроку (камера -- у него; Camera.main бывает другой камерой, тогда картинка стоит боком)
        PlayerHealth p = PlayerReach.Player;
        Camera cam = p == null ? Camera.main : null;
        Transform look = p != null ? p.transform : cam != null ? cam.transform : null;
        if (look != null)
        {
            Vector3 d = look.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(-d.normalized);   // квадрат смотрит лицом к камере
        }
        if (sprite == null) return;
        if (Yelling)
        {
            if (Time.time >= nextFrame)
            {
                open = !open || Random.value < 0.3f;
                nextFrame = Time.time + frameTime * Random.Range(0.7f, 1.4f);
                SetFrame(open);
            }
        }
        else if (open) SetFrame(open = false);
        punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 0.6f);
        float shake = Yelling ? 0.02f : 0f;
        float sway = Mathf.Sin(Time.time * 1.6f) * 0.015f;
        sprite.localScale = baseScale * (1f + punch * Mathf.Abs(Mathf.Sin(Time.time * 18f)));
        sprite.localPosition = basePos + new Vector3(Random.Range(-shake, shake), sway + punch * 0.4f, 0f);
    }

    private void SetFrame(bool yelling)
    {
        if (spriteRenderer == null) return;
        Texture2D t = yelling && yell != null ? yell : calm;
        if (t == null) return;
        spriteRenderer.GetPropertyBlock(block);
        block.SetTexture("_BaseMap", t);
        spriteRenderer.SetPropertyBlock(block);
    }
}
