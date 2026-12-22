using UnityEngine;
using Football.Match.Core;

/// <summary>
/// Moves one player with the input device instead of the AI. The chosen player is driven directly, the
/// ball is carried when it is within reach, and the rest of the team keeps playing, so direct control
/// happens inside the same match and the same engine rather than in a separate demo.
/// </summary>
public class DirectControl : MonoBehaviour
{
    public MatchRuntimeDriver Driver;
    public bool HomeSide = true;
    public int PlayerIndex = 9;          // an attacker, so the ball is usually near
    public float Speed = 7.5f;           // metres per second
    public float TouchReach = 1.2f;

    public bool UseScripted;                 // the capture run has no keyboard
    public Vector3 ScriptedInput;

    Vector3 _input;
    bool _active;

    public void SetActive(bool on) { _active = on; }

    public Vector3 ControlledPosition()
    {
        if (Driver == null || Driver.State == null) return Vector3.zero;
        TeamState team = HomeSide ? Driver.State.Home : Driver.State.Away;
        if (PlayerIndex < 0 || PlayerIndex >= team.Players.Length) return Vector3.zero;
        PlayerState p = team.Players[PlayerIndex];
        return new Vector3(p.Position.X, p.Position.Y, p.Position.Z);
    }

    void Update()
    {
        if (!_active || Driver == null || Driver.State == null) return;

        _input = UseScripted ? ScriptedInput : ReadInput();
        if (_input.sqrMagnitude < 0.0001f) return;

        MatchState s = Driver.State;
        TeamState team = HomeSide ? s.Home : s.Away;
        if (PlayerIndex < 0 || PlayerIndex >= team.Players.Length) return;

        PlayerState p = team.Players[PlayerIndex];
        float step = Speed * Time.deltaTime;
        Vec3 next = new Vec3(p.Position.X + _input.x * step, p.Position.Y, p.Position.Z + _input.z * step);
        p.Position = next;
        p.Facing = Mathf.Atan2(_input.x, _input.z);

        // Carry the ball when it is at the player's feet.
        float dx = s.Ball.Position.X - next.X;
        float dz = s.Ball.Position.Z - next.Z;
        if (Mathf.Sqrt(dx * dx + dz * dz) < TouchReach)
        {
            s.Ball.Position = new Vec3(next.X + _input.x * 0.6f, s.Ball.Position.Y, next.Z + _input.z * 0.6f);
        }
    }

    Vector3 ReadInput()
    {
        float x = 0f, z = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z += 1f;

        if (Input.touchCount > 0)
        {
            Touch t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                Vector2 d = t.deltaPosition / Mathf.Max(1f, Screen.dpi);
                x += Mathf.Clamp(d.x * 40f, -1f, 1f);
                z += Mathf.Clamp(d.y * 40f, -1f, 1f);
            }
        }

        Vector3 v = new Vector3(x, 0f, z);
        return v.sqrMagnitude > 1f ? v.normalized : v;
    }
}
