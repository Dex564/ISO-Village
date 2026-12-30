using System.Collections.Generic;
using UnityEngine;

public class JobBoard : MonoBehaviour
{
    public static JobBoard Instance { get; private set; }

    [Tooltip("Сколько ближайших ресурсов проверять на достижимость за один запрос")]
    [SerializeField] private int maxPathChecks = 5;
    [Tooltip("Через сколько секунд пробовать снова, если к ресурсу не подойти")]
    [SerializeField] private float unreachableRetrySeconds = 5f;

    private readonly List<ResourceNode> designated = new List<ResourceNode>();
    private readonly List<ResourceNode> candidates = new List<ResourceNode>();

    public int Count => designated.Count;
    public IReadOnlyList<ResourceNode> Designated => designated;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void Designate(ResourceNode node)
    {
        if (node == null || node.IsDesignated) return;

        node.SetDesignated(true);
        node.NextPathAttemptTime = 0f;
        designated.Add(node);
    }

    public void Cancel(ResourceNode node)
    {
        if (node == null) return;

        designated.Remove(node);
        node.SetDesignated(false);
    }

    public void Remove(ResourceNode node)
    {
        designated.Remove(node);
    }

    public int CountBySkill(WorkSkill skill)
    {
        int count = 0;
        for (int i = designated.Count - 1; i >= 0; i--)
        {
            ResourceNode n = designated[i];
            if (n == null) designated.RemoveAt(i);
            else if (n.Data != null && n.Data.skill == skill) count++;
        }
        return count;
    }

    /// <summary>Снимает все метки. Возвращает, сколько было снято.</summary>
    public int CancelAll()
    {
        int count = 0;
        for (int i = designated.Count - 1; i >= 0; i--)
        {
            if (designated[i] == null) continue;
            designated[i].SetDesignated(false);
            count++;
        }
        designated.Clear();
        return count;
    }

    public void Release(ResourceNode node, Settler settler)
    {
        if (node != null && node.ClaimedBy == settler) node.ClaimedBy = null;
    }

    public bool TryClaim(Settler settler, out ResourceNode claimed, out List<Vector2Int> path)
    {
        claimed = null;
        path = null;

        WorldMap map = WorldMap.Instance;
        if (map == null || map.Size == 0) return false;

        candidates.Clear();
        for (int i = designated.Count - 1; i >= 0; i--)
        {
            ResourceNode n = designated[i];
            if (n == null)
            {
                designated.RemoveAt(i);
                continue;
            }

            if (n.IsDepleted) continue;     // пустой куст ждёт, пока отрастёт

            if (n.ClaimedBy != null) continue;
            if (Time.time < n.NextPathAttemptTime) continue;
            if (!settler.CanWork(n.Data)) continue;

            candidates.Add(n);
        }

        if (candidates.Count == 0) return false;

        Vector2Int from = settler.CellPos;
        candidates.Sort((a, b) => (a.CellPos - from).sqrMagnitude.CompareTo((b.CellPos - from).sqrMagnitude));

        int checks = Mathf.Min(maxPathChecks, candidates.Count);
        for (int i = 0; i < checks; i++)
        {
            ResourceNode n = candidates[i];
            List<Vector2Int> found = Pathfinder.FindPathToNeighbour(map, from, n.CellPos);

            if (found == null)
            {
                n.NextPathAttemptTime = Time.time + unreachableRetrySeconds;
                continue;
            }

            n.ClaimedBy = settler;
            claimed = n;
            path = found;
            return true;
        }

        return false;
    }
}