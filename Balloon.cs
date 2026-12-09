using Sons.Weapon;
using TheForest.Utils;

namespace HotAirBalloon;

// The numbers that make it fly, public so balloon_tune can change them live.
public static class Tune
{
    // Envelope volume (m³), air density (kg/m³), the air around (K).
    public static float Volume = 2200, Air = 1.2f, Ambient = 288;
    // Empty balloon (envelope, basket, burner) and each rider (kg).
    public static float Empty = 220, Rider = 80;
    // Heating (°C/s) from a blast and from the pilot light; cooling per second per °C; venting (°C/s); hottest it gets.
    public static float BlastHeat = 9, PilotHeat = 1.1f, Cooling = 0.075f, VentCool = 2.5f, MaxHeat = 115;
    // Each hole lets heat out faster; a torn envelope also holds less air.
    public static float HoleCooling = 0.22f, HoleVolume = 0.045f;
    public const int Torn = 6, Shredded = 12;
    // Vertical drag (N per (m/s)²), extra mass that has to be moved with it (the air it carries).
    public static float Drag = 260, Inertia = 400;
    // Horizontal: how many seconds to take the wind's speed; on the ground the basket drags to a stop.
    public static float WindLag = 6, GroundDrag = 0.6f;
    // Turning vents (°/s).
    public static float TurnRate = 9;
    // Fuel: seconds of full blast per bottle, tank size in bottles, the pilot light's thirst (per second).
    public static float BottleSeconds = 60, PilotUse = 0.05f;
    public const int TankBottles = 8;
    // Seconds to stand the envelope up with the burner going, and to lie it down once cold.
    public static float InflateTime = 18, DeflateTime = 14;
    // Above this the air is too thin to climb much higher.
    public static float Ceiling = 650;
    // Landings faster than this hurt the riders (m/s).
    public static float SafeLanding = 3.5f;
}

public class Balloon
{
    // Basket (half width, wall height), burner frame height, envelope mouth height above the basket floor.
    public const float Half = 0.8f, Wall = 1.1f, BurnerY = 2.55f, MouthY = 4.1f;
    public static readonly Vector3[] SpotAt = { new(-0.4f, 0, -0.4f), new(0.4f, 0, -0.4f), new(0.4f, 0, 0.4f), new(-0.4f, 0, 0.4f) };
    public static readonly Vector3 CanAt = new(-0.62f, 0.32f, 0.2f), RopeAt = new(0.35f, Wall, Half + 0.06f);

    public int Id;
    public Transform Root, Rig, Env, Burner, Flame, Can, Spool, Hitbox;
    public readonly Transform[] Tapes = new Transform[4];
    public readonly List<Collider> Walls = new();

    public Vector3 Pos, Vel;
    public float Yaw, YawRate, Heat, Inflate, Fuel;
    public int Holes;
    public bool Lit, RopeOut, Blast, Vent, Grounded = true;
    public float Turn;
    public readonly ulong[] Spots = new ulong[4];

    // Seen from another machine: the last pose heard.
    public Vector3 HeardPos, HeardVel;
    public float HeardYaw, HeardAt = -1, NextPose, LastVy, Swing;
    public Vector2 Tilt;
    float _rayAt = -1, _rayGround = -1e9f, _bumpAt;
    static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<RaycastHit> _hits = new(32);
    Vector3 _rayPos;
    float _shownInflate = -1, _shownHoles = -1, _seed = Random.value * 100;

    public bool Burning => Lit && Fuel > 0;
    public int Riders => Spots.Count(s => s != 0);
    public bool HasRiders => Riders > 0;
    public Quaternion Rot => Quaternion.Euler(0, Yaw, 0);
    public Vector3 SpotPos(int i) => Root ? Root.TransformPoint(SpotAt[i] + Vector3.up * 0.09f) : Pos;
    public Vector3 BurnerPos => Root ? Root.TransformPoint(new Vector3(0, BurnerY, 0)) : Pos;
    public Vector3 CanPos => Root ? Root.TransformPoint(CanAt + Vector3.up * 0.3f) : Pos;
    public Vector3 RopeTop => Root ? Root.TransformPoint(RopeAt) : Pos;
    public float Fill => Fuel / (Tune.BottleSeconds * Tune.TankBottles);
    public float Agl => Pos.y - Ground(Pos);

