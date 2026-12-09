using TheForest.Player.Actions;
using TheForest.Utils;

namespace HotAirBalloon;

// The rope thrown over the rim: the game's own climbing rope, hung from the basket and long enough to reach the
// ground (up to 80 m). Climbed with the game's own climb; whoever is on it is carried along as the balloon drifts,
// and reaching the rim puts them in the basket.
public static class Rope
{
    static readonly Dictionary<Balloon, (GameObject Go, RopeSetGroundHeight G, activateClimb Bottom, activateClimbTop Top)> _ropes = new();
    static PlayerClimbRopeAction _climb;
    static Vector3 _lastTop;
    static Balloon _on;
    static float _lengthAt;
    public static float MaxLength = 80;

    static PlayerClimbRopeAction Climb => _climb ? _climb : _climb = LocalPlayer.GameObject ? LocalPlayer.GameObject.GetComponentInChildren<PlayerClimbRopeAction>(true) : null;

    public static bool Busy => _on != null || _down != null;
    public static bool Climbing(Balloon b) => b != null && (_on == b || _down == b);

    // Down the rope from the basket: hand over hand, carried with the balloon, let go with Jump.
    static Balloon _down;
    static float _depth;
    public static float DownSpeed = 2.2f;
    static Vector3 Hand(Balloon b, float depth) => b.RopeTop + b.Rot * Vector3.forward * 0.35f - Vector3.up * depth;

    public static void Clear()
    {
        foreach (var r in _ropes.Values) if (r.Go) Object.Destroy(r.Go);
        _ropes.Clear();
        _climb = null;
        _on = null;
        if (_down != null) Release(false);
    }

    public static void Drop(Balloon b)
    {
        if (!_ropes.TryGetValue(b, out var r)) return;
        if (_on == b) LetGo();
        if (_down == b) Release(false);
        if (r.Go) Object.Destroy(r.Go);
        _ropes.Remove(b);
    }

    static void Hang(Balloon b)
    {
        if (!Parts.RopePrefab || !b.Root) return;
        var go = Object.Instantiate(Parts.RopePrefab, b.RopeTop, b.Rot * Quaternion.Euler(0, 180, 0));
        go.name = "BalloonRope" + b.Id;
        // (The log the game's rope is tied round would float beside the basket.)
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh && mf.sharedMesh.name.StartsWith("RopeLogAMesh")) mf.gameObject.SetActive(false);
        var g = go.GetComponentInChildren<RopeSetGroundHeight>(true);
        if (g) g._maxRopeLengthCheck = MaxLength;
        go.SetActive(true);
        if (g) Reach(b, g);
        _ropes[b] = (go, g, go.GetComponentInChildren<activateClimb>(true), go.GetComponentInChildren<activateClimbTop>(true));
        Fx.Lines(b, true);
    }

    // Every frame, after the balloon has moved.
    public static void Late(Balloon b)
    {
        var want = b.RopeOut && b.Inflate > 0.3f;
        var has = _ropes.TryGetValue(b, out var r) && r.Go;
        if (want && !has) { Hang(b); has = _ropes.TryGetValue(b, out r) && r.Go; }
        else if (!want && has) { Drop(b); Fx.Lines(b, false); return; }
        if (!has) return;
        var top = b.RopeTop;
        var t = r.Go.transform;
        var moved = top - t.position;
        t.position = top;
        t.rotation = b.Rot * Quaternion.Euler(0, 180, 0);
        if (_down == b) { Descend(b, r.G); return; }
        var cl = Climb;
        var climbing = cl && cl._isClimbing && cl._currentRopeRoot && cl._currentRopeRoot.IsChildOf(t);
        if (climbing)
        {
            _on = b;
            // Carried with the rope (the game's climb only holds a player to a rope that stands still).
            if (moved.sqrMagnitude > 0 && moved.sqrMagnitude < 100)
            {
                LocalPlayer.Transform.position += moved;
                if (LocalPlayer.Rigidbody) LocalPlayer.Rigidbody.position = LocalPlayer.Transform.position;
            }
            // Up under the basket: over the rim and in. (Any higher and the game's climb finds the basket floor over the
            // climber's head and lets go of the rope.)
            if (LocalPlayer.Transform.position.y > b.Pos.y - 2.9f && !Ride.Aboard) Arrive(b);
        }
        else
        {
            if (_on == b) _on = null;
            // The rope reaches down to whatever is under it now (a few times a second, not while someone is on it).
            if (r.G && Time.time > _lengthAt)
            {
                _lengthAt = Time.time + 0.4f;
                Reach(b, r.G);
            }
        }
    }

    // (The game's rope looks for the ground straight down from where it hangs: the basket's own floor and walls must
    // not count, or the rope ends a metre under the rim and lets go of whoever climbs onto it.)
    static void Reach(Balloon b, RopeSetGroundHeight g)
    {
        foreach (var w in b.Walls) if (w) w.enabled = false;
        try { g.CalculateGroundTriggerHeight(); }
        catch (Exception e) { Core.Err(e); }
        foreach (var w in b.Walls) if (w) w.enabled = true;
    }

    static void LetGo()
    {
        var cl = Climb;
        if (cl && cl._isClimbing)
            try { cl.ExitClimbRopeAtBottom(true); }
            catch (Exception e) { Core.Err(e); }
        _on = null;
    }

    static void Arrive(Balloon b)
    {
        var spot = b.FreeSpot();
        if (spot < 0) return;
        LetGo();
        Net.Board(b, spot);
    }

    // From the basket down the rope. (The game's own climb only takes hold of a rope from its foot: on the way down the
    // player is lowered along it instead, which looks and feels the same from the first person.)
    public static void Down(Balloon b)
    {
        if (!_ropes.TryGetValue(b, out var r) || !r.Go) return;
        if (r.G) Reach(b, r.G);
        Ride.Off(false);
        Net.Leave(b);
        _down = b;
        _depth = 1.1f;
        Ride.Hold(true);
        Place(Hand(b, _depth));
        Fx.Lines(b, true);
    }

    static void Place(Vector3 p)
    {
        LocalPlayer.Transform.position = p;
        if (Ride.Body) { Ride.Body.position = p; Ride.Body.velocity = Vector3.zero; }
    }

    static void Descend(Balloon b, RopeSetGroundHeight g)
    {
        if (!LocalPlayer.Transform || LocalPlayer.Vitals && LocalPlayer.Vitals.GetHealth() <= 0) { Release(false); return; }
        var map = Sons.Input.InputSystem.InputMapping.@default;
        if (LocalPlayer.IsInWorld && map.Jump.WasPressedThisFrame()) { Release(true); return; }
        _depth += Time.deltaTime * DownSpeed;
        var p = Hand(b, _depth);
        var ground = b.Ground(p);
        // The end of the rope (80 m) or the ground under it.
        if (p.y - ground < 0.9f || _depth > MaxLength - 1)
        {
            p.y = Mathf.Max(p.y, ground + 0.05f);
            Place(p);
            Release(true);
            return;
        }
        Place(p);
    }

    static void Release(bool keepSpeed)
    {
        var b = _down;
        _down = null;
        Ride.Hold(false);
        if (keepSpeed && b != null && Ride.Body) Ride.Body.velocity = new Vector3(b.Vel.x, 0, b.Vel.z);
    }

    public static bool CanDown(Balloon b) => _ropes.TryGetValue(b, out var r) && r.Go;
}
