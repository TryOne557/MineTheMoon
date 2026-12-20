using UnityEngine;
using UnityEngine.InputSystem;

// Laufen auf einer Kugel: Die Schwerkraft zeigt zur Mondmitte und wird mit der Entfernung schwächer.
// Leertaste = springen, Shift halten = Jetpack in Blickrichtung (unbegrenzt), V = Ich-/Third-Person.
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlanetPlayer : MonoBehaviour
{
    [SerializeField] Transform camPivot; // Kopfhöhe, dreht hoch/runter
    [SerializeField] Transform cam;
    [SerializeField] Transform planet;
    [SerializeField] float planetRadius = 50f;
    [SerializeField] float surfaceGravity = 6f;
    [SerializeField] float moveSpeed = 6f;
    [SerializeField] float jumpSpeed = 5f;
    [SerializeField] float airAccel = 4f;
    [SerializeField] float jetSpeed = 12f;
    [SerializeField] float jetAccel = 15f;
    [SerializeField] float mouseSensitivity = 0.1f;
    [SerializeField] float thirdPersonDistance = 5f;

    public float JetSpeed { get => jetSpeed; set => jetSpeed = value; }

    Rigidbody rb;
    float pitch, yaw;
    bool grounded, jumpRequested, thirdPerson = true;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void OnDisable() => jumpRequested = false;

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        Vector2 look = mouse.delta.ReadValue() * mouseSensitivity;
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
        camPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);

        if (grounded && kb.spaceKey.wasPressedThisFrame) jumpRequested = true;
        if (kb.vKey.wasPressedThisFrame) thirdPerson = !thirdPerson;

        if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
    }

    void LateUpdate()
    {
        // Kamera hinter den Spieler, aber nicht durch Wände
        float dist = thirdPerson ? thirdPersonDistance : 0f;
        Vector3 back = -camPivot.forward;
        if (dist > 0f && Physics.SphereCast(camPivot.position, 0.25f, back, out var hit, dist,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            dist = Mathf.Max(0f, hit.distance - 0.1f);
        cam.SetPositionAndRotation(camPivot.position + back * dist, camPivot.rotation);
    }

    void FixedUpdate()
    {
        var kb = Keyboard.current;
        Vector3 toPlayer = rb.position - planet.position;
        float r = toPlayer.magnitude;
        Vector3 up = toPlayer / r;

        // An der Oberfläche ausrichten + Mausdrehung anwenden
        Quaternion rot = Quaternion.FromToRotation(rb.rotation * Vector3.up, up) * rb.rotation * Quaternion.Euler(0f, yaw, 0f);
        yaw = 0f;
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
            // Jetpack: fliegt dorthin, wo die Kamera hinschaut
            vel = Vector3.MoveTowards(vel, cam.forward * jetSpeed, jetAccel * Time.fixedDeltaTime);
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