    // Whoever stands at the burner flies it; with nobody there, the host.
    public bool Mine => Spots[0] != 0 ? Spots[0] == Core.Me : Core.Host;

    public int SpotOf(ulong id)
    {
        for (var i = 0; i < Spots.Length; i++) if (Spots[i] == id) return i;
        return -1;
    }

    public int FreeSpot()
    {
        for (var i = 0; i < Spots.Length; i++) if (Spots[i] == 0) return i;
        return -1;
    }

    // ---------------------------------------------------------------- model

    public void Build()
    {
        Root = new GameObject("HotAirBalloon" + Id).transform;
        Root.position = Pos;
        Root.rotation = Rot;
        Model.Basket(Root, false);
        Burner = Model.Burner(Root, false);
        Flame = new GameObject("Flame").transform;
        Flame.SetParent(Burner, false);
        Flame.localPosition = new Vector3(0, 0.45f, 0);
        Can = Model.FuelCan(Root);
        Spool = Model.Spool(Root);
        Rig = new GameObject("Rig").transform;
        Rig.SetParent(Root, false);
        Env = Model.Envelope(Rig);
        for (var i = 0; i < 4; i++) Tapes[i] = Parts.Line(Root, Parts.Rope, Vector3.zero, Vector3.up, 0.03f);
        // Solid walls and floor to stand by (riders do not bump into them: see Ride).
        var layer = LayerMask.NameToLayer("Prop");
        void Side(Vector3 c, Vector3 size)
        {
            var go = new GameObject("Wall") { layer = layer < 0 ? 0 : layer };
            go.transform.SetParent(Root, false);
            go.transform.localPosition = c;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            Walls.Add(box);
        }
        Side(new Vector3(0, 0.05f, 0), new Vector3(Half * 2, 0.1f, Half * 2));
        Side(new Vector3(0, Wall / 2, Half), new Vector3(Half * 2, Wall, 0.06f));
        Side(new Vector3(0, Wall / 2, -Half), new Vector3(Half * 2, Wall, 0.06f));
        Side(new Vector3(Half, Wall / 2, 0), new Vector3(0.06f, Wall, Half * 2));
        Side(new Vector3(-Half, Wall / 2, 0), new Vector3(0.06f, Wall, Half * 2));
        MakeHitbox();
        Fx.Attach(this);
        Shape(true);
    }

    // The game's own kind of hit box round the envelope: bullets, arrows, blades and blasts land on it.
    void MakeHitbox()
    {
        try
        {
            var go = new GameObject("BalloonHitbox");
            go.SetActive(false);
            var l = LayerMask.NameToLayer("ImpactDetect");
            if (l >= 0) go.layer = l;
            go.transform.SetParent(Env, false);
            go.transform.localPosition = new Vector3(0, Parts.Shape.Height * 0.58f, 0);
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = Parts.Shape.Radius * 0.95f;
            var node = go.AddComponent<DamageNode>();
            node._collider = col;
            go.SetActive(true);
            Hitbox = go.transform;
            var self = this;
            node.RegisterImpactCallback((Action<IImpactSender, IImpactData>)((_, data) => self.Shot(data)));
        }
        catch (Exception e) { Core.Err(e); }
    }

    void Shot(IImpactData data)
    {
        try
        {
            if (data == null || Inflate < 0.3f) return;
            var dmg = Mathf.Max(data.OriginalRawDamage, data.RemainingRawDamage);
            if (dmg <= 0) return;
            // A blast tears it open; a shot, an arrow or a blade makes one hole.
            Net.Hurt(this, dmg >= 60 ? 4 : 1);
        }
        catch (Exception e) { Core.Err(e); }
    }

    public void Destroy()
    {
        Fx.Detach(this);
        Rope.Drop(this);
        if (Root) Object.Destroy(Root.gameObject);
        Root = null;
    }

