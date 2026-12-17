using System;
using UnityEngine;

[CreateAssetMenu(fileName = "MapProfile", menuName = "Game/Map Profile")]
public class MapProfile : ScriptableObject
{
    public string mapId = "0";
    public Sprite mapSprite;
    public TextAsset tilesCsv;
    public bool stripBorderWalls = true;
    public int[] nonSolidTileIds = { 0, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 35, 36, 38 };
    public float groundOffsetY = -0.3f;
    // Ground outline in map-local space. Consecutive points at the same X form a vertical step.
    public Vector2[] groundSurface = Array.Empty<Vector2>();
    // Floating ledges in map-local units, centered on each solid rectangle.
    public Bounds[] floatingPlatforms = Array.Empty<Bounds>();
    public MapWaypoint[] transitionWaypoints = Array.Empty<MapWaypoint>();
}

[Serializable]
public struct MapWaypoint
{
    public string destinationMapId;
    public Vector2 position;
}
