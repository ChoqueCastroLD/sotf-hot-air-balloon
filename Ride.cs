using TheForest.Utils;
using UnityEngine.InputSystem;

namespace HotAirBalloon;

// The local player in a basket: held at their spot, turned with it, flying it from the burner spot, and leaving again
// (stepping out, jumping off, or down the rope).
public static class Ride
{
    public static Balloon B;
    public static int Spot = -1;
    static Rigidbody _body;
    public static Rigidbody Body => _body ? _body : _body = LocalPlayer.FpCharacter ? LocalPlayer.FpCharacter.GetComponent<Rigidbody>() : null;
    static readonly List<(Collider mine, Collider its)> _ignored = new();
    static bool _held;
    static RigidbodyInterpolation _interp;
    static float _boardAt, _leftAt = -10, _lastYaw;
    static Balloon _leftFrom;
    static Vector3 _cameFrom;
    // Tests fly without a keyboard: (blast, vent, turn).
    public static (bool blast, bool vent, float turn)? Auto;

    public static bool Aboard => B != null;
    public static bool Pilot => B != null && Spot == 0;

    public static bool IsPlayer(Collider c) => c && LocalPlayer.Transform && c.transform.IsChildOf(LocalPlayer.Transform);

    // Just left this balloon: the host may not know yet, so do not climb back in on its say-so.
    public static bool JustLeft(Balloon b) => b == _leftFrom && Time.time - _leftAt < 2.5f;

    public static void Board(Balloon b, int spot)
    {
        if (B == b && Spot == spot) return;
        if (B != null && B != b) Off(false);
        var moving = B == b;
        B = b;
        Spot = spot;
        _boardAt = moving ? Time.time - 1 : Time.time;
        _cameFrom = LocalPlayer.Transform.position;
        _lastYaw = b.Yaw;
        if (!_body && LocalPlayer.FpCharacter) _body = LocalPlayer.FpCharacter.GetComponent<Rigidbody>();
        if (!moving)
        {
            foreach (var mine in LocalPlayer.Transform.GetComponentsInChildren<Collider>(true))
            {
                if (!mine || mine.isTrigger) continue;
                foreach (var its in b.Walls)
                {
                    if (!its) continue;
                    Physics.IgnoreCollision(mine, its, true);
                    _ignored.Add((mine, its));
                }
            }
            Hold(true);
            Fx.Step(b);
        }
        Legend.Pulse();
    }

    // Out of the basket. place: set down beside it (stepping out); otherwise the caller puts the player somewhere.
    public static void Off(bool place, Vector3? fling = null)
    {
        var b = B;
        if (b == null) return;
        B = null;
        Spot = -1;
        _leftFrom = b;
        _leftAt = Time.time;
        foreach (var (mine, its) in _ignored) if (mine && its) Physics.IgnoreCollision(mine, its, false);
        _ignored.Clear();
        Hold(false);
        if (!LocalPlayer.Transform) return;
        if (place && b.Root)
        {
            // Over the rim on the side they stand at.
            var local = Balloon.SpotAt[Mathf.Max(0, b.SpotOf(Core.Me))];
            var side = local.normalized;
            var p = b.Root.TransformPoint(side * (Balloon.Half + 0.9f));
            p.y = Mathf.Max(Core.Ground(p), b.Pos.y) + 0.15f;
            LocalPlayer.Transform.position = p;
            if (_body) { _body.position = p; _body.velocity = Vector3.zero; }
        }
        if (fling is { } v && _body) _body.velocity = v;
        Fx.Step(b);
    }

