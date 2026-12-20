using System.Collections.Generic;
using UnityEngine;

// Verkaufsportal: Wer daneben steht, verkauft seinen Rucksack direkt – ohne zur Station zu fliegen.
public class Portal : MonoBehaviour
{
    public const float SellRadius = 3.5f;
    public static readonly List<Portal> All = new();

    Transform ring;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update() => ring.Rotate(0f, 0f, 60f * Time.deltaTime, Space.Self);

    public static void Create(Vector3 pos, Vector3 up)
    {
        var go = new GameObject("Portal");
        go.transform.SetPositionAndRotation(pos, Quaternion.FromToRotation(Vector3.up, up));
        var portal = go.AddComponent<Portal>();

        var metal = Placer.Mat(new Color(0.3f, 0.32f, 0.38f));
        var glow = Placer.Mat(new Color(0.7f, 0.3f, 1f), glow: true);

        Placer.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.1f, 0f), new Vector3(2.4f, 0.1f, 2.4f), metal);
        Placer.Part(PrimitiveType.Cube, go.transform, new Vector3(-1.1f, 1.4f, 0f), new Vector3(0.25f, 2.6f, 0.25f), metal);
        Placer.Part(PrimitiveType.Cube, go.transform, new Vector3(1.1f, 1.4f, 0f), new Vector3(0.25f, 2.6f, 0.25f), metal);

        // Leuchtende Scheibe zwischen den Säulen, dreht sich
        portal.ring = Placer.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 1.5f, 0f), new Vector3(1.9f, 0.03f, 1.9f), glow);
        portal.ring.localRotation = Quaternion.Euler(90f, 0f, 0f);

        var light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(go.transform, false);
        light.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        light.color = new Color(0.7f, 0.3f, 1f);
        light.range = 8f;
        light.intensity = 2f;
    }
}
