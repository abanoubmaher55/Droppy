using UnityEngine;

// Put on the root of every city made by City Builder.
// Cleanup only ever deletes objects that carry this component, never by name.
[DisallowMultipleComponent]
public class GeneratedCityMarker : MonoBehaviour
{
    public string generator = "CityBuilder v2";
    public string createdAt;
    public int seed;
    public int blocksX;
    public int blocksZ;
}
