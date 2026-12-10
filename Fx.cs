using Sons.Items.Core;
using TheForest.Utils;

namespace HotAirBalloon;

// What a balloon shows and sounds like: the pilot light and the roaring blast (the game's own torch flames, the light
// they throw up into the envelope), the wind and creak at height, the rope, the landings. No words on screen.
public static class Fx
{
    public const string BlastEvent = "event:/combat/aerosol_flamer", PilotEvent = "event:/fire/fire_standing",
        WindEvent = "event:/ambient/wind/wind_sfx", CreakEvent = "event:/ambient/wind/wind_wood_structure_creaking",
        FlapEvent = "event:/SotF Events/world_objects/cloth_flapping";
    const string Ignite = "event:/SotF Events/player sounds/Lighter_arc", Out = "event:/SotF Events/player sounds/Lighter Close",
        RopeOut = "event:/SotF Events/player sounds/Build Sounds/build_rope", RopeIn = "event:/player/foley/new_pickups/pickup_rope",
        Bottle = "event:/SotF Events/player sounds/Inv/Pickups/pickup_VodkaBottle", Wicker = "event:/player/foley/new_pickups/pickup_rope",
        Soft = "event:/player/foley/body_fall", Hard = "event:/SotF Events/player sounds/Build Sounds/build_destruction_wood",
        Brush = "event:/SotF Events/player sounds/Glider/Glider_Impact", Patch = "event:/SotF Events/player sounds/Crafting/BoneArmour/crafting_boneArmour_tieRope";

    // What a balloon can bump into and stand on: the ground, rocks, trees, buildings.
    static int _solid;
    public static int Solid => _solid != 0 ? _solid : _solid = LayerMask.GetMask("Terrain", "Default", "Prop", "TreeTrunk", "BasicCollider", "Structure") | 1;

    class Look
    {
        public ParticleSystem[] Pilot, Blast;
        public UnityEngine.Light Light;
        public UnityEngine.Rendering.HighDefinition.HDAdditionalLightData Hd;
        public FMOD.Studio.EventInstance Roar, Hiss, Wind, Creak, Flap;
        public float Glow, Flicker;
    }

    static readonly Dictionary<Balloon, Look> _looks = new();
    static GameObject _torch;
    static bool _searched;
    public static float BlastSize = 1.1f, BlastSpeed = 5.5f, BlastLife = 0.45f, BlastRate = 70, PilotSize = 0.22f;
    public static float PilotLumen = 600, BlastLumen = 42000;

