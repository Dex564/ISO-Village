using System;
using System.Collections.Generic;
using UnityEngine;

public class Settler : MonoBehaviour
{
    private enum State { Idle, Moving, Mining }

    public static readonly List<Settler> All = new List<Settler>();

    private static readonly int XHash = Animator.StringToHash("X");
    private static readonly int YHash = Animator.StringToHash("Y");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

    private static readonly Vector2[] Dirs8 =
    {
        new Vector2( 1,  0), new Vector2( 1,  1), new Vector2( 0,  1), new Vector2(-1,  1),
        new Vector2(-1,  0), new Vector2(-1, -1), new Vector2( 0, -1), new Vector2( 1, -1)
    };

    [Header("Личность")]
    [SerializeField] private string settlerName;
    [SerializeField] private RaceData race;
    [SerializeField] private SettlerSkills skills = new SettlerSkills();

    [Header("Движение")]
    [SerializeField] private float moveSpeed = -1;
    [SerializeField] private Vector2Int startCell = Vector2Int.zero;

    [Header("Работа")]
    [SerializeField] private bool autoWork = true;
    [SerializeField] private float jobCheckInterval = 0.75f;
    [SerializeField] private float manualOverrideSeconds = 3f;

    [Header("Ссылки")]
    [SerializeField] private Animator animator;

    [Header("Отладка")]
    [SerializeField] private bool drawPath = true;

    public string DisplayName => string.IsNullOrEmpty(settlerName) ? gameObject.name : settlerName;
    public RaceData Race => race;
    public SettlerSkills Skills => skills;

    private SettlerWorkStats stats;
    public SettlerWorkStats Stats => stats;

    public string Id { get; private set; } = Guid.NewGuid().ToString("N");
    public string PrefabId { get; set; }
    public ResourceNode TargetNode => targetNode;

    private Vector2Int? pendingTargetCell;

    public Vector2Int CellPos { get; private set; }
    // Клетка, в которую поселенец шагает прямо сейчас (если стоит — его клетка)
    public Vector2Int NextCell => state == State.Moving && pathIndex < path.Count ? path[pathIndex] : CellPos;

    public BuildingInteractable AssignedWorkplace { get; private set; }
    public bool HasAssignedWorkplace => AssignedWorkplace != null;

    public string StatusText
    {
        get
        {
            if (HasAssignedWorkplace)
                return $"Назначен: {AssignedWorkplace.BuildingTitle}";

            switch (state)
            {
                case State.Moving:
                    return targetNode != null ? $"Идёт к ресурсу: {targetNode.Data.displayName}" : "Идёт";
                case State.Mining:
                    return targetNode != null
                        ? $"Добывает: {targetNode.Data.displayName} (осталось {targetNode.Remaining})"
                        : "Работает";
                default:
                    return "Свободен";
            }
        }
    }

    public bool IsMining => state == State.Mining && targetNode != null;
    public ResourceNode MiningTarget => targetNode;
    public float MiningProgress
    {
        get
        {
            if (!IsMining || targetNode.Data == null) return 0f;
            float seconds = targetNode.Data.GetWorkSeconds(SkillSpeed(targetNode.Data));
            return seconds > 0.0001f ? Mathf.Clamp01(mineTimer / seconds) : 0f;
        }
    }

    private float MoveSpeed => moveSpeed < 0 ? race.moveSpeed : moveSpeed;

    private State state = State.Idle;
    private bool initialized;

    private List<Vector2Int> path = new List<Vector2Int>();
    private int pathIndex;

    private ResourceNode targetNode;
    private float mineTimer;
    private float nextJobCheck;
    private bool holdAutoWork;

    private SpriteRenderer bodyRenderer;
    private SpriteRenderer marker;

    private Vector2 facing = new Vector2(0f, -1f);

    public int GetMaxLevel(WorkSkill skill)
    {
        return race.GetMaxLevel(skill);
    }

    public bool CanWork(ResourceNodeData resource)
    {
        return skills.CanWork(resource);
    }

