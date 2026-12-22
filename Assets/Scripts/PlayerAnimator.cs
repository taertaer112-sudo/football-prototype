using UnityEngine;

/// <summary>
/// Turns what the engine says a player is doing into what the body does. Locomotion follows the
/// measured speed; a pass, a shot, a tackle, a jump, a header and a keeper dive are one-shot actions
/// fired from the match's own events, so the movement on screen is the decision the engine made.
/// The leg swing for a pass or a shot is built here from the skeleton's thigh and shin bones, because
/// the free clip library has no football kicks yet; everything else uses a library clip.
/// </summary>
public class PlayerAnimator : MonoBehaviour
{
    public enum ActionKind { None, Pass, Shoot, Tackle, Jump, Header, Dive, GetUp, Celebrate, Dribble, ShotFake, FallImpact, Catch, ThrowIn }

    public Animation Target;
    public Animator Animator;          // set when the player is a Humanoid avatar with a controller
    public string IdleClip = "Idle_Loop";
    public string WalkClip = "Walk_Loop";
    public string JogClip = "Jog_Fwd_Loop";
    public string SprintClip = "Sprint_Loop";

    Transform _thighR, _shinR, _thighL, _spine;
    Transform _neck, _head, _spineTop;
    Quaternion _neckBase, _headBase, _spineTopBase;
    float _headerUntil;
    float _getUpAt;
    Quaternion _thighRBase, _shinRBase, _thighLBase, _spineBase;

    string _current;
    ActionKind _action = ActionKind.None;
    float _actionStart;
    float _actionLength;
    bool _bonesBound;