    // ---------------------------------------------------------------- flight (on the machine that flies it)

    public static float Sea = float.NaN;

    // The ground (or the sea, or a roof) under a point.
    public float Ground(Vector3 p)
    {
        if (float.IsNaN(Sea))
        {
            try { Sea = Sons.Physics.WaterUtilities.GetSeaLevel(); }
            catch { Sea = 0; }
        }
        var g = Mathf.Max(Core.Ground(p), Sea - 0.4f);
        if (Time.time - _rayAt > 0.1f || (p - _rayPos).sqrMagnitude > 1)
        {
            _rayAt = Time.time;
            _rayPos = p;
            _rayGround = -1e9f;
            var hits = Physics.RaycastAll(p + Vector3.up * 3, Vector3.down, 40, Fx.Solid, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
                if (h.collider && !h.collider.transform.IsChildOf(Root) && h.point.y > _rayGround && !Ride.IsPlayer(h.collider)) _rayGround = h.point.y;
        }
        return Mathf.Max(g, _rayGround);
    }

    public void Simulate(float dt)
    {
        if (dt <= 0) return;
        dt = Mathf.Min(dt, 0.1f);
        var burning = Burning;
        if (Lit && Fuel <= 0) Lit = false;
        var blast = burning && Blast && Inflate > 0.05f ? 1f : 0f;
        if (Lit) Fuel = Mathf.Max(0, Fuel - dt * (blast + Tune.PilotUse));
        // How warm the air inside is (above the air around).
        var cool = Tune.Cooling * Heat * (1 + Tune.HoleCooling * Holes);
        Heat += dt * (blast * Tune.BlastHeat + (Lit ? Tune.PilotHeat : 0) - cool - (Vent ? Tune.VentCool : 0));
        Heat = Mathf.Clamp(Heat, 0, Tune.MaxHeat);
        // Standing it up takes a burner; once cold on the ground it lies down again.
        if (burning && Inflate < 1) Inflate = Mathf.MoveTowards(Inflate, 1, dt / Tune.InflateTime * (blast > 0 ? 2.2f : 1));
        else if (!burning && Grounded && Heat < 6) Inflate = Mathf.MoveTowards(Inflate, 0, dt / Tune.DeflateTime);
        var torn = Mathf.Clamp01(Holes * Tune.HoleVolume);
        var volume = Tune.Volume * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1, Inflate)) * (1 - torn * 0.6f);
        var thin = Mathf.Clamp01(1 - (Pos.y - Tune.Ceiling) / 120);
        var lift = volume * Tune.Air * (Heat / (Tune.Ambient + Heat)) * thin;
        var mass = Tune.Empty + Riders * Tune.Rider + Fuel / Tune.BottleSeconds;
        // (A torn envelope holds less air against the fall: it comes down faster.)
        var drag = Tune.Drag * Mathf.Lerp(0.25f, 1, Inflate) * (1 - torn * 0.7f);
        var force = (lift - mass) * 9.81f - drag * Vel.y * Mathf.Abs(Vel.y);
        Vel.y += force / (mass + Tune.Inertia) * dt;
        // Sideways it goes with the wind at its height; on the ground it drags to a stop (unless it is nearly afloat).
        var w = Wind.At(Pos, Agl);
        var flat = new Vector3(Vel.x, 0, Vel.z);
        if (Grounded)
        {
            var afloat = Mathf.Clamp01((lift / mass - 0.8f) / 0.2f);
            flat = Vector3.MoveTowards(flat, w * 0.25f * afloat, dt / Tune.GroundDrag * 2);
        }
        else flat += (w - flat) * Mathf.Clamp01(dt / Tune.WindLag);
        // Torn open, it lurches and spins.
        var wild = Mathf.Clamp01((Holes - Tune.Torn + 1) / (float)(Tune.Shredded - Tune.Torn));
        if (wild > 0 && !Grounded)
        {
            var t = Time.time * 0.6f;
            flat += new Vector3(Mathf.PerlinNoise(_seed, t) - 0.5f, 0, Mathf.PerlinNoise(t, _seed) - 0.5f) * (wild * 6 * dt);
        }
        Vel.x = flat.x;
        Vel.z = flat.z;
        var spin = wild > 0 && !Grounded ? (Mathf.PerlinNoise(_seed + 7, Time.time * 0.3f) - 0.5f) * 80 * wild : 0;
        YawRate = Mathf.MoveTowards(YawRate, Turn * Tune.TurnRate + spin, dt * 6);
        if (Grounded) YawRate = Mathf.MoveTowards(YawRate, 0, dt * 20);
        Yaw = Mathf.Repeat(Yaw + YawRate * dt, 360);
        Move(dt);
    }

    void Move(float dt)
    {
        var next = Pos + Vel * dt;
        // Into a tree, a cliff or a roof: the basket or the envelope stops against it and slides along.
        var step = new Vector3(next.x - Pos.x, 0, next.z - Pos.z);
        if (step.sqrMagnitude > 1e-6f && Root)
        {
            var dir = step.normalized;
            var len = step.magnitude + 0.3f;
            if (Block(Pos + Vector3.up * 0.7f, 0.75f, dir, len, out var n) || Inflate > 0.6f && Block(Pos + Vector3.up * (MouthY + Parts.Shape.Height * 0.58f), Parts.Shape.Radius * 0.8f, dir, len, out n))
            {
                n.y = 0;
                n.Normalize();
                var into = Vector3.Dot(Vel, n);
                if (into < 0) Vel -= n * into;
                if (into < -2.5f && Time.time > _bumpAt) { _bumpAt = Time.time + 1; Fx.Bump(this); }
                next = Pos + new Vector3(Vel.x, Vel.y, Vel.z) * dt;
            }
        }
        var g = Ground(next);
        if (next.y <= g + 0.02f)
        {
            if (!Grounded && Vel.y < -1) Landed(-Vel.y);
            next.y = g;
            if (Vel.y < 0) Vel.y = 0;
            Grounded = true;
        }
        else Grounded = next.y - g < 0.08f;
        Pos = next;
    }

    bool Block(Vector3 from, float r, Vector3 dir, float len, out Vector3 normal)
    {
        normal = default;
        // (SphereCastAll is stripped from the game; the buffered cast is not. Colliders the sphere starts inside, like
        // the basket's own walls and whoever stands in it, are not hits.)
        var n = Physics.SphereCastNonAlloc(from, r, dir, _hits, len, Fx.Solid, QueryTriggerInteraction.Ignore);
        var best = float.MaxValue;
        for (var i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (!h.collider || h.collider.transform.IsChildOf(Root) || Ride.IsPlayer(h.collider) || h.distance <= 0 && h.point == Vector3.zero) continue;
            if (h.distance < best) { best = h.distance; normal = h.normal; }
        }
        return best < float.MaxValue;
    }

    // Down hard: everyone aboard feels it (each machine hurts its own player).
    public void Landed(float speed)
    {
        LastVy = -speed;
        Fx.Thump(this, speed);
        if (speed > Tune.SafeLanding) Ride.Bumped(this, speed);
    }

    // ---------------------------------------------------------------- seen from elsewhere

    public void Follow(float dt)
    {
        if (HeardAt < 0) return;
        var ahead = Mathf.Min(0.5f, Time.time - HeardAt);
        var target = HeardPos + HeardVel * ahead;
        var k = 1 - Mathf.Exp(-10 * dt);
        if ((target - Pos).sqrMagnitude > 25 * 25) Pos = target;
        else Pos = Vector3.Lerp(Pos, target, k);
        Vel = HeardVel;
        Yaw = Mathf.LerpAngle(Yaw, HeardYaw, k);
    }

    // ---------------------------------------------------------------- the look

    public void Show(float dt)
    {
        if (!Root) return;
        // The basket swings a little under the envelope as it speeds up and turns.
        var acc = Root.InverseTransformDirection(Vel - _lastVel) / Mathf.Max(dt, 0.001f);
        _lastVel = Vel;
        var want = Grounded ? Vector2.zero : new Vector2(Mathf.Clamp(acc.z * 1.5f, -4, 4), Mathf.Clamp(-acc.x * 1.5f, -4, 4));
        var wild = Mathf.Clamp01((Holes - Tune.Torn + 1) / (float)(Tune.Shredded - Tune.Torn));
        if (wild > 0 && !Grounded) want += new Vector2(Mathf.PerlinNoise(_seed, Time.time * 0.8f) - 0.5f, Mathf.PerlinNoise(Time.time * 0.8f, _seed) - 0.5f) * (18 * wild);
        Tilt = Vector2.Lerp(Tilt, want, 1 - Mathf.Exp(-2 * dt));
        Root.position = Pos;
        Root.rotation = Rot * Quaternion.Euler(Tilt.x, 0, Tilt.y);
        Shape(false);
        Fx.Show(this, dt);
    }

    Vector3 _lastVel;

    // The envelope from laid out flat behind the basket, through filling on its side, to standing over the burner.
    // Changed only when the inflation or the holes change (and gently, the flutter of a torn one).
    void Shape(bool force)
    {
        var torn = Holes >= Tune.Torn;
        if (!force && Mathf.Abs(Inflate - _shownInflate) < 0.002f && Holes == (int)_shownHoles && !torn && Heat > 1) return;
        _shownInflate = Inflate;
        _shownHoles = Holes;
        var k = Inflate;
        var fill = Mathf.Lerp(0.05f, 0.5f, Mathf.SmoothStep(0, 1, Mathf.Clamp01(k / 0.5f)));
        var rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.5f, 1, k));
        fill = Mathf.Lerp(fill, 1, rise);
        // A cold envelope in the air slumps; a torn one sags at the crown and flutters.
        var slump = Mathf.Clamp01(1 - Heat / 25) * rise * 0.12f;
        var sag = Mathf.Clamp01(Holes / (float)Tune.Shredded) * 0.3f;
        var flutter = torn ? Mathf.Sin(Time.time * 7 + _seed) * 0.02f * sag / 0.3f : 0;
        var lying = Parts.Shape.Radius * fill * 0.97f;
        var mouth = new Vector3(0, Mathf.Lerp(lying, MouthY, rise), Mathf.Lerp(-Half - 1.2f, 0, rise));
        Rig.localPosition = mouth;
        Rig.localRotation = Quaternion.Euler(Mathf.Lerp(-90, 0, rise), 0, 0);
        var r = Mathf.Lerp(1.04f, 1, rise) * (1 + flutter);
        // (Lying down, the envelope's own z is the height above the ground.)
        Env.localScale = new Vector3(r, (1 - sag - slump) * Mathf.Lerp(0.95f, 1, rise), Mathf.Lerp(fill, r, rise));
        // The load tapes, from the burner frame to the mouth.
        var top = new Vector3(0, BurnerY + 0.05f, 0);
        for (var i = 0; i < 4; i++)
        {
            var a = (45 + 90 * i) * Mathf.Deg2Rad;
            var from = top + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.38f;
            var to = Root.InverseTransformPoint(Rig.TransformPoint(new Vector3(Mathf.Cos(a) * Parts.Shape.Mouth * r, 0, Mathf.Sin(a) * Parts.Shape.Mouth * r)));
            Place(Tapes[i], from, to, 0.03f);
        }
    }

    static void Place(Transform t, Vector3 a, Vector3 b, float thick)
    {
        var size = Parts.Rope.Mesh.bounds.size;
        var dir = b - a;
        var len = dir.magnitude;
        if (len < 0.01f) { t.gameObject.SetActive(false); return; }
        if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        t.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
        t.localScale = new Vector3(thick / size.x, len / size.y, thick / size.z);
        var b0 = Parts.Rope.Mesh.bounds;
        t.localPosition = a - t.localRotation * Vector3.Scale(new Vector3(b0.center.x, b0.min.y, b0.center.z), t.localScale);
    }
}
