using UnityEngine;
using UnityEngine.InputSystem;

// Laufen auf einer Kugel: Die Schwerkraft zeigt zur Planetenmitte und wird mit der Entfernung schwächer.
// Leertaste = springen, Shift halten = Jetpack in Blickrichtung (unbegrenzt), V = Ich-/Third-Person.
// Kamera dreht mit voller Bildrate (Update), die Physik folgt ihr im FixedUpdate – so ruckelt nichts.
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlanetPlayer : MonoBehaviour
{
    [SerializeField] Transform camPivot; // wird beim Start vom Spieler gelöst und folgt ihm
    [SerializeField] Transform cam;
    [SerializeField] Transform model;    // sichtbare Figur, neigt sich in Flugrichtung
    [SerializeField] Transform hand;             // hält das Werkzeug
    [SerializeField] Transform shoulderMount;    // Hand-Platz in Third Person (an der Figur)
    [SerializeField] Transform firstPersonMount; // Hand-Platz in der Ich-Perspektive (an der Kamera)
    [SerializeField] Light headlamp;             // Stirnlampe, L = an/aus
    [SerializeField] Transform planet;
    [SerializeField] float planetRadius = 50f;
    [SerializeField] float surfaceGravity = 6f;
    [SerializeField] float moveSpeed = 6f;
    [SerializeField] float jumpSpeed = 5f;
    [SerializeField] float airAccel = 4f;
    [SerializeField] float jetSpeed = 12f;
    [SerializeField] float jetAccel = 18f;
    [SerializeField] float diveBonus = 0.8f; // +80% Tempo, wenn man direkt auf den Mars zufliegt
    [SerializeField] float maxTilt = 100f;
    [SerializeField] float tiltSmoothing = 8f;
    [SerializeField] float mouseSensitivity = 0.1f;
    [SerializeField] float thirdPersonDistance = 5f;

    public float JetSpeed { get => jetSpeed; set => jetSpeed = value; }

    Rigidbody rb;
    Miner miner;
    Quaternion heading; // Blickrichtung ohne Neigung, "oben" = weg vom Planeten
    float pitch;
    float shake;
    bool grounded, jumpRequested, thirdPerson = true, showingFirstPerson;

    // Kurzes Kamera-Rucken, z. B. beim Zuschlagen
    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    // Im Shop: Spieler steht still und fliegt nicht weiter
    public void SetFrozen(bool frozen)
    {
        if (frozen)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.isKinematic = frozen;
        enabled = !frozen;
    }

    Vector3 Up => (transform.position - planet.position).normalized;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        miner = GetComponent<Miner>();
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        heading = transform.rotation;
        camPivot.SetParent(null, true);
        Cursor.lockState = CursorLockMode.Locked;
    }

    void OnDestroy()
    {
        if (camPivot != null) Destroy(camPivot.gameObject);
    }

    void OnDisable() => jumpRequested = false;

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        Vector2 look = mouse.delta.ReadValue() * mouseSensitivity;
        heading = Quaternion.FromToRotation(heading * Vector3.up, Up) * heading;
        heading *= Quaternion.Euler(0f, look.x, 0f);
        pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);

        if (grounded && kb.spaceKey.wasPressedThisFrame) jumpRequested = true;
        if (kb.vKey.wasPressedThisFrame)
        {
            thirdPerson = !thirdPerson;
        }
        if (kb.lKey.wasPressedThisFrame) headlamp.enabled = !headlamp.enabled;

        if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
    }

    void LateUpdate()
    {
        // Kamera: folgt der (interpolierten) Spielerposition, hinter dem Kopf, nicht durch Wände
        camPivot.SetPositionAndRotation(transform.position + Up * 1.6f, heading * Quaternion.Euler(pitch, 0f, 0f));
        float dist = thirdPerson ? thirdPersonDistance : 0f;
        Vector3 back = -camPivot.forward;
        if (dist > 0f && Physics.SphereCast(camPivot.position, 0.25f, back, out var hit, dist,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            dist = Mathf.Max(0f, hit.distance - 0.1f);

        // Ist es hinter dem Spieler zu eng, rutscht die Kamera in den Kopf -> dann wie Ich-Perspektive zeigen
        bool fp = !thirdPerson || dist < (showingFirstPerson ? 1.5f : 1f); // Abstand-Lücke verhindert Flackern
        if (fp != showingFirstPerson)
        {
            showingFirstPerson = fp;
            hand.SetParent(fp ? firstPersonMount : shoulderMount, false); // Werkzeug wandert zur Kamera
            model.gameObject.SetActive(!fp);                              // eigene Figur ausblenden
            if (miner != null) miner.FirstPersonView = fp;                // andere Haltung im Bild
        }

        shake = Mathf.Lerp(shake, 0f, 1f - Mathf.Exp(-15f * Time.deltaTime));
        cam.SetPositionAndRotation(camPivot.position + back * dist + Random.insideUnitSphere * shake, camPivot.rotation);

        // Figur neigt sich in Bewegungsrichtung – je schneller, desto stärker
        Quaternion tilt = Quaternion.identity;
        Vector3 localVel = transform.InverseTransformDirection(rb.linearVelocity);
        if (!grounded && localVel.magnitude > 1f)
        {
            Vector3 dir = localVel.normalized;
            Vector3 axis = Vector3.Cross(Vector3.up, dir);
            float angle = Mathf.Min(Vector3.Angle(Vector3.up, dir), maxTilt) * Mathf.Clamp01(localVel.magnitude / jetSpeed);
            if (axis.sqrMagnitude > 0.001f) tilt = Quaternion.AngleAxis(angle, axis.normalized); // nach unten: Füsse voran, keine Neigung
        }
        model.localRotation = Quaternion.Slerp(model.localRotation, tilt, 1f - Mathf.Exp(-tiltSmoothing * Time.deltaTime));
    }

    void FixedUpdate()
    {
        var kb = Keyboard.current;
        Vector3 toPlayer = rb.position - planet.position;
        float r = toPlayer.magnitude;
        Vector3 up = toPlayer / r;

        // Körper schaut in Kamerarichtung, steht senkrecht zur Planetenoberfläche
        Vector3 fwd = Vector3.ProjectOnPlane(heading * Vector3.forward, up);
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(rb.rotation * Vector3.forward, up);
        Quaternion rot = Quaternion.LookRotation(fwd, up);
        rb.MoveRotation(rot);

        grounded = Physics.SphereCast(rb.position + up * 0.6f, 0.35f, -up, out _, 0.35f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float x = 0f, z = 0f;
        bool jet = false;
        if (kb != null)
        {
            x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
            z = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0);
            jet = kb.leftShiftKey.isPressed;
        }
        Vector3 wish = (rot * Vector3.right * x + rot * Vector3.forward * z).normalized;

        Vector3 vel = rb.linearVelocity;
        if (jet)
        {
            // Jetpack: fliegt dorthin, wo die Kamera hinschaut – Richtung Mars schneller (Sturzflug)
            float boost = 1f + diveBonus * Mathf.Max(0f, Vector3.Dot(cam.forward, -up));
            vel = Vector3.MoveTowards(vel, cam.forward * jetSpeed * boost, jetAccel * boost * Time.fixedDeltaTime);
        }
        else if (grounded)
        {
            Vector3 vertical = Vector3.Project(vel, up);
            Vector3 tangential = Vector3.MoveTowards(vel - vertical, wish * moveSpeed, 40f * Time.fixedDeltaTime);
            if (jumpRequested) vertical = up * jumpSpeed;
            vel = tangential + vertical;
        }
        else
        {
            vel += wish * airAccel * Time.fixedDeltaTime; // im All bleibt der Schwung erhalten
        }
        jumpRequested = false;
        rb.linearVelocity = vel;

        // Schwerkraft nimmt mit dem Quadrat der Entfernung ab (beim Jetpack-Fliegen aus)
        if (!jet)
        {
            float g = surfaceGravity * Mathf.Pow(planetRadius / Mathf.Max(r, planetRadius), 2f);
            rb.AddForce(-up * g, ForceMode.Acceleration);
        }
    }
}
