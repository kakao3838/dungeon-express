using System.Collections.Generic;
using UnityEngine;

public sealed class MapPinMarker
{
    public string mapId;
    public int pinType;
    public float x;
    public float y;
}

public static class MapPinStore
{
    private static readonly List<MapPinMarker> pins = new List<MapPinMarker>();
    public static IReadOnlyList<MapPinMarker> Pins => pins;

    public static MapPinMarker Add(string mapId, int pinType, Vector2 normalizedPosition)
    {
        var pin = new MapPinMarker
        {
            mapId = mapId,
            pinType = pinType,
            x = Mathf.Clamp01(normalizedPosition.x),
            y = Mathf.Clamp01(normalizedPosition.y)
        };
        pins.Add(pin);
        return pin;
    }

    public static void Remove(MapPinMarker pin) => pins.Remove(pin);
}
