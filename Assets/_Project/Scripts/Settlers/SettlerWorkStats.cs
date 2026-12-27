using System.Collections.Generic;
using UnityEngine;

public class SettlerWorkStats
{
    private const float MaxWindow = 30f;

    private struct Record
    {
        public float time;
        public ResourceNodeData resource;
        public int amount;
    }

    private readonly Queue<Record> log = new Queue<Record>();
    private readonly float startTime;

    public SettlerWorkStats()
    {
        startTime = Time.time;
    }

    public float WindowSeconds => Mathf.Clamp(Time.time - startTime, 1f, MaxWindow);

    public void Add(ResourceNodeData resource, int amount)
    {
        log.Enqueue(new Record { time = Time.time, resource = resource, amount = amount });
        Trim();
    }

    public void GetRecentTotals(Dictionary<ResourceNodeData, int> totals)
    {
        totals.Clear();
        Trim();

        foreach (Record r in log)
        {
            totals.TryGetValue(r.resource, out int sum);
            totals[r.resource] = sum + r.amount;
        }
    }

    private void Trim()
    {
        float oldest = Time.time - MaxWindow;
        while (log.Count > 0 && log.Peek().time < oldest) log.Dequeue();
    }
}