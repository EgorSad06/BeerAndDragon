using System.Collections.Generic;
using UnityEngine;

// Сетка лабиринта для врагов: '#' -- стена, '.' -- проход. Строка j -- ось +X мира, столбец i -- ось +Z
// (клетка (j, i) -- в origin + (j * cell, 0, i * cell)). Враги (FurryEnemy) бегут к игроку не напрямик сквозь стены,
// а по клеткам кратчайшего пути (поиск в ширину) и замечают его, только если до него не больше detectCells клеток.
public class MazeNav : MonoBehaviour
{
    public string[] rows;
    public float cell = 4f;
    public Vector3 origin;
    public int detectCells = 7;

    public static MazeNav Current { get; private set; }

    void OnEnable() => Current = this;
    void OnDisable() { if (Current == this) Current = null; }

    public int Rows => rows != null ? rows.Length : 0;
    public int Cols => Rows > 0 ? rows[0].Length : 0;

    public bool Open(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Rows && c.y < Cols && rows[c.x][c.y] != '#';

    public Vector3 Center(Vector2Int c) => origin + new Vector3(c.x * cell, 0f, c.y * cell);

    public Vector2Int CellOf(Vector3 p) =>
        new Vector2Int(Mathf.RoundToInt((p.x - origin.x) / cell), Mathf.RoundToInt((p.z - origin.z) / cell));

    static readonly Vector2Int[] Steps = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

    // Кратчайший путь по клеткам (без начальной); пусто -- не дойти или уже на месте
    public List<Vector2Int> Path(Vector2Int from, Vector2Int to)
    {
        var path = new List<Vector2Int>();
        if (!Open(from) || !Open(to) || from == to) return path;
        var prev = new Dictionary<Vector2Int, Vector2Int>();
        var q = new Queue<Vector2Int>();
        q.Enqueue(from);
        prev[from] = from;
        while (q.Count > 0)
        {
            Vector2Int c = q.Dequeue();
            if (c == to) break;
            foreach (Vector2Int s in Steps)
            {
                Vector2Int n = c + s;
                if (!Open(n) || prev.ContainsKey(n)) continue;
                prev[n] = c;
                q.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(to)) return path;
        for (Vector2Int c = to; c != from; c = prev[c]) path.Add(c);
        path.Reverse();
        return path;
    }

    // Карта расстояний (в клетках) до клетки цели: считается один раз, пока цель (игрок) не сменит клетку --
    // так десятки врагов не ищут путь каждый кадр
    private int[,] field;
    private Vector2Int fieldTarget = new Vector2Int(int.MinValue, int.MinValue);

    public int DistanceTo(Vector2Int target, Vector2Int from)
    {
        if (!Open(from) || !Open(target)) return int.MaxValue;
        Field(target);
        int d = field[from.x, from.y];
        return d < 0 ? int.MaxValue : d;
    }

    private void Field(Vector2Int target)
    {
        if (field != null && fieldTarget == target && field.GetLength(0) == Rows && field.GetLength(1) == Cols) return;
        if (field == null || field.GetLength(0) != Rows || field.GetLength(1) != Cols) field = new int[Rows, Cols];
        for (int x = 0; x < Rows; x++) for (int y = 0; y < Cols; y++) field[x, y] = -1;
        fieldTarget = target;
        var q = new Queue<Vector2Int>();
        field[target.x, target.y] = 0;
        q.Enqueue(target);
        while (q.Count > 0)
        {
            Vector2Int c = q.Dequeue();
            foreach (Vector2Int s in Steps)
            {
                Vector2Int n = c + s;
                if (!Open(n) || field[n.x, n.y] >= 0) continue;
                field[n.x, n.y] = field[c.x, c.y] + 1;
                q.Enqueue(n);
            }
        }
    }

    // Куда бежать от a к b: центр соседней клетки, что на шаг ближе к цели (или сама цель, если уже рядом).
    // cells -- длина пути в клетках (int.MaxValue -- не дойти)
    public Vector3 Waypoint(Vector3 a, Vector3 b, out int cells)
    {
        Vector2Int ca = CellOf(a), cb = CellOf(b);
        if (ca == cb) { cells = 0; return b; }
        cells = DistanceTo(cb, ca);
        if (cells == int.MaxValue) return a;
        if (cells == 1) return b;
        int here = field[ca.x, ca.y];
        foreach (Vector2Int s in Steps)
        {
            Vector2Int n = ca + s;
            if (Open(n) && field[n.x, n.y] == here - 1)
            {
                Vector3 next = Center(n);
                return new Vector3(next.x, a.y, next.z);
            }
        }
        return a;
    }
}
