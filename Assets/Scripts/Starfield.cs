using UnityEngine;

// Sternenhimmel: einmal beim Start ein paar tausend feste Lichtpunkte weit weg rund um den Planeten.
public class Starfield : MonoBehaviour
{
    [SerializeField] int count = 2500;
    [SerializeField] float distance = 1100f; // innerhalb der Kamera-Sichtweite (1500 m)

    void Start()
    {
        var ps = gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.maxParticles = count;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        var emission = ps.emission;
        emission.enabled = false;

        // shortcut: Shader.Find zur Laufzeit, für den Steam-Build später ein Material-Asset verwenden
        GetComponent<ParticleSystemRenderer>().sharedMaterial =
            new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));

        for (int i = 0; i < count; i++)
        {
            float b = Random.Range(0.4f, 1f);
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = transform.position + Random.onUnitSphere * distance,
                startSize = Random.Range(0.8f, 2.6f),
                startLifetime = 1e6f, // bleibt für immer
                startColor = new Color(b, b, b * Random.Range(0.9f, 1.1f)),
            }, 1);
        }
    }
}
