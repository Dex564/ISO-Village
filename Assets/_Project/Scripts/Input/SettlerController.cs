using UnityEngine;

// ПКМ: добыть, назначить на здание или идти. С Shift приказ встаёт в очередь.
// Стройка и выделение области забирают ПКМ раньше (для отмены).
[DefaultExecutionOrder(-20)]
public class SettlerController : MonoBehaviour
{
    [SerializeField] private Camera mainCamera;
    [Tooltip("0 = ЛКМ, 1 = ПКМ")]
    [SerializeField] private int orderMouseButton = 1;

    private void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
    }

    private void Update()
    {
        if (UiGate.Blocked) return;
        if (!Input.GetMouseButtonDown(orderMouseButton)) return;

        Settler settler = SelectionManager.Instance != null ? SelectionManager.Instance.Selected : null;
        if (settler == null || UiGate.PointerOverUi) return;

        WorldMap map = WorldMap.Instance;
        if (map == null || map.Size == 0) return;

        Vector2Int pos = map.WorldToCell(mainCamera.ScreenToWorldPoint(Input.mousePosition));
        Cell cell = map.GetCell(pos);
        if (cell == null || !UiGate.TryTakeRightClick()) return;

        bool queue = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        if (cell.Occupant != null)
        {
            if (cell.Occupant.TryGetComponent(out ResourceNode node))
            {
                if (queue) settler.QueueMine(node);
                else settler.Mine(node);
            }
            else if (cell.Occupant.TryGetComponent(out BuildingInteractable building))
            {
                Assign(settler, building);
            }
            return;
        }

        if (!cell.Walkable) return;

        if (queue) settler.QueueMove(pos);
        else settler.MoveTo(pos);
    }

    private static void Assign(Settler settler, BuildingInteractable building)
    {
        if (!building.CanAssignWorker)
        {
            ScreenLog.Info($"«{building.BuildingTitle}» не требует рабочего.");
            return;
        }
        if (building.AssignedWorker == settler) return;

        Settler previous = building.AssignedWorker;
        if (!building.AssignWorker(settler)) return;

        string replaced = previous != null ? $" вместо {previous.DisplayName}" : "";
        ScreenLog.Info($"{settler.DisplayName} назначен: {building.BuildingTitle}{replaced}.");
    }
}
