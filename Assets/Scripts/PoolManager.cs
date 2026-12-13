using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 可池化对象的接口：被复用/回收时会收到通知，用来重置自己的状态。
/// </summary>
public interface IPoolable
{
    void OnSpawned();
    void OnDespawned();
}

/// <summary>挂在池化对象上，记住它是从哪个预制体来的。</summary>
public class PooledTag : MonoBehaviour
{
    public GameObject SourcePrefab;
}

/// <summary>
/// 对象池：反复使用的对象不销毁，而是失活后存起来下次复用。
/// 塔防里子弹和敌人会成百上千次地生成/销毁，
/// 用池子能避免频繁 Instantiate/Destroy 带来的内存碎片和帧率抖动。
/// </summary>
public class PoolManager : MonoBehaviour
{
    public static PoolManager Instance { get; private set; }

    private readonly Dictionary<GameObject, Queue<GameObject>> pools =
        new Dictionary<GameObject, Queue<GameObject>>();

    private GUIStyle hudStyle;

    // 调试用：显示池里各预制体空闲对象数量，证明对象池真的在工作
    private void OnGUI()
    {
        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 16 };
        }

        string text = "Pool idle: ";
        foreach (KeyValuePair<GameObject, Queue<GameObject>> kv in pools)
        {
            if (kv.Key == null) continue;
            text += kv.Key.name + " x" + kv.Value.Count + "    ";
        }

        GUI.Label(new Rect(12f, 108f, 1300f, 24f), text, hudStyle);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    /// <summary>从池里取一个（没有就新建），并让它出现在指定位置。</summary>
    public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null) return null;

        if (!pools.TryGetValue(prefab, out Queue<GameObject> queue))
        {
            queue = new Queue<GameObject>();
            pools[prefab] = queue;
        }

        GameObject go = null;

        // 队列里可能有被外部销毁的空引用，丢掉
        while (queue.Count > 0)
        {
            GameObject candidate = queue.Dequeue();
            if (candidate != null)
            {
                go = candidate;
                break;
            }
        }

        if (go == null)
        {
            go = Instantiate(prefab);
            PooledTag tag = go.AddComponent<PooledTag>();
            tag.SourcePrefab = prefab;
        }

        go.transform.SetPositionAndRotation(position, rotation);
        go.SetActive(true);

        foreach (IPoolable p in go.GetComponents<IPoolable>())
        {
            p.OnSpawned();
        }

        return go;
    }

    /// <summary>把对象收回池里（失活而不是销毁）。</summary>
    public void Despawn(GameObject go)
    {
        if (go == null) return;

        foreach (IPoolable p in go.GetComponents<IPoolable>())
        {
            p.OnDespawned();
        }

        go.SetActive(false);

        PooledTag tag = go.GetComponent<PooledTag>();

        if (tag != null && tag.SourcePrefab != null)
        {
            if (!pools.TryGetValue(tag.SourcePrefab, out Queue<GameObject> queue))
            {
                queue = new Queue<GameObject>();
                pools[tag.SourcePrefab] = queue;
            }

            queue.Enqueue(go);
        }
        else
        {
            // 不是池化出来的对象，直接销毁
            Destroy(go);
        }
    }

    /// <summary>没有 PoolManager 时的安全回退。</summary>
    public static void Recycle(GameObject go)
    {
        if (go == null) return;

        if (Instance != null) Instance.Despawn(go);
        else Destroy(go);
    }
}