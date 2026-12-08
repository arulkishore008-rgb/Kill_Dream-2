using UnityEngine;

public class Wallrunning : MonoBehaviour
{
    [Header("Wallrunning")]
    public LayerMask Iswall;
    public LayerMask Isground;

    public float WallrunSpeed;
    public float Wallruntimer;
    public float wallStickForce;
    public float Wallrunforce;
    public float WallrunTime;
    public float MaxWallruntime;
    public float WallJumpupForce;
    public float WallJumpsideForce;

    [Header("Input")]

    private float horizontalinput;
    private float verticalinput;

    [Header("Detection")]

    public float Wallcheckdistance;
    public float Minjumpheight;
    private RaycastHit Isleftwallhit;
    private RaycastHit Isrightwallhit;
    public bool wallleft;
    public bool wallright;
    public bool IsWallrunning;

    private Rigidbody rb;
    private GrappleHook grapple;
    public Transform CamHolder;

    [Header("Exiting")]
    public bool exitingWall;
    public float exitingWalltime;
    public float exitingWallTimer;


    void Start()
    {
        rb = GetComponent<Rigidbody>();
        grapple = GetComponent<GrappleHook>();
    }

    void Update()
    {
        if (grapple != null && grapple.IsGrappling)
        {
            if (IsWallrunning) stopwallrun();
            return;
        }
        Checkforwall();

        if (IsWallrunning && Input.GetKeyDown(KeyCode.Space))
        {
            Walljump();
            return;
        }

        Statemachine();
    }

    private void FixedUpdate()
    {
        if (grapple != null && grapple.IsGrappling) return;
        if (IsWallrunning)
        {
            WallRunning();
        }
    }

    void Checkforwall()
    {
        wallleft = Physics.Raycast(CamHolder.position, -transform.right, out Isleftwallhit, Wallcheckdistance, Iswall);
        wallright = Physics.Raycast(CamHolder.position, transform.right, out Isrightwallhit, Wallcheckdistance, Iswall);

    }

    void Statemachine()
    {
        horizontalinput = Input.GetAxis("Horizontal");
        verticalinput = Input.GetAxis("Vertical");

        if (exitingWall)     // 1
        {
            if (IsWallrunning)
                stopwallrun();

            if (exitingWallTimer > 0)
                exitingWallTimer -= Time.deltaTime;

            else
                exitingWall = false;

        }

        if ((wallleft || wallright) && verticalinput > 0f && Aboveground() && !exitingWall)
        {
            if (!IsWallrunning)  // 2
            {
                StartWallrun();

            }

            //if (Input.GetKeyDown(KeyCode.Space))
            //{
            //    Walljump();
            //}

            if (Wallruntimer > 0)
                Wallruntimer -= Time.deltaTime;

            if (Wallruntimer <= 0 && IsWallrunning)
            {
                exitingWall = true;
                exitingWallTimer = exitingWalltime;
            }
        }

        else    // 3
        {
            if (IsWallrunning)
                stopwallrun();
        }
    }


    private void WallRunning()
    {
        rb.useGravity = false;

        Vector3 WallNormal = wallright
            ? Isrightwallhit.normal
            : Isleftwallhit.normal;

        Vector3 WallForward =
            Vector3.Cross(WallNormal, Vector3.up).normalized;

        if (Vector3.Dot(WallForward, transform.forward) < 0f)
        {
            WallForward = -WallForward;
        }

        Vector3 targetVelocity = WallForward * WallrunSpeed;

        Vector3 currentVelocity = new Vector3(
            rb.linearVelocity.x,
            0f,
            rb.linearVelocity.z);

        rb.linearVelocity = Vector3.MoveTowards(
            currentVelocity,
            targetVelocity,
            Wallrunforce * Time.fixedDeltaTime);

        if (!(wallleft && horizontalinput > 0) &&
            !(wallright && horizontalinput < 0))
        {
            rb.AddForce(
                -WallNormal * wallStickForce,
                ForceMode.Acceleration);
        }

        Debug.DrawRay(transform.position,
            WallNormal * 2f, Color.red);

        Debug.DrawRay(transform.position,
            WallForward * 2f, Color.green);
    }
    private bool Aboveground()
    {
        return !Physics.Raycast(transform.position, Vector3.down, Minjumpheight, Isground);
    }
    private void StartWallrun()
    {
        IsWallrunning = true;
        Wallruntimer = MaxWallruntime;
    }
    public void CancelWallrun()
    {
        if (IsWallrunning) stopwallrun();
    }

    void stopwallrun()
    {
        IsWallrunning = false;
        rb.useGravity = true;

    }

    void Walljump()
    {
        exitingWall = true;
        exitingWallTimer = exitingWalltime;

        stopwallrun();

        Vector3 WallNormal = wallright ? Isrightwallhit.normal : Isleftwallhit.normal;

        Vector3 WallForward = Vector3.Cross(WallNormal, transform.up);
        if ((transform.forward - WallForward).magnitude > (transform.forward - -WallForward).magnitude)
        {
            WallForward = -WallForward;
        }

        float keepSpeed = rb.linearVelocity.magnitude;

        rb.linearVelocity = Vector3.zero;

        Vector3 forcetoApply = (transform.up * WallJumpupForce) + (WallNormal * WallJumpsideForce) + (WallForward * keepSpeed);

        rb.AddForce(forcetoApply, ForceMode.Impulse);
    }
    private void OnDisable()
    {
        if (rb != null && IsWallrunning) stopwallrun();
    }

    private void OnDrawGizmos()
    {
        Debug.DrawRay(CamHolder.position, transform.right * Wallcheckdistance, Color.green);
        Debug.DrawRay(CamHolder.position, -transform.right * Wallcheckdistance, Color.green);
    }
}
