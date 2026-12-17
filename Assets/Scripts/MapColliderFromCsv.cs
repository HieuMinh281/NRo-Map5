using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class MapColliderFromCsv : MonoBehaviour
{
    [SerializeField] private MapProfile mapProfile;
    [SerializeField] private string mapId = "0";
    [SerializeField] private TextAsset tilesCsv;
    [SerializeField] private bool stripBorderWalls = true;
    [SerializeField] private bool createBoundaryWalls = true;
    [SerializeField] private string groundLayerName = "Default";
    [SerializeField] private int[] nonSolidTileIds = { 0, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 35, 36, 38 };

    private const string ResourcePathFormat = "MapData/{0}_Tiles";
    private const string GeneratedRootName = "GeneratedColliders";

    private Vector2[] GroundSurface => mapProfile != null ? mapProfile.groundSurface : null;

    public bool TryPlaceAboveSurface(Vector3 position, float clearance, out Vector3 placed)
    {
        placed = position;
        Vector2[] points = GroundSurface;
        if (points == null || points.Length < 2)
            return false;

        Vector3 local = transform.InverseTransformPoint(position);
        local.x = Mathf.Clamp(local.x, points[0].x, points[^1].x);
        for (int i = 1; i < points.Length; i++)
        {
            Vector2 from = points[i - 1];
            Vector2 to = points[i];
            bool beforeEnd = i == points.Length - 1 ? local.x <= to.x : local.x < to.x;
            if (from.x >= to.x || local.x < from.x || !beforeEnd)
                continue;

            float fraction = Mathf.InverseLerp(from.x, to.x, local.x);
            local.y = Mathf.Lerp(from.y, to.y, fraction);
            placed = transform.TransformPoint(local) + Vector3.up * clearance;
            return true;
        }

        return false;
    }

    private void Start()
    {
        BuildColliders();
    }

    [ContextMenu("Build Colliders Now")]
    public void BuildColliders()
    {
        if (mapProfile == null)
            mapProfile = Resources.Load<MapProfile>($"MapData/MapProfile_{mapId}");

        SpriteRenderer mapRenderer = GetComponent<SpriteRenderer>();
        if (mapProfile != null && mapProfile.mapSprite != null)
            mapRenderer.sprite = mapProfile.mapSprite;

        if (tilesCsv == null)
            tilesCsv = mapProfile != null && mapProfile.tilesCsv != null
                ? mapProfile.tilesCsv
                : Resources.Load<TextAsset>(string.Format(ResourcePathFormat, mapProfile != null ? mapProfile.mapId : mapId));

        if (tilesCsv == null)
        {
            Debug.LogError("CSV not found. Add a MapProfile or put <mapId>_Tiles.csv in Assets/Resources/MapData/.", this);
            return;
        }

        if (!TryParseCsv(tilesCsv.text, out int[,] grid, out int width, out int height))
        {
            Debug.LogError("Could not parse the map CSV. Expected a header row followed by y,tile0,tile1,... rows.", this);
            return;
        }

        if (mapRenderer.sprite == null)
        {
            Debug.LogError("Map SpriteRenderer has no sprite assigned.", this);
            return;
        }

        Transform previous = transform.Find(GeneratedRootName);
        if (previous != null)
        {
            if (Application.isPlaying)
            {
                previous.gameObject.SetActive(false);
                Destroy(previous.gameObject);
            }
            else
                DestroyImmediate(previous.gameObject);
        }

        GameObject root = new GameObject(GeneratedRootName);
        root.transform.SetParent(transform, false);
        Rigidbody2D staticBody = root.AddComponent<Rigidbody2D>();
        staticBody.bodyType = RigidbodyType2D.Static;
        CompositeCollider2D composite = root.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Outlines;
        composite.generationType = CompositeCollider2D.GenerationType.Synchronous;

        int layer = LayerMask.NameToLayer(groundLayerName);
        if (layer < 0)
        {
            Debug.LogWarning($"Layer '{groundLayerName}' does not exist; using Default.", this);
            layer = 0;
        }

        bool shouldStripBorders = mapProfile != null ? mapProfile.stripBorderWalls : stripBorderWalls;
        int startX = shouldStripBorders ? 1 : 0;
        int endX = shouldStripBorders ? width - 2 : width - 1;
        int startY = 0;
        int endY = shouldStripBorders ? height - 2 : height - 1;
        int visibleColumns = endX - startX + 1;
        int visibleRows = endY - startY + 1;

        if (visibleColumns <= 0 || visibleRows <= 0)
        {
            Debug.LogError("CSV dimensions are too small to strip border cells.", this);
            DestroyGeneratedRoot(root);
            return;
        }

        Bounds bounds = mapRenderer.bounds;
        float cellWidth = bounds.size.x / visibleColumns;
        float cellHeight = bounds.size.y / visibleRows;
        int[] ignoredTileIds = mapProfile != null ? mapProfile.nonSolidTileIds : nonSolidTileIds;
        HashSet<int> nonSolid = new HashSet<int>(ignoredTileIds ?? System.Array.Empty<int>());
        float surfaceOffset = mapProfile != null ? mapProfile.groundOffsetY : -0.3f;

        if (GroundSurface is { Length: >= 2 } surface)
            CreateContinuousGround(root.transform, surface, bounds, layer);
        else
            CreateTileGround();

        if (mapProfile != null && mapProfile.floatingPlatforms != null)
        {
            int index = 0;
            foreach (Bounds platform in mapProfile.floatingPlatforms)
            {
                var ledge = new GameObject($"Ground_Platform_{++index}");
                ledge.layer = layer;
                ledge.transform.SetParent(root.transform, false);
                ledge.transform.localPosition = platform.center;
                var box = ledge.AddComponent<BoxCollider2D>();
                box.size = platform.size;
                box.compositeOperation = Collider2D.CompositeOperation.Merge;
            }
        }

        if (createBoundaryWalls)
        {
            CreateBoundaryWall(root.transform, "Wall_Left", bounds.min.x - cellWidth * 0.5f,
                bounds.center.y, cellWidth, bounds.size.y + 4f, layer);
            CreateBoundaryWall(root.transform, "Wall_Right", bounds.max.x + cellWidth * 0.5f,
                bounds.center.y, cellWidth, bounds.size.y + 4f, layer);
        }

        Debug.Log($"Built map colliders for {name}: {root.transform.childCount} collider objects.", this);

        void CreateTileGround()
        {
            for (int y = startY; y <= endY; y++)
            {
                int runStart = -1;
                for (int x = startX; x <= endX + 1; x++)
                {
                    bool solid = x <= endX && !nonSolid.Contains(grid[y, x]);
                    if (solid && runStart < 0)
                        runStart = x;
                    else if (!solid && runStart >= 0)
                    {
                        CreateRowBox(root.transform, runStart, x - 1, y, startX, visibleRows,
                            bounds, cellWidth, cellHeight, surfaceOffset, layer);
                        runStart = -1;
                    }
                }
            }
        }
    }

    private void CreateContinuousGround(Transform root, Vector2[] surface, Bounds bounds, int layer)
    {
        GameObject ground = new GameObject("Ground Surface");
        ground.transform.SetParent(root, false);
        ground.layer = layer;

        float bottom = transform.InverseTransformPoint(bounds.min).y;
        var points = new Vector2[surface.Length + 2];
        System.Array.Copy(surface, points, surface.Length);
        points[^2] = new Vector2(surface[^1].x, bottom);
        points[^1] = new Vector2(surface[0].x, bottom);

        var collider = ground.AddComponent<PolygonCollider2D>();
        collider.points = points;
        collider.compositeOperation = Collider2D.CompositeOperation.Merge;
    }

    private void CreateRowBox(Transform root, int x1, int x2, int y, int startX,
        int visibleRows, Bounds bounds, float cellWidth, float cellHeight, float surfaceOffset, int layer)
    {
        int count = x2 - x1 + 1;
        int visibleX = x1 - startX;
        int visibleY = (visibleRows - 1) - y;
        float worldX = bounds.min.x + (visibleX + count * 0.5f) * cellWidth;
        float worldY = bounds.min.y + (visibleY + 0.5f) * cellHeight + surfaceOffset;

        GameObject boxObject = new GameObject($"Ground_y{y}_x{x1}-{x2}");
        boxObject.layer = layer;
        boxObject.transform.SetParent(root, true);
        boxObject.transform.position = new Vector3(worldX, worldY, transform.position.z);
        BoxCollider2D box = boxObject.AddComponent<BoxCollider2D>();
        box.size = new Vector2(count * cellWidth, cellHeight);
        box.compositeOperation = Collider2D.CompositeOperation.Merge;
    }

    private void CreateBoundaryWall(Transform root, string objectName, float x, float y,
        float width, float height, int layer)
    {
        GameObject wall = new GameObject(objectName);
        wall.layer = layer;
        wall.transform.SetParent(root, true);
        wall.transform.position = new Vector3(x, y, transform.position.z);
        BoxCollider2D box = wall.AddComponent<BoxCollider2D>();
        box.size = new Vector2(width, height);
        box.compositeOperation = Collider2D.CompositeOperation.Merge;
    }

    private void DestroyGeneratedRoot(GameObject root)
    {
        if (Application.isPlaying)
            Destroy(root);
        else
            DestroyImmediate(root);
    }

    private static bool TryParseCsv(string text, out int[,] grid, out int width, out int height)
    {
        grid = null;
        width = 0;
        height = 0;
        string[] lines = text.TrimStart('\uFEFF').Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
            return false;

        string[] header = lines[0].Split(',');
        width = header.Length - 1;
        height = lines.Length - 1;
        if (width <= 0 || height <= 0)
            return false;

        grid = new int[height, width];
        for (int y = 0; y < height; y++)
        {
            string[] columns = lines[y + 1].Split(',');
            if (columns.Length < width + 1)
                return false;
            for (int x = 0; x < width; x++)
            {
                if (!int.TryParse(columns[x + 1].Trim(), out grid[y, x]))
                    return false;
            }
        }
        return true;
    }
}
