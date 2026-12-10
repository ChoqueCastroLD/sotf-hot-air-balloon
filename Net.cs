using Bolt;
using SonsSdk.Networking;
using UdpKit;

namespace HotAirBalloon;

// The host owns every balloon: that it exists, who stands where, the fuel, the holes, the rope, the burner being lit.
// Whoever stands at the burner flies it and sends where it is a dozen times a second; the host passes it on.
// Alone, none of this is sent.
public class Net : Packets.NetEvent
{
    public enum Kind : byte { Board = 1, Leave, Fuel, Light, Rope, Patch, Hurt }
    const byte HelloMsg = 1, StateMsg = 2, PoseMsg = 3, AskMsg = 4, WindMsg = 5, GoneMsg = 6, BuiltMsg = 7;

    public static readonly Net Event = new();
    public override string Id => "HotAirBalloon_Net";

    static GlobalTargets Out => Core.Client ? GlobalTargets.OnlyServer : GlobalTargets.Others;

    public static void Hello()
    {
        // Host: the wind, and every balloon for players already in (a dedicated server may take its time to start).
        if (!Core.Client)
        {
            Wind();
            foreach (var b in Fleet.All) State(b);
            return;
        }
        var p = Event.NewPacket(1, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(HelloMsg);
        Event.Send(p);
    }

    static void V3(UdpPacket p, Vector3 v) { p.WriteFloat(v.x); p.WriteFloat(v.y); p.WriteFloat(v.z); }
    static Vector3 V3(UdpPacket p) => new(p.ReadFloat(), p.ReadFloat(), p.ReadFloat());

    public static void Wind()
    {
        if (!Core.Online || Core.Client) return;
        var p = Event.NewPacket(12, GlobalTargets.Others);
        p.Packet.WriteByte(WindMsg);
        p.Packet.WriteInt(HotAirBalloon.Wind.Seed);
        p.Packet.WriteFloat(HotAirBalloon.Wind.Base);
        Event.Send(p);
    }

    // Host: everything about one balloon.
    public static void State(Balloon b)
    {
        if (!Core.Online || Core.Client) return;
        var p = Event.NewPacket(96, GlobalTargets.Others);
        p.Packet.WriteByte(StateMsg);
        p.Packet.WriteInt(b.Id);
        V3(p.Packet, b.Pos);
        p.Packet.WriteFloat(b.Yaw);
        p.Packet.WriteFloat(b.Fuel);
        p.Packet.WriteFloat(b.Heat);
        p.Packet.WriteFloat(b.Inflate);
        p.Packet.WriteInt(b.Holes);
        p.Packet.WriteByte((byte)((b.Lit ? 1 : 0) | (b.RopeOut ? 2 : 0) | (b.Grounded ? 4 : 0)));
        foreach (var s in b.Spots) p.Packet.WriteULong(s);
        Event.Send(p);
    }

    public static void Gone(Balloon b)
    {
        if (!Core.Online || Core.Client) return;
        var p = Event.NewPacket(8, GlobalTargets.Others);
        p.Packet.WriteByte(GoneMsg);
        p.Packet.WriteInt(b.Id);
        Event.Send(p);
    }

    // The machine that flies it: where it is and how hot it burns.
    public static void Pose(Balloon b)
    {
        if (!Core.Online) return;
        var p = Event.NewPacket(64, Out);
        WritePose(p.Packet, b.Id, b.Pos, b.Vel, b.Yaw, b.Heat, b.Inflate, b.Fuel, (byte)((b.Blast ? 1 : 0) | (b.Vent ? 2 : 0) | (b.Grounded ? 4 : 0) | (b.Lit ? 8 : 0)));
        Event.Send(p);
    }

    static void WritePose(UdpPacket p, int id, Vector3 pos, Vector3 vel, float yaw, float heat, float inflate, float fuel, byte flags)
    {
        p.WriteByte(PoseMsg);
        p.WriteInt(id);
        V3(p, pos);
        V3(p, vel);
        p.WriteFloat(yaw);
        p.WriteFloat(heat);
        p.WriteFloat(inflate);
        p.WriteFloat(fuel);
        p.WriteByte(flags);
    }

    // Something a player does to a balloon: done at once by the host (or alone), asked of the host by a client.
    public static void Act(Balloon b, Kind kind, int arg = 0)
    {
        if (!Core.Client)
        {
            if (Fleet.Do(b, kind, arg, Core.Me)) State(b);
            return;
        }
        var p = Event.NewPacket(24, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(AskMsg);
        p.Packet.WriteInt(b.Id);
        p.Packet.WriteByte((byte)kind);
        p.Packet.WriteInt(arg);
        p.Packet.WriteULong(Core.Me);
        Event.Send(p);
    }

    // A client finished a balloon blueprint: the host makes the balloon.
    public static void Built(Vector3 pos, float yaw)
    {
        var p = Event.NewPacket(20, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(BuiltMsg);
        V3(p.Packet, pos);
        p.Packet.WriteFloat(yaw);
        Event.Send(p);
    }

    public static void Board(Balloon b, int spot) => Act(b, Kind.Board, spot);
    public static void Leave(Balloon b) => Act(b, Kind.Leave);
    public static void Hurt(Balloon b, int holes) => Act(b, Kind.Hurt, holes);

    public override void Read(UdpPacket packet, BoltConnection from)
    {
        if (!Core.InGame) return;
        try { Handle(packet); }
        catch (Exception e) { Core.Err(e); }
    }

    static void Handle(UdpPacket packet)
    {
        var msg = packet.ReadByte();
        switch (msg)
        {
            case HelloMsg:
                if (Core.Client) return;
                Wind();
                foreach (var b in Fleet.All) State(b);
                break;
            case WindMsg:
                HotAirBalloon.Wind.Seed = packet.ReadInt();
                HotAirBalloon.Wind.Base = packet.ReadFloat();
                break;
            case GoneMsg:
                Fleet.Remove(Fleet.Find(packet.ReadInt()));
                break;
            case StateMsg:
            {
                var id = packet.ReadInt();
                var at = V3(packet);
                var b = Fleet.Find(id) ?? Fleet.Spawn(id, at, 0, false);
                if (b == null) return;
                var yaw = packet.ReadFloat();
                var fuel = packet.ReadFloat();
                var heat = packet.ReadFloat();
                var inflate = packet.ReadFloat();
                b.Holes = packet.ReadInt();
                var flags = packet.ReadByte();
                b.Lit = (flags & 1) != 0;
                b.RopeOut = (flags & 2) != 0;
                b.Fuel = fuel;
                if (!b.Mine || b.HeardAt < 0)
                {
                    b.Heat = heat;
                    b.Inflate = inflate;
                    if (b.HeardAt < 0) { b.Pos = at; b.Yaw = yaw; b.HeardYaw = yaw; b.HeardPos = at; b.HeardAt = Time.time; }
                }
                for (var i = 0; i < b.Spots.Length; i++) b.Spots[i] = packet.ReadULong();
                Fleet.Seated(b);
                break;
            }
            case PoseMsg:
            {
                var id = packet.ReadInt();
                var b = Fleet.Find(id);
                var pos = V3(packet);
                var vel = V3(packet);
                var yaw = packet.ReadFloat();
                var heat = packet.ReadFloat();
                var inflate = packet.ReadFloat();
                var fuel = packet.ReadFloat();
                var flags = packet.ReadByte();
                if (b == null || b.Mine) return;
                b.HeardPos = pos;
                b.HeardVel = vel;
                b.HeardYaw = yaw;
                b.HeardAt = Time.time;
                b.Heat = heat;
                b.Inflate = inflate;
                b.Fuel = fuel;
                b.Blast = (flags & 1) != 0;
                b.Vent = (flags & 2) != 0;
                var grounded = (flags & 4) != 0;
                if (grounded && !b.Grounded && b.LastVy < -1) b.Landed(-b.LastVy);
                b.LastVy = vel.y;
                b.Grounded = grounded;
                // (The host keeps the burner's state: lit or out is its word, but running dry happens where it flies.)
                if ((flags & 8) == 0 && b.Lit && fuel <= 0) b.Lit = false;
                if (!Core.Client)
                {
                    // (Relayed as heard, not as smoothed here.)
                    var p = Event.NewPacket(64, GlobalTargets.Others);
                    WritePose(p.Packet, id, pos, vel, yaw, heat, inflate, fuel, flags);
                    Event.Send(p);
                }
                break;
            }
            case BuiltMsg:
            {
                if (Core.Client) return;
                var pos = V3(packet);
                var yaw = packet.ReadFloat();
                Blueprint.Finish(pos, yaw);
                break;
            }
            case AskMsg:
            {
                if (Core.Client) return;
                var b = Fleet.Find(packet.ReadInt());
                var kind = (Kind)packet.ReadByte();
                var arg = packet.ReadInt();
                var who = packet.ReadULong();
                if (b != null && Fleet.Do(b, kind, arg, who)) State(b);
                break;
            }
        }
    }
}
