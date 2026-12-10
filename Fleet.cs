using Sons.Gui.Input;
using SonsSdk;
using TheForest.Utils;

namespace HotAirBalloon;

public class Data
{
    public int Version = 1;
    public int Seed;
    public float Base;
    // Per balloon: x, y, z, yaw, fuel, holes, rope out.
    public List<float[]> Balloons = new();
}

// Every balloon in the world: made when a blueprint is finished, flown, saved. What the player can do with the one
// they look at is offered with the game's own key prompt.
public static class Fleet
{
    public const int Vodka = 414, ClothItem = 415, LighterIcon = 413;
    public static readonly List<Balloon> All = new();
    static Data _saved;
    static float _nextFocus, _nextCheck;
    static Transform _ui;
    static Option _focus;

    struct Option
    {
        public Balloon B;
        public Vector3 At;
        public string Text;
        public int Icon;
        public Action Do;
    }

    public static Balloon Find(int id) => All.FirstOrDefault(b => b.Id == id);

    public static Balloon Nearest(Vector3 p, float reach = 1e9f)
    {
        Balloon best = null;
        var bd = reach * reach;
        foreach (var b in All)
        {
            var d = (b.Pos - p).sqrMagnitude;
            if (d < bd) { bd = d; best = b; }
        }
        return best;
    }

    public static Balloon Spawn(int id, Vector3 pos, float yaw, bool announce)
    {
        if (!Parts.Find()) { Core.Log("parts not ready"); return null; }
        if (id <= 0) id = All.Count == 0 ? 1 : All.Max(x => x.Id) + 1;
        var b = new Balloon { Id = id, Pos = pos, Yaw = yaw, HeardYaw = yaw, HeardPos = pos };
        b.Build();
        All.Add(b);
        if (announce) Net.State(b);
        return b;
    }

    public static void Remove(Balloon b)
    {
        if (b == null) return;
        if (Ride.B == b) Ride.Off(true);
        b.Destroy();
        All.Remove(b);
    }

    // A blueprint finished here (on the host).
    public static void Built(Vector3 pos, float yaw)
    {
        var b = Spawn(0, pos, yaw, true);
        if (b != null) Core.Log($"balloon {b.Id} built at {pos:F0}");
    }

    public static void Enter()
    {
        Parts.Find();
        if (Core.Host)
        {
            Wind.Init();
            if (_saved != null)
            {
                if (_saved.Seed != 0) { Wind.Seed = _saved.Seed; Wind.Base = _saved.Base; }
                foreach (var s in _saved.Balloons)
                {
                    if (s.Length < 7) continue;
                    var b = Spawn(0, new Vector3(s[0], s[1], s[2]), s[3], false);
                    if (b == null) continue;
                    b.Fuel = s[4];
                    b.Holes = (int)s[5];
                    b.RopeOut = s[6] > 0;
                }
                _saved = null;
            }
        }
    }

    public static void Clear()
    {
        Ride.Off(false);
        Ride.Reset();
        Rope.Clear();
        foreach (var b in All) b.Destroy();
        All.Clear();
        Fx.Clear();
        if (_ui) Object.Destroy(_ui.gameObject);
        _ui = null;
        _focus = default;
    }

    // ---------------------------------------------------------------- save

    public static Data Save()
    {
        var d = new Data { Seed = Wind.Seed, Base = Wind.Base };
        if (Core.Client) return d;
        foreach (var b in All)
        {
            // A balloon in the air is put down where it was over, laid out, its burner cold.
            var p = b.Pos;
            p.y = b.Ground(p);
            d.Balloons.Add(new[] { p.x, p.y, p.z, b.Yaw, b.Fuel, b.Holes, b.RopeOut ? 1 : 0 });
        }
        if (d.Balloons.Count == 0 && _saved != null) return _saved;
        return d;
    }

    public static void Load(Data d)
    {
        _saved = d;
        if (Core.InGame && Core.Host && All.Count == 0) Enter();
    }

    // ---------------------------------------------------------------- what players do (decided by the host)

    public static bool Do(Balloon b, Net.Kind kind, int arg, ulong who)
    {
        switch (kind)
        {
            case Net.Kind.Board:
            {
                if (arg < 0 || arg >= b.Spots.Length || b.Spots[arg] != 0) return false;
                var was = b.SpotOf(who);
                if (was >= 0) b.Spots[was] = 0;
                b.Spots[arg] = who;
                break;
            }
            case Net.Kind.Leave:
            {
                var was = b.SpotOf(who);
                if (was < 0) return false;
                b.Spots[was] = 0;
                if (was == 0) { b.Blast = b.Vent = false; b.Turn = 0; }
                break;
            }
            case Net.Kind.Fuel:
                b.Fuel = Mathf.Min(Tune.BottleSeconds * Tune.TankBottles, b.Fuel + arg);
                break;
            case Net.Kind.Light:
                b.Lit = arg == 1 && b.Fuel > 0;
                break;
            case Net.Kind.Rope:
                b.RopeOut = arg == 1;
                break;
            case Net.Kind.Patch:
                b.Holes = Mathf.Max(0, b.Holes - Mathf.Max(1, arg));
                break;
            case Net.Kind.Hurt:
                b.Holes = Mathf.Min(Tune.Shredded + 4, b.Holes + Mathf.Max(1, arg));
                break;
        }
        Seated(b);
        return true;
    }

