using System.Collections;
using UnityEngine;

// Где крутить корутины статическим системам (SaveGame, SceneCarry): невидимый объект, живёт между сценами.
public class CoroutineHost : MonoBehaviour
{
    private static CoroutineHost instance;

    public static Coroutine Run(IEnumerator routine)
    {
        if (instance == null)
        {
            var go = new GameObject("CoroutineHost");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            instance = go.AddComponent<CoroutineHost>();
        }
        return instance.StartCoroutine(routine);
    }
}
