using UnityEngine;

// Крутится на месте (огненный шар Вендиго: лава течёт по шару), градусы в секунду по осям
public class Spin : MonoBehaviour
{
    public Vector3 speed = new Vector3(0f, 90f, 0f);

    void Update() => transform.Rotate(speed * Time.deltaTime, Space.Self);
}
