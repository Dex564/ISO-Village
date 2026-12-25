using UnityEngine;
using UnityEngine.Tilemaps;

public class WorldGenerator : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private WorldMap map;
    [SerializeField] private Tilemap groundTilemap;
    [SerializeField] private Transform resourcesParent;

    [Header("Земля")]
    [SerializeField] private TileBase[] grassTiles = new TileBase[2];
    [SerializeField, Range(0.05f, 0.3f)] private float grassNoiseScale = 0.12f;
    [SerializeField, Range(0f, 1f)] private float grassVariantThreshold = 0.55f;

    [Header("Камни")]
    [SerializeField] private GameObject stonePrefab;
    [SerializeField] private ResourceNodeData stoneData;
    [SerializeField, Range(0f, 1f)] private float stoneChance = 0.35f;

    [Header("Разброс камней")]
    [SerializeField, Range(0.05f, 0.3f)] private float stoneNoiseScale = 0.1f;
    [SerializeField, Range(0f, 1f)] private float stoneNoiseThreshold = 0.6f;
    [SerializeField] private CellAnchor stoneAnchor = CellAnchor.Center;
    [SerializeField, Range(0f, 0.25f)] private float stoneJitter = 0f;

    [Header("Кусты с ягодами")]
    [SerializeField] private GameObject berryBushPrefab;
    [SerializeField] private ResourceNodeData berryBushData;
    [SerializeField, Range(0f, 1f)] private float berryChance = 0.04f;

    [Header("Деревья")]
    [SerializeField] private GameObject treePrefab;
    [SerializeField] private ResourceNodeData treeData;
    [SerializeField, Range(0f, 1f)] private float treeChance = 0.04f;

    [Header("Карта")]
    [SerializeField] private int size = 64;
    [SerializeField] private bool useRandomSeed = true;

    [Header("Стартовая зона")]
    [SerializeField] private int startRadius = 20;

    public event System.Action OnWorldGenerated;

    private const int SaltStoneChance = 101;
    private const int SaltStoneJitterX = 102;
    private const int SaltStoneJitterY = 103;
    private const int SaltStonePool = 104;

    private const int SaltBerryChance = 201;
    private const int SaltBerryPool = 202;

    private const int SaltTreeChance = 301;
    private const int SaltTreePool = 302;

    private struct NoiseSettings
    {
        public bool enabled;
        public Vector2 offset;
        public float scale;
        public float threshold;
    }

    private struct JitterSettings
    {
        public bool enabled;
        public float amount;
        public int saltX;
        public int saltY;
        public Vector2 baseOffset;
    }

    private int currentSeed;

    [ContextMenu("Generate")]
    public void Generate(int seed)
    {

        if (useRandomSeed && string.IsNullOrEmpty(SaveManager.CurrentWorldId))
        {
            seed = Random.Range(0, 1000000);
            SaveManager.Current.seed = seed;
        }
        Debug.Log($"WorldGenerator: seed = {seed}");
        currentSeed = seed;

        Clear();

        var rng = new System.Random(seed);
        Vector2 grassOffset = RandomOffset(rng);
        Vector2 stoneOffset = RandomOffset(rng);

        map.Init(size);
        FillCells(grassOffset);
        PaintGround();
        PlaceStones(stoneOffset);
        PlaceBerryBushes();
        PlaceTrees();

        OnWorldGenerated?.Invoke();
    }
    

    private void FillCells(Vector2 offset)
    {
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2Int pos = map.Origin + new Vector2Int(x, y);
                float n = Mathf.PerlinNoise(offset.x + x * grassNoiseScale, offset.y + y * grassNoiseScale);
                int variant = n > grassVariantThreshold ? 1 : 0;
                map.SetCell(new Cell(pos, TerrainType.Grass, variant));
            }
        }
    }

    private void PaintGround()
    {
        var tiles = new TileBase[size * size];
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Cell cell = map.GetCell(map.Origin + new Vector2Int(x, y));
                tiles[x + y * size] = grassTiles[cell.GroundVariant];
            }
        }
        groundTilemap.SetTilesBlock(new BoundsInt(map.Origin.x, map.Origin.y, 0, size, size, 1), tiles);
    }

    private void PlaceResources(
        GameObject prefab,
        ResourceNodeData data,
        string displayName,
        float chance,
        int saltChance,
        int saltPool,
        float minDistanceFromCenter,
        NoiseSettings noise = default,
        JitterSettings jitter = default)
    {
        if (prefab == null || data == null) return;

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2Int pos = map.Origin + new Vector2Int(x, y);
                if (MaxDistanceFromCenter(pos) <= minDistanceFromCenter) continue;

                if (noise.enabled)
                {
                    float n = Mathf.PerlinNoise(
                        noise.offset.x + x * noise.scale,
                        noise.offset.y + y * noise.scale);
                    if (n < noise.threshold) continue;
                }

                if (SeededRandom.Value01(currentSeed, pos, saltChance) > chance) continue;

                Cell cell = map.GetCell(pos);
                if (cell == null || !cell.Buildable || HasOccupiedNeighbour(pos)) continue;

                Vector2 worldOffset = jitter.baseOffset;
                if (jitter.enabled && jitter.amount > 0f)
                {
                    float jx = SeededRandom.Value01(currentSeed, pos, jitter.saltX) * 2f - 1f;
                    float jy = SeededRandom.Value01(currentSeed, pos, jitter.saltY) * 2f - 1f;
                    worldOffset += new Vector2(jx, jy) * jitter.amount;
                }

                GameObject instance = Instantiate(prefab, map.CellToWorld(pos, worldOffset), Quaternion.identity, resourcesParent);
                instance.name = $"{displayName} {pos.x},{pos.y}";

                int pool = SeededRandom.Range(currentSeed, pos, saltPool, data.minPool, data.maxPool);
                ResourceNode node = instance.GetComponent<ResourceNode>();
                if (node == null) node = instance.AddComponent<ResourceNode>();
                node.Init(data, pos, pool);

                cell.Occupant = instance;
            }
        }
    }

    private void PlaceBerryBushes()
    {
        PlaceResources(
            berryBushPrefab,
            berryBushData,
            "BerryBush",
            berryChance,
            SaltBerryChance,
            SaltBerryPool,
            startRadius / 2f);
    }

    private void PlaceTrees()
    {
        PlaceResources(
            treePrefab,
            treeData,
            "Tree",
            treeChance,
            SaltTreeChance,
            SaltTreePool,
            startRadius * 2f);
    }

    private void PlaceStones(Vector2 offset)
    {
        PlaceResources(
            stonePrefab,
            stoneData,
            "Stone",
            stoneChance,
            SaltStoneChance,
            SaltStonePool,
            startRadius,
            noise: new NoiseSettings
            {
                enabled = true,
                offset = offset,
                scale = stoneNoiseScale,
                threshold = stoneNoiseThreshold
            },
            jitter: new JitterSettings
            {
                enabled = true,
                amount = stoneJitter,
                saltX = SaltStoneJitterX,
                saltY = SaltStoneJitterY,
                baseOffset = stoneAnchor.ToOffset()
            });
    }

    private bool HasOccupiedNeighbour(Vector2Int pos)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                Cell c = map.GetCell(pos + new Vector2Int(dx, dy));
                if (c != null && c.IsOccupied) return true;
            }
        }
        return false;
    }

    private static int MaxDistanceFromCenter(Vector2Int pos)
    {
        return Mathf.Max(Mathf.Abs(pos.x), Mathf.Abs(pos.y));
    }

    private static Vector2 RandomOffset(System.Random rng)
    {
        return new Vector2(rng.Next(0, 10000), rng.Next(0, 10000));
    }

    [ContextMenu("Clear")]
    private void Clear()
    {
        groundTilemap.ClearAllTiles();
        for (int i = resourcesParent.childCount - 1; i >= 0; i--)
            DestroyImmediate(resourcesParent.GetChild(i).gameObject);
    }
}