    // Held by the basket, not by physics: no gravity, a kinematic body, no smoothing between physics steps.
    public static void Hold(bool on)
    {
        if (on == _held) return;
        _held = on;
        try
        {
            var fp = LocalPlayer.FpCharacter;
            if (fp)
            {
                fp.SetDisabledGravity(on);
                fp.fallShakeBlock = on;
            }
            if (!_body) return;
            if (on)
            {
                _interp = _body.interpolation;
                _body.velocity = Vector3.zero;
                _body.isKinematic = true;
                _body.interpolation = RigidbodyInterpolation.None;
            }
            else
            {
                _body.isKinematic = false;
                _body.interpolation = _interp;
                _body.velocity = Vector3.zero;
            }
        }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Reset()
    {
        _held = false;
        B = null;
        Spot = -1;
        _ignored.Clear();
        _body = null;
    }

    static float Axis(InputAction a, Key neg, Key pos)
    {
        try { return Mathf.Clamp(a.ReadValue<float>(), -1, 1); }
        catch
        {
            var kb = Keyboard.current;
            if (kb == null) return 0;
            return (kb[pos].isPressed ? 1 : 0) - (kb[neg].isPressed ? 1 : 0);
        }
    }

    // Input, every frame while aboard.
    public static void Tick()
    {
        var b = B;
        if (b == null) return;
        if (!b.Root || !LocalPlayer.Transform) { Off(false); return; }
        var map = Sons.Input.InputSystem.InputMapping.@default;
        var free = LocalPlayer.IsInWorld;
        if (LocalPlayer.Vitals && LocalPlayer.Vitals.GetHealth() <= 0)
        {
            Off(true);
            Net.Leave(b);
            return;
        }
        if (free && Time.time - _boardAt > 0.4f && map.Jump.WasPressedThisFrame())
        {
            JumpOff(b);
            return;
        }
        if (Spot != 0) return;
        bool blast, vent;
        float turn;
        if (Auto is { } a) (blast, vent, turn) = a;
        else
        {
            blast = free && map.Run.IsPressed();
            vent = free && map.Crouch.IsPressed();
            turn = free ? Axis(map.Horizontal, Key.A, Key.D) : 0;
        }
        if (blast != b.Blast || vent != b.Vent) Legend.Pulse(false);
        b.Blast = blast && b.Burning;
        b.Vent = vent;
        b.Turn = turn;
    }

    static void JumpOff(Balloon b)
    {
        // With the basket's speed, a push out over the rim the way they look.
        var look = LocalPlayer.MainCamTr ? LocalPlayer.MainCamTr.forward : LocalPlayer.Transform.forward;
        look.y = 0;
        look = look.sqrMagnitude > 0.01f ? look.normalized : b.Rot * Vector3.forward;
        var v = b.Vel + look * 3.2f + Vector3.up * 2.5f;
        // Over the rim on the side they look to (clear of the wall, whatever spot they stood at).
        var from = b.Pos + look * (Balloon.Half * 1.42f + 0.45f) + Vector3.up * (Balloon.Wall + 0.25f);
        Off(false, v);
        LocalPlayer.Transform.position = from;
        if (_body) { _body.position = LocalPlayer.Transform.position; _body.velocity = v; }
        Net.Leave(b);
        Fx.Jump(b);
    }

    // Hit the ground too hard: hurt as by a fall.
    public static void Bumped(Balloon b, float speed)
    {
        if (B != b || !LocalPlayer.Stats) return;
        try { LocalPlayer.Stats.HitFromTrap(Mathf.RoundToInt(Mathf.Clamp((speed - Tune.SafeLanding) * 9, 5, 70))); }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Late()
    {
        var b = B;
        if (b == null || !b.Root || !LocalPlayer.Transform) return;
        var spot = b.SpotPos(Spot);
        // Climbing in takes a moment: a short glide over the rim, not a jump cut.
        var into = Mathf.SmoothStep(0, 1, (Time.time - _boardAt) / 0.45f);
        if (into < 1) spot = Vector3.Lerp(_cameFrom, spot, into) + Vector3.up * (Mathf.Sin(into * Mathf.PI) * 0.5f);
        if (_body && !_body.isKinematic) { _held = false; Hold(true); }
        LocalPlayer.Transform.position = spot;
        if (_body) _body.position = spot;
        // Turned with the basket.
        var dy = Mathf.DeltaAngle(_lastYaw, b.Yaw);
        _lastYaw = b.Yaw;
        if (Mathf.Abs(dy) > 0.0001f) LocalPlayer.Transform.Rotate(0, dy, 0, Space.World);
    }

    // Other players in a basket near me: put where they stand, so nobody trails behind their own balloon.
    public static void Others(Balloon b)
    {
        if (!b.Root || !Core.Online) return;
        for (var i = 0; i < b.Spots.Length; i++)
        {
            var s = b.Spots[i];
            if (s == 0 || s == Core.Me) continue;
            var t = Core.PlayerById(s);
            if (t) t.position = b.SpotPos(i);
        }
    }
}