    private float SkillSpeed(ResourceNodeData resource)
    {
        float levelBonus = SkillProgression.SpeedMultiplier(skills.GetLevel(resource.skill));
        float raceBonus = race != null ? race.GetWorkSpeedMultiplier(resource.skill) : 1f;
        return levelBonus * raceBonus * ColonyLife.WorkMultiplier;
    }

    private void GainXp(ResourceNodeData resource)
    {
        float multiplier = race != null ? race.GetXpMultiplier(resource.skill) : 1f;
        float xp = resource.xpPerAction * multiplier;

        if (skills.AddXp(resource.skill, xp, GetMaxLevel(resource.skill)))
        {
            int newLevel = skills.GetLevel(resource.skill);
            ScreenLog.Info($"Поселенец {DisplayName} повысил уровень навыка «{resource.skill.DisplayName()}» до {newLevel}");
        }
    }

    public void AssignToBuilding(BuildingInteractable building)
    {
        if (AssignedWorkplace != null && AssignedWorkplace != building)
            AssignedWorkplace.UnassignWorker(this);

        AssignedWorkplace = building;
        StopWork();
    }

    public void ClearWorkplace()
    {
        AssignedWorkplace = null;
        StopWork();
    }

    public void SetDisplayName(string newName)
    {
        settlerName = newName;
        name = newName;
    }

    public void SetStartCell(Vector2Int cell)
    {
        startCell = cell;
        CellPos = cell;
    }

    public void ApplySavedState(SettlerState s)
    {
        Id = s.id;
        settlerName = s.displayName;
        skills.Load(s.skills);
        skills.EnsureFor(race);

        if (s.hasTarget) pendingTargetCell = s.targetCell;
    }

    private void RestoreTarget(WorldMap map, Vector2Int cell)
    {
        Cell c = map.GetCell(cell);
        if (c == null || c.Occupant == null) return;

        ResourceNode node = c.Occupant.GetComponent<ResourceNode>();
        if (node != null) Mine(node);
    }

