using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Implementuj na komponentach, które mają reagować na wyjęcie z puli / zwrot do puli.</summary>
public interface IPoolable
{
    void OnGet();
    void OnRelease();
}

/// <summary>Znacznik doklejany do obiektów z puli (pamięta prefab i stan).</summary>
public sealed class PooledObject : MonoBehaviour
{
    public GameObject Prefab;
    public bool InPool;
    public IPoolable[] Poolables;

    private void Awake()
    {
        Poolables = GetComponents<IPoolable>();
    }
}

/// <summary>
/// Prosta statyczna pula GameObjectów.
/// Spawn(prefab, pos, rot) zamiast Instantiate, Despawn(obj) zamiast Destroy.
/// Obiekt bez PooledObject jest po prostu niszczony, więc działa też z nie-poolowanymi instancjami.
/// </summary>
public static class ObjectPool
{
    private static readonly Dictionary<GameObject, Stack<GameObject>> pools = new Dictionary<GameObject, Stack<GameObject>>();
    private static Transform root;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        pools.Clear();
        root = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
        {
            pools.Clear();
            root = null;
        }
    }

    public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null)
        {
            return null;
        }

        Stack<GameObject> stack = GetStack(prefab);
        GameObject instance = null;

        while (stack.Count > 0 && instance == null)
        {
            instance = stack.Pop();
        }

        PooledObject pooled;
        if (instance == null)
        {
            instance = Object.Instantiate(prefab, position, rotation);
            pooled = instance.AddComponent<PooledObject>();
            pooled.Prefab = prefab;
        }
        else
        {
            instance.transform.SetParent(null);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.SetActive(true);
            pooled = instance.GetComponent<PooledObject>();
        }

        if (pooled != null)
        {
            pooled.InPool = false;
            IPoolable[] poolables = pooled.Poolables;
            for (int i = 0; poolables != null && i < poolables.Length; i++)
            {
                poolables[i].OnGet();
            }
        }

        return instance;
    }

    public static T Spawn<T>(T prefab, Vector3 position, Quaternion rotation) where T : Component
    {
        GameObject go = Spawn(prefab.gameObject, position, rotation);
        return go != null ? go.GetComponent<T>() : null;
    }

    public static void Despawn(GameObject instance)
    {
        if (instance == null)
        {
            return;
        }

        PooledObject pooled = instance.GetComponent<PooledObject>();
        if (pooled == null || pooled.Prefab == null)
        {
            Object.Destroy(instance);
            return;
        }

        if (pooled.InPool)
        {
            return;
        }

        pooled.InPool = true;

        IPoolable[] poolables = pooled.Poolables;
        for (int i = 0; poolables != null && i < poolables.Length; i++)
        {
            poolables[i].OnRelease();
        }

        instance.SetActive(false);
        instance.transform.SetParent(GetRoot());
        GetStack(pooled.Prefab).Push(instance);
    }

    public static void Prewarm(GameObject prefab, int count)
    {
        if (prefab == null || count <= 0)
        {
            return;
        }

        Stack<GameObject> stack = GetStack(prefab);
        for (int i = 0; i < count; i++)
        {
            GameObject instance = Object.Instantiate(prefab, GetRoot());
            PooledObject pooled = instance.AddComponent<PooledObject>();
            pooled.Prefab = prefab;
            pooled.InPool = true;
            instance.SetActive(false);
            stack.Push(instance);
        }
    }

    private static Stack<GameObject> GetStack(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out Stack<GameObject> stack))
        {
            stack = new Stack<GameObject>(32);
            pools[prefab] = stack;
        }

        return stack;
    }

    private static Transform GetRoot()
    {
        if (root == null)
        {
            root = new GameObject("[ObjectPool]").transform;
        }

        return root;
    }
}