    // Who stands where changed: the local player goes where the host says.
    public static void Seated(Balloon b)
    {
        // (A dedicated server stands in no basket: its id, 0, is every free spot's.)
        if (Core.Ds) return;
        var mine = b.SpotOf(Core.Me);
        if (mine >= 0)
        {
            if ((Ride.B != b || Ride.Spot != mine) && !Ride.JustLeft(b)) Ride.Board(b, mine);
        }
        else if (Ride.B == b) Ride.Off(true);
    }

    // ---------------------------------------------------------------- every frame

    public static void Tick()
    {
        var dt = Time.deltaTime;
        if (!Core.Ds) Ride.Tick();
        foreach (var b in All)
        {
            if (!b.Root) continue;
            if (b.Mine)
            {
                var lit = b.Lit;
                b.Simulate(dt);
                if (Core.Online && Time.time >= b.NextPose)
                {
                    var busy = !b.Grounded || b.Blast || b.HasRiders || b.Inflate is > 0.01f and < 0.99f;
                    b.NextPose = Time.time + (busy ? 1 / 12f : 1);
                    Net.Pose(b);
                }
                // Ran dry: everyone hears from the host that the burner is out.
                if (lit && !b.Lit && Core.Host) Net.State(b);
            }
            else b.Follow(dt);
        }
        if (Core.Host && Core.Online && Time.time > _nextCheck)
        {
            // A player who left the game leaves their spot.
            _nextCheck = Time.time + 1;
            foreach (var b in All)
            {
                var changed = false;
                for (var i = 0; i < b.Spots.Length; i++)
                    if (b.Spots[i] != 0 && b.Spots[i] != Core.Me && !Core.PlayerById(b.Spots[i])) { b.Spots[i] = 0; changed = true; }
                if (changed) Net.State(b);
            }
        }
        // A dedicated server only flies the balloons nobody pilots: no prompt, nobody to look or press a key.
        if (Core.Ds) return;
        if (Time.time >= _nextFocus) Focus();
        var map = Sons.Input.InputSystem.InputMapping.@default;
        if (_focus.Do != null && LocalPlayer.IsInWorld && map.Take.WasPressedThisFrame())
        {
            var act = _focus.Do;
            _focus = default;
            Core.Safe(act);
            _nextFocus = 0;
        }
    }

    public static void Late()
    {
        var dt = Time.deltaTime;
        foreach (var b in All)
        {
            b.Show(dt);
            if (!Core.Ds) Ride.Others(b);
        }
        // (The server only keeps where each basket is: nobody of its own to hold, no rope to climb.)
        if (Core.Ds) return;
        Ride.Late();
        foreach (var b in All) Rope.Late(b);
    }

    // ---------------------------------------------------------------- the prompt

