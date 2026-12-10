namespace HotAirBalloon;

// The wind a balloon drifts with. The game's wind sets the main direction; higher up it turns and grows stronger, in
// layers that change from day to day, so steering is choosing the height whose wind goes your way. Every machine works
// out the same field from the host's seed and direction.
public static class Wind
{
    public static int Seed;
    public static float Base;
    public static float Low = 1.2f, High = 8.5f, HighAt = 450, Turn = 0.55f;

    // The host reads its own wind once a world is entered.
    public static void Init()
    {
        Seed = Random.Range(1, 1 << 20);
        Base = 0;
        try
        {
            var z = Sons.Atmosphere.WindManager._instance ? Sons.Atmosphere.WindManager._instance._windZone : null;
            if (z)
            {
                var f = z.transform.forward;
                Base = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            }
        }
        catch (Exception e) { Core.Err(e); }
    }

    static float Day
    {
        get
        {
            // (A dedicated server is in the world without a player: it counts the days too, or its wind would not be theirs.)
            try { return Core.Ds || TheForest.Utils.LocalPlayer.IsInWorld ? Mathf.Floor((float)Sons.Environment.TimeOfDayHolder.GetTimeOfDay().ToSeconds() / 86400f) : 0; }
            catch { return 0; }
        }
    }

    static float _day = -1, _dayAt = -10;

    // Wind at a point (m/s, horizontal), agl: height above the ground there.
    public static Vector3 At(Vector3 p, float agl)
    {
        if (Time.time - _dayAt > 5) { _dayAt = Time.time; _day = Day; }
        var s = (Seed % 997) * 0.37f + _day * 1.618f;
        var y = Mathf.Max(0, p.y);
        // Each layer about 80 m thick turns the wind a little further, back and forth.
        var angle = Base + y * Turn + 40 * Mathf.Sin(y / 95 + s) + 25 * (Mathf.PerlinNoise(s, y / 160) - 0.5f);
        var speed = Mathf.Lerp(Low, High, Mathf.Clamp01(y / HighAt)) * (0.75f + 0.5f * Mathf.PerlinNoise(s + 3, Time.time * 0.02f + y / 300));
        // Close to the ground the trees and the ground hold it back.
        speed *= Mathf.Lerp(0.25f, 1, Mathf.Clamp01(agl / 20));
        var a = angle * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * speed;
    }
}
