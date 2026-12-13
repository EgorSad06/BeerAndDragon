using UnityEngine;

// Картинка по кадрам на квадрате (пламя -- fire_sheet.png, columns x columns кадров), всегда лицом к камере
public class Flipbook : MonoBehaviour
{
    public int columns = 4, frames = 16;
    public float fps = 20f;

    private Renderer view;
    private MaterialPropertyBlock block;
    private float start;

    void Awake()
    {
        view = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        start = Random.Range(0f, frames);
    }

    void LateUpdate()
    {
        Camera cam = FurryEnemy.ViewCamera();
        if (cam != null) transform.rotation = cam.transform.rotation;
        if (view == null) return;
        int frame = (int)(start + Time.time * fps) % frames;
        int col = frame % columns, row = frame / columns;
        block.SetVector("_BaseMap_ST", new Vector4(1f / columns, 1f / columns, col / (float)columns, (columns - 1 - row) / (float)columns));
        view.SetPropertyBlock(block);
    }
}
