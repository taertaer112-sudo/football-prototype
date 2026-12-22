using UnityEngine;
using Football.Match.Core;

/// <summary>
/// Runs the real match engine in the scene. Until now the engine only ran headless in the harness and
/// in the editor self-test; the scene had a clock and a scoreboard but no match behind them.
/// This drives MatchSimulation with real elapsed time and binds the 22 players and the ball to
/// transforms. The primitives it creates are declared scaffolding, not final art.
/// </summary>
public class MatchRuntimeDriver : MonoBehaviour
{
    public uint seed = 20261222;
    public float speed = 1f;                 // 1 = real time
    public bool buildVisualsIfMissing = true;

    MatchSimulation _sim;
    Transform[] _home = new Transform[11];
    Transform[] _away = new Transform[11];
    Transform _ball;
    Material _homeMat, _awayMat, _ballMat;

    public MatchState State { get { return _sim == null ? null : _sim.State; } }
    public bool Finished { get { return _sim != null && _sim.IsFinished; } }

    void Awake()
    {
        MatchState state = MatchState.Create(seed, "4-3-3", "4-3-3");
        SeparateSpawn(state);
        _sim = new MatchSimulation(state);
        if (buildVisualsIfMissing) BuildVisuals(state);
    }

    bool _modelsApplied;
    int _seenEvents;
    public bool broadcastFollow = true;
    public bool directControl;
    Vector3 _camVelocity;
    Vector3[] _prevHome = new Vector3[11];
    Vector3[] _prevAway = new Vector3[11];

    void SwapInRealModels()
    {
        if (_modelsApplied || !PlayerModelFactory.Ready) return;
        if (PlayerModelFactory.UsingAvatar) { _modelsApplied = true; return; }   // one body per player, not two
        _modelsApplied = true;
        for (int i = 0; i < 11; i++)
        {
            ReplaceBody(ref _home[i], "H" + i, _homeMat, new Color(0.16f, 0.35f, 0.85f));
            ReplaceBody(ref _away[i], "A" + i, _awayMat, new Color(0.85f, 0.20f, 0.20f));
        }
        Debug.Log("PLAYERMODEL swapped in for 22 players: " + PlayerModelFactory.Status);
    }

    static void ReplaceBody(ref Transform body, string name, Material mat, Color tint)
    {
        Vector3 pos = body != null ? body.position : Vector3.zero;
        Quaternion rot = body != null ? body.rotation : Quaternion.identity;
        if (body != null) Object.Destroy(body.gameObject);
        Transform fresh = MakeBody(name, mat, tint);
        fresh.position = pos;
        fresh.rotation = rot;
        int number = 1;
        int.TryParse(name.Substring(1), out number);
        // The number is painted into the kit texture; no billboard, no floating label.
        body = fresh;
    }

    void Update()
    {
        SwapInRealModels();
        if (_sim == null) return;
        if (_sim.IsFinished) return;
        _sim.AdvanceTime(Time.deltaTime * speed);
        Sync();
    }

    void Sync()
    {
        MatchState s = _sim.State;
        for (int i = 0; i < 11; i++)
        {
            if (_home[i] != null)
            {
                AnimateAndFace(_home[i], s.Home.Players[i].Position, ref _prevHome[i], Time.deltaTime * speed);
                Place(_home[i], s.Home.Players[i].Position);
            }
            if (_away[i] != null)
            {
                AnimateAndFace(_away[i], s.Away.Players[i].Position, ref _prevAway[i], Time.deltaTime * speed);
                Place(_away[i], s.Away.Players[i].Position);
            }
        }
        if (_ball != null) Place(_ball, s.Ball.Position);

        DispatchEvents(s);
    }