    // Looked up once a game is loaded.
    static void Find()
    {
        if (_searched) return;
        _searched = true;
        try
        {
            foreach (var ps in Resources.FindObjectsOfTypeAll<ParticleSystem>())
            {
                if (!ps || ps.gameObject.scene.IsValid() || ps.name != "RisingFlamesA" || ps.transform.root.name != "WallTorchStructure") continue;
                _torch = ps.gameObject;
                break;
            }
            Core.Log("fx torch flames=" + (bool)_torch);
        }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Clear()
    {
        foreach (var l in _looks.Values) StopSounds(l);
        _looks.Clear();
        _searched = false;
        _torch = null;
    }

    static ParticleSystem[] Flames(Transform parent, bool blast)
    {
        if (!_torch) return Array.Empty<ParticleSystem>();
        var go = Object.Instantiate(_torch, parent);
        go.name = blast ? "Blast" : "Pilot";
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        var list = go.GetComponentsInChildren<ParticleSystem>(true);
        foreach (var ps in list)
        {
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            if (blast)
            {
                main.startSizeMultiplier = BlastSize;
                main.startLifetimeMultiplier = BlastLife;
                main.startSpeedMultiplier = BlastSpeed;
                main.maxParticles = 400;
                var em = ps.emission;
                em.enabled = true;
                em.rateOverTime = new ParticleSystem.MinMaxCurve(0);
            }
            else
            {
                main.startSizeMultiplier = PilotSize;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
        go.SetActive(true);
        return list;
    }

    public static void Attach(Balloon b)
    {
        // (A dedicated server shows nothing: no flames, glow or sound, and Show then does nothing either.)
        if (Core.Ds) return;
        Find();
        try
        {
            var l = new Look();
            l.Pilot = Flames(b.Flame, false);
            l.Blast = Flames(b.Flame, true);
            var lg = new GameObject("Glow");
            lg.transform.SetParent(b.Flame, false);
            lg.transform.localPosition = new Vector3(0, 1.4f, 0);
            l.Light = lg.AddComponent<UnityEngine.Light>();
            l.Light.type = LightType.Point;
            l.Light.range = 30;
            l.Light.color = new Color(1, 0.62f, 0.3f);
            l.Light.shadows = LightShadows.None;
            l.Hd = lg.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>() ?? lg.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
            l.Light.enabled = false;
            _looks[b] = l;
        }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Detach(Balloon b)
    {
        if (_looks.TryGetValue(b, out var l)) StopSounds(l);
        _looks.Remove(b);
    }

    static void StopSounds(Look l)
    {
        Core.Stop(ref l.Roar);
        Core.Stop(ref l.Hiss);
        Core.Stop(ref l.Wind);
        Core.Stop(ref l.Creak);
        Core.Stop(ref l.Flap);
    }

    public static void Show(Balloon b, float dt)
    {
        if (!_looks.TryGetValue(b, out var l)) return;
        var blast = b.Blast && b.Burning;
        var pilot = b.Burning;
        foreach (var ps in l.Pilot)
        {
            if (!ps) continue;
            if (pilot && !ps.isEmitting) ps.Play(true);
            else if (!pilot && ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        foreach (var ps in l.Blast)
        {
            if (!ps) continue;
            var em = ps.emission;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(blast ? BlastRate : 0);
            if (blast && !ps.isPlaying) ps.Play(true);
        }
        // The flame lights the envelope from inside: a soft glow for the pilot light, a roar of orange for a blast.
        l.Glow = Mathf.MoveTowards(l.Glow, blast ? 1 : pilot ? 0.02f : 0, dt * (blast ? 6 : 3));
        l.Flicker = Mathf.PerlinNoise(Time.time * 9, b.Id) * 0.35f + 0.65f;
        var lumen = (l.Glow > 0.02f ? Mathf.Lerp(PilotLumen, BlastLumen, l.Glow) : PilotLumen * l.Glow / 0.02f) * l.Flicker;
        var on = lumen > 5;
        if (l.Light && l.Light.enabled != on) l.Light.enabled = on;
        if (on && l.Hd) l.Hd.SetIntensity(lumen, UnityEngine.Rendering.HighDefinition.LightUnit.Lumen);
        // Sounds, only near a listener.
        var cam = LocalPlayer.MainCamTr;
        var near = cam && (cam.position - b.Pos).sqrMagnitude < 160 * 160;
        var at = b.BurnerPos;
        if (near)
        {
            Core.Loop(ref l.Roar, BlastEvent, at, blast ? 1 : 0, 0.75f);
            if (!blast && l.Roar.isValid()) Core.Stop(ref l.Roar);
            Core.Loop(ref l.Hiss, PilotEvent, at, pilot ? 0.35f : 0, 1.3f);
            if (!pilot && l.Hiss.isValid()) Core.Stop(ref l.Hiss);
            // Up high, the wind and the creak of the basket for whoever is in it.
            var aboard = Ride.B == b || Rope.Climbing(b);
            var high = !b.Grounded ? Mathf.Clamp01(b.Agl / 40) : 0;
            Core.Loop(ref l.Wind, WindEvent, cam.position, aboard ? high * 0.55f : 0, 1);
            Core.Loop(ref l.Creak, CreakEvent, b.Pos + Vector3.up, aboard && !b.Grounded ? 0.35f + 0.4f * Mathf.Clamp01(b.Tilt.magnitude / 5) : 0, 1);
            var torn = Mathf.Clamp01((b.Holes - 2) / 8f);
            Core.Loop(ref l.Flap, FlapEvent, b.Pos + Vector3.up * (Balloon.MouthY + 8), b.Inflate > 0.3f ? torn * 0.9f + (b.Inflate < 0.95f && pilot ? 0.4f : 0) : 0, 0.8f);
        }
        else StopSounds(l);
    }

    public static void Lit(Balloon b, bool on) => Core.Sound(on ? Ignite : Out, b.BurnerPos, 1, on ? 1 : 0.8f);
    public static void Pour(Balloon b) => Core.Sound(Bottle, b.CanPos, 1, 0.8f);
    public static void Lines(Balloon b, bool on) => Core.Sound(on ? RopeOut : RopeIn, b.RopeTop, 1, 1);
    public static void Step(Balloon b) => Core.Sound(Wicker, b.Pos + Vector3.up * 0.6f, 0.8f, 0.7f);
    public static void Jump(Balloon b) => Core.Sound(Wicker, b.Pos + Vector3.up, 0.8f, 0.9f);
    public static void Patched(Balloon b) => Core.Sound(Patch, b.Pos + Vector3.up, 1, 1);
    public static void Bump(Balloon b) => Core.Sound(Brush, b.Pos + Vector3.up * 2, 0.8f, 0.7f);

    public static void Thump(Balloon b, float speed)
    {
        if (Core.Ds) return;
        Core.Sound(speed > Tune.SafeLanding * 1.6f ? Hard : Soft, b.Pos, Mathf.Clamp01(0.4f + speed / 8), 0.75f);
        try
        {
            if (speed > 1.5f) Sons.Weapon.ImpactEffectManager.SpawnSplash(Sons.Weapon.ImpactEffectManager.ParticleType.Dirt, b.Pos, Quaternion.LookRotation(Vector3.up), false);
        }
        catch (Exception e) { Core.Err(e); }
    }
}
