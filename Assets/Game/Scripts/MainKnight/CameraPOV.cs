using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class CameraPOV : MonoBehaviour
{
    public float sensX;
    public float sensY;

    public Transform orientation;

    [Header("Recoil (отдача от оружия)")]
    public float recoilSnappiness = 25f;
    public float recoilReturnSpeed = 10f;

    float xRotation;
    float yRotation;

    // Поворот камеры по горизонтали -- им пользуется скейт, чтобы камера вставала за спину
    public float Yaw
    {
        get => yRotation;
        set => yRotation = value;
    }

    Vector2 recoilCurrent;
    Vector2 recoilTarget;

    // Покачивание (CameraBob): кивок, поворот и крен в градусах поверх мыши и отдачи
    public Vector3 Shake { get; set; }

    private void Start()
    {
        Cursor.lockState = CursorLockMode. Locked;
        Cursor.visible = false;
    }


    private void Update()
    {
        if (PlayerInputLock.Locked) return; // открыт инвентарь или игрок мёртв

        // чувствительность и инверсия -- из настроек игрока (GameSettings, страница SETTINGS в меню)
        float sens = GameSettings.MouseSensitivity;
        float mouseX = Input.GetAxisRaw("Mouse X") * Time.deltaTime * sensX * sens;
        float mouseY = Input.GetAxisRaw("Mouse Y") * Time.deltaTime * sensY * sens * (GameSettings.InvertY ? -1f : 1f);

        yRotation += mouseX;
        xRotation -= mouseY;

        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        recoilCurrent = Vector2.Lerp(recoilCurrent, recoilTarget, Time.deltaTime * recoilSnappiness);
        recoilTarget = Vector2.Lerp(recoilTarget, Vector2.zero, Time.deltaTime * recoilReturnSpeed);

        float pitch = Mathf.Clamp(xRotation + recoilCurrent.x + Shake.x, -90f, 90f);
        transform.rotation = Quaternion.Euler(pitch, yRotation + recoilCurrent.y + Shake.y, Shake.z);
        orientation.rotation = Quaternion.Euler(0, yRotation, 0);
    }

    // Вызывается оружием при выстреле: pitch -- вверх, yaw -- в сторону (градусы)
    // Сила умножается на GameSettings.CameraKick (настройка «тряска камеры»)
    public void AddRecoil(float pitch, float yaw)
    {
        recoilTarget += new Vector2(-pitch, yaw) * GameSettings.CameraKick;
    }


}
