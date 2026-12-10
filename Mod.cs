using System.Globalization;
using System.Reflection;
using RedLoader;
using SonsSdk;
using SonsSdk.Attributes;
using SUI;
using TheForest.Utils;

namespace HotAirBalloon;

public class HotAirBalloonMod : SonsMod, ICustomSaveable<Data>, IOnBeforeLoadSaveReceiver
{
    public string Name => "HotAirBalloon";
    public bool IncludeInPlayerSave => false;
    public Data Save() => Fleet.Save();
    public void Load(Data data) => Fleet.Load(data);
    // (Before the save is read: its data must find the mod registered, and the kits in it their blueprint.)
    public void OnBeforeLoadSave()
    {
        Setup();
        Blueprint.Register();
    }

    protected override void OnInitializeMod() => Config.Init();

    bool _setup;

    protected override void OnSdkInitialized()
    {
        // (A settings page is for a screen: a dedicated server has none, and never gets here anyway.)
        if (!Core.Ds) SettingsRegistry.CreateSettings(this, null, typeof(Config));
        Setup();
    }

    // A dedicated server never calls OnSdkInitialized: it sets up here, and starts once the world has ground.
    protected override void OnGameStart()
    {
        Setup();
        // (A client joining a game never reads a save, so this is where its blueprint gets registered.)
        Blueprint.Register();
        Core.Started = true;
    }

    void Setup()
    {
        if (_setup) return;
        _setup = true;
        SonsSaveTools.Register(this);
        Blueprint.Register();
        Core.Boot();
    }

    // The commands that act where the player stands: nobody stands anywhere on a dedicated server.
    static bool NoPlayer()
    {
        if (!Core.Ds && LocalPlayer.Transform) return false;
        if (Core.Ds) Core.Log("this command needs a player (not on a dedicated server)");
        return true;
    }

    static float F(string s, float d) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
    static string[] Args(string a) => (a ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

    // A balloon a few metres in front of you (host or alone).
    [DebugCommand("balloon_spawn")]
    static void Spawn(string a)
    {
        if (NoPlayer() || Core.Client) return;
        var f = LocalPlayer.Transform.forward;
        f.y = 0;
        f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        var p = LocalPlayer.Transform.position + f * 5;
        p.y = Core.Ground(p);
        var b = Fleet.Spawn(0, p, Quaternion.LookRotation(f).eulerAngles.y, true);
        if (b == null) return;
        b.Fuel = Tune.BottleSeconds * Tune.TankBottles;
        Net.State(b);
        Core.Log($"balloon {b.Id} at {p:F1}");
    }

    // balloon_fuel [bottles]: fills the nearest balloon's tank.
    [DebugCommand("balloon_fuel")]
    static void Fuel(string a)
    {
        if (NoPlayer() || Fleet.Nearest(LocalPlayer.Transform.position) is not { } b) return;
        Net.Act(b, Net.Kind.Fuel, (int)(F(Args(a).FirstOrDefault(), Tune.TankBottles) * Tune.BottleSeconds));
    }

    // balloon_hurt [holes]: tears the nearest balloon.
    [DebugCommand("balloon_hurt")]
    static void Hurt(string a)
    {
        if (NoPlayer() || Fleet.Nearest(LocalPlayer.Transform.position) is not { } b) return;
        Net.Hurt(b, (int)F(Args(a).FirstOrDefault(), 4));
    }

    [DebugCommand("balloon_remove")]
    static void Remove(string a)
    {
        if (NoPlayer() || Core.Client || Fleet.Nearest(LocalPlayer.Transform.position) is not { } b) return;
        Net.Gone(b);
        Fleet.Remove(b);
    }

    [DebugCommand("balloon_status")]
    static void Status(string a)
    {
        foreach (var b in Fleet.All)
            Core.Log($"#{b.Id} pos={b.Pos:F1} agl={b.Agl:F1} vel={b.Vel:F2} heat={b.Heat:F1} inflate={b.Inflate:F2} fuel={b.Fuel:F0}s lit={b.Lit} holes={b.Holes} rope={b.RopeOut} grounded={b.Grounded} spots={string.Join(",", b.Spots.Select(s => s == 0 ? "-" : s == Core.Me ? "me" : "p"))}");
        Core.Log($"ride={(Ride.B?.Id ?? 0)} spot={Ride.Spot} wind={Wind.At(LocalPlayer.Transform ? LocalPlayer.Transform.position : Vector3.zero, 50):F2}");
    }

    // balloon_tune: list every number; balloon_tune <name> <value> to change one live.
    [DebugCommand("balloon_tune")]
    static void TuneCmd(string a)
    {
        var parts = Args(a);
        var fields = new[] { typeof(Tune), typeof(Fx), typeof(Wind), typeof(Rope) }
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static)).Where(f => !f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(float)).ToList();
        if (parts.Length < 2)
        {
            foreach (var f in fields) Core.Log($"{f.DeclaringType.Name}.{f.Name} = {f.GetValue(null)}");
            return;
        }
        var field = fields.FirstOrDefault(f => string.Equals(f.Name, parts[0], StringComparison.OrdinalIgnoreCase));
        if (field == null) { Core.Log("no such number: " + parts[0]); return; }
        field.SetValue(null, F(parts[1], (float)field.GetValue(null)));
        Core.Log($"{field.Name} = {field.GetValue(null)}");
    }
}

public static class Config
{
    public static ConfigCategory Category;
    public static ConfigEntry<bool> ShowLegend;

    public static bool Legend => ShowLegend?.Value ?? true;

    public static void Init()
    {
        Category = ConfigSystem.CreateFileCategory("HotAirBalloon", "Hot Air Balloon", "HotAirBalloon.cfg");
        ShowLegend = Category.CreateEntry("legend", true, "Controls legend", "Show the controls while in a basket.");
    }
}