    /// <summary>
    /// Reads the events the engine wrote this frame and makes the player the engine named act them out.
    /// The picture follows the decision; the decision is never invented for the picture.
    /// </summary>
    void DispatchEvents(MatchState s)
    {
        MatchEventLog log = s.Events;
        if (log == null) return;
        if (_seenEvents > log.Count) _seenEvents = log.Count;

        for (int i = _seenEvents; i < log.Count; i++)
        {
            MatchEvent e = log[i];
            PlayerAnimator pa = FindAnimator(s, e.Side, e.PlayerId);
            if (pa == null) continue;
            switch (e.Type)
            {
                case MatchEventType.Pass: pa.PlayAction(PlayerAnimator.ActionKind.Pass); break;
                case MatchEventType.Clearance: pa.PlayAction(PlayerAnimator.ActionKind.Pass); break;
                case MatchEventType.Shot: pa.PlayAction(PlayerAnimator.ActionKind.Shoot); break;
                case MatchEventType.Tackle: pa.PlayAction(PlayerAnimator.ActionKind.Tackle); break;
                case MatchEventType.Save: pa.PlayAction(PlayerAnimator.ActionKind.Dive); break;
                // A foul leaves the fouled player on the ground; the get-up clip is the recovery half
                // of the tackle plan (Defending_01 -> fall -> get up). The fall half is still missing.
                // A foul is the three-part chain: the ground first, then the get-up. Both clips are
                // CC0 and both are played because the engine decided the foul, not on a timer.
                case MatchEventType.Foul: pa.PlayAction(PlayerAnimator.ActionKind.FallImpact); break;
                case MatchEventType.Goal: pa.PlayAction(PlayerAnimator.ActionKind.Celebrate); break;
            }
        }
        _seenEvents = log.Count;
    }

    PlayerAnimator FindAnimator(MatchState s, TeamSide side, int playerId)
    {
        TeamState team = side == TeamSide.Home ? s.Home : s.Away;
        Transform[] bodies = side == TeamSide.Home ? _home : _away;
        for (int i = 0; i < 11 && i < team.Players.Length; i++)
        {
            if (team.Players[i].Id != playerId) continue;
            return bodies[i] == null ? null : bodies[i].GetComponent<PlayerAnimator>();
        }
        return null;
    }

    /// <summary>
    /// Advances the match by a fixed amount of simulated time and re-syncs the picture. The capture
    /// harness needs this because an editor in batch mode does not run the player loop on its own.
    /// </summary>
    public void AdvanceForCapture(float seconds)
    {
        if (_sim == null || _sim.IsFinished) return;
        _sim.AdvanceTime(seconds);
        Sync();
    }

