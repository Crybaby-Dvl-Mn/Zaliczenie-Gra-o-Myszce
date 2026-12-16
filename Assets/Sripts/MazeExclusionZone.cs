using UnityEngine;

/// <summary>
/// Strefa zakazu generacji labiryntu (np. obszar tutoriala przed KeyRoom_1).
/// Kazdy pokoj labiryntu, ktorego granice wchodza w te strefe, zostanie odrzucony przez generator.
/// </summary>
[ExecuteAlways]
public class MazeExclusionZone : MonoBehaviour
{
    [Header("Rozmiar strefy (jesli brak Collidera)")]
    [Tooltip("Rozmiar strefy wykluczenia w metrach (uzywany, gdy obiekt nie ma Collidera lub do podgladu)")]
    public Vector3 fallbackSize = new Vector3(30f, 10f, 30f);

    [Header("Wizualizacja")]
    public Color gizmoColor = new Color(1f, 0.2f, 0.2f, 0.25f);

    public Bounds GetWorldBounds()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            Bounds b = col.bounds;
            // Dla plaskiego Plane'a lub cienkiego triggera upewniamy sie, ze ma sensowna wysokosc Y
            if (b.size.y < 2f)
            {
                b.size = new Vector3(b.size.x, Mathf.Max(b.size.y, 10f), b.size.z);
            }
            return b;
        }

        return new Bounds(transform.position, fallbackSize);
    }

    public bool OverlapsRoom(Vector3 roomWorldCenter, float roomSize)
    {
        Bounds zoneBounds = GetWorldBounds();
        // Minimalny margines 0.5m, aby stykajace sie na granicy pokoje nie blokowaly sie przypadkowo
        float checkSize = Mathf.Max(1f, roomSize - 0.5f);
        Bounds roomBounds = new Bounds(
            new Vector3(roomWorldCenter.x, zoneBounds.center.y, roomWorldCenter.z),
            new Vector3(checkSize, zoneBounds.size.y, checkSize)
        );

        return zoneBounds.Intersects(roomBounds);
    }

    private void OnDrawGizmos()
    {
        Bounds b = GetWorldBounds();
        Gizmos.color = gizmoColor;
        Gizmos.DrawCube(b.center, b.size);

        Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.9f);
        Gizmos.DrawWireCube(b.center, b.size);
    }
}