    public void BindBones()
    {
        if (_bonesBound) return;
        _bonesBound = true;
        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLower();
            if (_thighR == null && n.EndsWith("thigh.r")) _thighR = t;
            else if (_shinR == null && n.EndsWith("shin.r")) _shinR = t;
            else if (_thighL == null && n.EndsWith("thigh.l")) _thighL = t;
            else if (_spine == null && (n.EndsWith("spine.003") || n == "spine")) _spine = t;
        }
        if (_thighR != null) _thighRBase = _thighR.localRotation;
        if (_shinR != null) _shinRBase = _shinR.localRotation;
        if (_thighL != null) _thighLBase = _thighL.localRotation;
        if (_spine != null) _spineBase = _spine.localRotation;
    }

    public void PlayAction(ActionKind kind)
    {
        if (kind == ActionKind.FallImpact)
        {
            // The fall and the get-up are two clips, played in order: the ground first, then up.
            _getUpAt = Time.time + 1.0f;
        }
        if (kind == ActionKind.Header)
        {
            // No free header clip exists, so the header is composed: the neck and the head snap to
            // the ball while the spine leans into it, timed by the engine's own decision.
            BindBones();
            _headerUntil = Time.time + 0.45f;
        }
        if (Animator != null && Animator.runtimeAnimatorController != null)
        {
            // The avatar's controller carries one state per football clip, named after the action.
            // The clip plays only because the engine decided to pass, shoot, tackle or dive.
            string state = StateFor(kind);
            if (!string.IsNullOrEmpty(state) && Animator.HasState(0, Animator.StringToHash(state)))
            {
                Animator.CrossFade(state, 0.08f);
                return;
            }
        }
        _action = kind;
        _actionStart = Time.time;
        switch (kind)
        {
            case ActionKind.Pass: _actionLength = 0.45f; break;
            case ActionKind.Shoot: _actionLength = 0.55f; break;
            case ActionKind.Tackle: _actionLength = 0.60f; break;
            case ActionKind.Jump: _actionLength = 0.70f; break;
            case ActionKind.Header: _actionLength = 0.45f; break;
            case ActionKind.Dive: _actionLength = 0.90f; break;
            default: _actionLength = 0f; break;
        }
        if (kind == ActionKind.Jump && Target != null && Target["Jump_Start"] != null)
            Target.CrossFade("Jump_Start", 0.08f);
        else if (kind == ActionKind.Tackle && Target != null && Target["Roll"] != null)
            Target.CrossFade("Roll", 0.1f);
    }

    static string StateFor(ActionKind kind)
    {
        switch (kind)
        {
            case ActionKind.Pass: return "Pass";
            case ActionKind.Shoot: return "Shoot";
            // There is no tackle clip in the project: returning a state name that does not exist
            // would cross-fade into nothing. The procedural lunge in the legacy path stays.
            case ActionKind.Tackle: return null;
            case ActionKind.Header: return "Header";
            case ActionKind.Dive: return "Dive";
            case ActionKind.GetUp: return "GetUp";
            case ActionKind.FallImpact: return "FallImpact";
            case ActionKind.Catch: return "Catch";
            case ActionKind.ThrowIn: return "ThrowIn";
            case ActionKind.Celebrate: return "Celebrate";
            // A shot fake has no clip of its own; it is the dribble played through a change of
            // direction, so the motion is the dribble and the fake is the timing.
            case ActionKind.Dribble: return "Dribble";
            case ActionKind.ShotFake: return "Dribble";
            default: return null;
        }
    }

    public void SetSpeed(float metersPerSecond)
    {
        if (Animator != null && Animator.runtimeAnimatorController != null)
        {
            Animator.SetFloat("speed", metersPerSecond);
            return;
        }
        if (Target == null) return;
        if (_action != ActionKind.None) return;   // an action owns the body while it lasts

        string wanted;
        float rate;
        if (metersPerSecond < 0.4f) { wanted = IdleClip; rate = 1f; }
        else if (metersPerSecond < 3.2f) { wanted = WalkClip; rate = Mathf.Clamp(metersPerSecond / 1.6f, 0.6f, 1.8f); }
        else if (metersPerSecond < 6.2f) { wanted = JogClip; rate = Mathf.Clamp(metersPerSecond / 4.2f, 0.7f, 1.6f); }
        else { wanted = SprintClip; rate = Mathf.Clamp(metersPerSecond / 7.5f, 0.8f, 1.6f); }

        if (_current != wanted)
        {
            if (Target[wanted] == null) return;
            _current = wanted;
            Target.CrossFade(wanted, 0.18f);
        }
        if (Target[_current] != null) Target[_current].speed = rate;
    }

    void LateUpdate()
    {
        if (_getUpAt > 0f && Time.time >= _getUpAt)
        {
            _getUpAt = 0f;
            if (Animator != null && Animator.runtimeAnimatorController != null
                && Animator.HasState(0, Animator.StringToHash("GetUp")))
                Animator.CrossFade("GetUp", 0.12f);
        }

        // Composed header: no free clip exists, so the neck and head snap to the ball while the spine
        // leans into it, timed by the engine's decision. This runs after the animator has written the
        // pose, so the two do not fight.
        if (Time.time < _headerUntil)
        {
            float left = _headerUntil - Time.time;
            float ht = 1f - Mathf.Clamp01(left / 0.45f);
            float weight = Mathf.Sin(ht * Mathf.PI);
            if (_neck != null) _neck.localRotation = _neckBase * Quaternion.Euler(-22f * weight, 0f, 0f);
            if (_head != null) _head.localRotation = _headBase * Quaternion.Euler(-16f * weight, 0f, 0f);
            if (_spineTop != null) _spineTop.localRotation = _spineTopBase * Quaternion.Euler(-14f * weight, 0f, 0f);
        }

        if (_action == ActionKind.None) return;

        float t = (Time.time - _actionStart) / Mathf.Max(0.01f, _actionLength);
        if (t >= 1f)
        {
            RestoreBones();
            _action = ActionKind.None;
            _current = null;   // force the locomotion clip to be picked again
            return;
        }

        float swing = Mathf.Sin(t * Mathf.PI);   // 0 at the start, peak at the middle, 0 at the end

        switch (_action)
        {
            case ActionKind.Pass:
                SwingLeg(swing, 55f, 35f);
                break;
            case ActionKind.Shoot:
                SwingLeg(swing, 85f, 55f);
                break;
            case ActionKind.Tackle:
                if (_thighR != null) _thighR.localRotation = _thighRBase * Quaternion.Euler(-70f * swing, 0f, 0f);
                if (_spine != null) _spine.localRotation = _spineBase * Quaternion.Euler(25f * swing, 0f, 0f);
                break;
            case ActionKind.Header:
                if (_spine != null) _spine.localRotation = _spineBase * Quaternion.Euler(-30f * swing, 0f, 0f);
                break;
            case ActionKind.Dive:
                if (_spine != null) _spine.localRotation = _spineBase * Quaternion.Euler(0f, 0f, 75f * swing);
                if (_thighL != null) _thighL.localRotation = _thighLBase * Quaternion.Euler(-40f * swing, 0f, 0f);
                break;
        }
    }

    void SwingLeg(float swing, float thighAngle, float shinAngle)
    {
        if (_thighR != null) _thighR.localRotation = _thighRBase * Quaternion.Euler(-thighAngle * swing, 0f, 0f);
        if (_shinR != null) _shinR.localRotation = _shinRBase * Quaternion.Euler(shinAngle * swing, 0f, 0f);
    }

    void RestoreBones()
    {
        if (_thighR != null) _thighR.localRotation = _thighRBase;
        if (_shinR != null) _shinR.localRotation = _shinRBase;
        if (_thighL != null) _thighL.localRotation = _thighLBase;
        if (_spine != null) _spine.localRotation = _spineBase;
    }
}