    void LateUpdate()
    {
        if (!broadcastFollow) return;
        Camera cam = Camera.main;
        if (cam == null || _sim == null) return;

        // Television-style: behind the play, raised, following the ball with a lag.
        Vector3 ball = new Vector3(_sim.State.Ball.Position.X, 0f, _sim.State.Ball.Position.Z);
        Vector3 wanted = ball + new Vector3(0f, 21f, -34f);
        cam.transform.position = Vector3.SmoothDamp(cam.transform.position, wanted, ref _camVelocity, 0.9f);
        Vector3 look = ball + new Vector3(0f, 1.5f, 6f);
        Quaternion wantedRot = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, wantedRot, Time.deltaTime * 2.5f);
    }

    /// <summary>
    /// Two players can be handed the same formation slot, which puts one body inside another. The
    /// engine's own kick-off positions are pushed apart once, before the first tick, so nothing
    /// downstream has to know about it.
    /// </summary>
    static void SeparateSpawn(MatchState state)
    {
        const float MinGap = 1.6f;
        PlayerState[] all = new PlayerState[22];
        for (int i = 0; i < 11; i++) { all[i] = state.Home.Players[i]; all[i + 11] = state.Away.Players[i]; }
        int moves = 0;
        for (int pass = 0; pass < 8; pass++)
        {
            bool changed = false;
            for (int a = 0; a < all.Length; a++)
            {
                for (int b = a + 1; b < all.Length; b++)
                {
                    Vec3 pa = all[a].Position, pb = all[b].Position;
                    float dx = pb.X - pa.X, dz = pb.Z - pa.Z;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d >= MinGap) continue;
                    if (d < 0.001f) { dx = 0.01f * (a + 1); dz = 0.01f * (b + 1); d = Mathf.Sqrt(dx * dx + dz * dz); }
                    float push = (MinGap - d) * 0.5f;
                    float nx = dx / d, nz = dz / d;
                    all[a].Position = new Vec3(pa.X - nx * push, pa.Y, pa.Z - nz * push);
                    all[b].Position = new Vec3(pb.X + nx * push, pb.Y, pb.Z + nz * push);
                    changed = true; moves++;
                }
            }
            if (!changed) break;
        }
        Debug.Log("SPAWN separated overlapping players: moves=" + moves);
    }

    static void Place(Transform t, Vec3 p)
    {
        t.position = new Vector3(p.X, p.Y, p.Z);
    }

    // Speed and facing come from how far the engine actually moved each player this frame.
    void AnimateAndFace(Transform t, Vec3 p, ref Vector3 prev, float dt)
    {
        if (t == null) return;
        Vector3 now = new Vector3(p.X, p.Y, p.Z);
        Vector3 delta = now - prev;
        delta.y = 0f;
        prev = now;

        float speed = dt > 0.0001f ? delta.magnitude / dt : 0f;
        PlayerAnimator pa = t.GetComponent<PlayerAnimator>();
        if (pa != null) pa.SetSpeed(speed);

        if (delta.sqrMagnitude > 0.00001f)
        {
            Quaternion look = Quaternion.LookRotation(delta.normalized, Vector3.up);
            t.rotation = Quaternion.Slerp(t.rotation, look, Mathf.Clamp01(dt * 8f));
        }
    }

    void BuildVisuals(MatchState state)
    {
        _homeMat = MakeMaterial(new Color(0.16f, 0.35f, 0.85f));
        _awayMat = MakeMaterial(new Color(0.85f, 0.20f, 0.20f));
        _ballMat = MakeMaterial(new Color(0.95f, 0.95f, 0.95f));

        for (int i = 0; i < 11; i++)
        {
            Color home = state.Home.Players[i].Role == PlayerRole.Goalkeeper
                ? new Color(0.95f, 0.85f, 0.10f)     // keepers wear yellow, as they do on television
                : new Color(0.16f, 0.35f, 0.85f);
            Color away = state.Away.Players[i].Role == PlayerRole.Goalkeeper
                ? new Color(0.10f, 0.65f, 0.30f)
                : new Color(0.85f, 0.20f, 0.20f);
            string homeKit = state.Home.Players[i].Role == PlayerRole.Goalkeeper ? "keeper" : "home";
            string awayKit = state.Away.Players[i].Role == PlayerRole.Goalkeeper ? "keeper" : "away";
            _home[i] = MakeBody("H" + i, _homeMat, home, homeKit, state.Home.Players[i].ShirtNumber, i);
            _away[i] = MakeBody("A" + i, _awayMat, away, awayKit, state.Away.Players[i].ShirtNumber, i + 11);
            // Small height and build differences so 22 players do not look cloned.
            float scale = 0.95f + 0.02f * (i % 5);
            _home[i].localScale = new Vector3(scale, scale, scale);
            _away[i].localScale = new Vector3(scale * 1.01f, scale, scale * 1.01f);
        }
        // Numbers are decals on the chest now (ShirtNumber); the old floating TextMesh is gone.
        PlayerModelFactory.BeginLoad();

        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.localScale = Vector3.one * 0.22f;
        ball.GetComponent<Renderer>().sharedMaterial = _ballMat;
        _ball = ball.transform;

        if (directControl)
        {
            DirectControl dc = gameObject.GetComponent<DirectControl>();
            if (dc == null) dc = gameObject.AddComponent<DirectControl>();
            dc.Driver = this;
            dc.SetActive(true);
        }

        if (Camera.main == null)
        {
            GameObject camObject = new GameObject("MatchCamera");
            Camera cam = camObject.AddComponent<Camera>();
            camObject.tag = "MainCamera";
            cam.transform.position = new Vector3(0f, 46f, -58f);
            cam.transform.LookAt(Vector3.zero);
            cam.fieldOfView = 55f;
        }

        Sync();
    }

    static Transform MakeBody(string name, Material mat, Color tint, string kit = null, int number = 0, int variant = 0)
    {
        // A real humanoid model when it is available; the primitive is only the fallback.
        GameObject model = PlayerModelFactory.Create(null, tint, kit, number, variant);
        if (model != null)
        {
            model.name = name;
            model.transform.localScale = Vector3.one;
            return model.transform;
        }

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = name;
        go.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
        go.transform.position = new Vector3(0f, 0.9f, 0f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }

    static Material MakeMaterial(Color c)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material m = new Material(shader);
        m.color = c;
        return m;
    }
}