    static void Focus()
    {
        _nextFocus = Time.time + 0.1f;
        var best = default(Option);
        var cam = LocalPlayer.MainCamTr;
        if (LocalPlayer.IsInWorld && cam && !Rope.Busy && All.Count > 0)
        {
            var eye = cam.position;
            var look = cam.forward;
            var score = 0.8f;
            void Offer(Balloon b, Vector3 at, string text, int icon, Action act, float reach = 3.2f)
            {
                var to = at - eye;
                var d = to.magnitude;
                if (d > reach || d < 0.05f) return;
                var s = Vector3.Dot(to / d, look);
                if (s <= score) return;
                score = s;
                best = new Option { B = b, At = at, Text = text, Icon = icon, Do = act };
            }
            var inv = LocalPlayer.Inventory;
            foreach (var b in All)
            {
                if (!b.Root || (b.Pos - eye).sqrMagnitude > 20 * 20) continue;
                var aboard = Ride.B == b;
                var low = b.Agl < 1.6f;
                var cap = Tune.BottleSeconds * Tune.TankBottles;
                // The burner: lit or put out by anyone who can reach it.
                if (b.Burning) Offer(b, b.BurnerPos, Lang.T(Lang.PutOut), LighterIcon, () => { Net.Act(b, Net.Kind.Light, 0); Fx.Lit(b, false); });
                else if (b.Fuel > 0) Offer(b, b.BurnerPos, Lang.T(Lang.Light), LighterIcon, () => { Net.Act(b, Net.Kind.Light, 1); Fx.Lit(b, true); });
                if (b.Fuel < cap - 1 && inv && inv.AmountOf(Vodka, true, false) > 0)
                    Offer(b, b.CanPos, $"{Lang.T(Lang.AddFuel)} ({Mathf.CeilToInt(b.Fuel / Tune.BottleSeconds)}/{Tune.TankBottles})", Vodka, () =>
                    {
                        if (inv.AmountOf(Vodka, true, false) <= 0) return;
                        inv.RemoveItem(Vodka, 1, false, false, false, null, false);
                        Net.Act(b, Net.Kind.Fuel, (int)Tune.BottleSeconds);
                        Fx.Pour(b);
                    });
                else if (b.Fuel <= 0) Offer(b, b.CanPos, $"{Lang.T(Lang.AddFuel)} ({Lang.T(Lang.NoFuel)})", Vodka, null);
                if (aboard)
                {
                    var me = Ride.Spot;
                    var spot = b.SpotPos(me);
                    if (low) Offer(b, spot + (spot - b.Pos).normalized * 0.7f + Vector3.up * 1.1f, Lang.T(Lang.StepOut), -1, () => { Ride.Off(true); Net.Leave(b); });
                    if (me != 0 && b.Spots[0] == 0) Offer(b, b.SpotPos(0) + Vector3.up * 1.3f, Lang.T(Lang.TakeBurner), -1, () => Net.Board(b, 0));
                    var spool = b.RopeTop + Vector3.up * 0.1f;
                    if (!b.RopeOut) Offer(b, spool, Lang.T(Lang.Throw), Model.RopeItem, () => Net.Act(b, Net.Kind.Rope, 1));
                    else
                    {
                        Offer(b, spool, Lang.T(Lang.Pull), Model.RopeItem, () => { Net.Act(b, Net.Kind.Rope, 0); });
                        if (!low && Rope.CanDown(b)) Offer(b, spool - (b.Rot * Vector3.forward) * -0.5f + Vector3.up * 0.2f, Lang.T(Lang.ClimbDown), Model.RopeItem, () => Rope.Down(b));
                    }
                }
                else if (Ride.B == null)
                {
                    // Into the basket over the rim, while it sits on the ground or hangs low.
                    var feet = LocalPlayer.Transform.position.y;
                    if (b.FreeSpot() >= 0 && b.Pos.y - feet < 1.3f && b.Pos.y - feet > -2.2f)
                    {
                        var side = b.Root.InverseTransformPoint(eye);
                        side.y = 0;
                        var rim = b.Root.TransformPoint(side.normalized * Balloon.Half + Vector3.up * (Balloon.Wall + 0.1f));
                        Offer(b, rim, Lang.T(Lang.Board), -1, () => Climb(b), 3);
                    }
                    if (b.Holes > 0 && b.Inflate < 0.5f && inv && inv.AmountOf(ClothItem, true, false) > 0)
                        Offer(b, b.Rig.position + b.Rig.up * 5 + Vector3.up * 0.6f, $"{Lang.T(Lang.Patch)} ({b.Holes})", ClothItem, () =>
                        {
                            if (inv.AmountOf(ClothItem, true, false) <= 0) return;
                            inv.RemoveItem(ClothItem, 1, false, false, false, null, false);
                            Net.Act(b, Net.Kind.Patch, 1);
                            Fx.Patched(b);
                        }, 6);
                }
            }
        }
        _focus = best;
        Prompt(ref _ui, best.At, best.Icon, best.Text != null ? best.Text : null);
    }

    // In over the rim: the spot nearest to where they stand (the burner spot if it is free and close).
    static void Climb(Balloon b)
    {
        var me = LocalPlayer.Transform.position;
        var best = -1;
        var bd = float.MaxValue;
        for (var i = 0; i < b.Spots.Length; i++)
        {
            if (b.Spots[i] != 0) continue;
            var d = (b.SpotPos(i) - me).sqrMagnitude;
            if (d < bd) { bd = d; best = i; }
        }
        if (best >= 0) Net.Board(b, best);
    }

    // ---------------------------------------------------------------- the game's own key prompt

    static Texture _grab;
    static bool _grabSearched;

    static Texture Icon(int item)
    {
        if (item > 0) return Sons.Items.Core.ItemDatabaseManager.ItemById(item)?._uiData?._icon;
        if (!_grabSearched)
        {
            _grabSearched = true;
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
                if (t.name == "GrabIcon") { _grab = t; break; }
        }
        return _grab;
    }

    static void Prompt(ref Transform ui, Vector3 at, int item, string text)
    {
        var show = text != null;
        if (!ui)
        {
            if (!show) return;
            ui = SonsUiTools.CreateLinkUi(null, "screen.interact", 4.5f, true);
        }
        if (show)
        {
            var l = ui.GetComponent<LinkUiElement>();
            var icon = Icon(item);
            if (l._texture != icon || l._text != text)
            {
                ui.gameObject.SetActive(false);
                l.SetApplyTexture(true);
                l.SetTexture(icon);
                l._applyText = true;
                l.SetText(text);
            }
            ui.position = at;
        }
        if (ui.gameObject.activeSelf != show) ui.gameObject.SetActive(show);
    }
}
