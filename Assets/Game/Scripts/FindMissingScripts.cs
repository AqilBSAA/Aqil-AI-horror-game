using UnityEngine;
using UnityEditor;

public class FindMissingScripts
{
    [MenuItem("Tools/Find Missing Scripts")]
    static void FindMissing()
    {
        GameObject[] objects =
            Object.FindObjectsByType<GameObject>(
                FindObjectsSortMode.None
            );

        int count = 0;

        foreach (GameObject obj in objects)
        {
            Component[] components =
                obj.GetComponents<Component>();

            foreach (Component component in components)
            {
                if (component == null)
                {
                    count++;

                    Debug.LogWarning(
                        "Missing Script: " +
                        GetPath(obj.transform),
                        obj
                    );
                }
            }
        }

        Debug.Log("Total Missing Scripts: " + count);
    }

    static string GetPath(Transform obj)
    {
        string path = obj.name;

        while (obj.parent != null)
        {
            obj = obj.parent;
            path = obj.name + "/" + path;
        }

        return path;
    }
}
