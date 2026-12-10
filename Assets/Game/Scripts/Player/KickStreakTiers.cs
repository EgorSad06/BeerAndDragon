using UnityEngine;

// Ступени стрика подката (KickStreak): сколько скелетов сбито ногой за один заезд -> цвет дыма, надпись и бонусы.
//   1 -- белый дым,  "kill":         чуть шире обзор, полоски скорости;
//   3 -- жёлтый,     "not bad":      быстрее, урон +10%, входящий урон -15%;
//   6 -- красный,    "amazing":      ещё быстрее, урон +25%, входящий урон -25%;
//   9 -- синий,      "WHO ARE YOU?": финал, урон +35%, входящий урон -35%.
// Чистые данные и расчёты без сцены -- покрываются KickStreakTests.
public static class KickStreakTiers
{
    public struct Tier
    {
        public int kicks;           // с какого числа сбитых начинается ступень
        public string label;        // надпись на экране
        public Color smoke;         // цвет дыма из-под ноги и надписи
        public float fovAdd;        // градусов к обзору
        public float speed;         // множитель скоростей (ходьба, бег, подкат)
        public float damageDealt;   // множитель урона игрока (дробовик, меч, нога)
        public float damageTaken;   // множитель урона по игроку
        public float lines;         // сила полосок скорости, 0..1
    }

    public static readonly Tier None = new Tier { kicks = 0, label = "", smoke = Color.clear, fovAdd = 0f, speed = 1f, damageDealt = 1f, damageTaken = 1f, lines = 0f };

    public static readonly Tier[] All =
    {
        new Tier { kicks = 1, label = "kill",         smoke = new Color(1f, 1f, 1f),        fovAdd = 5f,  speed = 1.00f, damageDealt = 1.00f, damageTaken = 1.00f, lines = 0.40f },
        new Tier { kicks = 3, label = "not bad",      smoke = new Color(1f, 0.85f, 0.12f),  fovAdd = 10f, speed = 1.20f, damageDealt = 1.10f, damageTaken = 0.85f, lines = 0.60f },
        new Tier { kicks = 6, label = "amazing",      smoke = new Color(1f, 0.12f, 0.1f),   fovAdd = 14f, speed = 1.35f, damageDealt = 1.25f, damageTaken = 0.75f, lines = 0.80f },
        new Tier { kicks = 9, label = "WHO ARE YOU?", smoke = new Color(0.22f, 0.55f, 1f),  fovAdd = 18f, speed = 1.50f, damageDealt = 1.35f, damageTaken = 0.65f, lines = 1.00f },
    };

    // Номер ступени: 0 -- стрика нет, иначе 1..All.Length
    public static int LevelFor(int kicks)
    {
        int level = 0;
        for (int i = 0; i < All.Length; i++)
            if (kicks >= All[i].kicks) level = i + 1;
        return level;
    }

    public static Tier For(int kicks)
    {
        int level = LevelFor(kicks);
        return level == 0 ? None : All[level - 1];
    }
}