    private void Awake()
    {
        if (race == null) Debug.LogWarning($"Settler {name}: не назначена раса, навыки будут по умолчанию.");
        skills.EnsureFor(race);

        stats = new SettlerWorkStats();

        bodyRenderer = animator != null
            ? animator.GetComponentInChildren<SpriteRenderer>()
            : GetComponentInChildren<SpriteRenderer>();
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Update()
    {
        if (!EnsureInitialized()) return;

        switch (state)
        {
            case State.Idle: UpdateIdle(); break;
            case State.Moving: UpdateMoving(); break;
            case State.Mining: UpdateMining(); break;
        }
    }

    private void OnDestroy()
    {
        ReleaseTarget();
    }

    private bool EnsureInitialized()
    {
        if (initialized) return true;

        WorldMap map = WorldMap.Instance;
        if (map == null || map.Size == 0) return false;

        CellPos = startCell;
        transform.position = map.CellToWorld(CellPos);
        initialized = true;
        UpdateAnimator(false);

        if (pendingTargetCell.HasValue)
        {
            RestoreTarget(map, pendingTargetCell.Value);
            pendingTargetCell = null;
        }

        return true;
    }

    public bool ContainsPoint(Vector2 world, float padding)
    {
        if (bodyRenderer == null) return false;

        Bounds b = bodyRenderer.bounds;
        b.Expand(padding * 2f);
        return world.x >= b.min.x && world.x <= b.max.x && world.y >= b.min.y && world.y <= b.max.y;
    }

    public void SetSelected(bool selected)
    {
        if (selected && marker == null) CreateMarker();
        if (marker != null) marker.enabled = selected;
    }

    private void CreateMarker()
    {
        var go = new GameObject("SelectionMarker");
        go.transform.SetParent(transform, false);
        go.transform.localScale = new Vector3(0.8f, 0.8f, 1f);

        marker = go.AddComponent<SpriteRenderer>();
        marker.sprite = CellSprites.Diamond;
        marker.color = new Color(0.4f, 1f, 0.5f, 0.9f);

        if (System.Array.Exists(SortingLayer.layers, l => l.name == "Overlay"))
            marker.sortingLayerName = "Overlay";
        marker.sortingOrder = -1;
    }

    public bool MoveTo(Vector2Int goal)
    {
        if (!initialized) return false;

        Vector2Int from = GetPlanningStart();
        List<Vector2Int> newPath = Pathfinder.FindPath(WorldMap.Instance, from, goal);
        if (newPath == null)
        {
            ScreenLog.Error($"{DisplayName}: пути в клетку {goal} нет.");
            return false;
        }

        if (from != CellPos) newPath.Insert(0, from);

        StopWork();
        holdAutoWork = true;
        BeginPath(newPath);
        return true;
    }

    public bool Mine(ResourceNode node)
    {
        if (!initialized || node == null || node.IsDepleted) return false;

        if (!CanWork(node.Data))
        {
            ScreenLog.Info($"{DisplayName}: не умеет добывать «{node.Data.displayName}» " +
                      $"(нужен навык «{node.Data.skill.DisplayName()}» уровня {node.Data.requiredSkillLevel}).");
            return false;
        }

        if (node.ClaimedBy != null && node.ClaimedBy != this)
        {
            ScreenLog.Info($"{DisplayName}: этот ресурс уже добывает другой поселенец.");
            return false;
        }

        Vector2Int from = GetPlanningStart();
        List<Vector2Int> newPath = Pathfinder.FindPathToNeighbour(WorldMap.Instance, from, node.CellPos);
        if (newPath == null)
        {
            ScreenLog.Error($"{DisplayName}: к ресурсу не подойти.");
            return false;
        }

        if (from != CellPos) newPath.Insert(0, from);

        StopWork();
        if (JobBoard.Instance != null) JobBoard.Instance.Designate(node);
        node.ClaimedBy = this;
        targetNode = node;
        BeginPath(newPath);
        return true;
    }

    private Vector2Int GetPlanningStart()
    {
        if (state == State.Moving && pathIndex < path.Count) return path[pathIndex];
        return CellPos;
    }

    private void UpdateIdle()
    {
        if (HasAssignedWorkplace)
        {
            UpdateWorkplaceBehavior();
            return;
        }

        if (!autoWork || Time.time < nextJobCheck) return;
        nextJobCheck = Time.time + jobCheckInterval;

        JobBoard board = JobBoard.Instance;
        if (board == null) return;

        if (board.TryClaim(this, out ResourceNode node, out List<Vector2Int> newPath))
        {
            targetNode = node;
            BeginPath(newPath);
        }
    }

    private void UpdateWorkplaceBehavior()
    {
        BuildingInteractable b = AssignedWorkplace;
        if (b == null) return;

        if (b.IsAdjacent(CellPos))
        {
            b.TickWork(this, Time.deltaTime);
            return;
        }

        if (Time.time < nextJobCheck) return;
        nextJobCheck = Time.time + jobCheckInterval;

        List<Vector2Int> p = Pathfinder.FindPathToArea(WorldMap.Instance, CellPos, b.Origin, b.Footprint);
        if (p != null && p.Count > 0) BeginPath(p);
    }

    private void BeginPath(List<Vector2Int> newPath)
    {
        path = newPath;
        pathIndex = 0;

        if (path.Count == 0)
        {
            ArriveAtDestination();
            return;
        }

        state = State.Moving;
    }

    private void UpdateMoving()
    {
        if (TargetLost())
        {
            StopWork();
            return;
        }

        WorldMap map = WorldMap.Instance;
        float budget = MoveSpeed * Time.deltaTime;

        while (budget > 0f && pathIndex < path.Count)
        {
            // Путь строился раньше: пока шли, на нём могли что-то построить
            Cell next = map.GetCell(path[pathIndex]);
            if (next == null || !next.Walkable)
            {
                StopWork();
                return;
            }

            Vector3 target = map.CellToWorld(path[pathIndex]);
            Vector3 delta = target - transform.position;
            float dist = delta.magnitude;

            if (dist > 0.0001f) SetFacing(delta);

            if (dist <= budget)
            {
                transform.position = target;
                CellPos = path[pathIndex];
                pathIndex++;
                budget -= dist;
            }
            else
            {
                transform.position += delta / dist * budget;
                budget = 0f;
            }
        }

        if (pathIndex >= path.Count) ArriveAtDestination();
        else UpdateAnimator(true);
    }

    private void ArriveAtDestination()
    {
        path.Clear();
        pathIndex = 0;

        if (targetNode != null && !TargetLost())
        {
            SetFacing(targetNode.transform.position - transform.position);
            mineTimer = 0f;
            state = State.Mining;
        }
        else
        {
            ReleaseTarget();
            state = State.Idle;

            if (holdAutoWork)
            {
                nextJobCheck = Time.time + manualOverrideSeconds;
                holdAutoWork = false;
            }
        }

        UpdateAnimator(false);
    }

    private void UpdateMining()
    {
        if (TargetLost())
        {
            StopWork();
            return;
        }

        ResourceNodeData resource = targetNode.Data;
        lastResource = resource;
        float seconds = resource.GetWorkSeconds(SkillSpeed(resource));

        mineTimer += Time.deltaTime;
        if (mineTimer < seconds) return;
        mineTimer -= seconds;

        int taken = targetNode.Harvest(resource.yieldPerAction);
        if (taken > 0)
        {
            float bonus = race != null ? race.RollYieldMultiplier(resource.skill) : 1f;
            int amount = Mathf.Max(taken, Mathf.RoundToInt(taken * bonus));

            ResourceService.Add(resource.yieldType, amount);
            stats.Add(resource, amount);
            GainXp(resource);
        }

        if (targetNode.IsDepleted) StopWork();
    }

    private bool TargetLost()
    {
        return targetNode != null && (targetNode.IsDepleted || !targetNode.IsDesignated);
    }

    private void StopWork()
    {
        ReleaseTarget();
        mineTimer = 0f;
        path.Clear();
        pathIndex = 0;
        state = State.Idle;
        UpdateAnimator(false);
    }

    private void ReleaseTarget()
    {
        if (targetNode != null && JobBoard.Instance != null)
            JobBoard.Instance.Release(targetNode, this);

        targetNode = null;
    }

    private void SetFacing(Vector2 delta)
    {
        if (delta.sqrMagnitude < 0.000001f) return;

        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        int index = Mathf.RoundToInt(angle / 45f);
        index = (index % 8 + 8) % 8;
        facing = Dirs8[index];
    }

    private void UpdateAnimator(bool moving)
    {
        if (animator == null) return;

        animator.SetFloat(XHash, facing.x);
        animator.SetFloat(YHash, facing.y);
        animator.SetBool(IsMovingHash, moving);
    }

    private ResourceNodeData lastResource;

    public ResourceNodeData WorkResource => targetNode != null ? targetNode.Data : lastResource;

    public float GetSecondsPerAction(ResourceNodeData resource)
    {
        return resource.GetWorkSeconds(SkillSpeed(resource));
    }

    public float GetTheoreticalRate(ResourceNodeData resource)
    {
        if (resource == null || !CanWork(resource)) return 0f;

        float bonus = race != null ? race.GetExpectedYieldMultiplier(resource.skill) : 1f;
        return resource.yieldPerAction * bonus / GetSecondsPerAction(resource);
    }


    private void OnDrawGizmos()
    {
        if (!drawPath || !Application.isPlaying || WorldMap.Instance == null) return;

        Gizmos.color = Color.yellow;
        Vector3 prev = transform.position;
        for (int i = pathIndex; i < path.Count; i++)
        {
            Vector3 p = WorldMap.Instance.CellToWorld(path[i]);
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
    }
}