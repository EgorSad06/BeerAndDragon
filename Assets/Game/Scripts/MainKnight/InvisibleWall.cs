using UnityEngine;

// Невидимая стена: BoxCollider, который не пускает игрока и врагов, но в игре его не видно.
//  - пули (Weapon), стрелы скелетов (SkeletonArrow) проходят насквозь -- без дырок от пуль в воздухе;
//  - слой Ignore Raycast -- обычные лучи (камера от 3-го лица, взгляд врагов, ground check) её тоже не замечают;
//  - в редакторе -- полупрозрачный красный ящик (гизмо), чтобы видеть, где стоит;
//  - размер -- масштабом объекта; ноль объекта -- посередине низа стены (ставь прямо на землю).
// Префаб: Assets/Game/Prefabs/Level/InvisibleWall; в сцену -- GameObject > BeerAndDragon > Invisible Wall.
[RequireComponent(typeof(BoxCollider))]
public class InvisibleWall : MonoBehaviour
{
    public Color editorColor = new Color(1f, 0.25f, 0.2f, 0.22f);

    public const int Layer = 2;   // Ignore Raycast

    // Это невидимая стена? (лучи оружия и стрел её пропускают)
    public static bool Is(Collider c) => c != null && c.GetComponent<InvisibleWall>() != null;

    void Reset()
    {
        gameObject.layer = Layer;
        BoxCollider box = GetComponent<BoxCollider>();
        box.size = Vector3.one;
        box.center = new Vector3(0f, 0.5f, 0f);
    }

    void OnDrawGizmos()
    {
        if (DebugGizmos.Hidden) return;   // в окне Game во время игры не рисуем
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = editorColor;
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = new Color(editorColor.r, editorColor.g, editorColor.b, 0.9f);
        Gizmos.DrawWireCube(box.center, box.size);
    }
}
